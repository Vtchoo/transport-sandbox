using Godot;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>Small isolated graph for an uncommitted node/handle/spacing edit.</summary>
public sealed class TrackEditPreview
{
    public TrackNetwork Graph { get; }
    public int[] Edges { get; }
    private readonly GameSave _baseline = new();
    private readonly int _node;
    private readonly int? _handle;
    private readonly bool _spacing;
    public Vector3 Point { get; private set; }
    public float Offset { get; private set; }
    public bool HasUpdate { get; private set; }
    public TrackEditPreview(TrackNetwork source, int node, int? handle = null, bool spacing = false)
    {
        _node = node; _handle = handle; _spacing = spacing;
        var selected = source.Nodes[node];
        var ids = selected.Group == 0 ? new HashSet<int> { node } : source.Groups[selected.Group].Offsets.Keys.ToHashSet();
        Edges = source.Edges.Values.Where(e => spacing ? e.A == node || e.B == node : ids.Contains(e.A) || ids.Contains(e.B)).Select(e => e.Id).ToArray();
        foreach (int id in Edges) { ids.Add(source.Edges[id].A); ids.Add(source.Edges[id].B); }
        Graph = new() { Space = source.Space };
        // Capture only the affected neighbourhood, never the world's terrain or train data.
        _baseline.Nodes = ids.Select(id => source.Nodes[id]).Select(n => new SavedNode(n.Id, n.Gauge, n.Group, n.WorldPosition, TrackVector.From(n.Axis))).ToArray();
        _baseline.Edges = Edges.Select(id => source.Edges[id].Clone()).ToArray();
        _baseline.Groups = selected.Group == 0 ? System.Array.Empty<SavedGroup>() : new[] {
            new SavedGroup(selected.Group, source.Groups[selected.Group].Anchor, source.Groups[selected.Group].WorldOrigin,
                TrackVector.From(source.Groups[selected.Group].Axis), new(source.Groups[selected.Group].Offsets)) };
        Graph.Restore(_baseline);
    }
    public void Update(Vector3 point, float offset = 0)
    {
        Graph.Restore(_baseline);
        Point = point; Offset = offset;
        HasUpdate = true;
        Apply(Graph);
    }
    public void Apply(TrackNetwork network)
    {
        if (!HasUpdate) return;
        if (_spacing) network.SetParallelOffset(network.Nodes[_node], Offset);
        else if (_handle is int edge) network.SetHandle(network.Edges[edge], _node, Point);
        else network.MoveNode(network.Nodes[_node], Point);
    }
    public void Rebase(Vector3 shift) => Point -= shift;
}
