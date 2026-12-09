using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Visits existing terrain coordinates near tree LOD transitions, plus the
/// previous neighborhood once so departing chunks reach their final distant state.</summary>
internal sealed class TreeLodGrid
{
    private HashSet<Vector2I> _previous = new(), _next = new();
    private readonly HashSet<Vector2I> _visits = new();
    internal void Committed(Vector2I key) => _previous.Add(key);
    internal HashSet<Vector2I> Collect(TrackVector eye, int detail)
    {
        _next.Clear();
        if (detail != 0)
        {
            double radius = TreeChunk.LodUpdateRadius(detail) + 1;
            int x0 = (int)Math.Floor((eye.X - radius) / TerrainWorld.Chunk), x1 = (int)Math.Floor((eye.X + radius) / TerrainWorld.Chunk);
            int z0 = (int)Math.Floor((eye.Z - radius) / TerrainWorld.Chunk), z1 = (int)Math.Floor((eye.Z + radius) / TerrainWorld.Chunk);
            for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) _next.Add(new(x, z));
        }
        _visits.Clear(); _visits.UnionWith(_previous); _visits.UnionWith(_next);
        (_previous, _next) = (_next, _previous);
        return _visits;
    }
}
