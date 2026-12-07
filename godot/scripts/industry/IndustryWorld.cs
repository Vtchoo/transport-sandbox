using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox;

/// <summary>Discovery, distance-culling, manual placement and industry windows. Simulation stays loaded.</summary>
public partial class IndustryWorld : Node3D
{
    public TerrainGenerator Generator = null!;
    public TerrainWorld? Terrain;
    public TrackNetwork Network = null!;
    public WorldCamera Camera = null!;
    public TrackEditor TrackEditor = null!;
    public TrainEditor Trains = null!;
    public TrainWindows TrainUI = null!;
    public WindowManager Windows = null!;
    public CanvasLayer Interface = null!;
    public IndustrySimulation Simulation = null!;
    public readonly HashSet<string> Regions = new();
    public readonly Dictionary<string, GameWindow> Views = new();
    public GameWindow ListWindow = null!;
    private VBoxContainer _list = null!;
    internal readonly Dictionary<string, IndustryWindow> DetailViews = new();
    private readonly Dictionary<string, Camera3D> _viewCameras = new();
    private readonly Dictionary<string, Node3D> _visuals = new();
    private readonly Dictionary<string, int> _visualStages = new();
    private IndustryOverlay _overlay = null!;
    private PointerMessage _message = null!;
    private Task<IndustryState[]>? _generation;
    private string _pendingRegion = "";
    private int _epoch, _generationEpoch, _nextManual = 1;
    private string? _placing;
    private Node3D? _preview;
    private TrackVector? _previewPoint;
    private double _tick, _refresh;
    private bool _connectionsDirty = true;
    private readonly Dictionary<int, (TrackVector[] Controls, TrackVector[] Points)> _townRails = new();
    private readonly Dictionary<string, double> _townRetry = new();
    private double _townClock;
    private bool _townRailsDirty = true;
    private bool _sceneryDirty;
    private int _scenerySites = -1;
    private readonly Dictionary<int, (int Station, TrackVector[] Controls, StationPolyline Line)> _platformCache = new();
    public bool Placing => _placing != null;
    public const float DrawDistance = 3500;
    internal int WorldVisualCount => _visuals.Count;
    internal bool HasWorldVisual(string id) => _visuals.ContainsKey(id);
    public override void _Ready()
    {
        Simulation ??= new(IndustryCatalog.Load(), Generator.Settings.CargoHandling);
        Simulation.GrowTown = GrowTown;
        Network.Changed += Changed; Network.Space.Rebased += Rebased;
        Trains.ServiceStation = Service;
        Trains.EndCargoVisit = Simulation.EndVisit;
        Trains.CargoServiceStatus = id => Simulation.ServiceMessages.GetValueOrDefault(id);
        ListWindow = Windows.Create("Industries and towns", WindowPlacement.Center, new(470, 460));
        var placement = new HFlowContainer(); ListWindow.Body.AddChild(placement);
        foreach (var type in Simulation.Catalog.Types.Values)
        {
            var button = new Button { Text = "+ " + type.Name, TooltipText = "Place an industry manually" }; UiSkin.Button(button); placement.AddChild(button);
            button.Pressed += () => BeginPlacement(type.Id);
        }
        _list = new(); ListWindow.Body.AddChild(_list);
        ListWindow.Opened += RefreshList;
        ListWindow.StateChanged += () => { if (!ListWindow.Visible || ListWindow.IsCollapsed) CancelPlacement(); };
        _overlay = new() { Industries = this }; Interface.AddChild(_overlay);
        _message = new(); Interface.AddChild(_message);
        TrackEditor.EnabledChanged += TrackMode;
        Windows.StackingChanged += ActiveTool;
        RefreshList();
    }
    private void Changed() { _connectionsDirty = true; _townRailsDirty = true; _townRetry.Clear(); }
    private bool GrowTown(IndustryState town, int population)
    {
        if (_townRetry.GetValueOrDefault(town.Id) > _townClock) return false;
        if (_townRailsDirty)
        {
            foreach (var edge in Network.Edges.Values)
            {
                var controls = Network.WorldControls(edge);
                if (!_townRails.TryGetValue(edge.Id, out var cached) || !cached.Controls.AsSpan().SequenceEqual(controls))
                {
                    var curve = new TrackCurve(controls); int steps = Math.Max(1, (int)Math.Ceiling(curve.Length / 8));
                    _townRails[edge.Id] = (controls, Enumerable.Range(0, steps + 1).Select(i => curve.PointAt((double)i / steps)).ToArray());
                }
            }
            foreach (int id in _townRails.Keys.Where(id => !Network.Edges.ContainsKey(id)).ToArray()) _townRails.Remove(id);
            _townRailsDirty = false;
        }
        var rails = _townRails.Values.Select(r => r.Points).Where(points => points.Any(p => Math.Abs(p.X - town.Position.X) < 720 && Math.Abs(p.Z - town.Position.Z) < 720)).ToArray();
        var sites = Simulation.Industries.Values.Where(i => i.Id != town.Id && Math.Abs(i.Position.X - town.Position.X) < 800 && Math.Abs(i.Position.Z - town.Position.Z) < 800).ToArray();
        bool Clear(TrackVector p, double radius) => !rails.Any(r => IndustrySimulation.DistanceTo(r, p) < radius + 8)
            && !sites.Any(i => i.Type == "town" ? i.Town?.Buildings.Any(b => Math.Abs(p.X - b.Position.X) < radius + 9 && Math.Abs(p.Z - b.Position.Z) < radius + 9) == true
                : Math.Abs(p.X - i.Position.X) < radius + 42 && Math.Abs(p.Z - i.Position.Z) < radius + 40);
        int revision = town.Town?.Revision ?? 0;
        bool result = TownGrowth.Ensure(town, population, Generator.HeightWorld, Clear, Generator.SeaLevel);
        if ((town.Town?.Revision ?? 0) != revision) { _connectionsDirty = true; _sceneryDirty = true; }
        if (!result) _townRetry[town.Id] = _townClock + 30;
        return result;
    }
    private void Rebased(TrackVector shift)
    {
        foreach (var (id, visual) in _visuals) visual.Position = Network.Space.ToLocal(Simulation.Industries[id].Position);
        if (_previewPoint is { } p && _preview != null) _preview.Position = Network.Space.ToLocal(p);
        foreach (string id in _viewCameras.Keys) UpdateViewCamera(id);
    }
    private void TrackMode(bool enabled) { if (enabled) CancelPlacement(); }
    private void ActiveTool() { if (Placing && Windows.Active != ListWindow) CancelPlacement(); }
    public override void _ExitTree()
    {
        Network.Changed -= Changed; Network.Space.Rebased -= Rebased; TrackEditor.EnabledChanged -= TrackMode;
        Windows.StackingChanged -= ActiveTool;
        Trains.ServiceStation = null; Trains.EndCargoVisit = null; Trains.CargoServiceStatus = null;
        Simulation.GrowTown = null;
        if (IsInstanceValid(_overlay)) _overlay.QueueFree();
        if (IsInstanceValid(_message)) _message.QueueFree();
    }
    public void OpenList() { CancelPlacement(); TrackEditor.SetEnabled(false); Trains.CancelPlacement(); TrainUI.CancelOrderPicking(); RefreshList(); ListWindow.Open(); }
    private void RefreshList()
    {
        if (!ListWindow.Visible) return;
        foreach (var child in _list.GetChildren()) { _list.RemoveChild(child); child.QueueFree(); }
        UiSkin.Label(_list, $"{Simulation.Industries.Count} discovered industries and towns", 11);
        foreach (var industry in Simulation.Industries.Values.OrderBy(i => i.Type).ThenBy(i => i.Id, StringComparer.Ordinal))
        {
            var p = industry.Position;
            var button = new Button { Text = $"{DisplayName(industry)}  |  X {p.X:F0}, Z {p.Z:F0}", Alignment = HorizontalAlignment.Left, ClipText = true, TooltipText = industry.Id };
            UiSkin.Button(button); _list.AddChild(button); button.Pressed += () => OpenIndustry(industry.Id);
        }
    }
    public void OpenIndustry(string id)
    {
        if (!Simulation.Industries.TryGetValue(id, out var industry)) return;
        CancelPlacement(); TrackEditor.SetEnabled(false); Trains.CancelPlacement(); TrainUI.CancelOrderPicking();
        if (!Views.TryGetValue(id, out var window))
        {
            window = Windows.Create(DisplayName(industry), WindowPlacement.Center, new(450, 460)); Views[id] = window;
            var view = new IndustryWindow(window, GetWorld3D(), () => Camera.GoTo(industry.Position), station => TrackEditor.Stations.Open(station));
            DetailViews[id] = view;
            Trains.RenderViews?.Register(view.Camera, () => view.Viewing, () => view.Camera.Far);
            _viewCameras[id] = view.Camera;
            view.Changed += () => { UpdateViewCamera(id); SyncVisuals(); };
            UpdateViewCamera(id);
        }
        RefreshDetails(id); UpdateViewCamera(id); window.Open();
    }
    private void UpdateViewCamera(string id)
    {
        if (!_viewCameras.TryGetValue(id, out var camera) || !Simulation.Industries.TryGetValue(id, out var industry)) return;
        var location = Network.Space.ToLocal(industry.Position);
        float scale = industry.Type == "town" ? (float)Math.Max(1, TownGeometry.Radius(industry) / 45) : 1;
        camera.Far = Math.Max(250, 350 * scale);
        camera.Position = location + new Vector3(86, 65, 95) * scale;
        camera.LookAt(location + new Vector3(0, 6, 0), Vector3.Up);
    }
    public string DisplayName(IndustryState state) => state.Type == "town" ? state.Name : Simulation.Catalog.Types[state.Type].Name;
    private void RefreshDetails(string id)
    {
        if (DetailViews.TryGetValue(id, out var view) && Simulation.Industries.TryGetValue(id, out var industry)) view.Refresh(Simulation, industry);
    }
    public void RefreshConnections()
    {
        using var probe = FrameProbe.Measure("industries.catchment");
        var platforms = Network.Edges.Values.Where(e => e.Station != 0).OrderBy(e => e.Id).Select(e =>
        {
            var controls = Network.WorldControls(e);
            if (_platformCache.TryGetValue(e.Id, out var cached) && cached.Station == e.Station && cached.Controls.AsSpan().SequenceEqual(controls)) return cached.Line;
            var curve = new TrackCurve(controls); int count = Math.Clamp((int)Math.Ceiling(curve.Length / 8), 1, 4096);
            var line = new StationPolyline(e.Station, Enumerable.Range(0, count + 1).Select(i => curve.PointAt((double)i / count)).ToArray(), e.Id);
            _platformCache[e.Id] = (e.Station, controls, line); return line;
        }).ToArray();
        foreach (int id in _platformCache.Keys.Where(id => !Network.Edges.TryGetValue(id, out var e) || e.Station == 0).ToArray()) _platformCache.Remove(id);
        if (_connectionsDirty || !platforms.SequenceEqual(Simulation.Platforms)) Simulation.SetPlatforms(platforms);
        _connectionsDirty = false;
    }
    public bool Service(TrainConsist train, int station, double seconds)
    {
        if (_connectionsDirty) RefreshConnections();
        var parked = Trains.Parked.FirstOrDefault(p => p.Id == train.Id); if (parked == null) return false;
        var route = parked.Route;
        return Simulation.Service(train, station, seconds, i =>
        {
            try
            {
                var position = route == null ? Trains.Placement.Sample(parked.Position, train.Offsets[i]).Position : route.Sample(parked.Position, train.Offsets[i]).Position;
                return Network.Edges.TryGetValue(position.Edge, out var edge) && edge.Station == station;
            }
            catch (InvalidOperationException) { return false; }
        });
    }
    public override void _Process(double delta)
    {
        using var updateProbe = FrameProbe.Measure("industries.update");
        _townClock += Math.Clamp(delta, 0, 1);
        if (_connectionsDirty) RefreshConnections();
        _tick += Math.Clamp(delta, 0, 1);
        while (_tick >= .25) { Simulation.Advance(.25); _tick -= .25; }
        _refresh -= delta;
        if (_refresh > 0) return; _refresh = .25;
        Discover(); SyncVisuals();
        RefreshSceneryClearance();
        foreach (var (id, window) in Views) if (window.Visible && !window.IsCollapsed) { RefreshDetails(id); if (Simulation.Industries[id].Type == "town") UpdateViewCamera(id); }
        if (Placing)
        {
            if (Trains.Placing || TrainUI.PickingOrder) { CancelPlacement(); return; }
            var point = Camera.GroundPoint(Generator); _previewPoint = Network.Space.ToWorld(point);
            if (_preview != null) _preview.Position = point;
        }
    }
    private void Discover()
    {
        if (_generation != null)
        {
            if (!_generation.IsCompleted) return;
            try
            {
                if (_generationEpoch == _epoch)
                {
                    foreach (var state in _generation.GetAwaiter().GetResult())
                        if (!Simulation.Industries.ContainsKey(state.Id) && IndustryGeneration.SiteClear(state, Simulation.Industries.Values)
                            && (state.Type != "town" || GrowTown(state, state.Population))) Simulation.Add(state);
                    Regions.Add(_pendingRegion); RefreshList();
                }
            }
            catch (Exception e) { GD.PushWarning("Industry generation: " + e.Message); }
            _generation = null;
        }
        int x = (int)Math.Floor(Camera.WorldTarget.X / IndustryGeneration.RegionSize), z = (int)Math.Floor(Camera.WorldTarget.Z / IndustryGeneration.RegionSize);
        foreach (var (dx, dz) in new[] { (0, 0), (-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (-1, 1), (1, -1), (1, 1) })
        {
            int rx = x + dx, rz = z + dz; string key = $"{rx}:{rz}"; if (Regions.Contains(key)) continue;
            _pendingRegion = key; _generationEpoch = _epoch;
            var settings = Generator.Settings with { Christmas = (GetTree().GetFirstNodeInGroup("winter_world") as WinterWorld)?.State.Enabled ?? Generator.Settings.Christmas }; _generation = Task.Run(() => IndustryGeneration.Generate(settings, rx, rz)); return;
        }
    }
    private void SyncVisuals()
    {
        var inspected = Views.Where(v => DetailViews[v.Key].Viewing && Simulation.Industries.ContainsKey(v.Key)).Select(v => v.Key).ToHashSet();
        var nearby = Simulation.Industries.Values.Where(i => (i.Position - Camera.WorldPosition).LengthSquared <= DrawDistance * DrawDistance).Select(i => i.Id).ToHashSet();
        nearby.UnionWith(inspected);
        foreach (var id in _visuals.Keys.Where(id => !nearby.Contains(id)).ToArray())
        { var visual = _visuals[id]; RemoveChild(visual); visual.QueueFree(); _visuals.Remove(id); _visualStages.Remove(id); }
        int Stage(IndustryState state) => state.Town?.Revision ?? 0;
        foreach (string id in nearby.Where(id => _visuals.ContainsKey(id) && _visualStages.GetValueOrDefault(id) != Stage(Simulation.Industries[id])).ToArray())
        { var old = _visuals[id]; RemoveChild(old); old.QueueFree(); _visuals.Remove(id); }
        int budget = 3;
        foreach (string id in nearby.Where(id => !_visuals.ContainsKey(id)).OrderByDescending(inspected.Contains))
        {
            if (!inspected.Contains(id) && budget-- <= 0) break;
            var state = Simulation.Industries[id]; var visual = state.Type == "town" ? TownGeometry.Create(state) : IndustryGeometry.Create(state.Type, state.Population);
            _visualStages[id] = Stage(state);
            visual.Position = Network.Space.ToLocal(state.Position); AddChild(visual); _visuals[id] = visual;
        }
    }
    private void RefreshSceneryClearance()
    {
        if (Terrain == null || !_sceneryDirty && _scenerySites == Simulation.Industries.Count) return;
        _scenerySites = Simulation.Industries.Count; _sceneryDirty = false;
        var boxes = new List<TreeExclusion>();
        foreach (var site in Simulation.Industries.Values)
        {
            if (site.Type != "town") { boxes.Add(new(site.Position.X - 38, site.Position.Z - 36, site.Position.X + 38, site.Position.Z + 36)); continue; }
            if (site.Town == null) continue;
            foreach (var house in site.Town.Buildings) boxes.Add(new(house.Position.X - 10, house.Position.Z - 10, house.Position.X + 10, house.Position.Z + 10));
            foreach (var road in site.Town.Roads)
            {
                var a = road.Points[0]; var b = road.Points[^1];
                boxes.Add(new(Math.Min(a.X, b.X) - 7, Math.Min(a.Z, b.Z) - 7, Math.Max(a.X, b.X) + 7, Math.Max(a.Z, b.Z) + 7));
            }
        }
        Terrain.SetSceneryClearance(boxes);
    }
    public void BeginPlacement(string type)
    {
        CancelPlacement(); TrackEditor.SetEnabled(false); Trains.CancelPlacement(); TrainUI.CancelOrderPicking();
        _placing = type; _preview = IndustryGeometry.Create(type); AddChild(_preview);
        _message.Display("Click terrain to place " + Simulation.Catalog.Types[type].Name + ". Esc cancels.", true, 10);
        _refresh = 0;
    }
    public void CancelPlacement()
    { _placing = null; _previewPoint = null; if (_preview != null) { _preview.QueueFree(); _preview = null; } }
    public IndustryState Place(string type, TrackVector position)
    {
        if (position.Y <= Generator.SeaLevel + 1) throw new InvalidOperationException("Place the industry on dry land.");
        if (Simulation.Industries.Values.Any(i => Math.Abs(i.Position.X - position.X) < 80 && Math.Abs(i.Position.Z - position.Z) < 75))
            throw new InvalidOperationException("Another industry occupies this site.");
        if (Simulation.Industries.Values.Where(i => i.Town != null).Any(i => i.Town!.Buildings.Any(h => Math.Abs(h.Position.X - position.X) < 45 && Math.Abs(h.Position.Z - position.Z) < 45)
            || i.Town.Roads.Any(r => IndustrySimulation.DistanceTo(r.Points, position) < 45)))
            throw new InvalidOperationException("Town streets or buildings occupy this site.");
        var industry = new IndustryState { Id = "manual-" + _nextManual++, Type = type, Position = position };
        if (type == "town" && !GrowTown(industry, 200)) throw new InvalidOperationException("Not enough dry, gently sloping land for a town away from tracks and industries.");
        Simulation.Add(industry); RefreshList(); SyncVisuals(); return industry;
    }
    public override void _UnhandledInput(InputEvent input)
    {
        if (Windows.HasModal) return;
        if (Placing && input is InputEventKey { Pressed: true, Keycode: Key.Escape })
        { CancelPlacement(); GetViewport().SetInputAsHandled(); return; }
        if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click) return;
        if (Placing)
        {
            try { var point = Network.Space.ToWorld(Camera.GroundPoint(Generator)); var state = Place(_placing!, point); CancelPlacement(); OpenIndustry(state.Id); }
            catch (InvalidOperationException e) { _message.Display(e.Message); }
            GetViewport().SetInputAsHandled(); return;
        }
        if (TrackEditor.Enabled || Trains.Placing || TrainUI.PickingOrder) return;
        var ray = Camera.ProjectRayOrigin(click.Position); var direction = Camera.ProjectRayNormal(click.Position);
        string? picked = null; float best = float.PositiveInfinity;
        foreach (var (id, visual) in _visuals)
        {
            if (Simulation.Industries[id].Type == "town" && TownGeometry.RayDistance(Simulation.Industries[id], Network.Space.ToWorld(ray), TrackVector.From(direction)) is { } hit && hit * hit < best)
            { best = (float)(hit * hit); picked = id; continue; }
            var p = new Plane(Vector3.Up, visual.Position.Y + 6).IntersectsRay(ray, direction);
            if (p is { } point && (Simulation.Industries[id].Type == "town" ? TownGeometry.Contains(Simulation.Industries[id], Network.Space.ToWorld(point))
                : Math.Abs(point.X - visual.Position.X) <= 35 && Math.Abs(point.Z - visual.Position.Z) <= 33) && ray.DistanceSquaredTo(point) < best)
            { best = ray.DistanceSquaredTo(point); picked = id; }
        }
        if (picked != null) { OpenIndustry(picked); GetViewport().SetInputAsHandled(); }
    }
    public void Capture(GameSave save)
    {
        save.Industries = Simulation.Industries.Values.Select(i => i.Copy()).ToArray();
        save.StationCargo = Simulation.Stations.Values.Select(s => s.Copy()).ToArray();
        save.IndustryGenerationVersion = IndustryGeneration.Version;
        save.IndustryRegions = Regions.ToArray(); save.NextIndustry = _nextManual;
        save.CargoVisits = Simulation.SaveVisits();
    }
    public void Restore(GameSave save)
    {
        _epoch++; CancelPlacement(); Simulation.Industries.Clear(); Simulation.Stations.Clear(); Simulation.ClearVisits(); Simulation.SetPlatforms(Array.Empty<StationPolyline>()); Regions.Clear();
        _townRails.Clear(); _townRetry.Clear(); _connectionsDirty = true; _townRailsDirty = true; _sceneryDirty = true;
        foreach (var state in save.Industries) Simulation.Add(state);
        foreach (var station in save.StationCargo) Simulation.Stations.Add(station.Id, station);
        if (save.IndustryGenerationVersion >= IndustryGeneration.Version) foreach (string region in save.IndustryRegions) Regions.Add(region);
        _nextManual = Math.Max(save.NextIndustry, 1); _connectionsDirty = true;
        Simulation.RestoreVisits(save.CargoVisits);
        foreach (var visual in _visuals.Values) visual.QueueFree(); _visuals.Clear(); _visualStages.Clear(); RefreshConnections(); RefreshList();
    }
}
