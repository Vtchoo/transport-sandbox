using Godot;
using System;
using System.Linq;

namespace TransportSandbox.Tests;

public static class TrainSamplingChecks
{
    private static double Radius(TrainRoute route, TrainPosition position)
    {
        var center = route.Sample(position, 0);
        TrainSample Nearby(double d)
        {
            try { return route.Sample(position, d); }
            catch (RouteEnd) { return center; }
            catch (RouteBlocked) { return center; }
        }
        var a = Nearby(-2); var b = Nearby(2);
        var ta = new TrackVector(a.Tangent.X, 0, a.Tangent.Z).Unit();
        var tb = new TrackVector(b.Tangent.X, 0, b.Tangent.Z).Unit();
        double angle = Math.Acos(Math.Clamp(ta.X * tb.X + ta.Z * tb.Z, -1, 1));
        return angle < 1e-6 ? double.PositiveInfinity
            : Math.Sqrt(Math.Pow(b.Point.X - a.Point.X, 2) + Math.Pow(b.Point.Z - a.Point.Z, 2)) / (2 * Math.Sin(angle / 2));
    }
    private static bool Same(VehiclePose a, VehiclePose b) => a.Center == b.Center && a.Front == b.Front && a.Rear == b.Rear
        && a.FrontDirection == b.FrontDirection && a.RearDirection == b.RearDirection && a.BodyOrigin == b.BodyOrigin
        && a.BodyRoll == b.BodyRoll && a.FrontBogieVisible == b.FrontBogieVisible && a.RearBogieVisible == b.RearBogieVisible
        && a.Sections.Length == b.Sections.Length && a.Sections.Zip(b.Sections).All(p => Same(p.First, p.Second))
        && (a.ArticulatedParts ?? Array.Empty<ArticulatedPartPose>()).SequenceEqual(b.ArticulatedParts ?? Array.Empty<ArticulatedPartPose>());

