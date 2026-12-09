using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace TransportSandbox;

public sealed record TownRoad(TrackVector[] Points, int Crossing = 0, double[]? GroundHeights = null);
public enum TownBuildingKind { House, Shop, Commercial, Apartments, MixedUse }
public sealed record TownBuilding(TrackVector Position, int Direction, int Style, int Floors = 1, TownBuildingKind Kind = TownBuildingKind.House, int Residents = 0)
{
    [JsonIgnore] public int ResidentialCapacity => Kind switch
    { TownBuildingKind.House => Floors * 5, TownBuildingKind.Apartments => Floors * 10, TownBuildingKind.MixedUse => Math.Max(0, Floors - 1) * 10, _ => 0 };
}

/// <summary>Saved streets and plots. Growth is independent of terrain/render chunk residency.</summary>
public sealed class TownLayout
{
    public List<TownRoad> Roads { get; set; } = new();
    public List<TownBuilding> Buildings { get; set; } = new();
    public List<TownLevelCrossing> Crossings { get; set; } = new();
    public int Revision { get; set; }
    public int DensityStage { get; set; }
    [JsonIgnore] public TownPlotCache BlockedPlots { get; } = new();
    [JsonIgnore] public int ResidentialCapacity => Buildings.Sum(b => b.ResidentialCapacity);
    private int _assignedPopulation = -1, _assignedRevision = -1;
    public void AssignResidents(int population)
    {
        using var probe = FrameProbe.Measure("town.residents");
        if (_assignedPopulation == population && _assignedRevision == Revision) return;
        int capacity = ResidentialCapacity, remaining = Math.Min(population, capacity);
        if (capacity == 0) return;
        var residents = Buildings.Select(b => (int)((long)remaining * b.ResidentialCapacity / capacity)).ToArray();
        int extra = remaining - residents.Sum();
        foreach (int i in Enumerable.Range(0, Buildings.Count).OrderByDescending(i => (long)remaining * Buildings[i].ResidentialCapacity % capacity).ThenBy(i => i).Take(extra)) residents[i]++;
        for (int i = 0; i < Buildings.Count; i++) if (Buildings[i].Residents != residents[i]) Buildings[i] = Buildings[i] with { Residents = residents[i] };
        _assignedPopulation = population; _assignedRevision = Revision;
    }
    public TownLayout Copy() => new() { Roads = Roads.Select(r => r with { Points = r.Points.ToArray(), GroundHeights = r.GroundHeights?.ToArray() }).ToList(), Buildings = new(Buildings), Crossings = Crossings.Select(c => c with { Tracks = c.Tracks.ToArray() }).ToList(), Revision = Revision, DensityStage = DensityStage };
}

