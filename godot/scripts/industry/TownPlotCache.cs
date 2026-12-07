using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public readonly record struct TownPlotKey(bool Road, double X, double Z, double EndX = 0, double EndZ = 0)
{
    public static TownPlotKey Home(TrackVector point) => new(false, Math.Round(point.X, 6), Math.Round(point.Z, 6));
    public static TownPlotKey Street(TrackVector a, TrackVector b)
    {
        if (a.X > b.X || a.X == b.X && a.Z > b.Z) (a, b) = (b, a);
        return new(true, Math.Round(a.X, 6), Math.Round(a.Z, 6), Math.Round(b.X, 6), Math.Round(b.Z, 6));
    }
}

public readonly record struct TownPlotBounds(double MinX, double MinZ, double MaxX, double MaxZ)
{
    public static TownPlotBounds Around(TrackVector p, double radius) => new(p.X - radius, p.Z - radius, p.X + radius, p.Z + radius);
    public static TownPlotBounds Street(TrackVector a, TrackVector b) => new(Math.Min(a.X, b.X) - 5, Math.Min(a.Z, b.Z) - 5, Math.Max(a.X, b.X) + 5, Math.Max(a.Z, b.Z) + 5);
}

/// <summary>Transient rejected candidates, indexed by all known blockers. World coordinates survive rebasing.</summary>
public sealed class TownPlotCache
{
    public const string Terrain = "terrain";
    public sealed record Rejection(TownPlotBounds Bounds, HashSet<string> Blockers);
    private readonly Dictionary<TownPlotKey, Rejection> _blocked = new();
    private readonly Dictionary<string, HashSet<TownPlotKey>> _byBlocker = new(StringComparer.Ordinal);
    private TrackVector[] _homes = Array.Empty<TrackVector>();
    private TrackVector[][] _roads = Array.Empty<TrackVector[]>();
    public IReadOnlyDictionary<TownPlotKey, Rejection> Blocked => _blocked;
    public long Hits { get; private set; }
    public static string Building(int index) => $"building:{index}";
    public static string Road(int index) => $"road:{index}";
    public bool Contains(TownPlotKey key)
    {
        if (!_blocked.ContainsKey(key)) return false;
        Hits++; return true;
    }
    public void Reject(TownPlotKey key, TownPlotBounds bounds, IEnumerable<string> blockers)
    {
        var ids = blockers.ToHashSet(StringComparer.Ordinal);
        if (ids.Count == 0) return; // Opaque clearance callbacks cannot safely be cached.
        Remove(key);
        _blocked[key] = new(bounds, ids);
        foreach (string id in ids)
        {
            if (!_byBlocker.TryGetValue(id, out var plots)) _byBlocker[id] = plots = new();
            plots.Add(key);
        }
    }
    private void Remove(TownPlotKey key)
    {
        if (!_blocked.Remove(key, out var rejection)) return;
        foreach (string id in rejection.Blockers)
            if (_byBlocker.TryGetValue(id, out var plots))
            { plots.Remove(key); if (plots.Count == 0) _byBlocker.Remove(id); }
    }
    public int Invalidate(string blocker)
    {
        if (!_byBlocker.TryGetValue(blocker, out var plots)) return 0;
        var affected = plots.ToArray();
        foreach (var key in affected) Remove(key);
        return affected.Length;
    }
    public int InvalidateTerrain(Func<TownPlotBounds, bool> affected)
    {
        if (!_byBlocker.TryGetValue(Terrain, out var plots)) return 0;
        var keys = plots.Where(key => affected(_blocked[key].Bounds)).ToArray();
        foreach (var key in keys) Remove(key);
        return keys.Length;
    }
    public void SyncLayout(TownLayout layout)
    {
        for (int i = 0; i < _homes.Length; i++)
            if (i >= layout.Buildings.Count || _homes[i] != layout.Buildings[i].Position) Invalidate(Building(i));
        for (int i = 0; i < _roads.Length; i++)
            if (i >= layout.Roads.Count || !_roads[i].AsSpan().SequenceEqual(layout.Roads[i].Points)) Invalidate(Road(i));
        _homes = layout.Buildings.Select(b => b.Position).ToArray();
        _roads = layout.Roads.Select(r => r.Points.ToArray()).ToArray();
    }
}
