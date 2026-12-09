using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Conservative X/Z broad phase for rendering only; never restricts simulation.</summary>
public sealed class RenderSpatialIndex
{
    private const float CellSize = 256;
    private const long MaxCells = 4096;
    private readonly Dictionary<(int X, int Z), List<int>> _cells = new();
    private readonly Dictionary<int, Aabb> _bounds = new();
    private readonly List<int> _large = new();
    private static int Cell(float coordinate) => (int)Math.Floor(coordinate / CellSize);
    public Aabb Bounds(int id) => _bounds[id];
    public void Clear() { _cells.Clear(); _bounds.Clear(); _large.Clear(); }
    public void Add(int id, Aabb bounds)
    {
        _bounds.Add(id, bounds);
        int x0 = Cell(bounds.Position.X), z0 = Cell(bounds.Position.Z), x1 = Cell(bounds.End.X), z1 = Cell(bounds.End.Z);
        if (((long)x1 - x0 + 1) * ((long)z1 - z0 + 1) > MaxCells) { _large.Add(id); return; }
        for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
        {
            if (!_cells.TryGetValue((x, z), out var list)) _cells[(x, z)] = list = new();
            list.Add(id);
        }
    }
    public void Query(Vector3 eye, float radius, HashSet<int> result)
    {
        int x0 = Cell(eye.X - radius), z0 = Cell(eye.Z - radius), x1 = Cell(eye.X + radius), z1 = Cell(eye.Z + radius);
        // Very large render ranges must not enumerate millions of empty cells.
        if (((long)x1 - x0 + 1) * ((long)z1 - z0 + 1) > MaxCells)
        { foreach (int id in _bounds.Keys) result.Add(id); return; }
        for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
            if (_cells.TryGetValue((x, z), out var list)) foreach (int id in list) result.Add(id);
        foreach (int id in _large) result.Add(id);
    }
}
