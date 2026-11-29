using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class UnionPacificChecks
{
    public static async Task Run(Action<bool, string> check, Node parent, Func<Task> frame)
    {
        var catalog = VehicleCatalog.Load();
        var stage = new Node3D(); parent.AddChild(stage);
        try
        {
            WorldLighting.AddTo(stage);
            var camera = new Camera3D { Position = new(-29, 17, 28), Current = true, Fov = 43 };
            stage.AddChild(camera); camera.LookAt(new(0, 2, 0));
            var instances = new TrainInstances(); stage.AddChild(instances);
            var visuals = new System.Collections.Generic.List<PosedVehicleVisual>();
            foreach (var id in UnionPacificPassengerModels.Ids)
            {
                var definition = catalog.Get(id);
                check(definition.Models.ContainsKey(1435) && definition.Sections.Count == 0, id + " is an independent standard-gauge car");
                check(definition.Physics.PowerW == 0 && definition.Physics.TractiveEffortN == 0, id + " has no traction");
                var visual = new PosedVehicleVisual(definition, 1435); stage.AddChild(visual);
                visual.Apply(PosedVehicleVisual.Straight(definition, Vector3.Zero, Vector3.Back));
                var model = visual.Vehicle.Model;
                check(model.FindChildren("wheel*", "MeshInstance3D", true, false).Count(n => n.Name.ToString().StartsWith("wheel") && !n.Name.ToString().StartsWith("wheel-hub")) == 8,
                    id + " has eight wheels on independent bogies");
                check(Math.Abs(model.GetNode<Node3D>("bogie_0").Position.Z - definition.BogieCenters / 2) < .001, id + " truck centres agree with the catalog");
                var meshes = model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>().ToArray();
                var bounds = meshes.Select(m => m.GlobalTransform * m.Mesh.GetAabb()).Aggregate((a, b) => a.Merge(b));
                check(Math.Abs(bounds.Size.Z - definition.Length) < .01, id + " coupling envelope uses metre dimensions");
                check(Math.Abs(bounds.End.Y - definition.Height) < .02 && bounds.Position.Y >= -.001, id + " railhead and height match");
                check(bounds.Size.X < definition.Width + .15, id + " stays in the vehicle width envelope");
                check(meshes.All(m => m.Mesh is not TextMesh), id + " lettering is baked for instancing");
                check(model.FindChildren("dome-window*", "MeshInstance3D", true, false).Count == (id == UnionPacificDome.Id ? 16 : 0), id + " has its own window arrangement");
                visual.Apply(PosedVehicleVisual.Straight(definition, new((visuals.Count - 1) * 6, 0, 0), Vector3.Back));
                visuals.Add(visual);
                GD.Print(id + ": " + bounds.Size);
            }
            instances.Sync(visuals);
            check(instances.BatchCount > 0, "UP cars use production vehicle instances");
            for (int i = 0; i < 4; i++) await frame();
            if (DisplayServer.GetName() != "headless")
            {
                await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = parent.GetViewport().GetTexture().GetImage();
                image.SavePng("res://.godot/union-pacific-cars.png");
            }
        }
        finally { stage.Free(); }

        var definitions = ConsistDefinition.LoadMenuConsists();
        int preset = definitions.ToList().FindIndex(d => d.Id == "union-pacific-big-boy");
        check(preset >= 0, "Big Boy formation is in random menu rotation");
        var menu = new MenuDiorama { Preset = preset, SoundSettings = new() { MasterVolume = 0 } };
        parent.AddChild(menu);
        try
        {
            menu.SetProcess(false); menu.Smoke.SetProcess(false);
            check(menu.Train.Vehicles.Select(v => v.Definition.Id).SequenceEqual(new[] {
                "up-big-boy", UnionPacificBaggage.Id, UnionPacificCoach.Id, UnionPacificDome.Id, UnionPacificCoach.Id }), "Menu uses Big Boy and the three new car types");
            menu.UpdateArrival(180);
            check(menu.Arrived && menu.ArrivalSpeed == 0, "Complete formation arrives and stops at the menu station");
            check(menu.Train.Vehicles.All(v => v.Scale == Vector3.One && v.Model.Scale == Vector3.One), "Menu retains all real vehicle dimensions");
            check(menu.Train.PosedVehicles.All(v => v.Pose != null), "All cars are posed using the game placement system");
            for (int i = 0; i < 240; i++) menu.Smoke.Advance(1.0 / 60);
            menu.Smoke._Process(0);
            for (int i = 0; i < 5; i++) await frame();
            if (DisplayServer.GetName() != "headless")
            {
                await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = parent.GetViewport().GetTexture().GetImage();
                image.SavePng("res://.godot/union-pacific-menu.png");
            }
            menu.DispatchTrain(); menu.UpdateArrival(181);
            check(menu.Departing && menu.ArrivalSpeed > 0, "Big Boy can depart with the passenger formation");
        }
        finally { menu.Free(); }
    }
}
