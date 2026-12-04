using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

/// <summary>Read-only saved-world routing diagnostics; never writes the source world.</summary>
public static class YardRoutingProbe
{
    public static async Task Run(Node parent, Func<Task> frame, string directory, Action<bool, string>? verify = null)
    {
        var save = WorldSaveStore.Read(ProjectSettings.GlobalizePath(directory));
        var network = new TrackNetwork(); network.Restore(save);
        var camera = new WorldCamera(); parent.AddChild(camera); camera.SetProcess(false);
        var layer = new CanvasLayer(); parent.AddChild(layer); var windows = new WindowManager(); layer.AddChild(windows);
        var editor = new TrainEditor { Network = network, Camera = camera, Windows = windows, Catalog = VehicleCatalog.Load(), SoundSettings = new() { Muted = true } };
        parent.AddChild(editor); editor.SetProcess(false); editor.Restore(save);
        try
        {
            for (int i = 0; i < 160; i++)
            { editor.AdvanceMovement(.05); if (editor.RoutingPending) await Task.Delay(1); if (i % 20 == 0) await frame(); }
            if (verify != null)
            {
                var target = editor.Parked.Single(p => p.Id == 20); var train = editor.Builder.Get(20);
                var leading = target.Route!.Copy().Sample(target.Position, train.TravelDirection * train.Length / 2).Position;
                var legs = target.Route.Inspect(leading, train.TravelDirection, target.Journey?.TargetPosition, out _);
                verify(legs.Any(l => l.Edge == 352) && legs.Any(l => l.Edge == 508) && legs.All(l => l.Edge != 353),
                    "Saved Train 20 chooses the free yard track and alternate approach to Waypoint 292");
                verify(train.Speed > 1 && train.Orders.Current is { Kind: TrainOrderKind.Waypoint, Target: 292 },
                    "Saved train leaves the entrance queue without skipping its waypoint order");
                for (int i = 0; i < 1800 && !(target.Position.Edge == 352 && train.Speed < .001); i++)
                { editor.AdvanceMovement(.1); if (editor.RoutingPending) await Task.Delay(1); }
                verify(target.Position.Edge == 352 && train.Speed < .001 && target.Supported,
                    "Saved train occupies the previously empty yard track and stops safely at its exit signal");
                verify(editor.Parked.Single(p => p.Id == 19).Position.Edge == 353 && editor.Parked.Single(p => p.Id == 18).Position.Edge == 354,
                    "Saved reroute does not displace the trains occupying the other approaches");
                return;
            }
            foreach (var parked in editor.Parked.Where(p => p.Id >= 16))
            {
                var train = editor.Builder.Get(parked.Id); var route = parked.Route!;
                var leading = route.Copy().Sample(parked.Position, train.TravelDirection * train.Length / 2).Position;
                var legs = route.Inspect(leading, train.TravelDirection, parked.Journey?.TargetPosition, out _);
                GD.Print($"TRAIN {train.Id} order={train.Orders.Current} speed={train.Speed:F3} status={train.Orders.Status} length={train.Length:F1}");
                GD.Print("LEGS " + string.Join("; ", legs.Select(l => $"{l.Edge} dir={l.Direction} station={network.Edges[l.Edge].Station} conflicts={editor.RoutingConflictCount(l.Edge)} clear={editor.Interlocking.DetourEdgeClear(l.Edge, train.Id)}")));
                if (parked.Id != 20 || train.Orders.Current == null) continue;
                var input = new SignalTrain(train.Id, route, parked.Position, train.Length, train.TravelDirection);
                var limit = editor.Interlocking.Limit(input, 100, false);
                GD.Print($"LIMIT {limit} journey={parked.Journey?.Distance} detours={editor.Detours.Successes}/{editor.Detours.Searches}");
                var before = route.Copy().Trace(leading, train.TravelDirection, 2000).Take(128).Select(s => RailRouter.StateId(s.Edge.Id, s.Direction)).ToArray();
                var generic = new RailDetourSearch();
                var rejoin = generic.Find(network, editor.Placement, input, limit.Distance, parked.Journey?.Distance ?? double.PositiveInfinity,
                    train.Orders.RoutingPolicy, e => editor.Interlocking.DetourEdgeClear(e, train.Id),
                    candidate => editor.Interlocking.CanDetour(train.Id, candidate.Before, candidate.After)
                        && editor.Interlocking.Limit(input with { Route = candidate.Route }, 100, false).Distance > limit.Distance + 1,
                    editor.RoutingConflictCount);
                GD.Print($"CURRENT_REJOIN_SEARCH found={rejoin != null} expanded={generic.ExpandedStates}");
                foreach (var goal in new[] { train.Orders.Current, new TrainOrder(999, TrainOrderKind.Station, 5) })
                    foreach (bool clearOnly in new[] { false, true }) foreach (bool weighted in new[] { false, true })
                    {
                        var search = new RailDetourSearch(); int accepted = 0;
                        var found = search.FindDestination(network, editor.Placement, input, editor.OrderTargets(goal), 2000, train.Orders.RoutingPolicy,
                            e => !clearOnly || editor.Interlocking.DetourEdgeClear(e, train.Id),
                            alternative =>
                            {
                                bool can = editor.Interlocking.CanDetour(train.Id, before, alternative.States);
                                var nextLimit = editor.Interlocking.Limit(input with { Route = alternative.Route }, 100, false,
                                    goal.Kind == TrainOrderKind.Station ? alternative.Distance : double.PositiveInfinity);
                                GD.Print($"CANDIDATE goal={goal.Kind}:{goal.Target} free={clearOnly} weights={weighted} edges={string.Join(',', alternative.States.Select(s => s / 2))} distance={alternative.Distance:F1} can={can} signal={nextLimit}");
                                accepted++; return can && (!clearOnly || nextLimit.Distance > limit.Distance + 1);
                            }, weighted ? editor.RoutingConflictCount : _ => 0);
                        GD.Print($"SEARCH goal={goal.Kind}:{goal.Target} free={clearOnly} weights={weighted} found={found != null} expanded={search.ExpandedStates} candidates={accepted}");
                    }
            }
        }
        finally { editor.Free(); layer.Free(); camera.Free(); }
        await frame();
    }
}
