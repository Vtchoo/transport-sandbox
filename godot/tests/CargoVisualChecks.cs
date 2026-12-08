using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

/// <summary>GPU smoke scene: empty, half coal, full coal and full ore, sharing the normal train renderer.</summary>
public static class CargoVisualChecks
{
    public static async Task Capture(Node parent, Func<Task> frame, Action<bool, string>? check = null)
    {
        var root = new Node3D(); parent.AddChild(root); WorldLighting.AddTo(root);
        var camera = new Camera3D { Current = true, Fov = 40, Position = new(26, 22, 28) }; root.AddChild(camera);
        camera.LookAt(new(0, 2, 0), Vector3.Up);
        var definition = VehicleCatalog.Load().Get("open-hopper");
        var vehicles = new PosedVehicleVisual[4];
        for (int i = 0; i < 4; i++)
        {
            var visual = new PosedVehicleVisual(definition, 1435); root.AddChild(visual); vehicles[i] = visual;
            visual.Vehicle.CargoFill!.SetLoad(i == 0 ? null : new(i == 3 ? "iron-ore" : "coal", i == 1 ? 35 : 70));
            visual.Apply(PosedVehicleVisual.Straight(definition, new((i - 1.5f) * 5, 0, 0), Vector3.Back));
        }
        var instances = new TrainInstances(); root.AddChild(instances); instances.Sync(vehicles);
        var ghost = new PosedVehicleVisual(definition, 1435, true); root.AddChild(ghost);
        ghost.Vehicle.CargoFill!.SetLoad(new("coal", 70));
        ghost.Apply(PosedVehicleVisual.Straight(definition, new(-12.5f, 0, 0), Vector3.Back)); ghost.Tint(true);
        for (int i = 0; i < 45; i++) await frame();
        await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var image = parent.GetViewport().GetTexture().GetImage();
        image.SavePng("res://.godot/cargo-visuals.png");
        root.QueueFree(); await frame();
        root = new Node3D(); parent.AddChild(root); WorldLighting.AddTo(root);
        camera = new Camera3D { Current = true, Fov = 42, Position = new(23, 20, 26) }; root.AddChild(camera);
        camera.LookAt(new(0, 2, 0));
        var flatcar = VehicleCatalog.Load().Get("flatcar");
        vehicles = new PosedVehicleVisual[4];
        for (int i = 0; i < 4; i++)
        {
            var visual = new PosedVehicleVisual(flatcar, 1435); root.AddChild(visual); vehicles[i] = visual;
            visual.Vehicle.CargoFill!.SetLoad(i == 3 ? new(CargoTypes.ConstructionMaterialsId, 60) : new(CargoTypes.GiftsId, new[] {400, 1200, 2000}[i]));
            visual.Apply(PosedVehicleVisual.Straight(flatcar, new((i - 1.5f) * 4, 0, 0), Vector3.Back));
        }
        instances = new TrainInstances(); root.AddChild(instances); instances.Sync(vehicles);
        for (int i = 0; i < 10; i++) await frame();
        await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var unitsImage = parent.GetViewport().GetTexture().GetImage();
        unitsImage.SavePng("res://.godot/cargo-units.png");
        camera.Projection = Camera3D.ProjectionType.Orthogonal; camera.Size = 22;
        camera.Position = new(0, 30, 0); camera.LookAt(Vector3.Zero, Vector3.Forward);
        for (int i = 0; i < 3; i++) await frame();
        await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var overhead = parent.GetViewport().GetTexture().GetImage();
        Color Sample(int car, int slot)
        {
            float gap = (11.5f - 5 * 2.2f) / 6;
            float z = -11.5f / 2 + gap + 1.1f + slot * (2.2f + gap);
            var pixel = camera.UnprojectPosition(new((car - 1.5f) * 4 + .5f, 3.2f, z + .5f));
            return overhead.GetPixel((int)pixel.X, (int)pixel.Y);
        }
        float Difference(Color a, Color b) => Math.Abs(a.R-b.R) + Math.Abs(a.G-b.G) + Math.Abs(a.B-b.B);
        bool partial = true;
        for (int slot = 1; slot < 5; slot++) partial &= Difference(Sample(0, slot), Sample(2, slot)) > .12f;
        for (int slot = 3; slot < 5; slot++) partial &= Difference(Sample(1, slot), Sample(2, slot)) > .12f;
        check?.Invoke(partial, "GPU hides unloaded gift units at 20% and 60% instead of displaying the full shared mesh");
        check?.Invoke(Difference(Sample(2, 0), Sample(2, 1)) > .15f && Difference(Sample(2, 1), Sample(2, 2)) > .15f,
            "GPU displays distinct preset gift colors through normal train instancing");
        // Isolate cargo primitives so unchanged car bodies/bogies cannot dilute the LOD measurement.
        foreach (var batch in instances.GetChildren().OfType<MultiMeshInstance3D>())
            if (!batch.Multimesh.UseCustomData) batch.Visible = false;
        for (int i = 0; i < 5; i++) await frame();
        int nearPrimitives = parent.GetViewport().GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame);
        camera.Projection = Camera3D.ProjectionType.Perspective; camera.Far = 4000;
        camera.Position = new Vector3(23, 20, 26).Normalized() * 1500; camera.LookAt(new(0, 2, 0));
        for (int i = 0; i < 5; i++) await frame();
        int farPrimitives = parent.GetViewport().GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame);
        check?.Invoke(farPrimitives > 0 && farPrimitives < nearPrimitives / 10,
            $"Distance LOD lowers actual GPU primitives in the same instanced scene ({nearPrimitives} -> {farPrimitives})");
        var closeViewport = new SubViewport { Size = new(512, 384), World3D = root.GetWorld3D(), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        root.AddChild(closeViewport);
        var closeCamera = new Camera3D { Current = true, Fov = 42, Position = new(23, 20, 26) }; closeViewport.AddChild(closeCamera); closeCamera.LookAt(new(0, 2, 0));
        for (int i = 0; i < 5; i++) await frame();
        int closePrimitives = closeViewport.GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame);
        check?.Invoke(closePrimitives > farPrimitives * 10,
            $"A close vehicle viewport keeps detailed cargo while the world camera uses simple boxes ({closePrimitives} vs {farPrimitives})");
        closeViewport.QueueFree(); await frame();
        camera.Position = new(23, 20, 26); camera.LookAt(new(0, 2, 0));
        for (int i = 0; i < 5; i++) await frame();
        int returnedPrimitives = parent.GetViewport().GetRenderInfo(Viewport.RenderInfoType.Visible, Viewport.RenderInfo.PrimitivesInFrame);
        check?.Invoke(returnedPrimitives == nearPrimitives, "Returning the camera restores detailed cargo without rebuilding its instances");
        GD.Print($"Cargo render LOD: near={nearPrimitives}, far={farPrimitives}, close viewport={closePrimitives}, returned={returnedPrimitives}");
        root.QueueFree(); await frame();
    }
}
