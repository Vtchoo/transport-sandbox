using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class AptPChecks
{
    public static async Task Run(Action<bool, string> check, Node parent, Func<Task> frame)
    {
        var catalog = VehicleCatalog.Load(); var stage = new Node3D(); parent.AddChild(stage);
        VehicleTiltPreviewChecks.Run(check);
        var definition = catalog.Get(AptPModels.Driving);
        var motor = catalog.Get(AptPModels.Motor);
        try
        {
            foreach (string id in AptPModels.Ids)
            {
                var d = catalog.Get(id);
                check(!d.AiCreated && d.Tilt != null && d.Models.Keys.SequenceEqual(new[] { 1435 }), id + " has no human-equivalent restriction, uses standard gauge and supports tilt");
                check((d.Physics.PowerW > 0) == (id == AptPModels.Motor), id + " has the correct traction role");
                using var scene = GD.Load<PackedScene>(d.Models[1435]); var root = scene.Instantiate<Node3D>();
                check(root.GetNodeOrNull<Node3D>("body") != null && root.GetNodeOrNull<Node3D>("bogie_0") != null
                    && root.GetNodeOrNull<Node3D>("bogie_1") != null, id + " has independently posed body and supports");
                int triangles = 0;
                foreach (var mesh in root.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>())
                    for (int surface = 0; surface < mesh.Mesh.GetSurfaceCount(); surface++)
                    {
                        using var arrays = mesh.Mesh.SurfaceGetArrays(surface);
                        var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                        check(vertices.All(p => p.IsFinite()), id + " has finite mesh geometry");
                        triangles += arrays[(int)Mesh.ArrayType.Index].VariantType == Variant.Type.PackedInt32Array
                            ? arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3 : vertices.Length / 3;
                    }
                GD.Print($"{id}: {triangles} triangles");
                check(triangles < 18000, id + " has a bounded mesh budget"); root.Free();
            }
            check(definition.Cargo!.CapacityFor("passengers") == 52 && motor.Cargo == null,
                "Driving trailers carry passengers; central power cars do not");
            var formation = AptPModels.Formation(); var builder = new TrainBuilder(); var train = builder.Create();
            foreach (var item in formation.Vehicles)
            {
                var added = builder.Add(train, catalog.Get(item.Id));
                if ((added.Facing < 0) != item.Reversed) builder.Flip(train.Id, added.Id);
            }
            check(train.Items.Count == 14 && TrainConnections.Valid(train.Items) && Math.Abs(train.Length - 293.88) < 1e-8,
                "Fourteen separate vehicles form two articulated rakes with central paired power cars");
            var straight = TrainConnections.Straight(train.Items, Vector3.Zero, Vector3.Back);
            check(straight.Sum(p => (p.FrontBogieVisible ? 1 : 0) + (p.RearBogieVisible ? 1 : 0)) == 18,
                "Full formation owns eighteen visible bogies, including four private motor bogies");
            var pose = PosedVehicleVisual.Straight(definition, Vector3.Zero, Vector3.Back) with {
                FrontDirection = new Vector3(.1f, 0, 1).Normalized(), RearDirection = new Vector3(-.1f, 0, 1).Normalized() };
            var tilted = VehicleTilt.Update(definition, pose, 60);
            check(tilted.BodyRoll < 0 && Math.Abs(Math.Abs(tilted.BodyRoll) - Math.PI / 20) < 1e-9,
                "Body tilt leans inward and clamps at nine degrees");
            check(VehicleTilt.BodyTransform(definition, tilted).Basis.Y.X > 0,
                "Roof leans towards the inside of the positive-X bend");
            var reverse = pose with { Front = pose.Rear, Rear = pose.Front, FrontDirection = -pose.RearDirection, RearDirection = -pose.FrontDirection };
            check(VehicleTilt.BodyTransform(definition, VehicleTilt.Update(definition, reverse, -60)).Basis.Y.X > 0,
                "Reversed vehicles lean to the same physical inside of the curve");
            check(VehicleTilt.Target(definition, pose, 0) == 0
                && VehicleTilt.Target(definition, PosedVehicleVisual.Straight(definition, Vector3.Zero, Vector3.Back), 60) == 0,
                "Stationary and straight-running vehicles remain level");
            var gradual = VehicleTilt.Update(definition, pose, 60, pose, .1);
            check(Math.Abs(Math.Abs(gradual.BodyRoll) - Math.PI / 360) < 1e-9,
                "Tilt rate is limited to five degrees per second");
            var half = TrainEditor.BlendPose(pose, tilted, .5f);
            check(Math.Abs(half.BodyRoll - tilted.BodyRoll / 2) < 1e-9, "Render interpolation includes suspension roll");
            var space = new WorldSpace(); space.Rebase(new(10000, 0, 10000));
            var shifted = TrainEditor.ShiftPose(tilted, new(0, 0, 0), space);
            check(shifted.BodyRoll == tilted.BodyRoll, "Floating origins preserve tilt state");
            var pivot = new Vector3(0, (float)definition.Tilt!.PivotHeight, 0);
            check((VehicleTilt.BodyTransform(definition, tilted) * pivot).DistanceTo(pose.BodyCenter + pose.Basis * pivot) < 1e-5,
                "Body rotates around its declared suspension pivot");
            var visual = new PosedVehicleVisual(motor, 1435); stage.AddChild(visual);
            var mp = PosedVehicleVisual.Straight(motor, Vector3.Zero, Vector3.Back) with { BodyRoll = -.12 };
            visual.Apply(mp);
            var pantograph = visual.Vehicle.Model.GetNode<Node3D>("motion_pantograph");
            check(pantograph.GlobalBasis.Y.Dot(Vector3.Up) > .99999 && Math.Abs(pantograph.GlobalPosition.X) < .00001
                && visual.Vehicle.Model.GetNode<Node3D>("body").GlobalBasis.Y.X > .1,
                "Compensated pantograph stays centred and upright while its power car tilts");
            check(visual.Vehicle.Model.GetNode<Node3D>("bogie_0").GlobalBasis.Y.Dot(Vector3.Up) > .99999,
                "Bogies remain aligned with the rails instead of following body roll");
            visual.Free();
            var instances = new TrainInstances(); stage.AddChild(instances);
            var visuals = train.Items.Select((item, i) => {
                var v = new PosedVehicleVisual(item.Definition, 1435, reversed: item.Facing < 0); stage.AddChild(v); v.Apply(straight[i]); return v; }).ToArray();
            instances.Sync(visuals);
            int count = instances.GetChildren().OfType<MultiMeshInstance3D>().Sum(b => b.Multimesh.InstanceCount);
            check(count == 70, "Instancing renders fourteen bodies, eighteen bogies, thirty-six wheelsets and two pantographs without shared-wheel duplicates");
            foreach (var v in visuals) v.AdvanceRunningGear(8);
            instances.Sync(visuals);
            check(visuals.All(v => v.WheelTurns > 0), "APT running gear supports distance-based wheel animation");
            // Actual movement path: placement provides curvature; fixed ticks rate-limit roll,
            // and save/restore keeps that state while retaining shared support ownership.
            await Movement(check, parent, frame, catalog);
            if (DisplayServer.GetName() != "headless")
            {
                instances.Hide(); foreach (var v in visuals) v.Hide();
                WorldLighting.AddTo(stage); var camera = new Camera3D { Position = new(-12, 5, 18), Current = true, Fov = 42 }; stage.AddChild(camera);
                stage.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(70, 70) }, Position = new(0, -.03f, 0),
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = new("4a5658"), Roughness = 1 } });
                var hero = new PosedVehicleVisual(definition, 1435); stage.AddChild(hero);
                hero.Apply(PosedVehicleVisual.Straight(definition, Vector3.Zero, Vector3.Back));
                foreach (var view in new[] {
                    ("review",new Vector3(-12, 5, 18),new Vector3(0,1.8f,3)),
                    ("front",new Vector3(0, 2.5f, 21),new Vector3(0,2.1f,7)),
                    ("left",new Vector3(-29, 3.7f, 0),new Vector3(0,1.8f,0)),
                    ("right",new Vector3(29, 3.7f, 0),new Vector3(0,1.8f,0)) })
                {
                    camera.Position = view.Item2; camera.LookAt(view.Item3);
                    for (int i = 0; i < 3; i++) await frame();
                    await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    using var image = parent.GetViewport().GetTexture().GetImage(); image.SavePng($"res://.godot/apt-p-{view.Item1}.png");
                }
            }
        }
        finally { stage.Free(); }
    }
    private static async Task Movement(Action<bool, string> check, Node parent, Func<Task> frame, VehicleCatalog catalog)
    {
        var network = new TrackNetwork(); var a = network.AddNode(new(0, 0, -350)); var b = network.AddNode(new(200, 0, 350));
        a.Axis = new Vector3(0, 0, 1); b.Axis = new Vector3(.5f, 0, 1).Normalized();
        var edge = network.ConnectNodes(a, b)!;
        var camera = new WorldCamera(); parent.AddChild(camera); camera.SetProcess(false);
        var layer = new CanvasLayer(); parent.AddChild(layer); var windows = new WindowManager(); layer.AddChild(windows);
        var editor = new TrainEditor { Network = network, Camera = camera, Windows = windows, Catalog = catalog, UseAiModelledVehicles = true };
        parent.AddChild(editor); editor.SetProcess(false);
        try
        {
            var train = editor.Builder.Create();
            foreach (var item in AptPModels.Formation().Vehicles)
            {
                var added = editor.Builder.Add(train, catalog.Get(item.Id));
                if ((added.Facing < 0) != item.Reversed) editor.Builder.Flip(train.Id, added.Id);
            }
            // Restore via the production save path to avoid screen-space placement dependencies.
            train.Running = true; train.Speed = 20;
            var position = new TrainPosition(edge.Id, .5); var poses = editor.Placement.Poses(train, position);
            var save = new GameSave(); network.Capture(save); editor.Capture(save);
            save.Trains[0].Position = position; save.Trains[0].Poses = poses.Select(p => new SavedPose(TrackVector.From(p.Center), TrackVector.From(p.Front), TrackVector.From(p.Rear),
                TrackVector.From(p.FrontDirection), TrackVector.From(p.RearDirection), Array.Empty<SavedPose>(), .02,
                p.BodyOrigin is { } origin ? TrackVector.From(origin) : null, p.FrontBogieVisible, p.RearBogieVisible)).ToArray();
            editor.Restore(save);
            check(Math.Abs(editor.Parked[0].Poses[0].BodyRoll - .02) < 1e-10, "Save restoration preserves roll without a one-frame suspension reset");
            check(editor.Parked[0].Poses.Sum(p => (p.FrontBogieVisible ? 1 : 0) + (p.RearBogieVisible ? 1 : 0)) == 18
                && editor.Parked[0].Poses[0].BodyOrigin == poses[0].BodyOrigin,
                "Shared support ownership and asymmetric body datums survive restoration");
            editor.AdvanceMovement(1.0 / 60);
            double angle = editor.Parked[0].Poses[0].BodyRoll;
            check(Math.Abs(angle - .02) <= Math.PI / 36 / 60 + 1e-8,
                "Production fixed-step movement respects the tilt rate limit");
            var captured = new GameSave(); network.Capture(captured); editor.Capture(captured);
            check(captured.Trains[0].Poses[0].BodyRoll == angle, "Save snapshots include suspension roll");
            network.Space.Rebase(new(512, 0, 512));
            check(editor.Parked[0].Poses[0].BodyRoll == angle, "Actual origin rebasing preserves current roll");
            var restored = editor.Builder.Get(train.Id); restored.Running = false; restored.Speed = 0;
            editor.AdvanceMovement(1.0 / 60, interpolate: true);
            var stopped = editor.Parked[0];
            check(Math.Abs(stopped.Poses[0].BodyRoll) < Math.Abs(angle)
                && stopped.PreviousPoses![0].BodyRoll == angle && !ReferenceEquals(stopped.PreviousPoses, stopped.Poses),
                "Stopped trains level gradually without overwriting the previous interpolation snapshot");
        }
        finally { editor.Free(); layer.Free(); camera.Free(); }
        await frame();
    }
}
