using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace TransportSandbox;

/// <summary>Exact opaque track surfaces grouped by material, world cell and render layer.
/// Sleeper LOD, snow masks and interactive previews remain independently rendered.</summary>
public partial class TrackSurfaceBatches : Node3D
{
    // Set before the first Sync. Geometry and per-edge render interest stay unchanged.
    internal int CellSize = 256;
    private readonly record struct Key(int X, int Z, uint Layers);
    private sealed record Source(TrackVisual Visual, TrackVector Anchor, Key Key);
    private sealed class Cell
    {
        public readonly Dictionary<int, Source> Sources = new();
        public readonly Node3D Root = new();
        public readonly Dictionary<string, MeshInstance3D> Surfaces = new();
    }
    private readonly Dictionary<int, Source> _sources = new();
    private readonly Dictionary<Key, Cell> _cells = new();
    private readonly HashSet<Key> _dirty = new();
    private readonly Dictionary<string, Material> _materials = new();
    public WorldSpace Space = null!;
    internal int MaxCellsPerFrame = 2;
    internal double UploadBudgetMs = 2;
    internal int Rebuilds { get; private set; }
    internal int SurfaceCount => _cells.Values.Sum(c => c.Surfaces.Count);

    public void Sync(int id, TrackVisual visual, TrackVector anchor)
    {
        var key = new Key((int)Math.Floor(anchor.X / CellSize), (int)Math.Floor(anchor.Z / CellSize), visual.SurfaceLayers);
        if (_sources.TryGetValue(id, out var old) && old.Visual == visual && old.Anchor == anchor && old.Key == key) return;
        Remove(id);
        var source = new Source(visual, anchor, key); _sources[id] = source;
        foreach (var surface in visual.StaticSurfaces)
        {
            surface.Visible = false;
            _materials.TryAdd(surface.Name.ToString(), surface.MaterialOverride!);
        }
        if (key.Layers == 0) return;
        if (!_cells.TryGetValue(key, out var cell))
        {
            _cells[key] = cell = new(); AddChild(cell.Root); PositionCell(key, cell);
        }
        cell.Sources[id] = source; MarkDirty(key, cell);
    }
    public void Remove(int id)
    {
        if (!_sources.Remove(id, out var old)) return;
        if (_cells.TryGetValue(old.Key, out var cell)) { cell.Sources.Remove(id); MarkDirty(old.Key, cell); }
    }
    private void MarkDirty(Key key, Cell cell)
    {
        _dirty.Add(key); cell.Root.Hide();
        // Geometry stays correct immediately, even if the upload budget defers this cell.
        foreach (var source in cell.Sources.Values)
            foreach (var surface in source.Visual.StaticSurfaces) surface.Show();
    }
    private void PositionCell(Key key, Cell cell) => cell.Root.Position = Space.ToLocal(new(key.X * (double)CellSize, 0, key.Z * (double)CellSize));
    public void Rebase() { foreach (var (key, cell) in _cells) PositionCell(key, cell); }
    public void Flush()
    {
        using var probe = FrameProbe.Measure("track.batches.rebuild");
        Rebuilds = 0;
        if (_dirty.Count == 0) return;
        var timer = Stopwatch.StartNew(); int operations = 0;
        foreach (var key in _dirty.ToArray())
        {
            if (operations >= MaxCellsPerFrame || timer.Elapsed.TotalMilliseconds >= UploadBudgetMs) break;
            operations++;
            var cell = _cells[key];
            if (cell.Sources.Count == 0)
            {
                Release(cell); _cells.Remove(key); _dirty.Remove(key); continue;
            }
            var grouped = new Dictionary<string, List<TrackSurface>>();
            foreach (var source in cell.Sources.Values)
            {
                var offset = (source.Anchor - new TrackVector(key.X * (double)CellSize, 0, key.Z * (double)CellSize)).Float();
                foreach (var surface in source.Visual.Geometry.Surfaces)
                {
                    string role = TrackVisual.SurfaceRole(surface);
                    if (!grouped.TryGetValue(role, out var list)) grouped[role] = list = new();
                    var vertices = new Vector3[surface.Vertices.Length];
                    for (int i = 0; i < vertices.Length; i++) vertices[i] = surface.Vertices[i] + offset;
                    list.Add(new(role, vertices, surface.Normals, surface.Indices));
                }
            }
            foreach (var role in cell.Surfaces.Keys.Except(grouped.Keys).ToArray())
            {
                var obsolete = cell.Surfaces[role]; obsolete.Hide(); obsolete.QueueFree(); obsolete.Mesh.Dispose(); cell.Surfaces.Remove(role);
            }
            foreach (var (role, surfaces) in grouped)
            {
                if (!cell.Surfaces.TryGetValue(role, out var visual))
                {
                    cell.Surfaces[role] = visual = new() { Name = "Batched" + role, MaterialOverride = _materials[role], Layers = key.Layers };
                    cell.Root.AddChild(visual);
                }
                var old = visual.Mesh;
                visual.Mesh = TrackSurface.Combine(role, surfaces).CreateMesh(); old?.Dispose();
            }
            Rebuilds++;
            cell.Root.Show();
            foreach (var source in cell.Sources.Values)
                foreach (var surface in source.Visual.StaticSurfaces) surface.Hide();
            _dirty.Remove(key);
        }
    }
    private static void Release(Cell cell)
    {
        cell.Root.Hide(); cell.Root.QueueFree();
        foreach (var visual in cell.Surfaces.Values) visual.Mesh.Dispose();
    }
    public override void _ExitTree()
    {
        foreach (var cell in _cells.Values) foreach (var visual in cell.Surfaces.Values) visual.Mesh.Dispose();
        _cells.Clear(); _sources.Clear(); _dirty.Clear(); _materials.Clear();
    }
}
