using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class RenderBatchChecks
{
    public static async Task Run(Action<bool, string> check, Node parent, Func<Task> frame)
    {
        var network = new TrackNetwork();
        TrackEdge Edge(float x)
        {
            var a = network.AddNode(new(x, 2, 0)); var b = network.AddNode(new(x, 2, 100));
            return network.ConnectNodes(a, b)!;
        }
        var first = Edge(0); var second = Edge(5);
        var camera = new Camera3D { Position = new(0, 20, 50) }; parent.AddChild(camera);
        float range = 500;
        var renderer = new TrackRenderer { Network = network, Camera = camera, Views = new(camera, () => range) };
        parent.AddChild(renderer); renderer.SetProcess(false);
        renderer.SurfaceBatches.CellSize = 512;
        MeshInstance3D[] Batches() => renderer.SurfaceBatches.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
        try
        {
            renderer._Process(0);
            check(renderer.SurfaceBatches.SurfaceCount == 2, "Parallel edges share exactly one rail and one ballast draw surface within a cell");
            check(renderer.Holders.Values.All(t => t.StaticSurfaces.All(m => !m.Visible)), "Batched source surfaces cannot render twice");
            var acrossOldCell = Edge(300); renderer._Process(0);
            check(renderer.SurfaceBatches.SurfaceCount == 2,
                "Tracks across the former 256 m boundary share the same 512 m material batches");
            if (DisplayServer.GetName() != "headless")
            {
                foreach (var batch in Batches())
                {
                    string role = batch.Name.ToString().Replace("Batched", "");
                    var expected = renderer.Holders.Values.SelectMany(t => t.Geometry.Surfaces).Where(s => TrackVisual.SurfaceRole(s) == role).ToArray();
                    check(((ArrayMesh)batch.Mesh).SurfaceGetArrayIndexLen(0) == expected.Sum(s => s.Indices.Length), "Batching preserves every original triangle, including rail sides and ballast");
                    using var arrays = batch.Mesh.SurfaceGetArrays(0);
                    var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var reference = renderer.Holders.Values.SelectMany(t => t.Geometry.Surfaces.Where(s => TrackVisual.SurfaceRole(s) == role).SelectMany(s => s.Vertices.Select(v => v + t.Position))).ToArray();
                    check(points.Length == reference.Length && points.Select((v, i) => (batch.GlobalTransform * v).DistanceTo(reference[i]) < .001f).All(x => x), "Batch vertices retain the source world positions");
                }
            }
            network.DeleteNode(acrossOldCell.A); renderer._Process(0); await frame();
            var meshes = Batches().Select(m => m.Mesh).ToArray();
            network.Space.Rebase(new(4096, 0, -4096)); camera.Position -= new Vector3(4096, 0, -4096); renderer._Process(0);
            check(Batches().Select(m => m.Mesh).SequenceEqual(meshes), "Origin rebasing repositions batch roots without rebuilding their meshes");
            check(Batches().All(m => m.GetParent<Node3D>().Position == new Vector3(-4096, 0, 4096)), "Batch origins follow the same world origin as edited tracks");
            renderer.SurfaceBatches.MaxCellsPerFrame = 0;
            network.MoveNode(network.Nodes[first.B], network.Nodes[first.B].Position + new Vector3(0, 3, 10)); renderer._Process(0);
            check(renderer.Holders.Values.All(t => t.StaticSurfaces.All(m => m.Visible)) && Batches().All(m => !m.IsVisibleInTree()),
                "A deferred batch upload falls back to current individual geometry without duplicate or missing surfaces");
            renderer.SurfaceBatches.MaxCellsPerFrame = 2; renderer._Process(0);
            check(!Batches().Select(m => m.Mesh).SequenceEqual(meshes), "Track edits invalidate and replace the affected cell's geometry");
            camera.Position = new(-20000, 20, -20000); renderer._Process(0); await frame();
            check(renderer.SurfaceBatches.SurfaceCount == 0, "Tracks outside all rendering interests leave no visible batch geometry");
            camera.Position = network.Nodes[first.A].Position + new Vector3(0, 20, 50); renderer._Process(0);
            network.DeleteNode(second.A); renderer._Process(0); await frame();
            check(renderer.Holders.Count == 1 && renderer.SurfaceBatches.SurfaceCount == 2, "Deleting a segment removes its batch contribution while preserving its neighbor");
        }
        finally { renderer.Free(); camera.Free(); }

        var vehicle = new PosedVehicleVisual(VehicleCatalog.Load().Get("open-hopper"), 1435);
        var instances = new TrainInstances(); parent.AddChild(vehicle); parent.AddChild(instances);
        try
        {
            var pose = PosedVehicleVisual.Straight(vehicle.Definition, new(10, 0, 10), Vector3.Back);
            vehicle.Apply(pose); instances.Sync(new[] { vehicle });
            check(instances.BatchUploads > 0, "Initial vehicle pose uploads instance buffers");
            vehicle.Apply(pose); instances.Sync(new[] { vehicle });
            check(instances.BatchUploads == 0, "Stationary repeated poses preserve uploaded buffers");
            vehicle.Apply(pose with { Center = pose.Center + Vector3.Up, Front = pose.Front + Vector3.Up, Rear = pose.Rear + Vector3.Up });
            instances.Sync(new[] { vehicle });
            check(instances.BatchUploads > 0, "Moving a vehicle invalidates its body and bogie instance transforms");
            foreach (var part in vehicle.Vehicle.Model.FindChildren("*", "Node3D", true, false).Cast<Node3D>())
                check(vehicle.RenderTransform(part).IsEqualApprox(part.GlobalTransform), "Cached render transforms agree with native model transforms");
        }
        finally { instances.Free(); vehicle.Free(); }
    }
}

