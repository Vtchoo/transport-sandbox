using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class RenderDistanceChecks
{
    public static async Task Run(Action<bool, string> check, Func<Task> frame, Node parent)
    {
        var network = new TrackNetwork();
        TrackEdge Edge(float z, float length)
        {
            var a = network.AddNode(new(0, 0, z)); var b = network.AddNode(new(0, 0, z + length));
            return network.ConnectNodes(a, b)!;
        }
        var near = Edge(0, 100); var far = Edge(10000, 500); var beyond = Edge(10500, 200);
        for (int i = 0; i < 40; i++) Edge(20000 + i * 500, 30);
        network.SetSignal(near.A, 1, RailSignalKind.Normal);
        var remoteSignalTrack = Edge(10250, 50);
        network.SetSignal(remoteSignalTrack.A, 1, RailSignalKind.Chain);
        var camera = new WorldCamera { Position = new(0, 20, 50) }; parent.AddChild(camera); camera.SetProcess(false);
        float range = 100; var interest = new RenderViews(camera, () => range);
        camera.CullMask &= ~RenderViews.RemoteLayer;
        var renderer = new TrackRenderer { Network = network, Camera = camera, Views = interest }; parent.AddChild(renderer); renderer.SetProcess(false);
        var layer = new CanvasLayer(); parent.AddChild(layer); var windows = new WindowManager(); layer.AddChild(windows);
        var editor = new TrainEditor { Network = network, Camera = camera, Catalog = VehicleCatalog.Load(), Windows = windows, RenderViews = interest };
        parent.AddChild(editor); editor.SetProcess(false);
        var preview = new VehiclePreview(); layer.AddChild(preview);
        bool open = false;
        interest.Register(preview.Camera, () => open && preview.SharedWorld);
        ParkedTrain Place(TrackEdge edge)
        {
            var train = editor.Builder.Create(); editor.Builder.Add(train, editor.Catalog.Get("atsf-f7a"));
            var position = new TrainPosition(edge.Id, .5); var poses = editor.Placement.Poses(train, position);
            var visual = new PosedVehicleVisual(train.Items[0].Definition, 1435); editor.AddChild(visual); visual.Apply(poses[0]);
            var parked = new ParkedTrain { Id = train.Id, Position = position, Poses = poses, Visuals = new[] { visual } };
            train.Placed = true; editor.Parked.Add(parked); return parked;
        }
        try
        {
            var local = Place(near); var remote = Place(far);
            editor.AdvanceMovement(0); renderer._Process(0);
            renderer.Signals._Process(0);
            check(renderer.Signals.Instances.GetChildren().OfType<MultiMeshInstance3D>().All(b => b.Layers == RenderViews.MainLayer),
                "Distant signals have no rendered instances");
            check(local.Visuals[0].RenderLayers == RenderViews.MainLayer && remote.Visuals[0].RenderLayers == 0,
                "Train visuals outside view distance are excluded from instancing");
            int stable = interest.Refresh();
            check(interest.Refresh() == stable, "Stationary cameras do not invalidate static track visibility");
            check(renderer.Holders[near.Id].Visible && !renderer.Holders[far.Id].Visible,
                "Track geometry outside view distance is hidden");
            camera.Position += Vector3.Right * .01f; renderer._Process(0);
            check(renderer.VisibilityChecks < network.Edges.Count / 4,
                "Moving the camera only visits nearby indexed tracks instead of scanning the whole railway");
            var train = editor.Builder.Get(remote.Id);
            preview.Train(train, remote, editor.Catalog, parent.GetViewport().World3D); open = true;
            editor.AdvanceMovement(0); renderer._Process(0);
            renderer.Signals._Process(0);
            check(renderer.Signals.Instances.GetChildren().OfType<MultiMeshInstance3D>().Any(b => b.Layers == RenderViews.RemoteLayer),
                "Remote viewports retain signal instances on the remote layer");
            check(remote.Visuals[0].RenderLayers == RenderViews.RemoteLayer && renderer.Holders[far.Id].Visible && !renderer.Holders[beyond.Id].Visible,
                "A remote train viewport retains only nearby track and trains, without a physics tick");
            check(renderer.SurfaceBatches.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Any(m => m.Layers == RenderViews.RemoteLayer),
                "Batched tracks retain their remote-only camera layer");
            check(preview.Camera.Far == 100 && (camera.CullMask & RenderViews.RemoteLayer) == 0
                && editor.Instances.GetChildren().OfType<MultiMeshInstance3D>().Any(b => b.Layers == RenderViews.RemoteLayer),
                "Remote batches use a separate layer and the train viewport has a 100 metre far plane");
            open = false; preview.Suspend(); editor.AdvanceMovement(0); renderer._Process(0);
            renderer.Signals._Process(0);
            check(!renderer.Signals.Instances.GetChildren().OfType<MultiMeshInstance3D>().Any(b => b.Layers == RenderViews.RemoteLayer),
                "Closing a remote viewport releases its signal instances");
            check(remote.Visuals[0].RenderLayers == 0 && !renderer.Holders[far.Id].Visible,
                "Closing or suspending the remote view releases its rendering interest");
            check(renderer.SurfaceBatches.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().Where(m => m.Layers == RenderViews.RemoteLayer).All(m => !m.IsVisibleInTree()),
                "Closing a remote view hides its batched tracks immediately");
            train.Running = true; double u = remote.Position.U;
            editor.AdvanceMovement(.1);
            check(remote.Position.U != u && remote.Visuals[0].WheelTurns > 0 && remote.Visuals[0].RenderLayers == 0,
                "Culled trains still simulate movement and accumulate wheel distance");
            camera.Position = remote.Poses[0].BodyCenter + Vector3.Up * 20;
            editor.AdvanceMovement(0); renderer._Process(0);
            check(remote.Visuals[0].RenderLayers == RenderViews.MainLayer && remote.Visuals[0].Pose!.BodyCenter == remote.Poses[0].BodyCenter,
                "Moving the main camera to a culled train restores its current pose immediately");
            var point = camera.GlobalPosition + Vector3.Right * 30;
            uint beforeShift = interest.Layers(point);
            camera.Position -= new Vector3(0, 0, 10000); preview.Camera.Position -= new Vector3(0, 0, 10000);
            interest.Refresh();
            check(interest.Layers(point - new Vector3(0, 0, 10000)) == beforeShift,
                "Camera and geometry origin shifts preserve rendering interest");
            range = 20000; renderer._Process(0);
            check(renderer.Holders[near.Id].Visible, "Changing view distance takes effect without rebuilding tracks");
            // Bounding boxes, rather than segment midpoints, retain long tracks that enter the view.
            check(interest.Layers(new Aabb(camera.GlobalPosition - new Vector3(50000, 0, 0), new(50000, 1, 1))) != 0,
                "A long segment touching the view is not culled because its midpoint is distant");
            range = 100;
            camera.Position = network.Nodes[far.A].Position + new Vector3(0, 20, 50);
            renderer._Process(0);
            network.Space.Rebase(network.Nodes[far.A].WorldPosition);
            camera.Position = network.Nodes[far.A].Position + new Vector3(0, 20, 50);
            renderer._Process(0);
            check(renderer.Holders[far.Id].Visible && !renderer.Holders[near.Id].Visible,
                "An origin shift rebuilds indexed bounds and preserves immediate track visibility");
        }
        finally { editor.Free(); renderer.Free(); layer.Free(); camera.Free(); }
        await frame();
    }
}
