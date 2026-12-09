using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>Per-search world-coordinate broad phase, updated as new streets and buildings are appended.</summary>
internal sealed class TownLayoutIndex
{
    private const double CellSize = 64;
    private readonly Dictionary<(long X, long Z), List<int>> _homes = new(), _roads = new();
    private readonly HashSet<int> _seen = new();
    private readonly List<int> _result = new();
    private static long Cell(double coordinate) => (long)Math.Floor(coordinate / CellSize);
    public TownLayoutIndex(TownLayout layout)
    {
        for (int i = 0; i < layout.Buildings.Count; i++) AddHome(i, layout.Buildings[i]);
        for (int i = 0; i < layout.Roads.Count; i++) AddRoad(i, layout.Roads[i]);
    }
    private static void Add(Dictionary<(long, long), List<int>> grid, long x, long z, int id)
    {
        if (!grid.TryGetValue((x, z), out var list)) grid[(x, z)] = list = new();
        list.Add(id);
    }
    public void AddHome(int id, TownBuilding home) => Add(_homes, Cell(home.Position.X), Cell(home.Position.Z), id);
    public void AddRoad(int id, TownRoad road)
    {
        long x0 = Cell(road.Points.Min(p => p.X)), x1 = Cell(road.Points.Max(p => p.X));
        long z0 = Cell(road.Points.Min(p => p.Z)), z1 = Cell(road.Points.Max(p => p.Z));
        for (long x = x0; x <= x1; x++) for (long z = z0; z <= z1; z++) Add(_roads, x, z, id);
    }
    // The returned scratch list is valid until the next query; callers consume it immediately.
    private IReadOnlyList<int> Query(Dictionary<(long, long), List<int>> grid, TownPlotBounds bounds)
    {
        _seen.Clear(); _result.Clear();
        for (long x = Cell(bounds.MinX); x <= Cell(bounds.MaxX); x++)
            for (long z = Cell(bounds.MinZ); z <= Cell(bounds.MaxZ); z++)
                if (grid.TryGetValue((x, z), out var list)) foreach (int id in list) if (_seen.Add(id)) _result.Add(id);
        _result.Sort(); return _result;
    }
    public IReadOnlyList<int> Homes(TrackVector p, double radius) => Query(_homes, TownPlotBounds.Around(p, radius));
    public IReadOnlyList<int> Roads(TrackVector p, double radius) => Query(_roads, TownPlotBounds.Around(p, radius));
    public IReadOnlyList<int> HomesAlong(TrackVector a, TrackVector b, double radius) => Query(_homes,
        new(Math.Min(a.X, b.X) - radius, Math.Min(a.Z, b.Z) - radius, Math.Max(a.X, b.X) + radius, Math.Max(a.Z, b.Z) + radius));
}
