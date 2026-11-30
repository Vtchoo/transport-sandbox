using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

/// <summary>Opt-in synthetic fleet benchmark. Uses production movement, routing, interlocking and visuals.</summary>
public static class FleetPerformance
{
    private const double Step = 1.0 / 60;
    private static string Option(string key, string fallback) => OS.GetCmdlineUserArgs()
        .FirstOrDefault(a => a.StartsWith("--" + key + "="))?.Split('=', 2)[1] ?? fallback;

    public static async Task Run(Node parent, Func<Task> frame)
    {
        int count = int.Parse(Option("trains", "50")), frames = int.Parse(Option("frames", "240"));
        // Five is coprime with the 12-tick aspect refresh. Sampling every fourth
        // tick can systematically miss the largest periodic job in a whole run.
        int probeEvery = Math.Max(1, int.Parse(Option("probe-every", "5")));
        string layout = Option("layout", "distributed");
        bool render = DisplayServer.GetName() != "headless", probes = Option("probes", "true") == "true";
        bool connected = Option("connected", "false") == "true";
        float viewDistance = float.Parse(Option("view-distance", "600"), System.Globalization.CultureInfo.InvariantCulture);
        string output = ProjectSettings.GlobalizePath(Option("output", "res://.godot/fleet-profile"));
        Directory.CreateDirectory(output);
        if (count is < 1 or > 1000 || layout is not ("distributed" or "junction")) throw new ArgumentException("Invalid fleet benchmark configuration");
        using var process = Process.GetCurrentProcess();
        var before = Memory(process);
        var setup = Stopwatch.StartNew();
        var catalog = VehicleCatalog.Load();
        var network = new TrackNetwork();
        var save = Fixture(network, catalog, count, layout, connected);
        var camera = new WorldCamera(); parent.AddChild(camera); camera.SetProcess(false); camera.SetProcessUnhandledInput(false);
        camera.Position = layout == "distributed" ? new(110, 100, 250) : new(150, 120, -130);
        camera.LookAt(layout == "distributed" ? new(0, 0, 230) : new(15, 0, -180));
        camera.Far = viewDistance > 600 ? 14000 : 1000;
        var views = new RenderViews(camera, () => viewDistance);
        var layer = new CanvasLayer(); parent.AddChild(layer); var windows = new WindowManager(); layer.AddChild(windows);
        var editor = new TrainEditor { Network = network, Camera = camera, Windows = windows, Catalog = catalog, RenderViews = views };
        parent.AddChild(editor); editor.SetProcess(false); editor.SetProcessUnhandledInput(false); editor.Audio.SetProcess(false);
        editor.Restore(save);
        var updateAudio = typeof(TrainEditor).GetMethod("UpdateAudio", BindingFlags.NonPublic | BindingFlags.Instance)!
            .CreateDelegate<Action<double>>(editor);
        TrackRenderer? tracks = null; Node3D? lighting = null;
        if (render)
        {
            lighting = new(); parent.AddChild(lighting);
            lighting.AddChild(new WorldEnvironment { Environment = new Godot.Environment {
                BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = new("bccbd3"),
                AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = .5f } });
            lighting.AddChild(new DirectionalLight3D { RotationDegrees = new(-45, -30, 0), ShadowEnabled = true, DirectionalShadowMaxDistance = 1000 });
            tracks = new() { Network = network, Camera = camera, Views = views }; parent.AddChild(tracks); tracks.SetProcess(false);
            tracks._Process(0); tracks.Signals.SetProcess(false);
        }
        var viewport = parent.GetViewport().GetViewportRid(); RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var samples = new List<Dictionary<string, double>>();
        int warnings = 0; editor.Warning += message => { warnings++; if (warnings < 5) GD.Print("Fleet warning: " + message); };
        double routingReadyMs = -1;
        double setupMs = setup.Elapsed.TotalMilliseconds;
        try
        {
            GD.Print($"Fleet setup: {layout}, trains={count}, vehicles={count*8}, edges={network.Edges.Count}, signals={network.Signals.Count}, render={render}, setupMs={setup.Elapsed.TotalMilliseconds:F0}");
            var warmup = Stopwatch.StartNew();
            int warmTicks = 0;
            do
            {
                editor._Process(Step); updateAudio(Step); tracks?.Signals._Process(Step);
                if (routingReadyMs < 0 && !editor.RoutingPending && editor.Parked.All(p => p.Journey is { Reachable: true })) routingReadyMs = warmup.Elapsed.TotalMilliseconds;
                if (render) await frame(); else if (editor.RoutingPending) await Task.Delay(1);
                warmTicks++;
            } while (warmTicks < 120 || editor.RoutingPending && warmup.Elapsed.TotalSeconds < 45);
            if (editor.Parked.Any(p => !p.Supported) || warnings != 0) throw new InvalidOperationException("Fleet fixture has unsupported trains");
            var afterSetup = Memory(process);
            double warmupMs = warmup.Elapsed.TotalMilliseconds;
            var routeStart = editor.RoutingStats;
            var states = editor.Builder.Trains.ToArray();
            GD.Print($"Fleet warmup: ticks={warmTicks}, wallMs={warmup.Elapsed.TotalMilliseconds:F0}, routingReadyMs={routingReadyMs:F0}, moving={states.Count(t => Math.Abs(t.Speed) > .1)}, memoryMiB={afterSetup["privateMiB"]:F0}");
            for (int i = 0; i < frames; i++)
            {
                bool instrumented = probes && i % probeEvery == 0;
                FrameProbe.Milliseconds.Clear(); FrameProbe.Enabled = instrumented;
                long allocated = GC.GetAllocatedBytesForCurrentThread(); int gc0 = GC.CollectionCount(0), gc2 = GC.CollectionCount(2);
                long start = Stopwatch.GetTimestamp();
                editor._Process(Step); updateAudio(Step);
                tracks?._Process(Step); tracks?.Signals._Process(Step);
                double cpu = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;
                var sample = new Dictionary<string, double>(FrameProbe.Milliseconds)
                {
                    ["tick.cpu"] = cpu, ["instrumented"] = instrumented ? 1 : 0, ["allocated.bytes"] = bytes,
                    ["gc0"] = GC.CollectionCount(0) - gc0, ["gc2"] = GC.CollectionCount(2) - gc2,
                    ["moving"] = states.Count(t => Math.Abs(t.Speed) > .1), ["speed.mean.mps"] = states.Average(t => Math.Abs(t.Speed)),
                    ["waiting"] = states.Count(t => t.Running && Math.Abs(t.Speed) <= .1),
                    ["rendered.vehicles"] = editor.Parked.Sum(p => p.Visuals.Count(v => v.RenderLayers != 0)),
                    ["route.workers"] = editor.RoutingStats.ActiveWorkers, ["route.queued"] = editor.RoutingStats.Queued
                };
                long renderStart = Stopwatch.GetTimestamp();
                if (render)
                {
                    await frame(); await parent.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    sample["render.cpu"] = RenderingServer.ViewportGetMeasuredRenderTimeCpu(viewport);
                    sample["render.gpu"] = RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
                    sample["render.draw_calls"] = Performance.GetMonitor(Performance.Monitor.RenderTotalDrawCallsInFrame);
                    sample["frame.wall"] = cpu + Stopwatch.GetElapsedTime(renderStart).TotalMilliseconds;
                }
                samples.Add(sample);
            }
            FrameProbe.Enabled = false;
            var end = Memory(process);
            var clean = samples.Where(s => s["instrumented"] == 0).ToArray();
            var measured = samples.Where(s => s["instrumented"] == 1).ToArray();
            var cleanSummary = Summarize(clean.Length == 0 ? samples : clean);
            var stages = Summarize(measured);
            var report = new { layout, connected, probeEvery, viewDistance, trains = count, vehicles = count*8, edges = network.Edges.Count, signals = network.Signals.Count, render,
                width = parent.GetViewport().GetVisibleRect().Size.X, height = parent.GetViewport().GetVisibleRect().Size.Y,
                adapter = render ? RenderingServer.GetVideoAdapterName() : "headless", processors = System.Environment.ProcessorCount,
                simulationSeconds = frames * Step, warmTicks, warmupMs, routingReadyMs, setupMs,
                memoryBefore = before, memoryAfterSetup = afterSetup, memoryAfter = end, routingStart = routeStart, routingEnd = editor.RoutingStats,
                detours = editor.Detours, warnings, unsupported = editor.Parked.Count(p => !p.Supported), cleanSummary, stages, samples };
            string viewSuffix = viewDistance == 600 ? "" : "-view" + viewDistance.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            string path = Path.Combine(output, $"{layout}{(connected ? "-connected" : "")}-{count}-{(render ? "native" : "cpu")}{viewSuffix}.json");
            File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            GD.Print($"Fleet result: {layout} {count} trains, CPU mean={cleanSummary["tick.cpu"]["mean"]:F2}ms p99={cleanSummary["tick.cpu"]["p99"]:F2}ms, moving={cleanSummary["moving"]["mean"]:F1}, privateMiB={end["privateMiB"]:F0}, output={path}");
        }
        finally { FrameProbe.Enabled = false; tracks?.Free(); editor.Free(); layer.Free(); camera.Free(); lighting?.Free(); }
    }

