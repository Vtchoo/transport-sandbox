using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Cached topology only; raw snow remains owned by the rails/save state.</summary>
internal sealed class WinterRailTransitions
{
    private readonly record struct End(int Edge, bool Start);
    private sealed class Junction
    {
        public readonly List<End> Ends = new();
        public bool Negative, Positive;
        public bool Connected => Negative && Positive;
        public float Coverage;
    }
    private readonly Dictionary<(int Node, int Gauge), Junction> _junctions = new();
    private readonly Dictionary<int, (Junction Start, Junction End)> _edges = new();
    private bool _dirty = true;
    public void Invalidate() => _dirty = true;
    private void Rebuild(TrackNetwork network)
    {
        _junctions.Clear(); _edges.Clear();
        Junction Add(TrackEdge edge, int node, bool start)
        {
            var key = (node, edge.Gauge);
            if (!_junctions.TryGetValue(key, out var junction)) _junctions[key] = junction = new();
            junction.Ends.Add(new(edge.Id, start));
            int side = TrackNetwork.SideAt(edge, node);
            junction.Negative |= side < 0; junction.Positive |= side > 0;
            return junction;
        }
        foreach (var edge in network.Edges.Values)
            _edges[edge.Id] = (Add(edge, edge.A, true), Add(edge, edge.B, false));
        _dirty = false;
    }
    public void Update(TrackNetwork network, IReadOnlyDictionary<int, WinterRail> rails,
        IReadOnlyDictionary<int, float[]> saved)
    {
        if (_dirty) Rebuild(network);
        foreach (var junction in _junctions.Values)
        {
            if (!junction.Connected) continue;
            float minimum = 1;
            foreach (var end in junction.Ends)
            {
                float coverage = 1;
                if (rails.TryGetValue(end.Edge, out var rail)) coverage = rail.EndpointCoverage(end.Start);
                else if (saved.TryGetValue(end.Edge, out var mask) && mask.Length > 0)
                {
                    float value = mask[end.Start ? 0 : mask.Length - 1];
                    if (float.IsFinite(value)) coverage = Math.Clamp(value, 0, 1);
                }
                minimum = Math.Min(minimum, coverage);
            }
            junction.Coverage = minimum;
        }
        foreach (var (id, rail) in rails)
        {
            float start = rail.EndpointCoverage(true), end = rail.EndpointCoverage(false);
            if (_edges.TryGetValue(id, out var binding))
            {
                if (binding.Start.Connected) start = binding.Start.Coverage;
                if (binding.End.Connected) end = binding.End.Coverage;
            }
            rail.SetJunctionCoverage(start, end);
        }
    }
}
