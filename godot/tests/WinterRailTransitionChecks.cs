using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Environment = Godot.Environment;

namespace TransportSandbox.Tests;

internal static class WinterRailTransitionChecks
{
    public static async Task Capture(Node parent, Func<Task> frame)
    {
        var viewport = new SubViewport { Size = new(1000, 720), OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        parent.AddChild(viewport);
        var scene = new Node3D(); viewport.AddChild(scene);
        try
        {
            RenderingServer.GlobalShaderParameterSet("winter_enabled", 1f);
            RenderingServer.GlobalShaderParameterSet("winter_snow", 1f);
            scene.AddChild(new WorldEnvironment { Environment = new Environment {
                BackgroundMode = Environment.BGMode.Color, BackgroundColor = new(.72f, .78f, .85f),
                AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = .65f } });
            scene.AddChild(new DirectionalLight3D { RotationDegrees = new(-60, -30, 0), LightEnergy = 1.2f });
            scene.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(180, 180) },
                Position = new(0, -.2f, 40), MaterialOverride = new StandardMaterial3D { AlbedoColor = new(.78f, .83f, .87f) } });
            var camera = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = 70, Position = new(45, 65, 95) };
            scene.AddChild(camera); camera.LookAt(new(5, 0, 40)); camera.MakeCurrent();
            var network = new TrackNetwork();
            var a = network.AddNode(new(0, 0, 0)); var n = network.AddNode(new(0, 0, 40));
            var b = network.AddNode(new(0, 0, 80)); var c = network.AddNode(new(25, 0, 80));
            var stem = network.ConnectNodes(a, n)!; network.ConnectNodes(b, n); network.ConnectNodes(n, c);
            var renderer = new TrackRenderer { Network = network, Camera = camera }; scene.AddChild(renderer);
            renderer.SetProcess(false); renderer._Process(0); renderer.Markers.Hide();
            var rails = new Dictionary<int, WinterRail>();
            foreach (var edge in network.Edges.Values)
            {
                var rail = new WinterRail(new TrackCurve(network.Controls(edge)), edge.Gauge / 1000f);
                renderer.Holders[edge.Id].AddChild(rail); rails[edge.Id] = rail;
                rail.Restore(Enumerable.Repeat(edge.Id == stem.Id ? 0f : 1f, rail.Capture().Length).ToArray());
            }
            new WinterRailTransitions().Update(network, rails, new Dictionary<int, float[]>());
            foreach (var rail in rails.Values) rail.Upload();
            for (int i = 0; i < 5; i++) await frame();
            string output = ProjectSettings.GlobalizePath("res://.godot/rail-snow-transitions");
            System.IO.Directory.CreateDirectory(output);
            using var image = viewport.GetTexture().GetImage(); image.SavePng(output + "/junction.png");
            GD.Print("Snow gradient preview: ", output + "/junction.png");
        }
        finally
        {
            viewport.Free();
            RenderingServer.GlobalShaderParameterSet("winter_enabled", 0f);
            RenderingServer.GlobalShaderParameterSet("winter_snow", 0f);
        }
    }
    public static void Run(Action<bool, string> check, Node parent)
    {
        var network = new TrackNetwork();
        var a = network.AddNode(new(0, 0, 0));
        var junction = network.AddNode(new(0, 0, 40));
        var b = network.AddNode(new(0, 0, 80));
        var c = network.AddNode(new(25, 0, 80));
        var incoming = network.ConnectNodes(a, junction)!;
        var through = network.ConnectNodes(b, junction)!; // Reversed edge: junction is B.
        var branch = network.ConnectNodes(junction, c)!;
        var rails = new Dictionary<int, WinterRail>();
        var transitions = new WinterRailTransitions();
        var saved = new Dictionary<int, float[]>();
        network.Changed += transitions.Invalidate;
        WinterRail Add(TrackEdge edge, float cover)
        {
            var rail = new WinterRail(new TrackCurve(network.Controls(edge)), edge.Gauge / 1000f);
            parent.AddChild(rail); rails[edge.Id] = rail;
            rail.Restore(Enumerable.Repeat(cover, rail.Capture().Length).ToArray());
            return rail;
        }
        try
        {
            var stem = Add(incoming, 0);
            var straight = Add(through, 1);
            var fork = Add(branch, 1);
            var parallelStart = network.AddNode(new(5, 0, 40));
            var parallelEnd = network.AddNode(new(5, 0, 80));
            var parallel = Add(network.ConnectNodes(parallelStart, parallelEnd)!, 1);
            transitions.Update(network, rails, saved);
            check(stem.VisualCoverage(stem.Capture().Length - 1) == 0
                && straight.VisualCoverage(straight.Capture().Length - 1) == 0 && fork.VisualCoverage(0) == 0,
                "All fork endpoints agree, including a segment stored in the opposite direction");
            check(parallel.VisualCoverage(0) == 1, "Nearby parallel tracks do not inherit an unrelated junction's clearing");
            check(fork.VisualCoverage(1) > 0 && fork.VisualCoverage(1) < 1 && fork.VisualCoverage(3) == 1,
                "Snow returns gradually over a short ramp instead of a hard segment boundary");
            check(fork.Capture().All(v => v == 1) && stem.Capture().All(v => v == 0),
                "Visual blending preserves raw coverage for saves, accumulation and plowing");
            foreach (var rail in rails.Values) rail.Upload();
            int uploads = rails.Values.Sum(r => r.UploadCount);
            network.NotifyChanged();
            transitions.Update(network, rails, saved);
            foreach (var rail in rails.Values) rail.Upload();
            check(uploads == rails.Values.Sum(r => r.UploadCount),
                "Unchanged junctions do not trigger extra mask uploads");
            branch.Gauge = 1000; network.NotifyChanged(); transitions.Update(network, rails, saved);
            check(fork.VisualCoverage(0) == 1, "Junction blending excludes incompatible track gauges");
            branch.Gauge = 1435; network.NotifyChanged(); transitions.Update(network, rails, saved);
            stem.Restore(Enumerable.Repeat(.4f, stem.Capture().Length).ToArray());
            transitions.Update(network, rails, saved);
            check(Math.Abs(fork.VisualCoverage(0) - .4f) < .0001f
                && Math.Abs(straight.VisualCoverage(straight.Capture().Length - 1) - .4f) < .0001f,
                "Partial snowfall produces the same fractional junction coverage on every connected leg");
            stem.Restore(new float[stem.Capture().Length]); transitions.Update(network, rails, saved);

            // Even a fully snowy connected leg must stay visually clear at a plowed junction.
            straight.Accumulate(1); transitions.Update(network, rails, saved);
            check(straight.VisualCoverage(straight.Capture().Length - 1) == 0,
                "A snowy unused leg cannot put snow back on the cleared shared junction");
            stem.Accumulate(1); transitions.Update(network, rails, saved);
            check(fork.VisualCoverage(0) == 1, "Natural accumulation removes the junction gradient when all legs fill");
            stem.Clear(1); transitions.Update(network, rails, saved);
            check(fork.VisualCoverage(0) == 0, "Clearing an endpoint invalidates neighbouring visual coverage");

            saved[incoming.Id] = stem.Capture(); rails.Remove(incoming.Id);
            transitions.Update(network, rails, saved);
            check(fork.VisualCoverage(0) == 0, "Unloaded neighbours contribute their saved endpoint coverage");
            rails[incoming.Id] = stem;

            network.DeleteNode(a.Id);
            rails.Remove(incoming.Id); transitions.Update(network, rails, saved);
            check(fork.VisualCoverage(0) == 1 && straight.VisualCoverage(straight.Capture().Length - 1) == 1,
                "Disconnecting the incoming leg removes obsolete gradients on same-side dead ends");
            stem.Free();

            // Short spans must satisfy both endpoint values without overlapping ramps.
            var shortCurve = new TrackCurve(new[] { new Vector3(0, 0, 0), new(0, 0, 1), new(0, 0, 2), new(0, 0, 3) });
            var shortRail = new WinterRail(shortCurve, 1.435f); parent.AddChild(shortRail);
            try
            {
                shortRail.SetJunctionCoverage(0, .6f);
                check(shortRail.VisualCoverage(0) == 0 && Math.Abs(shortRail.VisualCoverage(1) - .6f) < .0001f,
                    "Short segments preserve both junction endpoints when the desired ramps would overlap");
            }
            finally { shortRail.Free(); }
        }
        finally
        {
            network.Changed -= transitions.Invalidate;
            foreach (var rail in rails.Values) rail.Free();
        }
    }
}
