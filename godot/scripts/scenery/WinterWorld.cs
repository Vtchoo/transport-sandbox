using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public sealed class WinterState
{
    public Dictionary<int, float[]> RailSnow { get; set; } = new();
    public List<TrackVector> Trees { get; set; } = new();
    public bool Enabled { get; set; }
    public bool DayNight { get; set; } = true;
    public double Hour { get; set; } = 15;
    public double WeatherRemaining { get; set; } = 90;
    public int Weather { get; set; } = 1; // Clear, flurries, heavy snow.
    public double Snow { get; set; } = .65;
    public double Snowfall { get; set; } = .4;
    public uint Random { get; set; } = 20261225;
}

/// <summary>World-owned seasonal simulation. Bounded particles, batched bulbs and per-edge snow masks.</summary>
public partial class WinterWorld : Node3D
{
    public Main Game = null!;
    public WinterState State = new();
    public float Daylight { get; private set; } = 1;
    private DirectionalLight3D _sun = null!;
    private WorldEnvironment _environment = null!;
    internal WorldSnowfall Snowfall { get; private set; } = null!;
    private readonly Dictionary<int, WinterRail> _rails = new();
    private readonly WinterRailTransitions _railTransitions = new();
    private readonly Dictionary<int, SnowPlowParticles> _plows = new();
    private double _refresh;
    private Node3D _trees = null!;
    private readonly List<Node3D> _treeVisuals = new();
    public static readonly Color[] LightColors = { new("ff3434"), new("46ff70"), new("ffc84d"), new("469bff"), new("ff65ec") };
    public WinterState Capture()
    {
        var coverage = State.RailSnow.Where(pair => Game.TrackNetwork.Edges.ContainsKey(pair.Key))
            .ToDictionary(pair => pair.Key, pair => (float[])pair.Value.Clone());
        foreach (var (id, rail) in _rails) if (Game.TrackNetwork.Edges.ContainsKey(id)) coverage[id] = rail.Capture();
        return new() { Enabled = State.Enabled, DayNight = State.DayNight, Hour = State.Hour,
            WeatherRemaining = State.WeatherRemaining, Weather = State.Weather, Snow = State.Snow,
            Snowfall = State.Snowfall, Random = State.Random, Trees = new(State.Trees), RailSnow = coverage };
    }
    public void Restore(WinterState state)
    {
        State = state;
        State.RailSnow ??= new();
        foreach (var (id, rail) in _rails) if (State.RailSnow.TryGetValue(id, out var cover)) rail.Restore(cover);
        State.Hour = double.IsFinite(State.Hour) ? ((State.Hour % 24) + 24) % 24 : 15;
        State.Weather = Math.Clamp(State.Weather, 0, 2);
        State.Snow = double.IsFinite(State.Snow) ? Math.Clamp(State.Snow, 0, 1) : .65;
        State.Snowfall = double.IsFinite(State.Snowfall) ? Math.Clamp(State.Snowfall, 0, 1) : .4;
        State.WeatherRemaining = double.IsFinite(State.WeatherRemaining) ? Math.Clamp(State.WeatherRemaining, 0, 300) : 90;
        RebuildTrees();
        SetEnabled(State.Enabled);
    }
    public void SetEnabled(bool enabled)
    {
        State.Enabled = enabled;
        foreach (var bulb in GetTree().GetNodesInGroup("christmas_lights").OfType<Node3D>()) bulb.Visible = enabled;
        if (IsInstanceValid(_trees)) _trees.Visible = enabled;
        UpdateEnvironment();
        _refresh = 1;
    }
    public override void _Ready()
    {
        AddToGroup("winter_world");
        _trees = new() { Name = "PlantedChristmasTrees" }; AddChild(_trees);
        RebuildTrees();
        Game.Camera.Space.Rebased += Rebase;
        Game.TrackNetwork.Changed += _railTransitions.Invalidate;
        _sun = Game.GetChildren().OfType<DirectionalLight3D>().First();
        _environment = Game.GetChildren().OfType<WorldEnvironment>().First();
        Snowfall = new() { SourcePosition = Game.Camera.Position + Vector3.Up * 15 };
        AddChild(Snowfall);
        UpdateEnvironment();
    }
    public static ShaderMaterial BulbMaterial() => new() { Shader = GD.Load<Shader>("res://shaders/christmas_lights.gdshader") };
    internal static CpuParticles3D Particles(int amount, float lifetime, float radius)
    {
        var material = new StandardMaterial3D { AlbedoColor = new(.92f, .96f, 1), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        return new() { Amount = amount, Lifetime = lifetime, Emitting = false,
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2, RadialSegments = 4, Rings = 1, Material = material },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            LocalCoords = false,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = .7f };
    }
    public override void _Process(double delta)
    {
        using var probe = FrameProbe.Measure("winter.update");
        double dt = Math.Clamp(delta, 0, .25);
        if (State.DayNight) State.Hour = (State.Hour + dt * 24 / 1200) % 24;
        if (State.Enabled)
        {
            State.WeatherRemaining -= dt;
            if (State.WeatherRemaining <= 0)
            {
                State.Random = unchecked(State.Random * 1664525 + 1013904223);
                State.Weather = (int)(State.Random % 3);
                State.WeatherRemaining = 90 + State.Random % 151;
            }
            double target = State.Weather == 0 ? 0 : State.Weather == 1 ? .35 : 1;
            State.Snowfall += (target - State.Snowfall) * (1 - Math.Exp(-dt / 8));
            State.Snow = Math.Clamp(State.Snow + State.Snowfall * dt / 600, 0, 1);
        }
        Snowfall.SourcePosition = Game.Camera.Position + Vector3.Up * 15;
        UpdateEnvironment();
        UpdatePlowSources();
        _refresh += dt;
        if (_refresh < .15) return;
        double elapsed = _refresh; _refresh = 0;
        UpdateRails(elapsed);
        UpdatePlowSources();
        UpdateVehicleLights();
    }
    private void UpdateEnvironment()
    {
        using var probe = FrameProbe.Measure("winter.environment");
        if (!IsInstanceValid(_sun)) return;
        double angle = (State.Hour - 6) * Math.Tau / 24;
        float altitude = (float)Math.Sin(angle);
        float daylight = Mathf.SmoothStep(-.12f, .35f, altitude);
        Daylight = daylight;
        var direction = new Vector3((float)Math.Cos(angle), Math.Max(.08f, altitude), -.35f).Normalized();
        _sun.Basis = Basis.LookingAt(-direction, Vector3.Up);
        _sun.ShadowEnabled = Game.GraphicsSettings.Shadows && daylight > .12f;
        _sun.LightEnergy = Mathf.Lerp(.055f, 1.8f, daylight);
        _sun.LightColor = new Color(.63f, .72f, 1).Lerp(new(1, .94f, .83f), daylight);
        _environment.Environment.AmbientLightEnergy = Mathf.Lerp(.08f, .65f, daylight);
        RenderingServer.GlobalShaderParameterSet("winter_enabled", State.Enabled ? 1f : 0f);
        RenderingServer.GlobalShaderParameterSet("winter_snow", State.Enabled ? (float)State.Snow : 0f);
        RenderingServer.GlobalShaderParameterSet("winter_daylight", daylight);
        RenderingServer.GlobalShaderParameterSet("winter_sun", direction);
        if (IsInstanceValid(Snowfall))
        {
            Snowfall.Emitting = State.Enabled && State.Snowfall > .03;
            Snowfall.Visible = State.Enabled;
            int amount = State.Weather == 2 ? 1800 : 650;
            if (Snowfall.Amount != amount) Snowfall.Amount = amount;
        }
    }
    private void UpdateVehicleLights()
    {
        using var probe = FrameProbe.Measure("winter.vehicle_lights");
        if (!State.Enabled) return;
        foreach (var parked in Game.Trains.Parked)
            foreach (var visual in parked.Visuals)
                ChristmasDecorations.DecorateVehicle(visual);
    }
    private void UpdateRails(double dt)
    {
        using var probe = FrameProbe.Measure("winter.rails");
        foreach (int id in _rails.Keys.ToArray())
            if (!Game.TrackRenderer.Holders.TryGetValue(id, out var holder) || _rails[id].GetParent() != holder)
            { if (IsInstanceValid(_rails[id])) _rails[id].QueueFree(); _rails.Remove(id); }
        if (!State.Enabled)
        {
            foreach (var rail in _rails.Values) rail.Visible = false;
            foreach (var plow in _plows.Values) plow.Emitting = false;
            return;
        }
        foreach (var (id, holder) in Game.TrackRenderer.Holders)
        {
            if (holder.GlobalBounds.GetCenter().DistanceSquaredTo(Game.Camera.Position) > 1500 * 1500) continue;
            if (!_rails.TryGetValue(id, out var rail))
            {
                rail = new WinterRail(new TrackCurve(Game.TrackNetwork.Controls(Game.TrackNetwork.Edges[id])),
                    Game.TrackNetwork.Edges[id].Gauge / 1000f);
                if (State.RailSnow.TryGetValue(id, out var cover)) rail.Restore(cover);
                holder.AddChild(rail); _rails[id] = rail;
            }
            rail.Visible = true;
            rail.Accumulate((float)(State.Snowfall * dt / 90));
        }
        var live = new HashSet<int>();
        using (FrameProbe.Measure("winter.train_clearing"))
        foreach (var parked in Game.Trains.Parked)
        {
            live.Add(parked.Id);
            var train = Game.Trains.Builder.Get(parked.Id);
            bool cleared = false;
            if (Math.Abs(train.Speed) > .2 && parked.Supported)
                // Keep the four-metre mask footprint inside the train, including its
                // filtered edge, so snow disappears beneath the body rather than ahead.
                for (double offset = -train.Length / 2 + Math.Min(4,train.Length/4);
                    offset <= train.Length / 2 - Math.Min(4,train.Length/4); offset += 2)
                {
                    try
                    {
                        var sample = parked.Route != null ? parked.Route.Sample(parked.Position, offset) : Game.Trains.Placement.Sample(parked.Position, offset);
                        if (_rails.TryGetValue(sample.Position.Edge, out var rail)) cleared |= rail.Clear(sample.Position.U);
                    }
                    catch (InvalidOperationException) { }
                }
            if (!_plows.TryGetValue(parked.Id, out var particles))
            {
                particles = new SnowPlowParticles();
                AddChild(particles); _plows[parked.Id] = particles;
            }
            particles.Emitting = cleared && Math.Abs(train.Speed) > 1;
        }
        foreach (int id in _plows.Keys.Where(id => !live.Contains(id)).ToArray()) { _plows[id].QueueFree(); _plows.Remove(id); }
        using (FrameProbe.Measure("winter.rail_transitions"))
            _railTransitions.Update(Game.TrackNetwork, _rails, State.RailSnow);
        using (FrameProbe.Measure("winter.mask_upload"))
            foreach (var rail in _rails.Values) rail.Upload();
    }
    private void UpdatePlowSources()
    {
        foreach (var parked in Game.Trains.Parked)
        {
            if (!_plows.TryGetValue(parked.Id, out var particles)) continue;
            var train = Game.Trains.Builder.Get(parked.Id);
            if (parked.Visuals.Length > 0)
            {
                bool forward = train.TravelDirection > 0;
                int index = forward ? 0 : parked.Visuals.Length - 1;
                var pose = parked.Visuals[index].Pose;
                if (pose != null)
                {
                    var facing = (pose.Front - pose.Rear).Normalized() * train.Items[index].Facing * (forward ? 1 : -1);
                    particles.SourcePosition = pose.Center + facing * (float)(train.Items[index].Definition.Length / 2) + Vector3.Up * .3f;
                    particles.Forward = facing;
                    particles.TrainSpeed = (float)Math.Abs(train.Speed);
                }
            }
        }
    }
    public void PlantTree()
    {
        if (!State.Enabled || State.Trees.Count >= 2000) return;
        var target = Game.Camera.WorldTarget + new TrackVector(8, 0, 0);
        State.Trees.Add(new(target.X, Game.Generator.HeightWorld(target.X, target.Z), target.Z));
        var tree = ChristmasDecorations.ChristmasTree();
        _trees.AddChild(tree); _treeVisuals.Add(tree);
        tree.Position = Game.Camera.Space.ToLocal(State.Trees[^1]);
    }
    private void RebuildTrees()
    {
        if (!IsInstanceValid(_trees)) return;
        foreach (var visual in _treeVisuals) { _trees.RemoveChild(visual); visual.QueueFree(); }
        _treeVisuals.Clear();
        State.Trees ??= new();
        foreach (var point in State.Trees.Take(2000))
        {
            var tree = ChristmasDecorations.ChristmasTree();
            _trees.AddChild(tree); _treeVisuals.Add(tree); tree.Position = Game.Camera.Space.ToLocal(point);
        }
        _trees.Visible = State.Enabled;
    }
    private void Rebase(TrackVector shift)
    {
        for (int i = 0; i < _treeVisuals.Count; i++) _treeVisuals[i].Position = Game.Camera.Space.ToLocal(State.Trees[i]);
        Snowfall.Rebase(shift.Float());
        foreach (var plow in _plows.Values) plow.Rebase(shift.Float());
    }
    public override void _ExitTree()
    {
        Game.Camera.Space.Rebased -= Rebase;
        Game.TrackNetwork.Changed -= _railTransitions.Invalidate;
        RenderingServer.GlobalShaderParameterSet("winter_enabled", 0f);
        RenderingServer.GlobalShaderParameterSet("winter_snow", 0f);
        RenderingServer.GlobalShaderParameterSet("winter_daylight", 1f);
        RenderingServer.GlobalShaderParameterSet("winter_sun", new Vector3(-.7f,.8f,-.4f).Normalized());
    }
}
