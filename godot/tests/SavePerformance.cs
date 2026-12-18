using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class SavePerformance
{
    public static async Task Run(Func<Task> frame, Node parent, string phase, string directory)
    {
        directory = ProjectSettings.GlobalizePath(directory);
        string Option(string name, string fallback) => OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--" + name + "="))?.Split('=', 2)[1] ?? fallback;
        int count = int.Parse(Option("frames", "600"));
        string outputDirectory = ProjectSettings.GlobalizePath(Option("output", "res://.godot/stutter-profile"));
        System.IO.Directory.CreateDirectory(outputDirectory);
        var save = WorldSaveStore.Read(directory);
        int oldMaxFps = Engine.MaxFps;
        var oldVsync = DisplayServer.WindowGetVsyncMode();
        void ApplyBenchmarkTiming()
        {
            Engine.MaxFps = 0;
            if (DisplayServer.GetName() != "headless") DisplayServer.WindowSetVsyncMode(Option("vsync", "false") == "true" ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
        }
        ApplyBenchmarkTiming();
        GD.Print($"Profiling save {save.SavedUtc:O}, {save.Trains.Length} trains, {save.Trains.Sum(t => t.Items.Length)} vehicles, {save.Edges.Length} edges, {save.Signals.Length} signals");
        var samples = new List<Dictionary<string, double>>();
        var originalTreeDepthMeshes = new List<(ArrayMesh Mesh, ArrayMesh? Shadow)>();
        Main? game = null; TrainEditor editor; CanvasLayer? layer = null; WorldCamera? camera = null;
        if (phase.StartsWith("world"))
        {
            game = new Main { MenuPresetOverride = 0, MenuSettingsFile = "res://.godot/stutter-profile/menu.cfg", HudSettingsFile = "res://.godot/stutter-profile/hud.cfg" };
            parent.AddChild(game); game.LoadGame(directory); editor = game.Trains;
            ApplyBenchmarkTiming(); // Application preferences must not cap profiling runs.
            game.TrackRenderer.OptimizeVisibility = Option("track-visibility-cache", "true") != "false";
            game.TrackRenderer.BatchSurfaces = Option("track-batching", "true") != "false";
            game.World.OptimizeTreeLod = Option("tree-chunk-lod", "true") != "false";
            game.World.Trees.ShadowLodEnabled = Option("tree-shadow-lod", "true") != "false";
            if (!game.World.Trees.ShadowLodEnabled)
            {
                foreach (var mesh in new[] { TreeScenery.Trunk, TreeScenery.Crown(0, false), TreeScenery.Crown(0, true), TreeScenery.Crown(1, false), TreeScenery.Crown(1, true) })
                { originalTreeDepthMeshes.Add((mesh, mesh.ShadowMesh)); mesh.ShadowMesh = null; }
            }
            // Long traces must not overwrite their input snapshot unless saving itself is under test.
            game.SetProcess(Option("autosave", "false") == "true");
            game.SoundSettings.Muted = true;
            if (Option("live-weather", "false") != "true")
            { game.Winter.State.DayNight = false; game.Winter.State.WeatherRemaining = 1e9; }
            if (phase.Contains("daytime")) game.Winter.State.Hour = 15;
            game.Camera.SetProcess(false); game.TrackEditor.SetProcess(false);
            editor.SetProcess(false);
            if (int.TryParse(Option("near-train", ""), out int trainId))
            {
                var parked = editor.Parked.First(p => p.Id == trainId);
                var target = game.Camera.Space.ToWorld(parked.Poses[parked.Poses.Length / 2].Center + Vector3.Up);
                double side = double.Parse(Option("near-side", "1"), System.Globalization.CultureInfo.InvariantCulture);
                var offset = new TrackVector(12 * side, 7, 16 * side);
                game.Camera.Restore(new SavedCamera { Position = target + offset, Target = target,
                    Distance = offset.Length, Yaw = Math.Atan2(offset.X, offset.Z), Pitch = -Math.Asin(offset.Y / offset.Length) });
            }
            var settle = Stopwatch.StartNew();
            while ((game.World.Wanted.Count == 0 || game.World.Chunks.Count < game.World.Wanted.Count || game.World.ActiveJobs > 0 || game.TreeClearance.IsPending) && settle.Elapsed.TotalSeconds < 60) await frame();
            GD.Print($"World warmup {settle.Elapsed.TotalMilliseconds:F1} ms, {game.World.Chunks.Count}/{game.World.Wanted.Count} chunks, {game.World.ActiveJobs} jobs");
        }
        else
        {
            var network = new TrackNetwork(); network.Restore(save);
            camera = new WorldCamera(); parent.AddChild(camera); camera.SetProcess(false);
            layer = new CanvasLayer(); parent.AddChild(layer); var windows = new WindowManager(); layer.AddChild(windows);
            editor = new TrainEditor { Network = network, Camera = camera, Catalog = VehicleCatalog.Load(), Windows = windows };
            parent.AddChild(editor); editor.SetProcess(false); editor.Restore(save);
        }
        try
        {
            if (game != null && phase.Contains("production-repro"))
            {
                game.Industries.SetProcess(false); game.World.SetProcess(false);
                var town = game.Industries.Simulation.Industries.Values.Where(i => i.Town != null).MaxBy(i => i.Population)!;
                int population = town.Population;
                town.Inputs[CargoTypes.ConstructionMaterialsId] = 1;
                FrameProbe.Enabled = true; FrameProbe.Milliseconds.Clear();
                long allocated = GC.GetAllocatedBytesForCurrentThread(); var timer = Stopwatch.StartNew();
                game.Industries.Simulation.Advance(.25);
                double elapsed = timer.Elapsed.TotalMilliseconds;
                long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
                FrameProbe.Enabled = false;
                foreach (var (key, value) in FrameProbe.Milliseconds) GD.Print($"{key}: {value:F3}");
                System.IO.File.WriteAllText(System.IO.Path.Combine(outputDirectory, phase + ".json"), JsonSerializer.Serialize(new
                { phase, elapsed, bytes, populationBefore = population, town.Population, probes = FrameProbe.Milliseconds, town }, new JsonSerializerOptions { WriteIndented = true }));
                GD.Print($"Production repro: {elapsed:F2}ms, {bytes} bytes; {town.Id}: {population} -> {town.Population}");
                return;
            }
            bool fixedWorld = game != null && phase.Contains("fixed");
            if (fixedWorld) editor.SetProcess(false);
            if (game != null)
            {
                if (phase.Contains("noscene")) game.Hide();
                if (phase.Contains("notracks")) game.TrackRenderer.Hide();
                if (phase.Contains("nosignals")) game.TrackRenderer.Signals.Hide();
                if (phase.Contains("nobridges")) game.TrackRenderer.Bridges.Hide();
                if (phase.Contains("nosleepers")) foreach (var mesh in game.TrackRenderer.FindChildren("Sleepers", "MultiMeshInstance3D", true, false).Cast<MultiMeshInstance3D>()) mesh.Layers = 0;
                if (phase.Contains("noterrainshadows")) foreach (var chunk in game.World.Chunks.Values) chunk.GetChild<MeshInstance3D>(0).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                if (phase.Contains("notrains")) { editor.Instances.Hide(); editor.Smoke.Hide(); }
                if (phase.Contains("noindustries")) game.Industries.Hide();
                if (phase.EndsWith("-notrees")) foreach (var chunk in game.World.Chunks.Values) chunk.GetNodeOrNull<Node3D>("Trees")?.Hide();
                if (phase.Contains("notreeshadows")) foreach (var chunk in game.World.Chunks.Values)
                    if (chunk.GetNodeOrNull<Node3D>("Trees") is { } trees)
                        foreach (var mesh in trees.GetChildren().OfType<GeometryInstance3D>()) mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                if (phase.Contains("noshadows")) foreach (var light in game.FindChildren("*", "DirectionalLight3D", true, false).Cast<DirectionalLight3D>()) light.ShadowEnabled = false;
            }
            var viewport = parent.GetViewport().GetViewportRid();
            RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
            editor.ParallelCalculations = !phase.Contains("serial");
            if (phase.EndsWith("stopped"))
                foreach (var t in editor.Builder.Trains) { t.Running = false; t.Speed = 0; }
            // Exclude JIT/template initialization and use the same deterministic simulation warmup in comparisons.
            for (int i = 0; i < 120; i++)
            {
                if (!phase.Contains("render-isolation")) editor._Process(1.0 / 60);
                if (game != null) await frame();
                else if (editor.RoutingPending) await Task.Delay(1);
            }
            if (game != null && phase.Contains("render-isolation"))
            {
                if (Option("screenshot", "false") == "true") parent.GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(outputDirectory, phase + ".png"));
                await RenderIsolation(frame, game, phase, count, outputDirectory);
                return;
            }
            if (game != null && !fixedWorld) editor.SetProcess(true);
            if (game != null && int.TryParse(Option("follow-train", ""), out int following))
            {
                game.Camera.Following = editor.Parked.First(p => p.Id == following).Visuals[0].Vehicle.Model.FindChild("body", true, false) as Node3D;
                game.Camera.SetProcess(true);
                if (Option("train-window", "false") == "true") game.TrainUI.OpenTrain(following, false);
            }
            // Apply isolation after warmup so streamed trees and seasonal rail overlays already exist.
            if (game != null)
            {
                if (phase.Contains("nochristmas")) game.Winter.SetEnabled(false);
                if (phase.Contains("nobulbs")) foreach (var node in game.GetTree().GetNodesInGroup("christmas_lights").OfType<VisualInstance3D>()) node.Layers = 0;
                if (phase.Contains("norailsnow")) foreach (var node in game.FindChildren("RailSnow", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) node.Layers = 0;
                if (phase.Contains("nosnowfall")) game.Winter.Snowfall.Current.Layers = 0;
                if (phase.Contains("noplows")) foreach (var node in game.FindChildren("*", "SnowPlowParticles", true, false).OfType<SnowPlowParticles>()) node.Hide();
                if (phase.Contains("nosmoke")) editor.Smoke.Hide();
                if (phase.Contains("nostreetlights")) foreach (var pool in game.Industries.GetChildren().OfType<TownLighting>())
                { pool.SetProcess(false); foreach (var light in pool.GetChildren().OfType<Light3D>()) light.Hide(); }
                for (int i = 0; i < 12; i++) await frame();
                if (Option("screenshot", "false") == "true") parent.GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(outputDirectory, phase + ".png"));
                GD.Print($"Profile viewport: {parent.GetViewport().GetVisibleRect().Size}; seasonal bulbs={game.GetTree().GetNodesInGroup("christmas_lights").Count}; rail overlays={game.FindChildren("RailSnow", "MeshInstance3D", true, false).Count}");
            }
            GD.Print($"Renderer: {DisplayServer.GetName()}, {RenderingServer.GetVideoAdapterName()}, phase={phase}, frames={count}");
            FrameProbe.Enabled = Option("probes", "true") != "false";
            var journeyTimer = Stopwatch.StartNew(); double nextProgress = 10;
            int destination = int.Parse(Option("until-station", "0"));
            int travelTrain = int.Parse(Option("follow-train", "0"));
            double journeyLimit = double.Parse(Option("journey-limit", "0"), System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < count; i++)
            {
                FrameProbe.Milliseconds.Clear();
                long allocated = GC.GetAllocatedBytesForCurrentThread(); int gc = GC.CollectionCount(0);
                var timer = Stopwatch.StartNew();
                if (game == null)
                {
                    editor._Process(phase.EndsWith("30") ? 1.0 / 30 : 1.0 / 60);
                    if (editor.RoutingPending) await Task.Delay(1);
                }
                else { if (fixedWorld) editor._Process(1.0 / 60); await frame(); }
                var sample = new Dictionary<string, double>(FrameProbe.Milliseconds)
                {
                    ["elapsed"] = timer.Elapsed.TotalMilliseconds,
                    ["allocated.bytes"] = GC.GetAllocatedBytesForCurrentThread() - allocated,
                    ["gc.gen0"] = GC.CollectionCount(0) - gc,
                    ["render.cpu"] = RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport),
                    ["render.gpu"] = RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport),
                    ["render.setup"] = RenderingServer.GetFrameSetupTimeCpu(),
                    ["process.ms"] = Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000,
                    ["physics.ms"] = Performance.GetMonitor(Performance.Monitor.TimePhysicsProcess) * 1000,
                    ["render.draw_calls"] = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame),
                    ["render.primitives"] = Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame),
                    ["scene.nodes"] = Performance.GetMonitor(Performance.Monitor.ObjectNodeCount)
                };
                if (game != null)
                {
                    sample["track.visibility.checks"] = game.TrackRenderer.VisibilityChecks;
                    sample["track.sleepers.checks"] = game.TrackRenderer.SleeperLodChecks;
                    sample["trees.lod.checks"] = game.World.TreeLodChecks;
                    sample["trees.lod.lookups"] = game.World.TreeLodLookups;
                }
                samples.Add(sample);
                if (destination != 0 && game != null)
                {
                    var train = editor.Builder.Get(travelTrain);
                    sample["journey.seconds"] = journeyTimer.Elapsed.TotalSeconds;
                    sample["camera.x"] = game.Camera.WorldPosition.X; sample["camera.z"] = game.Camera.WorldPosition.Z;
                    sample["hour"] = game.Winter.State.Hour;
                    sample["train.order"] = train.Orders.Index;
                    sample["terrain.jobs"] = game.World.ActiveJobs;
                    sample["terrain.chunks"] = game.World.Chunks.Count;
                    if (journeyTimer.Elapsed.TotalSeconds >= nextProgress)
                    {
                        var recent = samples.TakeLast(Math.Min(600, samples.Count)).ToArray();
                        GD.Print($"Journey {journeyTimer.Elapsed.TotalSeconds:F0}s: frame {recent.Average(s => s["elapsed"]):F2} ms, GPU {recent.Average(s => s["render.gpu"]):F2} ms; {train.Orders.Status}; camera {game.Camera.WorldPosition}");
                        nextProgress += 10;
                    }
                    if (train.Orders.ServiceStation == destination)
                    { GD.Print($"Journey arrived at Station {destination} in {journeyTimer.Elapsed.TotalSeconds:F1}s, {samples.Count} frames"); break; }
                    if (journeyLimit > 0 && journeyTimer.Elapsed.TotalSeconds >= journeyLimit) break;
                }
            }
            FrameProbe.Enabled = false;
            var summaries = samples.SelectMany(s => s.Keys).Distinct().ToDictionary(key => key, key =>
            {
                var values = samples.Select(s => s.GetValueOrDefault(key)).Order().ToArray();
                return new { mean = values.Average(), p95 = values[(int)(values.Length * .95)], p99 = values[(int)(values.Length * .99)], max = values[^1] };
            });
            foreach (var (name, summary) in summaries) GD.Print($"{name}: mean={summary.mean:F3} p95={summary.p95:F3} p99={summary.p99:F3} max={summary.max:F3}");
            string output = System.IO.Path.Combine(outputDirectory, phase + ".json");
            System.IO.File.WriteAllText(output, JsonSerializer.Serialize(new { phase, save.SavedUtc, processors = System.Environment.ProcessorCount, summaries, samples }, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print("Profile written: ", output);
            if (game != null && Option("arrival-isolation", "false") == "true")
            {
                parent.GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(outputDirectory, phase + "-arrival.png"));
                editor.SetProcess(false); game.Camera.SetProcess(false);
                await RenderIsolation(frame, game, phase + "-arrival", int.Parse(Option("isolation-frames", "240")), outputDirectory);
            }
        }
        finally
        {
            FrameProbe.Enabled = false;
            Engine.MaxFps = oldMaxFps;
            foreach (var (mesh, shadow) in originalTreeDepthMeshes) mesh.ShadowMesh = shadow;
            if (DisplayServer.GetName() != "headless") DisplayServer.WindowSetVsyncMode(oldVsync);
            if (game != null) game.Free();
            else { editor.Free(); layer!.Free(); camera!.Free(); }
        }
    }

    // Compare the very same loaded scene, without changing its camera, terrain or simulation.
    internal static async Task RenderIsolation(Func<Task> frame, Main game, string phase, int count, string directory)
    {
        game.World.SetProcess(false); game.Winter.SetProcess(false); game.Industries.SetProcess(false);
        foreach (var pool in game.Industries.GetChildren().OfType<TownLighting>()) pool.SetProcess(false);
        var nodes = game.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>().ToArray();
        var lights = game.FindChildren("*", "Light3D", true, false).OfType<Light3D>().ToArray();
        var layers = nodes.Select(n => n.Layers).ToArray();
        var geometry = nodes.OfType<GeometryInstance3D>().ToArray();
        var casting = geometry.Select(n => n.CastShadow).ToArray();
        var shadows = lights.Select(l => l.ShadowEnabled).ToArray();
        var visible = lights.Select(l => l.Visible).ToArray();
        var trees = game.World.FindChildren("*", "Node3D", true, false).OfType<TreeChunk>().ToArray();
        var shadowModes = trees.Select(t => t.ShadowLodEnabled).ToArray();
        var treeMeshes = new[] { TreeScenery.Trunk, TreeScenery.Crown(0, false), TreeScenery.Crown(0, true), TreeScenery.Crown(1, false), TreeScenery.Crown(1, true) };
        var depthMeshes = treeMeshes.Select(m => m.ShadowMesh).ToArray();
        bool trainUiProcessing = game.TrainUI.IsProcessing();
        var originalTrackSurfaces = game.TrackRenderer.Holders.Values.SelectMany(t => t.StaticSurfaces).Select(n => (Node: n, n.Visible)).ToArray();
        var terrainMaterials = game.World.Chunks.Values.Select(c => c.GetChild<MeshInstance3D>(0))
            .Select(n => (Node: n, Material: n.MaterialOverride)).ToArray();
        GD.Print($"Track batching: {originalTrackSurfaces.Count(s => s.Node.IsVisibleInTree())} visible source surfaces, {game.TrackRenderer.SurfaceBatches.SurfaceCount} batched surfaces");
        bool batchesVisible = game.TrackRenderer.SurfaceBatches.Visible;
        var cases = new[] { "baseline", "legacytrees", "nobulbs", "norailsnow", "nosnowfall", "noplows", "nosmoke", "nostreetlights", "noshadows", "notown", "notrees", "notrains", "baseline-repeat" };
        var selectedCases = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--isolation-cases="))?.Split('=', 2)[1].Split(',');
        if (selectedCases != null) cases = selectedCases;
        foreach (string name in cases)
        {
            foreach (var (node, material) in terrainMaterials) node.MaterialOverride = material;
            game.TrainUI.SetProcess(trainUiProcessing);
            game.TrackRenderer.SurfaceBatches.Visible = batchesVisible;
            foreach (var (node, shown) in originalTrackSurfaces) if (GodotObject.IsInstanceValid(node)) node.Visible = shown;
            for (int i = 0; i < nodes.Length; i++) if (GodotObject.IsInstanceValid(nodes[i])) nodes[i].Layers = layers[i];
            for (int i = 0; i < geometry.Length; i++) if (GodotObject.IsInstanceValid(geometry[i])) geometry[i].CastShadow = casting[i];
            for (int i = 0; i < lights.Length; i++) { lights[i].ShadowEnabled = shadows[i]; lights[i].Visible = visible[i]; }
            for (int i = 0; i < trees.Length; i++) trees[i].ShadowLodEnabled = shadowModes[i];
            for (int i = 0; i < treeMeshes.Length; i++) treeMeshes[i].ShadowMesh = depthMeshes[i];
            void HideBelow(Node root)
            {
                foreach (var node in nodes) if (GodotObject.IsInstanceValid(node) && (node == root || root.IsAncestorOf(node))) node.Layers = 0;
            }
            void TrackCells(int size)
            {
                game.TrackRenderer.SurfaceBatches.Free();
                var batches = new TrackSurfaceBatches { Name = "TrackSurfaceBatches", Space = game.TrackNetwork.Space,
                    CellSize = size, MaxCellsPerFrame = int.MaxValue, UploadBudgetMs = double.PositiveInfinity };
                game.TrackRenderer.SurfaceBatches = batches;
                game.TrackRenderer.AddChild(batches);
                foreach (var (id, holder) in game.TrackRenderer.Holders)
                    batches.Sync(id, holder, game.TrackNetwork.Nodes[game.TrackNetwork.Edges[id].A].WorldPosition);
                batches.Flush(); batches.MaxCellsPerFrame = 2; batches.UploadBudgetMs = 2;
                // Subsequent isolation cases must include the replacement batch nodes.
                nodes = game.FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>().ToArray();
                layers = nodes.Select(n => n.Layers).ToArray();
                geometry = nodes.OfType<GeometryInstance3D>().ToArray();
                casting = geometry.Select(n => n.CastShadow).ToArray();
            }
            switch (name)
            {
                case "trackcells256": case "trackcells256-repeat": TrackCells(256); break;
                case "trackcells512": case "trackcells512-repeat": TrackCells(512); break;
                case "simpleterrain":
                    foreach (var (node, _) in terrainMaterials)
                        node.MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1 };
                    break;
                case "legacytrees": foreach (var tree in trees) tree.ShadowLodEnabled = false; foreach (var mesh in treeMeshes) mesh.ShadowMesh = null; break;
                case "nobulbs": foreach (var node in nodes.Where(n => GodotObject.IsInstanceValid(n) && n.IsInGroup("christmas_lights"))) node.Layers = 0; break;
                case "norailsnow": foreach (var node in nodes.Where(n => GodotObject.IsInstanceValid(n) && n.Name == "RailSnow")) node.Layers = 0; break;
                case "nosnowfall": HideBelow(game.Winter.Snowfall); break;
                case "noplows": foreach (var node in nodes.OfType<SnowPlowParticles>()) node.Layers = 0; break;
                case "nosmoke": HideBelow(game.Trains.Smoke); break;
                case "nostreetlights": foreach (var light in lights.OfType<SpotLight3D>()) light.Hide(); break;
                case "noshadows": foreach (var light in lights) light.ShadowEnabled = false; break;
                case "notown": HideBelow(game.Industries); break;
                case "notrees": foreach (var node in game.World.FindChildren("Trees", "Node3D", true, false)) HideBelow(node); break;
                case "notrains": HideBelow(game.Trains.Instances); break;
                case "notracks": HideBelow(game.TrackRenderer); break;
                case "nosignals": HideBelow(game.TrackRenderer.Signals); break;
                case "nobridges": HideBelow(game.TrackRenderer.Bridges); break;
                case "unbatchedtracks":
                    game.TrackRenderer.SurfaceBatches.Hide();
                    foreach (var (node, _) in originalTrackSurfaces) if (GodotObject.IsInstanceValid(node)) node.Show();
                    break;
                case "nosleepers": foreach (var node in nodes.Where(n => GodotObject.IsInstanceValid(n) && n.Name == "Sleepers")) node.Layers = 0; break;
                case "notrackshadows": foreach (var node in geometry.Where(n => GodotObject.IsInstanceValid(n) && game.TrackRenderer.IsAncestorOf(n))) node.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; break;
                case "noterrain": foreach (var chunk in game.World.Chunks.Values) HideBelow(chunk.GetChild(0)); break;
                case "notrainviewport": game.TrainUI.SetProcess(false); foreach (var view in game.TrainUI.Views.Values) view.Preview.Suspend(); break;
            }
            for (int i = 0; i < 45; i++) await frame();
            var samples = new List<Dictionary<string, double>>();
            var rid = game.GetViewport().GetViewportRid();
            for (int i = 0; i < count; i++)
            {
                var timer = Stopwatch.StartNew(); await frame();
                samples.Add(new()
                {
                    ["elapsed"] = timer.Elapsed.TotalMilliseconds,
                    ["render.cpu"] = RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid),
                    ["render.gpu"] = RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid),
                    ["render.draw_calls"] = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame),
                    ["render.primitives"] = Performance.GetMonitor(Performance.Monitor.RenderTotalPrimitivesInFrame)
                });
            }
            var summaries = samples[0].Keys.ToDictionary(key => key, key =>
            {
                var values = samples.Select(s => s[key]).Order().ToArray();
                return new { mean = values.Average(), p95 = values[(int)(values.Length * .95)], max = values[^1] };
            });
            string output = System.IO.Path.Combine(directory, phase + "-" + name + ".json");
            System.IO.File.WriteAllText(output, JsonSerializer.Serialize(new { phase = phase + "-" + name, summaries }, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"Isolation {name}: GPU {summaries["render.gpu"].mean:F2} ms, frame {summaries["elapsed"].mean:F2} ms, calls {summaries["render.draw_calls"].mean:F0}");
            if (OS.GetCmdlineUserArgs().Contains("--isolation-images=true"))
                game.GetViewport().GetTexture().GetImage().SavePng(System.IO.Path.Combine(directory, phase + "-" + name + ".png"));
        }
    }
}
