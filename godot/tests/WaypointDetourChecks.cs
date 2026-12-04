using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class WaypointDetourChecks
{
    public static async Task Run(Action<bool, string> check, Func<Task> frame, Node parent)
    {
        parent.GetTree().Root.Size = new(1280, 800);
        await Scenario(check, frame, parent, false);
        await Scenario(check, frame, parent, true);
    }
    private static async Task Scenario(Action<bool, string> check, Func<Task> frame, Node parent, bool reverse)
    {
        var network = new TrackNetwork();
        var a = network.AddNode(new(0, 0, 0)); var fork = network.AddNode(new(0, 0, 200));
        var left = network.AddNode(new(0, 0, 300)); var right = network.AddNode(new(80, 0, 300));
        var leftEnd = network.AddNode(new(0, 0, 500)); var rightEnd = network.AddNode(new(80, 0, 500));
        var waypoint = network.AddNode(new(0, 0, 700)); var platformStart = network.AddNode(new(0, 0, 850)); var end = network.AddNode(new(0, 0, 1300));
        var approach = network.ConnectNodes(a, fork)!;
        network.ConnectNodes(fork, left); network.ConnectNodes(fork, right);
        var occupied = network.ConnectNodes(left, leftEnd)!; var free = network.ConnectNodes(right, rightEnd)!;
        network.ConnectNodes(leftEnd, waypoint); var alternativeEnd = network.ConnectNodes(rightEnd, waypoint)!;
        var exitTrack = network.ConnectNodes(waypoint, platformStart)!; var platform = network.ConnectNodes(platformStart, end)!;
        network.AddStation(platform, 1);
        network.SetSignal(fork.Id, 1, RailSignalKind.Chain);
        network.SetSignal(left.Id, 1, RailSignalKind.Normal); network.SetSignal(right.Id, 1, RailSignalKind.Normal);
        network.SetSignal(leftEnd.Id, 1, RailSignalKind.Chain); network.SetSignal(rightEnd.Id, 1, RailSignalKind.Chain);
        network.SetSignal(waypoint.Id, 1, RailSignalKind.Normal);
        var camera = new WorldCamera { Position = new(300, 400, 500) }; parent.AddChild(camera); camera.SetProcess(false); camera.LookAt(new(0, 0, 400));
        var layer = new CanvasLayer(); parent.AddChild(layer); var windows = new WindowManager(); layer.AddChild(windows);
        var editor = new TrainEditor { Network = network, Camera = camera, Windows = windows, Catalog = VehicleCatalog.Load(), SoundSettings = new() { Muted = true } };
        parent.AddChild(editor); editor.SetProcess(false);
        try
        {
            int Place(TrackEdge edge, double u, bool backwards = false)
            {
                editor.AddVehicle("atsf-f7a"); int id = editor.Builder.Selected!.Id;
                editor.PlacementBlockOverride = () => true; editor.StartPlacement(id);
                if (editor.Facing != (backwards ? -1 : 1)) editor.ReversePreview();
                editor.RefreshPreview(camera.UnprojectPosition(editor.Placement.Curve(edge).PointAt(u).Float()));
                check(editor.Valid && editor.CommitPreview(), "Waypoint yard fixture places its trains");
                check(editor.Parked.Any(p => p.Id == id), "Waypoint yard blockers stay separate instead of coupling across parallel tracks"); return id;
            }
            int mover = Place(approach, .3, reverse); Place(occupied, .5); int rightBlocker = Place(free, .5); int exitBlocker = Place(exitTrack, .5);
            var train = editor.Builder.Get(mover); if (reverse) train.TravelDirection = -1;
            train.Orders.Add(TrainOrderKind.Waypoint, waypoint.Id); train.Orders.Add(TrainOrderKind.Station, platform.Station); train.Orders.Add(TrainOrderKind.Wait, seconds: 1000);
            editor.OrdersChanged(mover); editor.ToggleRunning(mover); var parked = editor.Parked.Single(p => p.Id == mover);
            async Task Tick()
            { editor.AdvanceMovement(.1); if (editor.RoutingPending) await Task.Delay(1); }
            for (int i = 0; i < 300; i++) await Tick();
            check(parked.Position.Edge == approach.Id && train.Speed < .001 && train.Orders.Index == 0,
                "Two occupied approaches keep a waypoint-bound train outside the junction");
            check(editor.DeleteTrain(rightBlocker), "The blocked alternate track can be cleared");
            bool usedFree = false, usedOccupied = false, waitedInsideYard = false;
            for (int i = 0; i < 1800; i++)
            {
                await Tick(); usedFree |= parked.Position.Edge == free.Id; usedOccupied |= parked.Position.Edge == occupied.Id;
                if (parked.Position.Edge == free.Id && train.Speed < .001) { waitedInsideYard = true; break; }
            }
            check(usedFree && !usedOccupied && waitedInsideYard && train.Orders.Index == 0,
                "Train takes the free approach to the same waypoint and waits inside the yard for the blocked exit");
            var leading = parked.Route!.Copy().Sample(parked.Position, train.TravelDirection * train.Length / 2).Position;
            check(parked.Route.Inspect(leading, train.TravelDirection, parked.Journey?.TargetPosition, out _).Any(l => l.Edge == alternativeEnd.Id),
                "Waypoint detour reaches its node through the alternate incoming segment without a route rejoin");
            check(editor.DeleteTrain(exitBlocker), "The blocked waypoint exit can be cleared");
            bool passedWithoutStopping = false;
            for (int i = 0; i < 2200; i++)
            {
                await Tick();
                passedWithoutStopping |= train.Orders.Index > 0 && Math.Abs(train.Speed) > 1;
                if (train.Orders.Index == 2 && train.Speed < .001) break;
            }
            check(passedWithoutStopping && train.Orders.Index == 2 && parked.Supported,
                "A waypoint detour passes through its node and continues to the following station order");
            var front = parked.Route!.Sample(parked.Position, train.TravelDirection * train.Length / 2).Point;
            check(Math.Abs(front.Z - 1300) < .15 && train.Speed < .001, "Waypoint rerouting preserves the precise subsequent station stop");
            GD.Print($"Waypoint detour reverse={reverse}: free={usedFree}, waited in yard={waitedInsideYard}, waypoint passed={passedWithoutStopping}, detours={editor.Detours.Successes} edge={parked.Position.Edge} front={front} speed={train.Speed} status={train.Orders.Status} order={train.Orders.Index} target={parked.Journey?.TargetPosition}");
        }
        finally { editor.Free(); layer.Free(); camera.Free(); }
        await frame();
    }
}