/// <summary>Road-frontage growth inspired by Locomotion: fill plots, then extend/branch connected roads.</summary>
public static class TownGrowth
{
    public const double StreetLength = 48;
    public static uint Seed(string id)
    { uint hash = 2166136261; foreach (char c in id) { hash ^= c; hash *= 16777619; } return hash; }
    private static TrackVector Direction(int n) => (n & 3) switch { 0 => new(1, 0, 0), 1 => new(0, 0, 1), 2 => new(-1, 0, 0), _ => new(0, 0, -1) };
    private static double Distance(TrackVector a, TrackVector b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
    public static int Density(int population) => Math.Min(8, population / 600);
    public static double ExpansionRadius(int population) => 640 * Math.Sqrt(Math.Max(1, population / 5000.0));
    public static bool NeedsGrowth(IndustryState town, int population) => town.Town == null || town.Town.ResidentialCapacity < population || town.Town.DensityStage != Density(population);
    private static TownBuilding Develop(TownBuilding building, TrackVector centre, int population)
    {
        double distance = Distance(building.Position, centre);
        int density = Density(population);
        var kind = building.Kind;
        if (density > 0 && distance < 45 + density * 4 && kind == TownBuildingKind.House)
            kind = building.Style % 3 == 0 ? TownBuildingKind.MixedUse : TownBuildingKind.Apartments;
        double core = Math.Clamp(1 - distance / 240, 0, 1);
        int rise = (int)Math.Floor(density * 2 * core);
        int floors = kind switch
        {
            TownBuildingKind.House => 1 + building.Style % 2,
            TownBuildingKind.Shop => 1,
            TownBuildingKind.Commercial => Math.Clamp(2 + rise / 2 + building.Style % 2, 2, 10),
            _ => Math.Clamp(2 + rise + building.Style % 3, 2, 16)
        };
        return building with { Kind = kind, Floors = Math.Max(building.Floors, floors) };
    }
    // Clearance callback receives a centre and horizontal footprint radius; terrain is sampled in world metres.
    public static bool Ensure(IndustryState town, int population, Func<double, double, double>? height = null,
        Func<TrackVector, double, bool>? clear = null, double seaLevel = double.NegativeInfinity,
        Func<TrackVector, double, IEnumerable<string>>? blockers = null,
        Func<TrackVector, TrackVector, TownCrossingPlan?>? crossing = null)
    {
        town.Town ??= new(); var layout = town.Town;
        var cache = layout.BlockedPlots;
        cache.SyncLayout(layout);
        if (layout.DensityStage != Density(population))
        {
            for (int i = 0; i < layout.Buildings.Count; i++)
            {
                var upgraded = Develop(layout.Buildings[i], town.Position, population);
                if (upgraded != layout.Buildings[i]) { layout.Buildings[i] = upgraded; layout.Revision++; }
            }
            layout.DensityStage = Density(population);
        }
        height ??= (_, _) => town.Position.Y;
        clear ??= (_, _) => true;
        var index = new TownLayoutIndex(layout);
        bool Road(TrackVector a, TrackVector b)
        {
            var key = TownPlotKey.Street(a, b);
            if (cache.Contains(key)) return false;
            var blocked = new HashSet<string>();
            foreach (int i in index.Roads(a, 1))
            {
                var r = layout.Roads[i];
                if (Distance(r.Points[0], a) < 1 && Distance(r.Points[^1], b) < 1 || Distance(r.Points[0], b) < 1 && Distance(r.Points[^1], a) < 1) blocked.Add(TownPlotCache.Road(i));
            }
            var line = new[] { a, b };
            foreach (int i in index.HomesAlong(a, b, 13))
                if (IndustrySimulation.DistanceTo(line, layout.Buildings[i].Position) < 13) blocked.Add(TownPlotCache.Building(i));
            // These obstructions alone prohibit the road (including a level crossing).
            // Removing/moving them invalidates this rejection through SyncLayout.
            if (blocked.Count > 0) { cache.Reject(key, TownPlotBounds.Street(a, b), blocked); return false; }
            bool opaqueBlock = false;
            var points = new TrackVector[5];
            for (int i = 0; i <= 4; i++)
            {
                var p = a + (b - a) * (i / 4.0); double y = height(p.X, p.Z);
                points[i] = new(p.X, y + .12, p.Z);
                if (y <= seaLevel + 1 || i > 0 && Math.Abs(y - points[i - 1].Y + .12) > StreetLength / 4 * .12) blocked.Add(TownPlotCache.Terrain);
                opaqueBlock |= !clear(p, 5);
                if (blockers != null) blocked.UnionWith(blockers(p, 5));
            }
            if (blocked.Count > 0 || opaqueBlock)
            {
                if (!opaqueBlock && crossing != null && blocked.Any(id => id.StartsWith("track:", StringComparison.Ordinal))
                    && blocked.All(id => id == TownPlotCache.Terrain || id.StartsWith("track:", StringComparison.Ordinal))
                    && crossing(a, b) is { } plan)
                {
                    foreach (var road in plan.Roads) { index.AddRoad(layout.Roads.Count, road); layout.Roads.Add(road); }
                    layout.Crossings.Add(plan.Crossing); layout.Revision++; return true;
                }
                cache.Reject(key, TownPlotBounds.Street(a, b), blocked); return false;
            }
            var added = new TownRoad(points); index.AddRoad(layout.Roads.Count, added);
            layout.Roads.Add(added); layout.Revision++; return true;
        }
        if (layout.Roads.Count == 0)
        {
            int start = (int)(Seed(town.Id) % 4);
            for (int d = 0; d < 4 && layout.Roads.Count == 0; d++) Road(town.Position, town.Position + Direction(start + d) * StreetLength);
        }
        bool Home()
        {
            using var probe = FrameProbe.Measure("town.search.homes");
            foreach (var road in layout.Roads)
            {
                var along = (road.Points[^1] - road.Points[0]);
                int dir = Math.Abs(along.X) > Math.Abs(along.Z) ? 0 : 1;
                foreach (double fraction in new[] { 1.0 / 3, 2.0 / 3 }) foreach (int side in new[] { -1, 1 })
                {
                    var point = road.Points[0] + along * fraction + Direction(dir + 1) * (side * 13);
                    var key = TownPlotKey.Home(point);
                    if (cache.Contains(key)) continue;
                    var blocked = new HashSet<string>();
                    foreach (int i in index.Homes(point, 15.5))
                        if (Distance(layout.Buildings[i].Position, point) < 15.5) blocked.Add(TownPlotCache.Building(i));
                    foreach (int i in index.Roads(point, 11.5))
                        if (IndustrySimulation.DistanceTo(layout.Roads[i].Points, point) < 11.5) blocked.Add(TownPlotCache.Road(i));
                    if (blocked.Count > 0) { cache.Reject(key, TownPlotBounds.Around(point, 10), blocked); continue; }
                    bool opaqueBlock = !clear(point, 10);
                    if (blockers != null) blocked.UnionWith(blockers(point, 10));
                    double low = height(point.X, point.Z), high = low;
                    foreach (int x in new[] { -6, 6 }) foreach (int z in new[] { -6, 6 })
                    { double y = height(point.X + x, point.Z + z); low = Math.Min(low, y); high = Math.Max(high, y); }
                    if (low <= seaLevel + 1 || high - low > 1.8) blocked.Add(TownPlotCache.Terrain);
                    if (blocked.Count > 0 || opaqueBlock) { cache.Reject(key, TownPlotBounds.Around(point, 10), blocked); continue; }
                    int style = (int)((Seed(town.Id) + (uint)layout.Buildings.Count * 2654435761u) % 5);
                    int facing = dir == 0 ? (side > 0 ? 2 : 0) : (side > 0 ? 1 : 3);
                    var kind = (layout.Buildings.Count % 12) switch
                    {
                        0 or 10 => TownBuildingKind.MixedUse, 1 or 9 => TownBuildingKind.Shop,
                        3 => TownBuildingKind.Commercial, 4 or 7 => TownBuildingKind.Apartments, _ => TownBuildingKind.House
                    };
                    var home = Develop(new(new(point.X, high, point.Z), facing, style, Kind: kind), town.Position, population);
                    index.AddHome(layout.Buildings.Count, home); layout.Buildings.Add(home); layout.Revision++; return true;
                }
            }
            return false;
        }
        bool Extend()
        {
            using var probe = FrameProbe.Measure("town.search.streets");
            if (layout.Roads.Count >= Math.Max(32, population / 5)) return false;
            // Prefer the centre first: build compact connected streets, then expand the outskirts.
            var endpoints = layout.Roads.SelectMany(r => new[] { r.Points[0], r.Points[^1] })
                .GroupBy(p => (Math.Round(p.X), Math.Round(p.Z))).Select(g => g.First())
                .OrderBy(p => Distance(p, town.Position)).ToArray();
            foreach (var a in endpoints)
            {
                int start = (int)((Seed(town.Id) + (uint)Math.Round(Distance(a, town.Position))) % 4);
                for (int d = 0; d < 4; d++)
                {
                    var b = a + Direction(start + d) * StreetLength;
                    if (Distance(b, town.Position) > ExpansionRadius(population)) continue;
                    if (Road(a, b)) return true;
                }
            }
            return false;
        }
        int budget = Math.Min(2048, Math.Max(48, population));
        while ((layout.ResidentialCapacity < population || layout.Buildings.Count < 8) && budget-- > 0)
        { if (Home()) continue; if (!Extend()) break; }
        layout.AssignResidents(town.Population);
        cache.SyncLayout(layout);
        return layout.ResidentialCapacity >= population;
    }
}
