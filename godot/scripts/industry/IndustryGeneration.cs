using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>Three industry sites and one town per 4 km region. Worker-safe and independent of discovery order.</summary>
public static class IndustryGeneration
{
    public const double RegionSize = 4096;
    public const int Version = 3;
    public static bool SiteClear(IndustryState candidate, IEnumerable<IndustryState> existing)
    {
        var p = candidate.Position;
        return !existing.Any(site => site.Type == "town" && site.Town != null
            ? site.Town.Buildings.Any(b => Math.Abs(b.Position.X - p.X) < 50 && Math.Abs(b.Position.Z - p.Z) < 47)
                || site.Town.Roads.Any(r => IndustrySimulation.DistanceTo(r.Points, p) < 45)
            : Math.Abs(site.Position.X - p.X) < 80 && Math.Abs(site.Position.Z - p.Z) < 75);
    }
    public static IndustryState[] Generate(WorldSettings settings, int rx, int rz)
    {
        var terrain = new Terrain.TerrainSampler(settings.Seed, settings.MountainHeight, settings.HorizontalScale, settings.SeaLevel);
        var result = new List<IndustryState>();
        var choices = new List<string> { "coal-mine", "iron-mine", "steel-mill", "quarry", "cement-works", "construction-materials-plant" };
        var selected = new List<string>();
        for (int slot = 0; slot < 3; slot++)
        {
            int pick = (int)(terrain.Hash(rx, rz, 98000 + slot) % (uint)choices.Count);
            selected.Add(choices[pick]); choices.RemoveAt(pick);
        }
        if (settings.Christmas) selected.Add("santas-factory");
        selected.Add("town"); var types = selected.ToArray();
        for (int type = 0; type < types.Length; type++)
        {
            IndustryState? best = null; double bestScore = double.NegativeInfinity;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                double x = (rx + .12 + .76 * (terrain.Hash(rx, rz, 1000 + type * 100 + attempt * 2) / (double)uint.MaxValue)) * RegionSize;
                double z = (rz + .12 + .76 * (terrain.Hash(rx, rz, 1001 + type * 100 + attempt * 2) / (double)uint.MaxValue)) * RegionSize;
                double h = terrain.Height(x, z), low = h, high = h;
                foreach (var (dx, dz) in new[] { (-35, -35), (-35, 35), (35, -35), (35, 35) })
                { double y = terrain.Height(x + dx, z + dz); low = Math.Min(low, y); high = Math.Max(high, y); }
                double relief = high - low;
                bool extraction = types[type] is "coal-mine" or "iron-mine" or "quarry";
                if (low < settings.SeaLevel + 5 || relief > (extraction ? 18 : 7)) continue;
                if (result.Exists(i => Math.Pow(i.Position.X - x, 2) + Math.Pow(i.Position.Z - z, 2) < 250 * 250)) continue;
                double score = !extraction ? -relief : Math.Min(h - settings.SeaLevel, 600) * .03 - relief;
                if (score > bestScore)
                { bestScore = score; best = new() { Id = $"{types[type]}:{rx}:{rz}", Type = types[type], Position = new(x, high, z) }; }
            }
            if (best != null)
            {
                if (best.Type == "town")
                {
                    string[] starts = { "Oak", "River", "Stone", "Green", "West", "Ash", "North", "Fair" };
                    string[] ends = { "ford", "bridge", "field", "haven", "brook", "vale", "ton", "hill" };
                    uint hash = terrain.Hash(rx, rz, 97001);
                    best.Name = starts[hash % starts.Length] + ends[(hash / 8) % ends.Length] + $" ({rx}, {rz})";
                    best.Population = 200;
                }
                result.Add(best);
            }
        }
        return result.ToArray();
    }
}
