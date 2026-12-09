using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>Applies the browser's independent body/bogie/rigid-section poses to named imported parts.</summary>
public partial class PosedVehicleVisual : Node3D
{
    public VehicleDefinition Definition { get; }
    public VehicleVisual Vehicle { get; }
    public VehiclePose? Pose { get; private set; }
    public int Gauge { get; }
    public uint RenderLayers { get; private set; } = TransportSandbox.RenderViews.MainLayer;
    public void SetRenderLayers(uint layers)
    {
        if (RenderLayers == layers) return;
        RenderLayers = layers; Visible = layers != 0;
    }
    public void StoreHiddenPose(VehiclePose pose) => Pose = pose;
    private readonly List<StandardMaterial3D> _ghostMaterials = new();
    private readonly Dictionary<ulong, StandardMaterial3D> _ghostMaterialCache = new();
    public override void _ExitTree()
    {
        foreach (var material in _ghostMaterials) material.Dispose();
        _ghostMaterials.Clear(); _ghostMaterialCache.Clear();
    }
    public PosedVehicleVisual(VehicleDefinition definition, int gauge, bool preview = false, string? livery = null, bool reversed = false)
    {
        Definition = definition; Gauge = gauge;
        Vehicle = new(definition, gauge, reversed, livery: livery, cargoPreview: preview);
        AddChild(Vehicle);
        _distanceGear=DistanceRunningGear.TryCreate(Vehicle.Model);
        if (preview) TintParts(Vehicle);
    }
    private void TintParts(Node node)
    {
        if (node is MeshInstance3D mesh)
            for (int i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
            {
                var original = mesh.GetActiveMaterial(i) as StandardMaterial3D;
                ulong id = original?.GetInstanceId() ?? 0;
                if (!_ghostMaterialCache.TryGetValue(id, out var material))
                {
                    material = original != null ? (StandardMaterial3D)original.Duplicate() : new StandardMaterial3D();
                    material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                    material.AlbedoColor = material.AlbedoColor with { A = Math.Min(material.AlbedoColor.A, .42f) };
                    material.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
                    material.EmissionEnabled = true;
                    _ghostMaterialCache[id] = material;
                    _ghostMaterials.Add(material);
                }
                mesh.SetSurfaceOverrideMaterial(i, material);
                mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
        foreach (var child in node.GetChildren()) TintParts(child);
    }
    public void Tint(bool valid)
    {
        foreach (var material in _ghostMaterials)
        {
            material.Emission = new(valid ? "143d23" : "861817");
            material.EmissionEnergyMultiplier = valid ? .22f : .65f;
        }
    }
    private readonly Dictionary<string, Node3D> _parts = new();
    private readonly Dictionary<Node3D, Transform3D> _renderTransforms = new();
    private Vector3? _appliedCenter;
    internal Transform3D RenderTransform(Node3D part) => _renderTransforms.TryGetValue(part, out var transform) ? transform : part.GlobalTransform;
    private void SetPartTransform(Node3D part, Transform3D transform, bool parentMoved)
    {
        if (parentMoved || !_renderTransforms.TryGetValue(part, out var prior) || prior != transform) part.GlobalTransform = transform;
        _renderTransforms[part] = transform;
    }
    private Node3D Part(string name)
    {
        if (!_parts.TryGetValue(name, out var part))
            _parts[name] = part = Vehicle.Model.FindChild(name, true, false) as Node3D ?? throw new InvalidOperationException("Missing imported model part: " + name);
        return part;
    }
    public void Apply(VehiclePose pose)
    {
        Pose = pose;
        bool moved = _appliedCenter != pose.Center;
        if (moved) Position = pose.Center;
        _appliedCenter = pose.Center;
        ApplyParts(Definition, pose, "", moved);
        if (Vehicle.CargoFill != null) SetPartTransform(Vehicle.CargoFill, VehicleTilt.BodyTransform(Definition, pose), moved);
    }
    private void ApplyParts(VehicleDefinition definition, VehiclePose pose, string prefix, bool parentMoved)
    {
        var bodyTransform = VehicleTilt.BodyTransform(definition, pose);
        var body = Part(prefix + "body");
        parentMoved |= !_renderTransforms.TryGetValue(body, out var priorBody) || priorBody != bodyTransform;
        SetPartTransform(body, bodyTransform, parentMoved);
        if (definition.Tilt is { } tilt)
            foreach (var stable in tilt.StabilizedParts)
                SetPartTransform(Part(prefix + stable.Node), new(pose.Basis, pose.BodyCenter + pose.Basis * stable.Position), parentMoved);
        SetPartTransform(Part(prefix + "bogie_0"), new(TrackRenderer.Frame(pose.FrontDirection), pose.Front), parentMoved);
        SetPartTransform(Part(prefix + "bogie_1"), new(TrackRenderer.Frame(pose.RearDirection), pose.Rear), parentMoved);
        if (definition.FrontConnection.SharedBogie || definition.RearConnection.SharedBogie)
        {
            Part(prefix + "bogie_0").Visible = pose.FrontBogieVisible;
            Part(prefix + "bogie_1").Visible = pose.RearBogieVisible;
        }
        for (int i = 0; i < pose.Sections.Length; i++) ApplyParts(definition.Sections[i].Definition, pose.Sections[i], $"{prefix}section_{i}_", parentMoved);
        if (pose.ArticulatedParts is { } parts)
        {
            for(int i=0;i<parts.Length;i++)
            {
                var part=parts[i];var config=definition.ArticulatedParts[i];
                var origin=config.Pivot is { } pivot?bodyTransform*pivot:part.Position;
                SetPartTransform(Part(part.Node), new(TrackRenderer.Frame(part.Direction),origin), parentMoved);
            }
        }
    }
    public IEnumerable<ExhaustOutlet> Exhausts()
    {
        var body = Part(Definition.Sections.Count == 0 ? "body" : "section_0_body");
        foreach (var outlet in Definition.Exhausts)
        {
            var local = outlet.Position;
            if (Definition.Sections.Count > 0) local.Z -= (float)Definition.Sections[0].Offset;
            yield return outlet with {
                Position = body.GlobalTransform * local,
                Direction = outlet.Direction != null || outlet.Steam ? body.GlobalBasis * outlet.EmissionDirection : null
            };
        }
    }
    private AnimationPlayer[]? _runningGear;
    private double _wheelPhase;
    private double? _renderedWheelTurns;
    private readonly DistanceRunningGear? _distanceGear;
    public double WheelTurns { get; private set; }
    public void AdvanceRunningGear(double distance, bool animate = true)
    {
        WheelTurns += distance / (Math.Tau * Definition.RunningGearWheelRadius);
        if (!animate) return;
        if (_renderedWheelTurns == WheelTurns) return;
        if (_runningGear == null)
        {
            _runningGear = Vehicle.Model.FindChildren("*", "AnimationPlayer", true, false).Cast<AnimationPlayer>().ToArray();
            foreach (var player in _runningGear)
            {
                var name = player.GetAnimationList().FirstOrDefault(n => n.EndsWith("running_gear"));
                if (name != null) { player.Play(name); player.Pause(); }
            }
        }
        _wheelPhase = ((WheelTurns % 1) + 1) % 1;
        _distanceGear?.ApplyDistance(WheelTurns*Math.Tau*Definition.RunningGearWheelRadius);
        foreach (var player in _runningGear)
            if (!string.IsNullOrEmpty(player.AssignedAnimation)) player.Seek(_wheelPhase, true);
        _renderedWheelTurns = WheelTurns;
    }
    public static VehiclePose Straight(VehicleDefinition definition, Vector3 center, Vector3 direction, int facing = 1)
    {
        direction *= facing;
        TrainSample Sample(TrainPosition _,double distance)=>new(center+direction*(float)distance,direction,default);
        return new(center, center + direction * (float)(definition.BodySupports?.Front ?? definition.BogieCenters / 2), center + direction * (float)(definition.BodySupports?.Rear ?? -definition.BogieCenters / 2), direction, direction,
            System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(definition.Sections, s => Straight(s.Definition, center + direction * (float)s.Offset, direction))),
            VehicleArticulation.Sample(definition,center,TrackRenderer.Frame(direction),default,Sample),definition.BodySupports!=null?center:null);
    }
}