    private static Dictionary<string, Dictionary<string, double>> Summarize(IEnumerable<Dictionary<string, double>> input)
    {
        var rows = input.ToArray();
        return rows.SelectMany(s => s.Keys).Distinct().ToDictionary(k => k, k =>
        {
            var v = rows.Select(s => s.GetValueOrDefault(k)).Order().ToArray();
            return new Dictionary<string, double> { ["mean"] = v.Average(), ["p95"] = v[(int)(v.Length*.95)], ["p99"] = v[(int)(v.Length*.99)], ["max"] = v[^1] };
        });
    }

    private static GameSave Fixture(TrackNetwork network, VehicleCatalog catalog, int count, string layout, bool connected)
    {
        var starts = new List<(TrackEdge Edge, int Station)>();
        TrackNode Node(float x, float z) => network.AddNode(new(x, 0, z));
        TrackEdge Edge(TrackNode a, TrackNode b) => network.ConnectNodes(a, b) ?? throw new InvalidOperationException("Invalid fixture edge");
        void Link(TrackNode a, TrackNode b)
        {
            // Ordinary short pieces avoid accidentally benchmarking enormous
            // row-wrap splines and their quadratic geometric crossing checks.
            var start = a.Position; var end = b.Position;
            int segments = Math.Max(1, (int)Math.Ceiling(start.DistanceTo(end) / 300));
            var previous = a;
            for (int i = 1; i <= segments; i++)
            {
                var next = i == segments ? b : network.AddNode(start.Lerp(end, (float)i / segments));
                Edge(previous, next); previous = next;
            }
        }
        if (layout == "distributed")
        {
            TrackNode? previous = null;
            for (int i = 0; i < count; i++)
            {
                float x = (connected ? i : i % 25) * 1200, z = connected ? 0 : (i / 25) * 3000;
                var nodes = Enumerable.Range(0, 7).Select(j => Node(x, z + j*300)).ToArray();
                var edges = Enumerable.Range(0, 6).Select(j => Edge(nodes[j], nodes[j+1])).ToArray();
                if (connected && previous != null) Link(previous, nodes[4]);
                previous = nodes[4];
                foreach (var node in nodes.Skip(1).SkipLast(1)) network.SetSignal(node.Id, 1, RailSignalKind.Normal);
                edges[^1].Station = i + 1; edges[^1].Platforms.Add(1);
                starts.Add((edges[0], i+1));
            }
        }
        else
        {
            for (int group = 0; starts.Count < count; group++)
            {
                float x = (group % 8)*1200, z = (group / 8)*3000;
                var merge = Node(x + 15, z + 120);
                var left = Node(x + 10, z + 300); var right = Node(x + 20, z + 300);
                Edge(merge, left); Edge(merge, right);
                var a = Edge(left, Node(x+10, z+900)); var b = Edge(right, Node(x+20, z+900));
                a.Station = b.Station = group+1; a.Platforms.Add(-1); b.Platforms.Add(1);
                network.SetSignal(left.Id, 1, RailSignalKind.Normal); network.SetSignal(right.Id, 1, RailSignalKind.Normal);
                for (int lane = 0; lane < 4; lane++)
                {
                    var nodes = Enumerable.Range(0, 5).Select(j => Node(x+lane*10, z-1200+j*300)).ToArray();
                    var edges = Enumerable.Range(0, 4).Select(j => Edge(nodes[j], nodes[j+1])).ToArray();
                    Edge(nodes[^1], merge);
                    for (int j = 1; j < nodes.Length; j++) network.SetSignal(nodes[j].Id, 1,
                        j == 4 ? RailSignalKind.Chain : j == 3 ? RailSignalKind.Path : RailSignalKind.Normal);
                    for (int j = 3; j >= 0 && starts.Count < count; j--) starts.Add((edges[j], group+1));
                }
            }
        }
        var save = new GameSave { Name = "Synthetic fleet benchmark" }; network.Capture(save);
        using var placement = new TrainPlacement(network);
        SavedPose Pose(VehiclePose p) => new(TrackVector.From(p.Center), TrackVector.From(p.Front), TrackVector.From(p.Rear),
            TrackVector.From(p.FrontDirection), TrackVector.From(p.RearDirection), p.Sections.Select(Pose).ToArray());
        save.Trains = starts.Select((start, i) =>
        {
            var train = new TrainConsist { Id = i+1 };
            for (int car = 0; car < 8; car++) train.Items.Add(new(i*8+car+1, catalog.Get(car == 0 ? "ge-dash9" : "atsf-coach")));
            var position = new TrainPosition(start.Edge.Id, layout == "junction" ? .6 : .5);
            var route = new TrainRoute(placement, position, (uint)(i+1));
            return new SavedTrain { Id = i+1, Name = $"Benchmark {i+1}", Running = true, Speed = layout == "distributed" ? 20 : 8,
                Items = train.Items.Select(item => new SavedItem(item.Id, item.Definition.Id, 1)).ToArray(), Position = position,
                Poses = placement.Poses(train, position, route.Sample).Select(Pose).ToArray(), Route = route.Save(),
                Orders = new[] { new TrainOrder(1, TrainOrderKind.Station, start.Station) }, NextOrder = 2 };
        }).ToArray();
        save.NextTrain = count+1; save.NextItem = count*8+1;
        return save;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Counters
    { public uint Size, Faults; public nuint PeakWorking, Working, PeakPaged, Paged, PeakNonPaged, NonPaged, Pagefile, PeakPagefile, Private; }
    [DllImport("psapi.dll")] private static extern bool GetProcessMemoryInfo(IntPtr process, ref Counters counters, uint size);
    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus
    { public uint Size, Load; public ulong Total, Available, CommitLimit, CommitAvailable, Virtual, VirtualAvailable, Extended; }
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
    private static Dictionary<string, double> Memory(Process process)
    {
        process.Refresh();
        var result = new Dictionary<string, double> { ["privateMiB"] = process.PrivateMemorySize64 / 1048576.0,
            ["residentMiB"] = process.WorkingSet64 / 1048576.0, ["managedMiB"] = GC.GetTotalMemory(false) / 1048576.0 };
        if (OperatingSystem.IsWindows())
        {
            var counters = new Counters { Size = (uint)Marshal.SizeOf<Counters>() };
            if (GetProcessMemoryInfo(process.Handle, ref counters, counters.Size)) result["pageFaults.softAndHard"] = counters.Faults;
            var status = new MemoryStatus { Size = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (GlobalMemoryStatusEx(ref status))
            {
                result["system.availableMiB"] = status.Available / 1048576.0; result["system.ramLoadPercent"] = status.Load;
                result["system.commitUsedMiB"] = (status.CommitLimit - status.CommitAvailable) / 1048576.0;
                result["system.commitLimitMiB"] = status.CommitLimit / 1048576.0;
            }
        }
        return result;
    }
}
