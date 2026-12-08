using Godot;
using System;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class TownChecks
{
    private static IndustryState Town(string id = "test-town") => new() { Id = id, Type = "town", Position = new(0, 10, 0), Population = 200 };
    public static void Run(Action<bool, string> check, Node parent)
    {
        var town = Town();
        check(TownGrowth.Ensure(town, 200) && town.Town!.ResidentialCapacity >= 200 && town.Town.Buildings.Count >= 8 && town.Town.Roads.Count >= 2, "A town starts with individual roadside buildings and enough housing");
        var initial = town.Town!.Copy();
        check(Enum.GetValues<TownBuildingKind>().All(kind => initial.Buildings.Any(b => b.Kind == kind)), "Towns include houses, shops, commercial buildings, apartments and mixed-use buildings");
        var timer = Stopwatch.StartNew();
        check(TownGrowth.Ensure(town, 5000) && town.Town.ResidentialCapacity >= 5000, "Town expands and densifies to house the full configured population");
        GD.Print($"Town expansion: {town.Town.Roads.Count} streets, {town.Town.Buildings.Count} buildings in {timer.Elapsed.TotalMilliseconds:F1} ms");
        check(initial.Buildings.Select(b => b.Position).SequenceEqual(town.Town.Buildings.Take(initial.Buildings.Count).Select(b => b.Position)) && initial.Roads.All(r => town.Town.Roads.Any(s => s.Points.SequenceEqual(r.Points))), "Growth preserves streets and building plots while allowing upgrades");
        check(town.Town.Buildings.Take(initial.Buildings.Count).Zip(initial.Buildings).Any(pair => pair.First.Floors > pair.Second.Floors)
            && town.Town.Buildings.Max(b => b.Floors) > 8, "Town growth upgrades the centre with taller buildings");
        check(town.Town.Buildings.Where(b => b.Kind is TownBuildingKind.Shop or TownBuildingKind.Commercial).All(b => b.ResidentialCapacity == 0)
            && town.Town.Buildings.Where(b => b.Kind == TownBuildingKind.MixedUse).All(b => b.ResidentialCapacity == (b.Floors - 1) * 10), "Commercial floors house no residents; mixed-use homes occupy upper floors");
        var apartment = new TownBuilding(new(), 0, 0, 3, TownBuildingKind.Apartments);
        check((apartment with { Floors = 8 }).ResidentialCapacity > apartment.ResidentialCapacity, "Taller residential buildings house more residents");
        town.Population = 5000; town.Town.AssignResidents(town.Population);
        check(town.Town.Buildings.Sum(b => b.Residents) == 5000 && town.Town.Buildings.All(b => b.Residents <= b.ResidentialCapacity)
            && town.Town.Buildings.Where(b => b.ResidentialCapacity == 0).All(b => b.Residents == 0), "All residents occupy real housing without filling commercial-only buildings");
        var occupancy = new TownLayout { Buildings = new() { apartment, apartment with { Floors = 8 } } };
        occupancy.AssignResidents(100);
        check(occupancy.Buildings[1].Residents > occupancy.Buildings[0].Residents, "A taller apartment building receives more actual residents");
        var catchment = new IndustrySimulation(IndustryCatalog.Load()); var outskirts = Town("outskirts");
        outskirts.Town = town.Town.Copy(); outskirts.Position = new(10000, 10, 10000); catchment.Add(outskirts);
        catchment.SetPlatforms(new[] { new StationPolyline(99, new[] { towerPoint(town), towerPoint(town) + new TrackVector(0, 0, 30) }) });
        check(catchment.Connections[99].Contains(outskirts.Id), "Station catchment reaches individual town buildings even when the town centre is far away");
        var overlapping = new IndustryState { Id = "new-mill", Type = "steel-mill", Position = town.Town.Buildings[0].Position };
        check(!IndustryGeneration.SiteClear(overlapping, new[] { outskirts }), "Regeneration cannot place an industry over a preserved town building");
        var previous = new IndustryState { Id = "old-mine", Type = "coal-mine", Position = overlapping.Position };
        check(!IndustryGeneration.SiteClear(overlapping, new[] { previous }), "Different industry IDs cannot occupy an existing saved footprint");
        overlapping.Position += new TrackVector(20000, 0, 20000);
        check(IndustryGeneration.SiteClear(overlapping, new[] { previous, outskirts }), "Regeneration permits unoccupied industry sites");
        static TrackVector towerPoint(IndustryState t) => t.Town!.Buildings[0].Position + new TrackVector(20, 0, 0);
        var tower = town.Town.Buildings.MaxBy(b => b.Floors)!;
        check(TownGeometry.RayDistance(town, tower.Position + new TrackVector(0, 100, 0), new(0, -1, 0)) is < 100,
            "Clicking a tall building roof selects its town");
        var reached = new System.Collections.Generic.HashSet<(double, double)> { (0, 0) };
        bool changed;
        do
        {
            changed = false;
            foreach (var road in town.Town.Roads)
            {
                var a = (road.Points[0].X, road.Points[0].Z); var b = (road.Points[^1].X, road.Points[^1].Z);
                if (reached.Contains(a) || reached.Contains(b)) { changed |= reached.Add(a); changed |= reached.Add(b); }
            }
        } while (changed);
        check(town.Town.Roads.All(r => reached.Contains((r.Points[0].X, r.Points[0].Z)) && reached.Contains((r.Points[^1].X, r.Points[^1].Z))), "Every new street remains connected to the town road network");
        check(town.Town.Buildings.All(h => town.Town.Roads.Any(r => IndustrySimulation.DistanceTo(r.Points, h.Position) is >= 11.5 and <= 14)), "Buildings retain street frontage without occupying carriageways");
        var saved = JsonSerializer.Deserialize<IndustryState>(JsonSerializer.Serialize(town.Copy()))!;
        check(saved.Town!.Buildings.SequenceEqual(town.Town.Buildings) && JsonSerializer.Serialize(saved.Town) == JsonSerializer.Serialize(town.Town), "Saved town retains exact street and building geometry");
        var direct = Town(); direct.Population = 5000; direct.Town = initial.Copy(); TownGrowth.Ensure(direct, 5000);
        check(JsonSerializer.Serialize(direct.Town) == JsonSerializer.Serialize(town.Town), "Saved layouts develop deterministically from the same population and environment");
        var blocked = Town("blocked");
        TownGrowth.Ensure(blocked, 1000, (x, z) => 10 + x * .04, (p, radius) => p.X + radius < 60 && p.Z + radius < 60, 0);
        check(blocked.Town!.Buildings.Count > 0 && blocked.Town.Buildings.All(h => h.Position.X + 10 < 60 && h.Position.Z + 10 < 60)
            && blocked.Town.Roads.All(r => r.Points.All(p => p.X + 5 < 60 && p.Z + 5 < 60)), "Town roads and houses respect track/industry clearance boundaries");
        check(blocked.Town.Buildings.All(h => Math.Abs(h.Position.Y - (10 + (h.Position.X + 6) * .04)) < 1e-7), "Buildings sit on terrain-following foundations");
        var water = Town("water"); check(!TownGrowth.Ensure(water, 200, (_, _) => -2, seaLevel: 0) && water.Town!.Roads.Count == 0, "No town roads are built underwater");
        BlockedPlots(check);
        UnboundedGrowth(check);
        var steep = Town("steep"); check(!TownGrowth.Ensure(steep, 200, (x, z) => 100 + x + z, seaLevel: 0), "Steep terrain prevents road and building construction");
        var sim = new IndustrySimulation(IndustryCatalog.Load()); var constrained = Town("landlocked"); sim.Add(constrained);
        constrained.Population = constrained.Town!.ResidentialCapacity;
        int constrainedPopulation = constrained.Population;
        sim.GrowTown = (_, _) => false; constrained.Inputs["construction-materials"] = 100; sim.Advance(1000);
        check(constrained.Population == constrainedPopulation && IndustrySimulation.Stock(constrained.Inputs, "construction-materials") == 0
            && IndustrySimulation.Stock(constrained.Consumed, "construction-materials") == 100 && constrained.ConstructionProgress == 0,
            "A town without new plots consumes materials without creating unhoused residents or banking growth credit");
        constrained.Inputs[CargoTypes.ConstructionMaterialsId] = 100;
        constrained.Inputs[CargoTypes.GiftsId] = 100;
        double materialsBefore = IndustrySimulation.Stock(constrained.Consumed, CargoTypes.ConstructionMaterialsId);
        double giftsBefore = IndustrySimulation.Stock(constrained.Consumed, CargoTypes.GiftsId);
        double materialRate = sim.ConsumptionRate(constrained, CargoTypes.ConstructionMaterialsId);
        double giftRate = sim.ConsumptionRate(constrained, CargoTypes.GiftsId);
        sim.Advance(.25);
        check(Math.Abs(IndustrySimulation.Stock(constrained.Consumed, CargoTypes.ConstructionMaterialsId) - materialsBefore - materialRate * .25) < 1e-8
            && Math.Abs(IndustrySimulation.Stock(constrained.Consumed, CargoTypes.GiftsId) - giftsBefore - giftRate * .25) < 1e-8,
            "Blocked cities consume every accepted material at its population-based rate, including fractional time steps");
        var consumingSave = JsonSerializer.Deserialize<IndustryState>(JsonSerializer.Serialize(constrained))!;
        var consumingLoaded = new IndustrySimulation(IndustryCatalog.Load()); consumingLoaded.Add(consumingSave);
        consumingLoaded.GrowTown = (_, _) => false;
        double remaining = IndustrySimulation.Stock(consumingSave.Inputs, CargoTypes.ConstructionMaterialsId);
        consumingLoaded.Advance(.25);
        check(consumingSave.Population == constrainedPopulation && consumingSave.ConstructionProgress == 0
            && Math.Abs(IndustrySimulation.Stock(consumingSave.Inputs, CargoTypes.ConstructionMaterialsId) - (remaining - materialRate * .25)) < 1e-8,
            "Blocked-city consumption resumes at the same rate after saving and loading");
        consumingLoaded.GrowTown = null;
        for (int i = 0; i < 20; i++) consumingLoaded.Advance(.25);
        check(consumingSave.Population > constrainedPopulation && consumingSave.Population <= consumingSave.Town!.ResidentialCapacity,
            "Growth resumes with small time steps when housing becomes available, without needing banked upkeep");
        var rendered = TownGeometry.Create(town); parent.AddChild(rendered);
        check(rendered.GetChildren().Count < 32 && rendered.GetChildren().OfType<MultiMeshInstance3D>().Sum(m => m.Multimesh.InstanceCount) > 200,
            "Town buildings/windows use bounded instanced batches instead of per-building scene nodes");
        rendered.Free();
        var regions = Enumerable.Range(0, 24).Select(i => IndustryGeneration.Generate(new("town-density", 100, 2), i, 0)).ToArray();
        check(regions.All(r => r.Count(i => i.Type != "town") <= 3 && r.Count(i => i.Type == "town") <= 1)
            && regions.SelectMany(r => r).Where(i => i.Type != "town").Select(i => i.Type).Distinct().Count() == 6,
            "Seeded regions retain three industry slots, choose all six industry types and add towns separately");
        var terrain = new Terrain.TerrainSampler("town-density", 100, 2, 0);
        int established = regions.SelectMany(r => r).Where(i => i.Type == "town").Count(t => TownGrowth.Ensure(t, 200, terrain.Height, seaLevel: 0));
        check(established > 0, "Generated town sites support real streets and populated buildings on the seeded terrain");
    }
    private static void UnboundedGrowth(Action<bool, string> check)
    {
        var sim = new IndustrySimulation(IndustryCatalog.Load());
        var town = Town("past-former-cap"); town.Population = 4999; sim.Add(town);
        town.Inputs[CargoTypes.ConstructionMaterialsId] = 100;
        sim.Advance(20);
        check(town.Population > 5000 && town.Population <= town.Town!.ResidentialCapacity,
            "Construction deliveries continue growing towns beyond the former 5,000-resident cap");
        double consumed = IndustrySimulation.Stock(town.Consumed, CargoTypes.ConstructionMaterialsId);
        check(Math.Abs((town.Population - 4999 + town.ConstructionProgress) * .5 - consumed) < 1e-7
            && Math.Abs(IndustrySimulation.Stock(town.Inputs, CargoTypes.ConstructionMaterialsId) + consumed - 100) < 1e-7,
            "Uncapped growth still conserves materials and requires real housing");
        var restored = JsonSerializer.Deserialize<IndustryState>(JsonSerializer.Serialize(town))!;
        var loaded = new IndustrySimulation(IndustryCatalog.Load()); loaded.Add(restored);
        int before = restored.Population; loaded.Advance(1);
        check(restored.Population > before, "A saved town above the former limit resumes growing after load");
        var large = Town("large-town-growth");
        var timer = Stopwatch.StartNew();
        for (int i = 0; i < 4 && (large.Town?.ResidentialCapacity ?? 0) < 25000; i++) TownGrowth.Ensure(large, 25000);
        check(large.Town!.ResidentialCapacity >= 25000, "Real town layout can provide housing for 25,000 residents");
        GD.Print($"Large town growth: {large.Town.Buildings.Count} buildings, {large.Town.Roads.Count} roads in {timer.Elapsed.TotalMilliseconds:F1} ms");
        var corridor = Town("radius-growth");
        corridor.Town = new() { Roads = new() { new(new TrackVector[] { new(624, 10, 0), new(672, 10, 0) }) } };
        TownGrowth.Ensure(corridor, 25000, (_, _) => 10, (p, radius) => p.X >= 620 && (radius > 5 || Math.Abs(p.Z) < .1), 0);
        check(corridor.Town.Roads.Skip(1).Any(r => r.Points[0].X > 640 && r.Points[^1].X > 640),
            "Larger towns extend roads beyond the former fixed 640 m boundary");
    }
    private static void BlockedPlots(Action<bool, string> check)
    {
        var town = Town("cached-plots");
        town.Town = new() { Roads = new() { new(new TrackVector[] { new(0, 10, 0), new(48, 10, 0) }) } };
        var cache = town.Town.BlockedPlots;
        var obstacles = new System.Collections.Generic.HashSet<string> { "track:1", "site:mill" };
        int clearanceCalls = 0, heightCalls = 0;
        System.Collections.Generic.IEnumerable<string> Blockers(TrackVector p, double radius) { clearanceCalls++; return obstacles; }
        double Height(double x, double z) { heightCalls++; return 10; }
        bool Grow(int population = 200) => TownGrowth.Ensure(town, population, Height, seaLevel: 0, blockers: Blockers);
        check(!Grow() && cache.Blocked.Count > 0 && town.Town.Buildings.Count == 0, "Rejected roads and home plots remember their blockers");
        int firstClearance = clearanceCalls, firstHeight = heightCalls;
        check(!Grow() && clearanceCalls == firstClearance && heightCalls == firstHeight && cache.Hits > 0,
            "Retrying an unchanged blocked town skips clearance scans and terrain sampling");
        check(cache.Blocked.Values.Any(p => p.Blockers.Contains("track:1") && p.Blockers.Contains("site:mill")),
            "A plot records every external obstruction, not just the first one");
        check(cache.Invalidate("track:elsewhere") == 0, "Editing an unrelated blocker leaves this town's rejected plots cached");
        obstacles.Remove("track:1"); cache.Invalidate("track:1");
        check(!Grow() && town.Town.Buildings.Count == 0 && clearanceCalls > firstClearance,
            "Removing one blocker retries plots but cannot build through the remaining industry");
        obstacles.Clear(); cache.Invalidate("site:mill");
        check(Grow(), "Removing the last obstruction allows the town to occupy previously rejected plots");
        int homes = town.Town.Buildings.Count;
        obstacles.Add("track:new");
        Grow(5000);
        check(town.Town.Buildings.Count == homes && cache.Blocked.Values.Any(p => p.Blockers.Contains("track:new")),
            "New obstacles are checked before construction; no positive clearance result is reused");
        var encoded = JsonSerializer.Serialize(town);
        var loaded = JsonSerializer.Deserialize<IndustryState>(encoded)!;
        check(loaded.Town!.BlockedPlots.Blocked.Count == 0 && loaded.Town.Buildings.SequenceEqual(town.Town.Buildings),
            "Plot caches are transient and town geometry still round-trips through saves");
        var terrainTown = Town("cached-water");
        int samples = 0;
        double ground = -2;
        double Sample(double x, double z) { samples++; return ground; }
        TownGrowth.Ensure(terrainTown, 200, Sample, seaLevel: 0);
        int before = samples;
        TownGrowth.Ensure(terrainTown, 200, Sample, seaLevel: 0);
        check(samples == before, "Unchanged underwater road attempts reuse terrain rejection entries");
        var terrainCache = terrainTown.Town!.BlockedPlots;
        int blockedCount = terrainCache.Blocked.Count;
        check(terrainCache.InvalidateTerrain(b => b.MinX > 10000) == 0 && terrainCache.Blocked.Count == blockedCount,
            "Distant earthworks preserve unrelated terrain rejection entries");
        ground = 10; terrainCache.InvalidateTerrain(_ => true);
        check(TownGrowth.Ensure(terrainTown, 200, Sample, seaLevel: 0), "Local terrain changes release cached water and slope failures");
        var own = Town("local-removal"); TownGrowth.Ensure(own, 200);
        var ownCache = own.Town!.BlockedPlots;
        var key = TownPlotKey.Home(own.Town.Buildings[0].Position);
        ownCache.Reject(key, TownPlotBounds.Around(own.Town.Buildings[0].Position, 10), new[] { TownPlotCache.Building(0) });
        own.Town.Buildings.RemoveAt(0); ownCache.SyncLayout(own.Town);
        check(!ownCache.Blocked.ContainsKey(key), "Removing a town building releases the plots linked to its old footprint");
    }
    public static async Task Capture(Node parent, Func<Task> frame)
    {
        var root = new Node3D(); parent.AddChild(root); WorldLighting.AddTo(root);
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(700, 1, 700) }, Position = new(0, 9.4f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new("889e65") } });
        var town = Town(); town.Population = 1500; TownGrowth.Ensure(town, 1500); var visual = TownGeometry.Create(town); root.AddChild(visual); visual.Position = town.Position.Float();
        var camera = new Camera3D { Current = true, Fov = 48, Far = 1500, Position = new(155, 145, 185) }; root.AddChild(camera); camera.LookAt(new(0, 18, 0));
        for (int i = 0; i < 20; i++) await frame();
        await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = parent.GetViewport().GetTexture().GetImage(); image.SavePng("res://.godot/town-visuals.png");
        root.QueueFree(); await frame();
    }
}
