using Godot;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public partial class TrackVisual : Node3D
{
    public TrackGeometry Geometry
    {
        get;
    }
    private readonly List<(SleeperBatch Data, MultiMeshInstance3D Visual, MultiMesh Multi)> _sleepers = new();
    private readonly List<int> _sleeperCounts = new();
    private Vector3? _lodEye;
    private Transform3D _lodTransform;
    private Aabb _bounds;
    private uint? _layers;
    private int _lodEpoch = -1;
    private double _lodTravel, _lodSlack;
    internal int SleeperChecks { get; private set; }
    internal uint SurfaceLayers => _layers ?? RenderViews.MainLayer;
    internal readonly List<MeshInstance3D> StaticSurfaces = new();
    internal static string SurfaceRole(TrackSurface s) => s.Name == "Ballast" ? "Ballast" : s.Name.StartsWith("PlatformEdge") ? "PlatformEdge" : s.Name.StartsWith("Platform") ? "Platform" : "Rail";
    public Aabb GlobalBounds => GlobalTransform * _bounds;
    public void UpdateVisibility(RenderViews views, Aabb? bounds = null, bool reuseSleeperLod = true)
    {
        uint layers = views.Layers(bounds ?? GlobalBounds);
        if (_layers != layers)
        { _layers = layers; Visible = layers != 0; RenderViews.SetLayers(this, layers); }
        if (layers == 0) return;
        var transform = GlobalTransform;
        // Nearest-eye distance is 1-Lipschitz: the accumulated maximum eye motion bounds
        // every batch's distance change, even if the nearest camera switches between views.
        if (reuseSleeperLod && _lodEpoch == views.EyeEpoch && _lodTransform == transform && views.EyeTravel - _lodTravel <= _lodSlack) return;
        _lodEye = null;
        _lodEpoch = views.EyeEpoch; _lodTransform = transform; _lodTravel = views.EyeTravel;
        _lodSlack = double.PositiveInfinity;
        for (int i = 0; i < _sleepers.Count; i++)
        {
            var (data, visual, multi) = _sleepers[i]; var point = transform * data.Center;
            double distance = point.DistanceTo(views.NearestEye(point));
            SleeperChecks++;
            int count = data.Update(distance);
            if (reuseSleeperLod) _lodSlack = System.Math.Min(_lodSlack, data.StableDistance(distance));
            if (_sleeperCounts[i] == count) continue;
            _sleeperCounts[i] = count; multi.VisibleInstanceCount = count; visual.Visible = count > 0;
        }
    }
    public TrackVisual(TrackGeometry geometry, bool preview = false, bool invalid = false)
    {
        Geometry = geometry;
        Position = geometry.Anchor;
        StandardMaterial3D Material(string color, float roughness, float metal = 0, float opacity = 1)
        {
            var material = new StandardMaterial3D { AlbedoColor = new(color), Roughness = roughness, Metallic = metal, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
            if (preview)
            {
                material.AlbedoColor = new Color(invalid ? "ff4545" : "7aefc1") { A = opacity };
                material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
                material.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;
            }
            return material;
        }
        var steel = Material("a2acaf", .3f, .7f, .42f);
        var ballast = Material("77766b", 1, 0, .25f);
        var slab = Material("94918a", .95f, 0, .45f);
        var edge = Material("e9ce75", .95f, 0, .45f);
        // Opaque surfaces with the same material need only one draw. Preserve the
        // separate preview surfaces so transparent sorting behaves as before.
        var surfaces = preview ? geometry.Surfaces : geometry.Surfaces.GroupBy(SurfaceRole)
            .Select(g => TrackSurface.Combine(g.Key, g)).ToArray();
        foreach (var surface in surfaces)
        {
            var material = surface.Name == "Ballast" ? ballast : surface.Name.StartsWith("PlatformEdge") ? edge : surface.Name.StartsWith("Platform") ? slab : steel;
            var mesh = surface.CreateMesh();
            _bounds = _bounds.Merge(mesh.GetAabb());
            var visual = new MeshInstance3D { Name = surface.Name, Mesh = mesh, MaterialOverride = material,
                CastShadow = preview ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On };
            StaticSurfaces.Add(visual); AddChild(visual);
        }
        var sleeperMesh = new BoxMesh { Size = geometry.SleeperSize, Material = Material("605346", .95f) };
        foreach (var batch in geometry.Sleepers)
        {
            var instances = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = sleeperMesh, InstanceCount = batch.Transforms.Length };
            for (int i = 0; i < batch.Transforms.Length; i++)
                instances.SetInstanceTransform(i, batch.Transforms[i]);
            var visual = new MultiMeshInstance3D { Name = "Sleepers", Multimesh = instances,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(visual);
            _sleepers.Add((batch, visual, instances)); _sleeperCounts.Add(-1);
        }
    }
    public void UpdateSleeperLod(Vector3 eye)
    {
        var transform = GlobalTransform;
        if (_lodEye == eye && _lodTransform == transform) return;
        _lodEpoch = -1;
        _lodEye = eye; _lodTransform = transform;
        for (int i = 0; i < _sleepers.Count; i++)
        {
            var (data, visual, multi) = _sleepers[i];
            int count = data.Update(eye.DistanceTo(transform * data.Center));
            if (_sleeperCounts[i] == count) continue;
            _sleeperCounts[i] = count;
            multi.VisibleInstanceCount = count; visual.Visible = count > 0;
        }
    }
    public override void _ExitTree() { foreach (var (_, _, multi) in _sleepers) multi.Dispose(); }
}
