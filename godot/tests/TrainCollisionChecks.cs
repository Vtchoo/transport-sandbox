using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox.Tests;

public static class TrainCollisionChecks
{
    private static bool ReferenceOverlap(VehicleDefinition a, VehiclePose pa, VehicleDefinition b, VehiclePose pb, double margin)
    {
        if (pa.Sections.Length != 0)
        {
            for (int i = 0; i < pa.Sections.Length; i++) if (ReferenceOverlap(a.Sections[i].Definition, pa.Sections[i], b, pb, margin)) return true;
            return false;
        }
        if (pb.Sections.Length != 0)
        {
            for (int i = 0; i < pb.Sections.Length; i++) if (ReferenceOverlap(a, pa, b.Sections[i].Definition, pb.Sections[i], margin)) return true;
            return false;
        }
        var delta = pb.BodyCenter - pa.BodyCenter;
        if (Math.Abs(delta.Y) > Math.Max(a.Height, b.Height)) return false;
        Vector3 Forward(VehiclePose p) { var v = p.Front - p.Rear; v.Y = 0; return v.Normalized(); }
        var af = Forward(pa); var bf = Forward(pb); var ar = new Vector3(af.Z, 0, -af.X); var br = new Vector3(bf.Z, 0, -bf.X);
        bool Separated(Vector3 axis)
        {
            double ra = Math.Abs(ar.Dot(axis)) * a.Width / 2 + Math.Abs(af.Dot(axis)) * (a.Length / 2 + margin);
            double rb = Math.Abs(br.Dot(axis)) * b.Width / 2 + Math.Abs(bf.Dot(axis)) * (b.Length / 2 + margin);
            return Math.Abs(delta.Dot(axis)) >= ra + rb;
        }
        return !Separated(ar) && !Separated(af) && !Separated(br) && !Separated(bf);
    }
    public static void Run(Action<bool, string> check)
    {
        var random = new Random(78239); var catalog = VehicleCatalog.Load();
        var fixtures = new List<(TrainConsist Train, VehiclePose[] Poses)>();
        var index = new TrainCollisionIndex();
        float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
        var types = new[] { catalog.Get("atsf-f7a"), catalog.Get("atsf-coach"), catalog.Get("drgw-consolidation"), catalog.Get("up-big-boy") };
        int overlapsMismatch = 0, positive = 0;
        for (int i = 0; i < 20000; i++)
        {
            var a = types[i % types.Length]; var b = types[(i / types.Length) % types.Length];
            Vector3 Direction() => new Vector3(Range(-1, 1), Range(-.25f, .25f), Range(-1, 1)).Normalized();
            var pa = PosedVehicleVisual.Straight(a, new(-1000, 0, 1024), Direction());
            float extent = i % 2 == 0 ? 30 : 10000;
            var pb = PosedVehicleVisual.Straight(b, pa.Center + new Vector3(Range(-extent, extent), Range(-5, 5), Range(-extent, extent)), Direction());
            double margin = i % 3 == 0 ? 0 : .08;
            bool expected = ReferenceOverlap(a, pa, b, pb, margin);
            if (expected) positive++;
            if (TrainPlacement.Overlap(a, pa, b, pb, margin) != expected) overlapsMismatch++;
            if (i % 19 == 0)
            {
                var left = new TrainConsist { Id = 1 }; left.Items.Add(new(1, a));
                var right = new TrainConsist { Id = 2 }; right.Items.Add(new(2, b));
                index.Begin(); index.Add(left, new[] { pa }); index.Add(right, new[] { pb });
                if (index.Overlaps(left, new[] { pa }, margin) != expected) overlapsMismatch++;
            }
        }
        check(overlapsMismatch == 0 && positive > 0,
            "Distant rejection matches 20,000 original SAT checks and spatial body queries, including rotated, graded and sectioned engines");
        VehiclePose Pose(Vector3 center)
        {
            var forward = new Vector3(Range(-1, 1), Range(-.3f, .3f), Range(-1, 1)).Normalized();
            return new(center, center + forward * 10, center - forward * 10, forward, forward, Array.Empty<VehiclePose>());
        }
        for (int t = 0; t < 8; t++)
        {
            var train = new TrainConsist { Id = t + 1 }; var poses = new VehiclePose[5];
            for (int i = 0; i < poses.Length; i++)
            {
                train.Items.Add(new(i + 1, catalog.Get(i % 2 == 0 ? "atsf-f7a" : "atsf-coach")));
                poses[i] = Pose(new((t - 4) * 64, Range(-10, 10), i * 64 - 128));
            }
            fixtures.Add((train, poses));
        }
        bool Original(Vector3 point, double width, int ignore)
        {
            foreach (var (train, poses) in fixtures)
                if (train.Id != ignore)
                    for (int i = 0; i < poses.Length; i++)
                    {
                        var d = train.Items[i].Definition; var delta = poses[i].Basis.Inverse() * (point - poses[i].BodyCenter);
                        if (Math.Abs(delta.X) < (d.Width + width) / 2 && Math.Abs(delta.Y) < d.Height && Math.Abs(delta.Z) < d.Length / 2 + 5) return true;
                    }
            return false;
        }
        index.Begin(); foreach (var (train, poses) in fixtures) index.Add(train, poses);
        int mismatch = 0, broadPhaseMisses = 0, broadPhaseHits = 0;
        for (int phase = 0; phase < 3; phase++)
        {
            foreach (var candidate in fixtures)
            {
                bool expected = false;
                foreach (var other in fixtures)
                    if (candidate.Train.Id != other.Train.Id)
                        for (int a = 0; a < candidate.Poses.Length; a++)
                            for (int b = 0; b < other.Poses.Length; b++)
                                expected |= ReferenceOverlap(candidate.Train.Items[a].Definition, candidate.Poses[a],
                                    other.Train.Items[b].Definition, other.Poses[b], .08);
                if (index.Overlaps(candidate.Train, candidate.Poses) != expected) mismatch++;
            }
            for (int i = 0; i < 6000; i++)
            {
                var fixture = fixtures[random.Next(fixtures.Count)]; int car = random.Next(fixture.Poses.Length);
                var pose = fixture.Poses[car]; var d = fixture.Train.Items[car].Definition;
                double width = i % 2 == 0 ? 3 : 7;
                var local = new Vector3(Range(-8, 8), Range(-7, 7), Range(-25, 25));
                // Probe strict envelope edges and immediately adjacent floating-point values too.
                if (i % 4 == 0) local.X = (float)((d.Width + width) / 2) + (i % 3 - 1) * .0001f;
                var point = pose.BodyCenter + pose.Basis * local; int ignore = random.Next(10);
                if (index.Blocked(point, width, ignore) != Original(point, width, ignore)) mismatch++;
            }
            for (int i = 0; i < 100; i++)
            {
                var fixture = fixtures[i % fixtures.Count]; var center = fixture.Poses[i % fixture.Poses.Length].BodyCenter;
                var controls = new[] { center + new Vector3(-80, -8, -100), center + new Vector3(120, 10, -30),
                    center + new Vector3(-100, -10, 40), center + new Vector3(80, 8, 100) };
                if (i == 0) controls = new[] { new Vector3(-10000, 0, -10000), new Vector3(-3000, 0, -3000),
                    new Vector3(3000, 0, 3000), new Vector3(10000, 0, 10000) };
                var curve = new TrackCurve(controls); int ignore = i % 3 == 0 ? fixture.Train.Id : 0;
                double width = i % 2 == 0 ? 3 : 7;
                bool mayBlock = index.MayBlock(curve, width, ignore);
                for (int j = 0; j <= 100; j++)
                    if (index.Blocked(curve.PointAt(j / 100.0).Float(), width, ignore))
                    { broadPhaseHits++; if (!mayBlock) broadPhaseMisses++; }
            }
            var changed = fixtures[phase];
            for (int i = 0; i < changed.Poses.Length; i++) changed.Poses[i] = Pose(changed.Poses[i].Center + new Vector3(-1024, 40, 64));
            index.Update(changed.Train, changed.Poses);
        }
        check(mismatch == 0, "Spatial collision lookup matches 18,000 brute-force checks across rotations, grades, overpasses, boundaries and in-step movement");
        check(broadPhaseMisses == 0 && broadPhaseHits > 0,
            "Curve-bound collision rejection preserves every blocked sample across grades, curves, wide bounds and in-step body updates");
        index.Begin(); index.Add(fixtures[0].Train, fixtures[0].Poses);
        check(!index.Blocked(fixtures[0].Poses[0].BodyCenter, 10, fixtures[0].Train.Id), "A rebuilt index drops removed trains and excludes the querying train");
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) index.Blocked(new(-1024, 40, 64), 3, 0);
        check(GC.GetAllocatedBytesForCurrentThread() == allocated, "Warm spatial point queries allocate no managed memory");
    }
}
