using Godot;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using TransportSandbox.Terrain;

namespace TransportSandbox.Tests;

public static class TreeSpeciesChecks
{
    public static void Distribution(Action<bool, string> check)
    {
        // Reproduction: the latest saved camera's lowland neighbourhood had no conifers.
        var sampler = new TerrainSampler("the-long-way-home", 400, 2, 0);
        int trees = 0, pines = 0;
        for (int z = 8; z <= 10; z++) for (int x = 0; x <= 2; x++)
        {
            var raw = Vegetation.Generate(sampler, x, z);
            for (int i = 0; i < raw.Length; i += Vegetation.Stride)
                if (raw[i + 1] < 250) { trees++; if (raw[i + 6] == 1) pines++; }
        }
        double ratio = (double)pines / Math.Max(1, trees);
        check(trees > 500 && ratio > .16 && ratio < .24,
            $"Actual accepted lowland trees retain approximately 20% conifers ({pines}/{trees}, {ratio:P1})");
        var first = Vegetation.Generate(sampler, -1, 9);
        Vegetation.Generate(sampler, 5, -3);
        check(first.SequenceEqual(Vegetation.Generate(sampler, -1, 9)), "Species remain deterministic across chunk generation order and negative coordinates");
        GD.Print($"Lowland tree species: {pines}/{trees} conifers ({ratio:P2})");
    }

    public static async Task CacheMigration(Action<bool, string> check)
    {
        string directory = ProjectSettings.GlobalizePath("res://.godot/tree-species-checks/" + Guid.NewGuid().ToString("N"));
        var settings = new WorldSettings("the-long-way-home", 400, 2, 0);
        var key = new Vector2I(1, 9);
        async Task<float[]> Chunk(TerrainBackend backend)
        {
            backend.Request(key, 32);
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < 20)
            {
                var results = backend.Poll();
                if (results.Count > 0)
                {
                    using var data = results[0];
                    if (data.ContainsKey("error")) throw new Exception(data["error"].AsString());
                    return data["trees"].AsFloat32Array();
                }
                await Task.Delay(1);
            }
            throw new Exception("Vegetation migration test timed out");
        }
        TerrainBackend Backend() { var b = new TerrainBackend(); b.Configure(settings.Seed, 400, 2, 0); b.Regions = new(directory, settings); return b; }
        float[] expected;
        using (var backend = Backend()) { expected = await Chunk(backend); backend.Shutdown(); }
        // Simulate an existing world with an obsolete natural-tree record and valid terrain mesh.
        new TerrainRegionStore(directory, settings).Write(key.X, key.Y, 0, "natural-trees", new byte[28]);
        using (var backend = Backend())
        {
            var actual = await Chunk(backend);
            check(backend.MeshGenerations == 0 && backend.NaturalTreeGenerations == 1 && actual.SequenceEqual(expected),
                "Existing saves regenerate obsolete vegetation while reusing their cached terrain meshes");
            backend.Shutdown();
        }
        using (var backend = Backend())
        {
            var actual = await Chunk(backend);
            check(backend.MeshGenerations == 0 && backend.NaturalTreeGenerations == 0 && actual.SequenceEqual(expected),
                "Corrected species survive a cold restart without regenerating terrain or vegetation again");
            backend.Shutdown();
        }
    }
}
