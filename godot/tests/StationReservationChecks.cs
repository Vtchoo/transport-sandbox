using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class StationReservationChecks
{
    public static async Task Run(Action<bool, string> check, Func<Task> frame, Node parent, string? directory)
    {
        if (directory == null) throw new ArgumentException("Provide --save=<world directory> for the saved station regression.");
        var save = WorldSaveStore.Read(ProjectSettings.GlobalizePath(directory));
        var network = new TrackNetwork(); network.Restore(save);
        var camera = new WorldCamera(); parent.AddChild(camera); camera.SetProcess(false);
        var layer = new CanvasLayer(); parent.AddChild(layer);
        var windows = new WindowManager(); layer.AddChild(windows);
        var editor = new TrainEditor { Network = network, Camera = camera, Catalog = VehicleCatalog.Load(), Windows = windows };
        parent.AddChild(editor); editor.SetProcess(false); editor.Restore(save);
        try
        {
            int tested = 0, violations = 0;
            for (int tick = 0; tick < 600; tick++)
            {
                editor.AdvanceMovement(.1);
                if (editor.RoutingPending) await Task.Delay(1);
                foreach (var parked in editor.Parked)
                {
                    var train = editor.Builder.Get(parked.Id);
                    if (parked.Journey is not { Reachable: true, ViaDeadEnd: false, TargetPosition: { } target } journey
                        || train.Orders.Current?.Kind != TrainOrderKind.Station) continue;
                    var edge = network.Edges[target.Edge];
                    int node = target.U > .5 ? edge.B : edge.A;
                    var exit = new SignalKey(node, -TrackNetwork.SideAt(edge, node));
                    if (!network.Signals.ContainsKey(exit) || journey.Distance > 100) continue;
                    tested++;
                    var bad = editor.Interlocking.SaveReservations().Where(l => l.Train == train.Id && !l.Entered && l.Signal == exit).ToArray();
                    if (bad.Length == 0) continue;
                    if (violations++ == 0) GD.Print($"Premature station exit lease: train={train.Id}, station={edge.Station}, distance={journey.Distance:F3}, signal={exit}, edges={string.Join(',', bad[0].Edges)}");
                }
            }
            check(tested > 0, "Saved world exercises approaching a station with a signal at the exact stopping endpoint");
            check(violations == 0, $"Station approaches never reserve beyond their stopping signal ({violations} premature grants in {tested} checks)");
        }
        finally { editor.Free(); layer.Free(); camera.Free(); }
        await frame();
    }
}
