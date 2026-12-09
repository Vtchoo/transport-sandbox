using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Indexes the same eight-metre rail samples used by town clearance; no geometry approximation.</summary>
internal sealed class TownRailIndex
{
    private const double CellSize = 64;
    private readonly record struct Segment(int Rail, TrackVector A, TrackVector B);
    private readonly List<Segment> _segments = new();
    private readonly Dictionary<(long X, long Z), List<int>> _cells = new();
    private readonly HashSet<int> _seen = new(), _hits = new();
    private readonly List<int> _result = new();
    private static long Cell(double value) => (long)Math.Floor(value / CellSize);
    public TownRailIndex(IEnumerable<(int Id, TrackVector[] Points)> lines)
    {
        foreach (var (id, points) in lines)
            for (int i = 1; i < points.Length; i++)
            {
                var a = points[i - 1]; var b = points[i]; int index = _segments.Count;
                _segments.Add(new(id, a, b));
                for (long x = Cell(Math.Min(a.X, b.X)); x <= Cell(Math.Max(a.X, b.X)); x++)
                    for (long z = Cell(Math.Min(a.Z, b.Z)); z <= Cell(Math.Max(a.Z, b.Z)); z++)
                    {
                        if (!_cells.TryGetValue((x, z), out var bucket)) _cells[(x, z)] = bucket = new();
                        bucket.Add(index);
                    }
            }
    }
    // Scratch results are consumed before the next query on the main simulation thread.
    public IReadOnlyList<int> Blockers(TrackVector point, double radius, IReadOnlySet<int> allowed)
    {
        _seen.Clear(); _hits.Clear(); _result.Clear();
        for (long x = Cell(point.X - radius); x <= Cell(point.X + radius); x++)
            for (long z = Cell(point.Z - radius); z <= Cell(point.Z + radius); z++)
                if (_cells.TryGetValue((x, z), out var bucket)) foreach (int index in bucket)
                {
                    var segment = _segments[index];
                    if (!allowed.Contains(segment.Rail) || _hits.Contains(segment.Rail) || !_seen.Add(index)) continue;
                    if (IndustrySimulation.DistanceToSegment(segment.A, segment.B, point) < radius)
                    { _hits.Add(segment.Rail); _result.Add(segment.Rail); }
                }
        _result.Sort(); return _result;
    }
}
