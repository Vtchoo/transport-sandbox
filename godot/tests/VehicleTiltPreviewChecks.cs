using Godot;
using System;
using System.Linq;

namespace TransportSandbox.Tests;

public static class VehicleTiltPreviewChecks
{
    // Exact piecewise circular centreline with continuous tangent at the join.
    private readonly record struct Bend(double Station, bool S, int Facing = 1) : IVehicleTiltPath
    {
        public bool TrySample(double distance, out TrainSample sample)
        {
            const double k = .0015;
            double s = Station + Facing * distance;
            double heading = S && s >= 0 ? -k * s : k * s;
            var point = !S && s < 0 ? new Vector3(0, 0, (float)s)
                : new Vector3((float)((1 - Math.Cos(k * s)) / k * (S && s >= 0 ? -1 : 1)), 0, (float)(Math.Sin(k * s) / k));
            var tangent = !S && s < 0 ? Vector3.Back : new Vector3((float)Math.Sin(heading), 0, (float)Math.Cos(heading));
            sample = new(point, tangent * Facing, default); return true;
        }
    }
    private static VehiclePose Pose(VehicleDefinition definition, Bend path)
    {
        path.TrySample(0, out var center);
        path.TrySample(definition.BodySupports!.Front, out var front);
        path.TrySample(definition.BodySupports.Rear, out var rear);
        return new(center.Point, front.Point, rear.Point, front.Tangent, rear.Tangent, Array.Empty<VehiclePose>(), BodyOrigin: center.Point);
    }
    public static void Run(Action<bool, string> check)
    {
        var definition = VehicleCatalog.Load().Get(AptPModels.Second);
        var approach = new Bend(-16, false); var pose = Pose(definition, approach);
        check(VehicleTilt.Target(definition, pose, 40) == 0 && VehicleTilt.PreviewTarget(definition, pose, 40, approach) < -.01,
            "Tilt anticipates the upcoming curve while both supports remain on straight track");
        check(VehicleTilt.PreviewTarget(definition, pose, 0, approach) == 0,
            "Stationary trains do not lean for a distant curve");
        foreach (bool sCurve in new[] { false, true }) foreach (int facing in new[] { 1, -1 })
        {
            const double speed = 40, dt = 1.0 / 60;
            var startPath = new Bend(-240, sCurve, facing); var previous = VehicleTilt.Update(definition, Pose(definition, startPath), speed);
            var reactive = previous; double before = 0, crossing = 0, after = 0, oldAfter = 0, maxRate = 0;
            for (int tick = 1; tick <= 720; tick++)
            {
                double time = -6 + tick * dt;
                var path = new Bend(speed * time, sCurve, facing); var current = Pose(definition, path);
                double target = VehicleTilt.PreviewTarget(definition, current, speed * facing, path);
                var next = VehicleTilt.Update(definition, current, speed, previous, dt, target);
                reactive = VehicleTilt.Update(definition, current, speed, reactive, dt);
                maxRate = Math.Max(maxRate, Math.Abs(next.BodyRoll - previous.BodyRoll) / dt);
                if (tick == 336) before = next.BodyRoll * facing; // 0.4 s before the join
                if (tick == 360) crossing = next.BodyRoll * facing;
                if (tick == 408) { after = next.BodyRoll * facing; oldAfter = reactive.BodyRoll * facing; }
                check(Math.Abs(next.BodyRoll) <= definition.Tilt!.MaxAngle + 1e-9, "Predictive suspension stays within its roll limit");
                previous = next;
            }
            check(maxRate <= definition.Tilt!.Rate + 1e-9, "Preview preserves the physical actuator rate in either vehicle orientation");
            if (sCurve)
            {
                check(Math.Abs(crossing) < .02, "An S-bend passes through level near its curvature inflection");
                check(after > .025 && oldAfter < -.025,
                    "Prediction removes the previous bend's outward lean after entering the opposite curve");
            }
            else check(before < -.01 && crossing < -.025 && after < -.06,
                "Curve entry starts leaning before the join and continues smoothly inside the curve");
        }
        ReadOnlyItinerary(check);
    }
    private static void ReadOnlyItinerary(Action<bool, string> check)
    {
        var network = new TrackNetwork();
        var a = network.AddNode(new(0, 0, -100)); var b = network.AddNode(Vector3.Zero);
        var c = network.AddNode(new(0, 0, 100)); var d = network.AddNode(new(40, 0, 100));
        var ab = network.ConnectNodes(a, b)!; var bc = network.ConnectNodes(b, c)!; var bd = network.ConnectNodes(b, d)!;
        using var placement = new TrainPlacement(network); var position = new TrainPosition(ab.Id, .9);
        var route = new TrainRoute(placement, position, 1234); var before = route.Save();
        check(!route.TryPreviewSample(position, 60, out _) && route.Save().Random == before.Random
            && route.Save().Legs.SequenceEqual(before.Legs) && !route.BlockedAhead,
            "Preview stops at an undecided junction without choosing a route or changing random/history state");
        route.SetPath(position, 1, new[] { RailRouter.StateId(ab.Id, 1), RailRouter.StateId(bc.Id, 1) }); before = route.Save();
        check(route.TryPreviewSample(position, 60, out var sample) && sample.Position.Edge == bc.Id
            && route.Save().Legs.SequenceEqual(before.Legs) && route.Save().Random == before.Random,
            "Preview follows a selected junction exit without materializing itinerary legs");
        route.SetPath(position, 1, new[] { RailRouter.StateId(ab.Id, 1), RailRouter.StateId(bd.Id, 1) });
        check(route.TryPreviewSample(position, 60, out sample) && sample.Position.Edge == bd.Id,
            "A reroute changes the preview immediately");
        check(!route.TryPreviewSample(position, 500, out _) && !route.BlockedAhead,
            "Preview stops at track ends without changing movement safety state");
        var reverse = new TrainPosition(bd.Id, .4, -1, 1);
        check(route.TryPreviewSample(reverse, 90, out sample) && sample.Position.Edge == ab.Id && sample.Tangent.Z < 0,
            "Preview follows the same itinerary backwards when the train reverses");
    }
}
