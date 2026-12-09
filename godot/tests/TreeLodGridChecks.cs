using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace TransportSandbox.Tests;

public static class TreeLodGridChecks
{
    public static void Run(Action<bool, string> check, Node parent)
    {
        var root = new Node3D(); parent.AddChild(root);
        var grid = new TreeLodGrid(); var space = new WorldSpace();
        var prepared = TreeScenery.Prepare(new[] { new TreeData(0, 0, 0, 10, 3, .7f, 0) });
        var chunks = new Dictionary<Vector2I, (TreeChunk Actual, TreeChunk Reference, TrackVector Center)>();
        TrackVector eye = new(0, 50, 0);
        void Apply(TreeChunk trees, TrackVector center, int detail) => trees.UpdateLod(space.ToLocal(eye).DistanceTo(space.ToLocal(center)), detail);
        void Add(Vector2I key, int detail)
        {
            var a = TreeScenery.Create(prepared); var b = TreeScenery.Create(prepared);
            root.AddChild(a); root.AddChild(b);
            var center = new TrackVector((key.X + .5) * TerrainWorld.Chunk, 100 + 80 * Math.Sin(key.X + key.Y), (key.Y + .5) * TerrainWorld.Chunk);
            // Streaming commits initialize all chunks, even outside the updating neighborhood.
            Apply(a, center, detail); Apply(b, center, detail); chunks.Add(key, (a, b, center));
            grid.Committed(key);
        }
        for (int z = -10; z <= 10; z++) for (int x = -10; x <= 10; x++) Add(new(x, z), 2);
        long optimized = 0, reference = 0;
        long gridTicks = 0, scanTicks = 0;
        try
        {
            for (int step = 0; step < 180; step++)
            {
                int detail = step < 45 ? 1 : step < 90 ? 2 : step < 135 ? 3 : 2;
                eye = new(Math.Sin(step * .1) * 4200, step % 23 == 0 ? 3500 : 50, Math.Cos(step * .08) * 4200);
                if (step == 50) Add(new(25, -7), detail);
                if (step == 90) space.Rebase(new(60000, 0, -60000));
                if (step == 120 || step == 140)
                    foreach (var (a, b, _) in chunks.Values) a.Visible = b.Visible = step != 120;
                long start = Stopwatch.GetTimestamp();
                foreach (var key in grid.Collect(eye, detail))
                    if (chunks.TryGetValue(key, out var chunk)) { Apply(chunk.Actual, chunk.Center, detail); optimized++; }
                gridTicks += Stopwatch.GetTimestamp() - start;
                start = Stopwatch.GetTimestamp();
                foreach (var (_, b, center) in chunks.Values) { Apply(b, center, detail); reference++; }
                scanTicks += Stopwatch.GetTimestamp() - start;
                bool same = true;
                foreach (var (a, b, center) in chunks.Values)
                {
                    var actual = a.Batches[0]; var expected = b.Batches[0];
                    same &= a.Visible == b.Visible && a.ShadowCoverage == b.ShadowCoverage
                        && actual.Trunk.Visible == expected.Trunk.Visible
                        && actual.Crown.Multimesh.Mesh == expected.Crown.Multimesh.Mesh
                        && actual.Crown.CastShadow == expected.Crown.CastShadow
                        && actual.ShadowCrown.Visible == expected.ShadowCrown.Visible;
                }
                check(same, $"Chunk-coordinate tree LOD matches full scan during motion, altitude/detail changes, origin shifts and contours (step {step})");
            }
            check(optimized < reference / 2, "Tree chunk neighborhoods avoid at least half the full-scan LOD updates");
            var leaving = new TreeLodGrid(); var old = leaving.Collect(new(-1, 0, -1), 2).ToArray();
            var departed = leaving.Collect(new(100000, 0, 100000), 2);
            check(old.All(departed.Contains), "A teleport visits every departing chunk once to finish its distant LOD state");
            check(!old.Any(leaving.Collect(new(100000, 0, 100000), 2).Contains), "Departing chunks stop receiving repeated checks after their final update");
            GD.Print($"Tree LOD grid: {optimized}/{reference} checks ({100.0 * optimized / reference:F1}% of full scan)");
            GD.Print($"Tree LOD CPU loop (180 moves): full scan {scanTicks * 1000.0 / Stopwatch.Frequency:F2} ms, chunk grid {gridTicks * 1000.0 / Stopwatch.Frequency:F2} ms; excludes test assertions");
        }
        finally { root.Free(); }
    }
}
