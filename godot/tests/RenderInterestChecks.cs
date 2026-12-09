using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox.Tests;

public static class RenderInterestChecks
{
    public static void Run(Action<bool, string> check, Node parent)
    {
        var random = new Random(7145);
        var bounds = Enumerable.Range(0, 500).Select(_ => new Aabb(
            new(random.Next(-10000, 10000), random.Next(-100, 300), random.Next(-10000, 10000)),
            new(random.Next(1, 900), random.Next(1, 100), random.Next(1, 900)))).ToList();
        bounds.Add(new(new(-50000, 0, -50000), new(100000, 1, 100000)));
        var index = new RenderSpatialIndex();
        for (int i = 0; i < bounds.Count; i++) index.Add(i, bounds[i]);
        var result = new HashSet<int>();
        for (int query = 0; query < 200; query++)
        {
            var eye = new Vector3(random.Next(-10000, 10000), 30, random.Next(-10000, 10000));
            float radius = query == 0 ? 30000 : random.Next(1, 1000);
            result.Clear(); index.Query(eye, radius, result);
            bool complete = bounds.Select((b, i) => (b, i)).All(p =>
                eye.DistanceSquaredTo(eye.Clamp(p.b.Position, p.b.End)) > radius * radius || result.Contains(p.i));
            check(complete, "Spatial rendering query retains every intersecting bound, including long segments and negative cells");
        }
        index.Clear(); result.Clear(); index.Query(Vector3.Zero, 100, result);
        check(result.Count == 0, "Rebuilding the rendering index releases deleted bounds and oversized segments");

        var camera = new Camera3D(); var remote = new Camera3D();
        parent.AddChild(camera); parent.AddChild(remote);
        bool open = false;
        var views = new RenderViews(camera, () => 20000);
        views.Register(remote, () => open);
        var geometry = new TrackGeometry(new[] { Vector3.Zero, new Vector3(0, 0, 33), new Vector3(0, 0, 67), new Vector3(0, 0, 100) }, 1435);
        var visual = new TrackVisual(geometry); parent.AddChild(visual);
        var reference = geometry.Sleepers.Select(b => new SleeperBatch(b.Transforms, b.Center, b.Counts)).ToArray();
        try
        {
            for (int step = 0; step < 6000; step++)
            {
                // Move through every original LOD boundary in both directions, open/close a remote
                // viewport, teleport, then shift both cameras and geometry to another local origin.
                float distance = step < 3000 ? step * .7f : (6000 - step) * .7f;
                camera.Position = new(distance, 12, 0);
                remote.Position = new(25 + step % 10, 10, 70);
                open = step >= 2200 && step < 2600;
                if (step >= 5000)
                {
                    var shift = new Vector3(4096, 0, -4096);
                    visual.Position = -shift; camera.Position -= shift; remote.Position -= shift;
                }
                views.Refresh(); visual.UpdateVisibility(views);
                for (int i = 0; i < reference.Length; i++)
                {
                    var center = visual.GlobalTransform * reference[i].Center;
                    reference[i].Update(center.DistanceTo(views.NearestEye(center)));
                    check(reference[i].Level == geometry.Sleepers[i].Level,
                        "Cached sleeper LOD matches a full scan through motion, view changes and origin shifts");
                }
            }
            check(visual.SleeperChecks < 6000 * reference.Length / 4,
                "Safe distance bounds skip at least 75% of sleeper distance checks without delaying LOD changes");
        }
        finally { visual.Free(); camera.Free(); remote.Free(); }
    }
}
