using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class ParticleOriginChecks
{
    public static async Task Run(Action<bool, string> check, Node parent, Func<Task> frame)
    {
        var root = new Node3D(); parent.AddChild(root);
        var camera = new Camera3D { Current = true, Position = new(18, 12, 22), Fov = 50 };
        root.AddChild(camera); camera.LookAt(new(0, 3, 0));
        var smoke = new MenuSmoke { Camera = camera }; root.AddChild(smoke); smoke.SetProcess(false);
        smoke.Particles.Add(new() { Position = new(0, 4, 0), Age = .5, Life = 6, Radius = 2, Growth = .3, Density = .9, Shade = .2, Steam = true });
        smoke._Process(0);
        var visual = smoke.GetChildren().OfType<MeshInstance3D>().Single(); var mesh = visual.Mesh;
        using var meshData = mesh.SurfaceGetArrays(0);
        var vertices = meshData[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var worldVertex = visual.GlobalTransform * vertices[0];
        var plow = new SnowPlowParticles { SourcePosition = new(2, 2, 0), Forward = Vector3.Back, TrainSpeed = 20, Emitting = true };
        root.AddChild(plow); plow.SetProcess(false); plow._Process(.1); plow.Emitting = false; plow._Process(.05);
        var sprayPosition = plow.ParticlePosition(0); float sprayAge = plow.ParticleAge(0);
        var snow = new WorldSnowfall { SourcePosition = camera.Position + Vector3.Up * 15, Emitting = true };
        root.AddChild(snow); snow.SetProcess(false);
        for (int i = 0; i < 6; i++) await frame();
        snow.Current.SpeedScale = 0;
        var emitter = snow.Current;
        var anchor = emitter.GlobalPosition;
        var emissionPoint = emitter.EmissionPoints[0];
        snow.SourcePosition += new Vector3(20, 0, 0); snow._Process(0);
        check(emitter.GlobalPosition == anchor && emitter.EmissionPoints[0].IsEqualApprox(emissionPoint + new Vector3(20, 0, 0))
            && emitter.LocalCoords, "Moving the snowfall source changes future spawn positions without dragging existing flakes");
        var space = new WorldSpace();
        space.Rebased += shift =>
        {
            var delta = shift.Float(); camera.Position -= delta;
            smoke.Rebase(delta); plow.Rebase(delta); snow.Rebase(delta);
        };
        async Task Draw()
        {
            await frame();
            if (DisplayServer.GetName() != "headless") await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        for (int i = 0; i < 4; i++) await Draw();
        Image? previous = DisplayServer.GetName() == "headless" ? null : parent.GetViewport().GetTexture().GetImage();
        try
        {
            foreach (var target in new[] { new TrackVector(512, 0, 512), new(0, 0, 0), new(1024, 0, -1024), new(0, 0, 0) })
            {
                space.Rebase(target);
                check(ReferenceEquals(mesh, visual.Mesh) && (space.Origin.Float() + visual.GlobalTransform * vertices[0]).DistanceTo(worldVertex) < .001f
                    && smoke.Particles.Count == 1 && smoke.Particles[0].Age == .5,
                    "Smoke's already-uploaded mesh remains at the same absolute position on the rebase tick");
                check(plow.ActiveCount == 90 && plow.ParticleAge(0) == sprayAge
                    && (space.Origin.Float() + plow.ParticlePosition(0)).DistanceTo(sprayPosition) < .001f,
                    "Plow spray keeps its world position, count and lifetime across positive and negative rebases");
                check(ReferenceEquals(emitter, snow.Current) && (space.Origin.Float() + emitter.GlobalPosition).IsEqualApprox(anchor)
                    && emitter.EmissionPoints[0].IsEqualApprox(emissionPoint + new Vector3(20, 0, 0)),
                    "Snowfall retains the live emitter and local particle coordinates across origin shifts");
                await Draw();
                if (previous != null)
                {
                    using var first = parent.GetViewport().GetTexture().GetImage();
                    var background = previous.GetPixel(0, 0); int foreground = 0, changed = 0;
                    float Difference(Color a, Color b) => Math.Abs(a.R-b.R) + Math.Abs(a.G-b.G) + Math.Abs(a.B-b.B);
                    for (int y = 0; y < first.GetHeight(); y += 2) for (int x = 0; x < first.GetWidth(); x += 2)
                    {
                        var before = previous.GetPixel(x, y); var after = first.GetPixel(x, y);
                        if (Difference(before, background) > .08f) foreground++;
                        if (Difference(before, after) > .08f) changed++;
                    }
                    check(foreground > 30 && changed < Math.Max(3, foreground * .05),
                        $"First rendered particle frame remains stable after rebasing ({changed}/{foreground} particle pixels changed)");
                }
            }
            smoke._Process(0); plow._Process(0);
            check((space.Origin.Float() + plow.ParticlePosition(0)).DistanceTo(sprayPosition) < .001f,
                "The next particle upload preserves the plume after its anchor moves");
            snow.SourcePosition += new Vector3(1500, 0, 0); snow._Process(0);
            check(!ReferenceEquals(emitter, snow.Current) && !emitter.Emitting && snow.EmitterCount == 2
                && snow.Current.GlobalPosition.DistanceTo(snow.SourcePosition) < 768,
                "Long travel starts a nearby snow anchor while the previous cloud finishes its existing flakes");
        }
        finally { previous?.Dispose(); root.QueueFree(); await frame(); }
    }
}
