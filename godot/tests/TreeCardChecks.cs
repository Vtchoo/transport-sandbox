using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.Tasks;
using Environment = Godot.Environment;

namespace TransportSandbox.Tests;

public static class TreeCardChecks
{
    // Test-only reconstruction of the former production geometry from its parity fixture.
    private static ArrayMesh LegacyMesh(JsonElement data, bool trunk = false)
    {
        var vertices = Enumerable.Range(0, data.GetArrayLength() / 3)
            .Select(i => new Vector3(data[i * 3].GetSingle(), data[i * 3 + 1].GetSingle(), data[i * 3 + 2].GetSingle())).ToArray();
        var normals = new Vector3[vertices.Length]; var indices = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; i += 3)
        {
            var normal = (vertices[i + 1] - vertices[i]).Cross(vertices[i + 2] - vertices[i]).Normalized();
            for (int j = 0; j < 3; j++)
            {
                var v = vertices[i + j];
                normals[i + j] = trunk && i < 30 ? new Vector3(new Vector2(v.X, v.Z).Normalized().X, .012f,
                    new Vector2(v.X, v.Z).Normalized().Y).Normalized() : normal;
            }
            indices[i] = i; indices[i + 1] = i + 2; indices[i + 2] = i + 1;
        }
        using var arrays = new Godot.Collections.Array(); arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices; arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { AlbedoColor = trunk ? new Color("655343") : Colors.White,
            Roughness = 1, VertexColorUseAsAlbedo = !trunk, VertexColorIsSrgb = false });
        return mesh;
    }
    public static async Task Compare(Node parent, Node game, Func<Task> frame, string output, bool volumeComparison = false)
    {
        IEnumerable<TreeChunk> Chunks(Node node)
        {
            if (node is TreeChunk chunk) yield return chunk;
            foreach (var child in node.GetChildren()) foreach (var tree in Chunks(child)) yield return tree;
        }
        var saved = Chunks(game).SelectMany(c => c.Batches).Where(b => volumeComparison || b.Species < 2).Select(b => (Batch: b, Crown: b.Crown.Multimesh.Mesh,
            Trunk: b.Trunk.Multimesh.Mesh, Far: b.Crown.Multimesh.Mesh == TreeScenery.Crown(b.Species, true),
            Lod: b.Crown.Multimesh.Mesh == TreeScenery.Crown(b.Species, true) ? 2 : b.Crown.Multimesh.Mesh == TreeScenery.Crown(b.Species, 1) ? 1 : 0)).ToArray();
        var geometry = JsonData.Read("res://tests/tree-fixtures.json").GetProperty("geometry");
        var legacy = volumeComparison ? Array.Empty<ArrayMesh>() : new[] { LegacyMesh(geometry.GetProperty("crowns")[0]), LegacyMesh(geometry.GetProperty("crowns")[1]),
            LegacyMesh(geometry.GetProperty("distant")[0]), LegacyMesh(geometry.GetProperty("distant")[1]), LegacyMesh(geometry.GetProperty("trunk"), true) };
        var controls = new List<ArrayMesh>();
        if (volumeComparison)
            for (int species = 0; species < TreeScenery.SpeciesCount; species++) for (int lod = 0; lod < 3; lod++)
            {
                var mesh = TreeGeometry.Crown(species, lod, false);
                var material = (ShaderMaterial)TreeScenery.Crown(species, lod).SurfaceGetMaterial(0).Duplicate();
                material.SetShaderParameter("normal_strength", 0f); mesh.SurfaceSetMaterial(0, material); controls.Add(mesh);
            }
        int previousMaxFps = Engine.MaxFps; var previousVsync = DisplayServer.WindowGetVsyncMode();
        Engine.MaxFps = 0; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        var mode = game.ProcessMode; game.ProcessMode = Node.ProcessModeEnum.Disabled;
        var rid = parent.GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(rid, true);
        var results = new List<object>();
        try
        {
            // ABBA order reduces time/thermal drift. Camera, simulation, weather and streaming stay frozen.
            foreach (bool cards in new[] { false, true, true, false })
            {
                foreach (var s in saved)
                {
                    s.Batch.Crown.Multimesh.Mesh = cards ? s.Crown : volumeComparison ? controls[s.Batch.Species * 3 + s.Lod] : legacy[s.Batch.Species + (s.Far ? 2 : 0)];
                    s.Batch.Trunk.Multimesh.Mesh = cards || volumeComparison ? s.Trunk : legacy[4];
                }
                for (int i = 0; i < 60; i++) await frame();
                var gpu = new List<double>(); var cpu = new List<double>(); var elapsed = new List<double>();
                var primitives = new List<double>(); var draws = new List<double>();
                long previous = Stopwatch.GetTimestamp();
                for (int i = 0; i < 240; i++)
                {
                    await frame(); await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    long now = Stopwatch.GetTimestamp(); elapsed.Add((now - previous) * 1000.0 / Stopwatch.Frequency); previous = now;
                    gpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid)); cpu.Add(RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid));
                    primitives.Add(RenderingServer.ViewportGetRenderInfo(rid, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.PrimitivesInFrame));
                    draws.Add(RenderingServer.ViewportGetRenderInfo(rid, RenderingServer.ViewportRenderInfoType.Visible, RenderingServer.ViewportRenderInfo.DrawCallsInFrame));
                }
                object Summary(List<double> values) { var a = values.Order().ToArray(); return new { mean = a.Average(), p95 = a[(int)(a.Length * .95)], max = a[^1] }; }
                results.Add(new { cards, frameMs = Summary(elapsed), gpuMs = Summary(gpu), cpuMs = Summary(cpu), primitives = primitives.Average(), draws = draws.Average() });
                using var image = parent.GetViewport().GetTexture().GetImage(); image.SavePng(output + (cards ? "-cards.png" : "-solid.png"));
                GD.Print($"Tree render ABBA: cards={cards}, GPU={gpu.Average():F2}ms, frame={elapsed.Average():F2}ms");
            }
            File.WriteAllText(output + ".json", JsonSerializer.Serialize(new { comparison = volumeComparison ? "curved-near-cards-and-normal-maps" : "legacy-solid-vs-cards", viewport = new[] { parent.GetViewport().GetVisibleRect().Size.X, parent.GetViewport().GetVisibleRect().Size.Y }, framesPerCase = 240, warmupFrames = 60, batches = saved.Length, nearBatches = saved.Count(s => s.Lod == 0), results }, new JsonSerializerOptions { WriteIndented = true }));
        }
        finally
        {
            foreach (var s in saved) { s.Batch.Crown.Multimesh.Mesh = s.Crown; s.Batch.Trunk.Multimesh.Mesh = s.Trunk; }
            game.ProcessMode = mode; Engine.MaxFps = previousMaxFps; DisplayServer.WindowSetVsyncMode(previousVsync);
            foreach (var mesh in legacy.Concat(controls)) { mesh.SurfaceGetMaterial(0).Dispose(); mesh.Dispose(); }
        }
    }
    public static async Task Capture(Node parent, Func<Task> frame, Action<bool, string> check, bool benchmarkVolume = false)
    {
        var viewport = new SubViewport { Size = new(1280, 800), OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        parent.AddChild(viewport);
        try
        {
            var stage = new Node3D(); viewport.AddChild(stage);
            stage.AddChild(new WorldEnvironment { Environment = new Environment {
                BackgroundMode = Environment.BGMode.Color, BackgroundColor = new(.55f, .7f, .84f),
                AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = Colors.White,
                AmbientLightEnergy = .55f, TonemapMode = Environment.ToneMapper.Filmic } });
            stage.AddChild(new DirectionalLight3D { RotationDegrees = new(-55, -30, 0), LightEnergy = 1,
                ShadowEnabled = true, DirectionalShadowMaxDistance = 160 });
            stage.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new(220, 220) },
                Position = new(0, -.9f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new(.3f, .4f, .2f) } });
            var data = new TreeData[30];
            for (int i = 0; i < data.Length; i++) data[i] = new((i % 6 - 2.5f) * 11, 0, (i / 6 - 2) * 14,
                16 + i % 4, i % 3 == 2 ? 1.3f : 4 + i % 3 * .4f, i * .71f, i % 3);
            var trees = TreeScenery.Create(data); stage.AddChild(trees);
            var camera = new Camera3D { Current = true, Far = 300 }; stage.AddChild(camera);
            string output = ProjectSettings.GlobalizePath("res://.godot/tree-cards-profile"); Directory.CreateDirectory(output);
            foreach (var (name, eye, distance) in new[] {
                ("oblique", new Vector3(50, 36, 75), 100), ("low", new Vector3(35, 9, 65), 100),
                ("above", new Vector3(1, 95, 1), 100), ("middle-lod", new Vector3(50, 36, 75), 500), ("far-lod", new Vector3(50, 36, 75), 900) })
            {
                trees.UpdateLod(distance);
                camera.Position = eye; camera.LookAt(new(0, 7, 0));
                for (int i = 0; i < 12; i++) await frame();
                await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                using var image = viewport.GetTexture().GetImage();
                check(!image.IsEmpty(), "Foliage renders to a native GPU viewport");
                image.SavePng(output + "/trees-" + name + ".png");
            }
            if (benchmarkVolume)
            {
                trees.UpdateLod(100); camera.Position = new(35, 12, 65); camera.LookAt(new(0, 7, 0));
                await Compare(stage, stage, frame, output + "/close-forest-volume", true);
            }
            GD.Print("Tree foliage previews: " + output);
        }
        finally { viewport.Free(); }
    }
}
