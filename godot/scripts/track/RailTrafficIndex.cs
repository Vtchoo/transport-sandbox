using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public sealed partial class RailInterlocking
{
    private const double TrafficCellSize = 128;
    private const int MaxTrafficCells = 4096;
    private readonly Dictionary<(long X, long Z), List<int>> _trafficCells = new();
    private readonly List<int> _wideTrafficEdges = new();
    private readonly HashSet<int> _trafficCandidates = new();
    private readonly Dictionary<int, int[]> _conflictEdges = new();
    // A train can reserve the same edge through several chain/path leases.
    // Counts preserve the owner until its last covering lease is released.
    private readonly Dictionary<int, Dictionary<int, int>> _reservationOwners = new();
    private double _trafficMargin;
    private static long TrafficCell(double coordinate) => (long)Math.Floor(coordinate / TrafficCellSize);

    private void RebuildTrafficGeometry()
    {
        _trafficCells.Clear(); _wideTrafficEdges.Clear(); _conflictEdges.Clear(); _trafficCandidates.Clear();
        _trafficMargin = Math.Max(3.5, _network.Edges.Count == 0 ? 0 : _network.Edges.Values.Max(e => e.Gauge) / 1000.0 + 2) + .01;
        foreach (var edge in _network.Edges.Values)
        {
            // Absolute double coordinates keep this index valid across origin shifts.
            var bounds = Bounds(edge);
            long x0 = TrafficCell(bounds.Min.X), x1 = TrafficCell(bounds.Max.X);
            long z0 = TrafficCell(bounds.Min.Z), z1 = TrafficCell(bounds.Max.Z);
            if ((double)(x1 - x0 + 1) * (z1 - z0 + 1) > MaxTrafficCells)
            { _wideTrafficEdges.Add(edge.Id); continue; }
            for (long x = x0; x <= x1; x++)
                for (long z = z0; z <= z1; z++)
                {
                    if (!_trafficCells.TryGetValue((x, z), out var entries)) _trafficCells[(x, z)] = entries = new();
                    entries.Add(edge.Id);
                }
        }
    }

    private int[] ConflictEdges(int edge)
    {
        if (_conflictEdges.TryGetValue(edge, out var cached)) return cached;
        // Keep the original self-conflict behavior even during a pending track deletion.
        if (!_network.Edges.TryGetValue(edge, out var segment)) return new[] { edge };
        var bounds = Bounds(segment);
        long x0 = TrafficCell(bounds.Min.X - _trafficMargin), x1 = TrafficCell(bounds.Max.X + _trafficMargin);
        long z0 = TrafficCell(bounds.Min.Z - _trafficMargin), z1 = TrafficCell(bounds.Max.Z + _trafficMargin);
        _trafficCandidates.Clear();
        if ((double)(x1 - x0 + 1) * (z1 - z0 + 1) > MaxTrafficCells)
            _trafficCandidates.UnionWith(_network.Edges.Keys);
        else
        {
            _trafficCandidates.UnionWith(_wideTrafficEdges);
            for (long x = x0; x <= x1; x++)
                for (long z = z0; z <= z1; z++)
                    if (_trafficCells.TryGetValue((x, z), out var entries)) _trafficCandidates.UnionWith(entries);
        }
        var result = new List<int>();
        // The broad phase is only a candidate filter. Preserve the exact existing
        // junction-side, signal-boundary, height and geometric crossing decision.
        foreach (int candidate in _trafficCandidates)
            if (Conflicts(edge, candidate)) result.Add(candidate);
        return _conflictEdges[edge] = result.ToArray();
    }

    private void AddLease(Lease lease)
    {
        _leases.Add(lease);
        foreach (int edge in lease.Edges)
        {
            if (!_reservationOwners.TryGetValue(edge, out var owners)) _reservationOwners[edge] = owners = new();
            owners[lease.Train] = owners.GetValueOrDefault(lease.Train) + 1;
        }
    }

    private void ClearLeases() { _leases.Clear(); _reservationOwners.Clear(); }

    private void RemoveLeases(Predicate<Lease> remove)
    {
        for (int i = _leases.Count - 1; i >= 0; i--)
        {
            var lease = _leases[i];
            if (!remove(lease)) continue;
            foreach (int edge in lease.Edges)
            {
                var owners = _reservationOwners[edge];
                int count = owners[lease.Train] - 1;
                if (count == 0) owners.Remove(lease.Train); else owners[lease.Train] = count;
                if (owners.Count == 0) _reservationOwners.Remove(edge);
            }
            _leases.RemoveAt(i);
        }
    }
}
