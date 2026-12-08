using Godot;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class TownLightingChecks
{
    public static void Run(Action<bool, string> check, Node parent)
    {
        var town = new IndustryState { Id = "night-town", Type = "town", Population = 700, Position = new(0, 10, 0) };
        TownGrowth.Ensure(town, town.Population);
        var copy = JsonSerializer.Deserialize<IndustryState>(JsonSerializer.Serialize(town))!;
        var windows = town.Town!.Buildings.SelectMany(b => Enumerable.Range(0, b.Floors).SelectMany(f => Enumerable.Range(0, 4)
            .Select(p => TownIllumination.WindowColor(town.Id, b.Position, f, p)))).ToArray();
        var copied = copy.Town!.Buildings.SelectMany(b => Enumerable.Range(0, b.Floors).SelectMany(f => Enumerable.Range(0, 4)
            .Select(p => TownIllumination.WindowColor(copy.Id, b.Position, f, p)))).ToArray();
        check(windows.SequenceEqual(copied) && windows.Any(w => w == null) && windows.Count(w => w != null) > windows.Length / 4
            && windows.Count(w => w != null) < windows.Length * .6,
            "A seeded subset of town windows is lit and survives rebuilding and saving without flicker");
        var root = TownGeometry.Create(town); parent.AddChild(root);
        var lamps = root.GetChildren().OfType<TownStreetLamps>().Single(); root.Position = town.Position.Float();
        check(lamps.Lamps.Count == town.Town.Roads.Count * 2 && lamps.GetChildren().Count == 4
            && lamps.FindChildren("*", "Light3D", true, false).Count == 0,
            "Street lamps use four instanced geometry batches, without a light node per lamp");
        check(root.GetChildren().OfType<MultiMeshInstance3D>().Count(n => n.Name.ToString().StartsWith("lit_windows_")) <= 3,
            "Lit windows share at most three emissive material batches");
        check(TownLighting.DistanceFade(60) == 1 && TownLighting.DistanceFade(220) == 0
            && Math.Abs(TownLighting.DistanceFade(140) - .5f) < .001f
            && TownLighting.Darkness(1) == 0 && TownLighting.Darkness(0) == 1,
            "Street illumination fades smoothly with distance and daylight");
        var camera = new Camera3D { Position = lamps.Lamps[0].World.Float() + new Vector3(0, 15, 0) }; parent.AddChild(camera);
        var space = new WorldSpace(); float night = 1;
        var lighting = new TownLighting { Space = space, Sources = () => new[] { lamps }, Cameras = () => new[] { camera }, Night = () => night };
        parent.AddChild(lighting); lighting.SetProcess(false);
        for (int i = 0; i < 25; i++) lighting._Process(.1);
        var active = lighting.ActiveLights.ToArray();
        check(active.Length > 0 && active.Length <= TownLighting.MaximumLights && active.All(l => !l.ShadowEnabled && l.LightEnergy > 0),
            "Nearby lamps share a bounded pool of eight shadowless real lights");
        var original = active.Select(l => l.GlobalPosition).ToArray();
        space.Rebase(new(512, 0, -512));
        check(active.Select((l, i) => (l.GlobalPosition + space.Origin.Float()).DistanceTo(original[i]) < .001).All(v => v),
            "Street illumination stays at the same absolute position on the rebase tick");
        space.Rebase(new(0, 0, 0));
        float energy = active[0].LightEnergy; camera.Position += new Vector3(1000, 0, 0); lighting._Process(.2);
        check(active[0].LightEnergy > 0 && active[0].LightEnergy < energy,
            "Leaving the light radius fades existing lights instead of snapping them off");
        for (int i = 0; i < 25; i++) lighting._Process(.1);
        check(!lighting.ActiveLights.Any(), "Distant lamps keep only emissive geometry and cost no real lights");
        camera.Position -= new Vector3(1000, 0, 0);
        for (int i = 0; i < 25; i++) lighting._Process(.1);
        night = 0;
        for (int i = 0; i < 25; i++) lighting._Process(.1);
        check(!lighting.ActiveLights.Any(), "Daylight releases all pooled street lights");
        lighting.Free(); camera.Free(); root.Free();
    }
    public static async Task Capture(Action<bool, string> check, Node parent, Func<Task> frame)
    {
        var root = new Node3D(); parent.AddChild(root); WorldLighting.AddTo(root);
        var sun = root.GetChildren().OfType<DirectionalLight3D>().Single(); sun.LightEnergy = .07f; sun.ShadowEnabled = false;
        var environment = root.GetChildren().OfType<WorldEnvironment>().Single().Environment;
        environment.BackgroundColor = new("101a2c"); environment.AmbientLightEnergy = .1f;
        RenderingServer.GlobalShaderParameterSet("winter_daylight", 0f);
        var town = new IndustryState { Id = "night-town", Type = "town", Population = 700, Position = new(0, 10, 0) };
        TownGrowth.Ensure(town, town.Population);
        var visual = TownGeometry.Create(town); root.AddChild(visual); visual.Position = town.Position.Float();
        root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(500, 1, 500) }, Position = new(0, 9.4f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new("4d6047") } });
        var camera = new Camera3D { Current = true, Fov = 48, Position = new(72, 58, 85) }; root.AddChild(camera); camera.LookAt(new(0, 18, 0));
        var lighting = new TownLighting { Space = new(), Sources = () => visual.GetChildren().OfType<TownStreetLamps>(), Cameras = () => new[] { camera }, Night = () => 1 };
        root.AddChild(lighting);
        for (int i = 0; i < 30; i++) await frame();
        await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var lit = parent.GetViewport().GetTexture().GetImage(); lit.SavePng("res://.godot/town-lights-night.png");
        var lights = lighting.ActiveLights.ToArray(); foreach (var light in lights) light.Visible = false; lighting.SetProcess(false);
        for (int i = 0; i < 4; i++) await frame();
        await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var unlit = parent.GetViewport().GetTexture().GetImage(); double difference = 0;
        for (int y = 0; y < lit.GetHeight(); y += 2) for (int x = 0; x < lit.GetWidth(); x += 2)
        { var a = lit.GetPixel(x, y); var b = unlit.GetPixel(x, y); difference += Math.Max(0, a.R-b.R) + Math.Max(0, a.G-b.G) + Math.Max(0, a.B-b.B); }
        check(lights.Length > 0 && difference > 5, $"Native street lights visibly illuminate the town surfaces ({difference:F1} accumulated brightness)");
        RenderingServer.GlobalShaderParameterSet("winter_daylight", 1f);
        for (int i = 0; i < 4; i++) await frame();
        await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        using var day = parent.GetViewport().GetTexture().GetImage(); int nightWindows = 0, dayWindows = 0;
        for (int y = 0; y < day.GetHeight(); y += 2) for (int x = 0; x < day.GetWidth(); x += 2)
        {
            var a = unlit.GetPixel(x, y); var b = day.GetPixel(x, y);
            if (a.R + a.G + a.B > 1.8f) nightWindows++;
            if (b.R + b.G + b.B > 1.8f) dayWindows++;
        }
        check(nightWindows > dayWindows + 30, "Daylight smoothly suppresses window and lamp emission through the shared shader");
        root.QueueFree(); await frame();
    }
}
