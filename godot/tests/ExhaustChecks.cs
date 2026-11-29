using Godot;
using System;
using System.Linq;
using System.Text.Json;

namespace TransportSandbox.Tests;

public static class ExhaustChecks
{
    public static void Run(Action<bool, string> check, Node parent)
    {
        var stage = new Node3D(); parent.AddChild(stage);
        try
        {
            var camera = new Camera3D(); stage.AddChild(camera);
            var smoke = new MenuSmoke { Camera = camera }; stage.AddChild(smoke); smoke.SetProcess(false);
            smoke.Outlets.Add(new(Vector3.Zero, true)); smoke.Advance(.1);
            var puff = smoke.Particles.Single();
            check(puff.Velocity.Y >= 4.5 && Math.Abs(puff.Velocity.X) < .3 && Math.Abs(puff.Velocity.Z) < .3,
                "Idle steam launches upward rather than expanding in place");
            float launchY = puff.Velocity.Y;
            smoke.Outlets.Clear();
            for (int i = 0; i < 5; i++) smoke.Advance(.1);
            check(puff.Position.Y > 1.8 && puff.Velocity.Y < launchY && puff.Velocity.Y > 1.8,
                "Steam carries launch momentum upward while slowing toward buoyant rise");
            smoke.Particles.Clear();
            smoke.Outlets.Add(new(Vector3.Zero, true, Direction: Vector3.Right, LaunchSpeed: 7)); smoke.Advance(.1);
            puff = smoke.Particles.Single();
            check(puff.Velocity.X > 6.7 && Math.Abs(puff.Velocity.Y) < .001,
                "A sideways exhaust launches away from its outlet instead of always upward");
            var before = puff.Velocity; smoke.Rebase(new(100, 0, 100));
            check(puff.Velocity == before, "Floating-origin rebasing preserves exhaust momentum");

            var original = VehicleCatalog.Load().Get("drgw-consolidation");
            var data = JsonSerializer.SerializeToElement(new {
                id = "direction-test", name = "direction-test", kind = "locomotive", length = original.Length,
                width = original.Width, height = original.Height, bogieCenters = original.BogieCenters,
                physics = new { massKg = 1000, powerW = 1, tractiveEffortN = 1, maxSpeedMps = 10 },
                models = original.Models.ToDictionary(p => p.Key.ToString(), p => p.Value),
                exhausts = new[] { new { position = new[] { 0, 4, 0 }, kind = "steam", direction = new[] { 0, 0, 2 }, launchSpeed = 7 } }
            });
            var definition = new VehicleDefinition(data);
            check(definition.Exhausts.Single().LaunchSpeed == 7, "Catalog reads SI exhaust launch speed");
            var visual = new PosedVehicleVisual(definition, 1435); stage.AddChild(visual);
            visual.Apply(PosedVehicleVisual.Straight(definition, Vector3.Zero, Vector3.Back));
            visual.Rotation = new(.3f, .7f, 0);
            var body = (Node3D)visual.Vehicle.Model.FindChild("body", true, false);
            check(visual.Exhausts().Single().EmissionDirection.DistanceTo((body.GlobalBasis * Vector3.Back).Normalized()) < .001,
                "Body-local outlet direction rotates with the locomotive into world space");
        }
        finally { stage.Free(); }
    }
}
