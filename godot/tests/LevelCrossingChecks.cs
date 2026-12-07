using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using TransportSandbox.Terrain;

namespace TransportSandbox.Tests;

public static class LevelCrossingChecks
{
    public static void Run(Action<bool, string> check, Node parent)
    {
        var network = new TrackNetwork();
        foreach (int x in new[] { 0, 5, 10 }) network.ConnectNodes(network.AddNode(new(x, 10, -200)), network.AddNode(new(x, 10, 200)));
        var town = new IndustryState { Id = "crossing-test", Type = "town", Position = new(-48, 9.47, 0), Population = 200, Town = new() };
        var planner = new TownCrossingPlanner(network);
        double Height(double x, double z) => 9.35;
        var plan = planner.Plan(town, new(-48, 9.47, 0), new(0, 9.47, 0), Height, 0, (_, _) => true);
        check(plan != null, "A road can cross a suitable railway with ramped approaches");
        if (plan == null) return;
        check(plan.Crossing.Tracks.Length == 3 && plan.Roads.Length == 2 && network.Nodes.Count == 6 && network.Edges.Count == 3,
            "One crossing spans all three parallel tracks without adding railway nodes or changing connections");
        foreach (var road in plan.Roads)
            check(road.Points.Zip(road.Points.Skip(1)).All(p => Math.Abs(p.Second.Y - p.First.Y) <= .0801 * (p.Second - p.First).Length),
                "Crossing road grades remain within the approach limit");
        town.Town.Roads.AddRange(plan.Roads); town.Town.Crossings.Add(plan.Crossing);
        check(planner.Plan(town, new(-48, 9.47, 48), new(0, 9.47, 48), Height, 0, (_, _) => true) == null,
            "Crossing spacing prevents every town street from crossing the same railway");
        var copy = JsonSerializer.Deserialize<IndustryState>(JsonSerializer.Serialize(town.Copy()))!;
        check(copy.Town!.Crossings.Single().Tracks.SequenceEqual(plan.Crossing.Tracks) && copy.Town.Roads.All(r => r.Crossing == plan.Crossing.Id && r.GroundHeights?.Length == r.Points.Length),
            "Crossing tracks, approaches and identifiers survive save/copy round trips");
        var gate = new TownCrossingVisual(plan.Crossing, town.Position); parent.AddChild(gate);
        gate.Update(true, 3, 0); check(gate.Closed && gate.Closure == 1, "Barriers lower when a train approaches");
        gate.Update(false, 3, 1); check(!gate.Closed && gate.Closure == 0, "Barriers reopen after the complete train clears");
        var spans = new Dictionary<int, List<(double From, double To)>> { [plan.Crossing.Tracks[1].Edge] = new() { (.4, .6) } };
        check(TownCrossingTraffic.Closed(plan.Crossing, spans), "Traffic on any parallel track holds the entire crossing closed");
        spans.Clear(); check(!TownCrossingTraffic.Closed(plan.Crossing, spans), "An empty corridor releases the crossing"); gate.Free();
        var placement = new TrainPlacement(network);
        var editor = new TrainEditor { Network = network, Placement = placement };
        var train = editor.Builder.Create(); editor.Builder.Add(train, VehicleCatalog.Load().Get("atsf-f7a"));
        train.Speed = 12; train.Running = true;
        var parked = new ParkedTrain { Id = train.Id, Position = new(1, .3), Route = new(placement, new(1, .3), 123) }; editor.Parked.Add(parked);
        string routeBefore = JsonSerializer.Serialize(parked.Route.Save());
        check(TownCrossingTraffic.Closed(plan.Crossing, TownCrossingTraffic.ApproachSpans(editor)), "Forward train closes barriers before reaching the road");
        check(JsonSerializer.Serialize(parked.Route.Save()) == routeBefore, "Crossing lookahead never changes a train's itinerary or random choices");
        train.TravelDirection = -1; parked.Position = new(1, .7);
        check(TownCrossingTraffic.Closed(plan.Crossing, TownCrossingTraffic.ApproachSpans(editor)), "Reverse-running train closes barriers on approach");
        train.Speed = 0; train.Running = false; parked.Position = new(1, .51);
        check(TownCrossingTraffic.Closed(plan.Crossing, TownCrossingTraffic.ApproachSpans(editor)), "A stopped train's trailing end keeps the crossing closed after its front passes");
        parked.Position = new(1, .65);
        check(!TownCrossingTraffic.Closed(plan.Crossing, TownCrossingTraffic.ApproachSpans(editor)), "The crossing reopens only after the trailing end has cleared");
        placement.Dispose(); editor.Free();
        var model = TownGeometry.Create(town); parent.AddChild(model);
        check(model.GetChildren().OfType<TownCrossingVisual>().Count() == 1 && model.GetNodeOrNull("crossing_approaches") != null,
            "Town renders one shared gate pair and solid approach shoulders"); model.Free();
        var emptyTown = town.Copy(); emptyTown.Town = new();
        var growing = new IndustryState { Id = "growing-across-rail", Type = "town", Position = new(-48, 9.47, 0), Population = 200,
            Town = new() { Roads = new() { new(new TrackVector[] { new(-96, 9.47, 0), new(-48, 9.47, 0) }) } } };
        IEnumerable<string> Obstacles(TrackVector p, double radius)
        {
            foreach (var edge in network.Edges.Values)
                if (Math.Abs(p.X - network.Nodes[edge.A].Position.X) < radius + 8) yield return $"track:{edge.Id}";
            if (radius > 5 && p.X < 20 || radius == 5 && Math.Abs(p.Z) > .1) yield return "site:unavailable-land";
        }
        bool grew = TownGrowth.Ensure(growing, 200, Height, seaLevel: 0, blockers: Obstacles,
            crossing: (a, b) => planner.Plan(growing, a, b, Height, 0, (p, _) => Math.Abs(p.Z) < .1));
        check(grew && growing.Town!.Crossings.Count == 1 && growing.Town.Buildings.All(b => b.Position.X >= 20),
            "Town growth builds a crossing and establishes buildings on the other side of the railway barrier");
        var grownCrossing = growing.Town!.Crossings.Single();
        check(planner.Plan(growing, grownCrossing.Start, grownCrossing.End, Height, 0, (_, _) => true, grownCrossing.Id, extend: false) != null,
            "A crossing remains valid after town streets extend from its far end");
        check(planner.Plan(emptyTown, new(-48, 0, 0), new(0, 0, 0), Height, 0, (_, _) => true) == null,
            "Excessive approach grades are rejected instead of producing a vertical road");
        network.Edges[1].Station = 1;
        check(new TownCrossingPlanner(network).Plan(emptyTown, new(-48, 9.47, 0), new(0, 9.47, 0), Height, 0, (_, _) => true) == null,
            "Crossings cannot cut through station platforms");
    }
    public static async Task Capture(Node parent, Func<Task> frame)
    {
        var root = new Node3D(); parent.AddChild(root); WorldLighting.AddTo(root);
        var network = new TrackNetwork();
        foreach (int x in new[] { 0, 5, 10 })
        {
            var edge = network.ConnectNodes(network.AddNode(new(x, 10, -100)), network.AddNode(new(x, 10, 100)))!;
            root.AddChild(new TrackVisual(new TrackGeometry(network.Controls(edge), 1435)));
        }
        var town = new IndustryState { Id = "crossing-capture", Type = "town", Position = new(-48, 9.47, 0), Town = new() };
        var plan = new TownCrossingPlanner(network).Plan(town, town.Position, new(0, 9.47, 0), (_, _) => 9.35, 0, (_, _) => true)!;
        town.Town.Roads.AddRange(plan.Roads); town.Town.Crossings.Add(plan.Crossing);
        var visual = TownGeometry.Create(town); visual.Position = town.Position.Float(); root.AddChild(visual);
        var gate = visual.GetChildren().OfType<TownCrossingVisual>().Single(); gate.Update(true, 3, 0);
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(220, 1, 220) }, Position = new(0, 8.85f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new("889e65") } });
        var camera = new Camera3D { Current = true, Fov = 48, Position = new(45, 42, 48) }; root.AddChild(camera); camera.LookAt(new(5, 10, 0));
        for (int i = 0; i < 10; i++) await frame();
        await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = parent.GetViewport().GetTexture().GetImage(); image.SavePng("res://.godot/crossings.png");
        root.QueueFree(); await frame();
    }
    public static async Task Saved(Action<bool, string> check, Node parent, Func<Task> frame, string directory)
    {
        var save = WorldSaveStore.Read(ProjectSettings.GlobalizePath(directory));
        var town = save.Industries.Where(i => i.Type == "town").OrderBy(i => (i.Position - save.Camera.Target).Length).First().Copy();
        var network = new TrackNetwork(); network.Restore(save); var generator = new TerrainGenerator(save.Settings);
        try
        {
            var controls = network.Edges.Values.Where(e => network.WorldControls(e).Any(p => Math.Abs(p.X - town.Position.X) < 2500 && Math.Abs(p.Z - town.Position.Z) < 2500))
                .Select(e => (Controls: network.WorldControls(e), e.Support)).ToArray();
            var task = Task.Run(() => new EarthworkField(controls.Select(e => EarthworkField.Prepare(TrackTreeClearance.SamplePath(e.Controls)
                .Select(p => p with { CutOnly = e.Support == TrackSupport.ConcreteBridge }).ToArray(), generator.Sampler.Height, generator.Settings.MountainHeight))));
            while (!task.IsCompleted) await frame(); generator.Earthworks = await task;
            var planner = new TownCrossingPlanner(network);
            var growthTown = town.Copy();
            int nodes = network.Nodes.Count, edges = network.Edges.Count;
            int found = 0;
            var rejected = new Dictionary<string, int>();
            var endpoints = town.Town!.Roads.SelectMany(r => new[] { r.Points[0], r.Points[^1] }).Distinct().ToArray();
            bool Clear(TrackVector p, double radius) => !save.Industries.Where(i => i.Id != town.Id).Any(i => i.Type == "town"
                ? i.Town?.Buildings.Any(b => Math.Abs(p.X - b.Position.X) < radius + 9 && Math.Abs(p.Z - b.Position.Z) < radius + 9) == true
                : Math.Abs(p.X - i.Position.X) < radius + 42 && Math.Abs(p.Z - i.Position.Z) < radius + 40);
            foreach (var a in endpoints)
            {
                foreach (var direction in new[] { new TrackVector(1, 0, 0), new(-1, 0, 0), new(0, 0, 1), new(0, 0, -1) })
                {
                    var plan = planner.Plan(town, a, a + direction * 48, generator.HeightWorld, generator.SeaLevel, Clear);
                    if (plan == null)
                    {
                        if (planner.LastTrackCount >= 2) rejected[planner.LastFailure] = rejected.GetValueOrDefault(planner.LastFailure) + 1;
                        continue;
                    }
                    town.Town.Roads.AddRange(plan.Roads); town.Town.Crossings.Add(plan.Crossing); found++;
                    GD.Print($"Saved crossing: {town.Name} {plan.Crossing.Start} to {plan.Crossing.End}; tracks {string.Join(',', plan.Crossing.Tracks.Select(t => t.Edge))}");
                    if (found >= 3) break;
                }
                if (found >= 3) break;
            }
            check(found > 0, "Saved Oakhaven layout admits suitable automatic level crossings");
            check(network.Nodes.Count == nodes && network.Edges.Count == edges, "Saved crossing inspection leaves the railway topology unchanged");
            GD.Print($"Saved crossing candidates accepted: {found}; source snapshot is never written");
            GD.Print("Multi-track rejection counts: " + string.Join("; ", rejected.Select(p => $"{p.Key}={p.Value}")));
            IEnumerable<string> GrowthObstacles(TrackVector p, double radius)
            {
                foreach (int id in planner.BlockingTracks(p, radius)) yield return $"track:{id}";
                if (!Clear(p, radius)) yield return "site:obstruction";
            }
            TownGrowth.Ensure(growthTown, growthTown.Population + 3000, generator.HeightWorld, seaLevel: generator.SeaLevel,
                blockers: GrowthObstacles, crossing: (a, b) => planner.Plan(growthTown, a, b, generator.HeightWorld, generator.SeaLevel, Clear));
            GD.Print($"Saved natural growth: {growthTown.Town!.Crossings.Count} crossings; {growthTown.Town.Roads.Count} roads");
            check(growthTown.Town.Crossings.Count > 0, "Automatic growth in the copied save actually builds a suitable crossing");
        }
        finally { generator.Backend.Shutdown(); generator.Backend.Dispose(); }
    }
}
