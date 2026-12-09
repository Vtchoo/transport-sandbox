using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class TreeShadowChecks
{
    public static async Task Run(Node parent, Func<Task> frame, Action<bool, string> check)
    {
        var stage = new Node3D(); parent.AddChild(stage); WorldLighting.AddTo(stage);
        var sun = stage.GetChildren().OfType<DirectionalLight3D>().Single();
        sun.RotationDegrees = new(-48, -28, 0); sun.DirectionalShadowMaxDistance = 100;
        var camera = new Camera3D { Current = true, Projection = Camera3D.ProjectionType.Orthogonal, Size = 32,
            Position = new(16, 22, 22), Far = 100 }; stage.AddChild(camera); camera.LookAt(new(0, 0, 0));
        stage.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(100, 100) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new(.65f, .65f, .65f), Roughness = 1 } });
        var trees = TreeScenery.Create(new[] { new TreeData(0, 0, 0, 10, 3, .7f, 0) }); stage.AddChild(trees);
        async Task<Image> Picture(double distance)
        {
            trees.UpdateLod(distance);
            foreach (var batch in trees.Batches) { batch.Crown.Hide(); batch.Trunk.Hide(); }
            for (int i = 0; i < 8; i++) await frame();
            await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            return parent.GetViewport().GetTexture().GetImage();
        }
        using var full = await Picture(600);
        using var half = await Picture(900);
        stage.Position -= new Vector3(4096, 0, -4096);
        using var rebased = await Picture(900);
        using var none = await Picture(1100);
        double Difference(Image a, Image b)
        {
            double total = 0;
            for (int y = 0; y < a.GetHeight(); y += 2) for (int x = 0; x < a.GetWidth(); x += 2)
            { var d = a.GetPixel(x, y) - b.GetPixel(x, y); total += Math.Abs(d.R) + Math.Abs(d.G) + Math.Abs(d.B); }
            return total;
        }
        double dark = Difference(full, none), faded = Difference(half, none);
        Vector2 Centre(Image image)
        {
            double total = 0, sx = 0, sy = 0;
            for (int y = 0; y < image.GetHeight(); y += 2) for (int x = 0; x < image.GetWidth(); x += 2)
            {
                var d = image.GetPixel(x, y) - none.GetPixel(x, y);
                double weight = Math.Abs(d.R) + Math.Abs(d.G) + Math.Abs(d.B);
                total += weight; sx += weight * x; sy += weight * y;
            }
            return new((float)(sx / Math.Max(total, 1e-9)), (float)(sy / Math.Max(total, 1e-9)));
        }
        float drift = Centre(half).DistanceTo(Centre(rebased));
        double rebasedCoverage = Difference(rebased, none);
        check(dark > 10, $"Coarse shadow-only crowns cast an actual GPU shadow ({dark:F1})");
        check(faded > dark * .03 && faded < dark * .95, $"GPU shadow fade reduces coverage smoothly ({dark:F1} -> {faded:F1})");
        // Shadow-map texels are resampled after translation; compare footprint and opacity, not individual dither pixels.
        check(drift < 4 && Math.Abs(rebasedCoverage - faded) < faded * .25,
            $"Shadow fade preserves its footprint and opacity across origin shifts (drift {drift:F2}px, {faded:F1}/{rebasedCoverage:F1})");
        full.SavePng("res://.godot/tree-shadows-full.png"); half.SavePng("res://.godot/tree-shadows-faded.png");
        GD.Print($"Tree shadow GPU: full={dark:F2}, faded={faded:F2}, rebased={rebasedCoverage:F2}, drift={drift:F2}px");
        stage.Free();
    }
}