    public static void Run(Action<bool, string> check)
    {
        var random = new Random(41623); bool identical = true;
        for (int curveIndex = 0; curveIndex < 100; curveIndex++)
        {
            var points = Enumerable.Range(0, 4).Select(_ => new TrackVector(random.NextDouble() * 500,
                random.NextDouble() * 20, random.NextDouble() * 500)).ToArray();
            if (curveIndex == 0) Array.Fill(points, new TrackVector(0, 0, 0));
            var curve = new TrackCurve(points);
            for (int j = 0; j <= 100; j++)
            {
                double u = j / 100.0; var sample = curve.SampleAt(u);
                identical &= sample.Point == curve.PointAt(u) && sample.Forward == curve.FrameAt(u).Forward;
            }
        }
        check(identical, "Combined curve samples exactly retain point/frame forward values, including degeneracy and endpoints");

        var graph = new TrackNetwork();
        var nodes = Enumerable.Range(0, 18).Select(i => graph.AddNode(new(i < 8 ? 0 : 35 * MathF.Sin(i * .25f),
            i < 8 ? 0 : 8 * MathF.Sin(i * .4f), i * 120))).ToArray();
        var edges = Enumerable.Range(0, nodes.Length - 1).Select(i => graph.ConnectNodes(nodes[i], nodes[i + 1])!).ToArray();
        using var placement = new TrainPlacement(graph);
        TrainRoute Route(TrainPosition p) => new(placement, p, 1673);
        bool radii = true, locations = true, limits = true;
        foreach (int facing in new[] { -1, 1 })
            foreach (var edge in edges)
                foreach (double u in new[] { 0, .00001, .5, .99999, 1 })
                {
                    var p = new TrainPosition(edge.Id, u, facing); var route = Route(p);
                    radii &= route.TurnRadius(p) == Radius(route, p);
                    foreach (double d in new[] { -50.0, 0, 50 })
                        try { locations &= route.Locate(p, d) == route.Sample(p, d).Position; }
                        catch (RouteEnd) { }
                }
        var catalog = VehicleCatalog.Load();
        foreach (int direction in new[] { -1, 1 })
            foreach (int edgeIndex in new[] { 4, 8, 12 })
            {
                var train = new TrainConsist { TravelDirection = direction };
                train.Items.Add(new(1, catalog.Get("ge-dash9")));
                train.Items.Add(new(2, catalog.Get("atsf-coach")));
                var p = new TrainPosition(edges[edgeIndex].Id, .5); var route = Route(p);
                var work = new MovementWork(new() { Position = p }, train, route, true, 80)
                    { Lookahead = 220, Clearance = 220, Braking = 2 };
                var reference = route.Copy(); double expected = double.PositiveInfinity;
                for (double d = -train.Length / 2; d <= train.Length / 2 + 220; d += 5)
                {
                    double limit = TrainPhysics.CurveLimit(Radius(reference, reference.Sample(p, direction * d).Position), true);
                    expected = Math.Min(expected, Math.Sqrt(limit * limit + 4 * Math.Max(0, d - train.Length / 2)));
                }
                work.CalculateCurveLimit(); limits &= work.Error == null && work.CurveLimit == expected;
            }
        check(radii && locations && limits, "Route locations, +/-2 m radii and 5 m braking lookahead retain exact results in both directions and at joins");

        var tgv = new TrainConsist();
        tgv.Items.Add(new(1, catalog.Get("tgv-sud-est-power-sketchup")));
        tgv.Items.Add(new(2, catalog.Get("tgv-sud-est-end-coach-sketchup")));
        tgv.Items.Add(new(3, catalog.Get("tgv-sud-est-intermediate-coach-sketchup")));
        tgv.Items.Add(new(4, catalog.Get("tgv-sud-est-end-coach-sketchup"), -1));
        tgv.Items.Add(new(5, catalog.Get("tgv-sud-est-power-sketchup"), -1));
        var apt = new TrainConsist();
        foreach (var car in AptPModels.Formation().Vehicles)
            apt.Items.Add(new(apt.Items.Count + 1, catalog.Get(car.Id), car.Reversed ? -1 : 1));
        var bigBoy = new TrainConsist(); bigBoy.Items.Add(new(1, catalog.Get("up-big-boy")));
        var passenger = new TrainConsist(); passenger.Items.Add(new(1, catalog.Get("ge-dash9")));
        for (int i = 0; i < 7; i++) passenger.Items.Add(new(i + 2, catalog.Get("atsf-coach")));
        bool poses = true;
        foreach (var train in new[] { passenger, bigBoy, tgv, apt })
            foreach (int facing in new[] { -1, 1 })
                foreach (int edgeIndex in new[] { 4, 8, 12 })
                {
                    train.Speed = 25;
                    var p = new TrainPosition(edges[edgeIndex].Id, .5, facing);
                    var a = Route(p); var b = Route(p);
                    var expected = placement.Poses(train, p, a.Sample);
                    var actual = placement.Poses(train, p, b.Sample, b.Locate);
                    poses &= expected.Zip(actual).All(pair => Same(pair.First, pair.Second))
                        && a.Save().Random == b.Save().Random;
                }
        check(poses, "Fast poses exactly retain conventional, sectioned, hinged, shared-bogie and tilting assemblies and seeded route choices");
        graph.Space.Rebase(new(4096, 0, -4096));
        var rebased = new TrainPosition(edges[8].Id, .5); var ra = Route(rebased); var rb = Route(rebased);
        check(placement.Poses(tgv, rebased, ra.Sample).Zip(placement.Poses(tgv, rebased, rb.Sample, rb.Locate))
            .All(pair => Same(pair.First, pair.Second)), "Fast sampling uses the current origin after a rebase");
        var collisions = new TrainCollisionIndex();
        var blocker = new TrainConsist { Id = 20 }; blocker.Items.Add(new(1, catalog.Get("atsf-coach")));
        var bp = new TrainPosition(edges[9].Id, .02); var blockerRoute = Route(bp);
        collisions.Begin(); collisions.Add(blocker, placement.Poses(blocker, bp, blockerRoute.Sample));
        bool braking = true; int stopped = 0, clear = 0;
        for (int phase = 0; phase < 2; phase++)
        {
            foreach (int direction in new[] { -1, 1 })
                foreach (int edgeIndex in new[] { 4, 8, 9, 10, 12 })
                    foreach (double u in new[] { .01, .5, .99 })
                        foreach (double requested in new[] { 4.0, 4.00001, 8, 100, 601 })
                        {
                            var p = new TrainPosition(edges[edgeIndex].Id, u);
                            var a = Route(p); var b = Route(p);
                            double free = Math.Max(0, Math.Min(requested, a.Clearance(p, direction * (15 + requested)) - 15));
                            b.Clearance(p, direction * (15 + requested));
                            double expected = free;
                            for (double d = 0; d < free; d += 4)
                                if (collisions.Blocked(a.Sample(p, direction * (15 + d)).Point, 3.2, 1))
                                { expected = Math.Min(free, Math.Max(0, d - 5)); break; }
                            double actual = collisions.Clearance(b, p, direction, 15, free, 3.2, 1);
                            braking &= actual == expected && a.Save().Random == b.Save().Random;
                            if (expected < free) stopped++; else clear++;
                        }
            bp = new(edges[5].Id, .98); blockerRoute = Route(bp);
            collisions.Update(blocker, placement.Poses(blocker, bp, blockerRoute.Sample));
        }
        check(braking && stopped > 0 && clear > 0,
            "Collision lookahead retains exact 4 m braking distances on empty and occupied curves, joins, reverse travel and same-tick body moves");
    }
}
