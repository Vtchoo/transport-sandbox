using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Godot;

namespace TransportSandbox.Tests;

public static class TownGrowthParityChecks
{
    // Hashes were captured from the original complete-scan growth algorithm before optimization.
    public sealed record Fixture(string Scenario, int Target, int Population, int Buildings, int Roads, string Hash);
    public static void Run(Action<bool, string> check, bool capture = false)
    {
        string path = ProjectSettings.GlobalizePath("res://tests/town-growth-fixtures.json");
        var fixtures = new List<Fixture>();
        foreach (string scenario in new[] { "flat", "rolling", "obstructed" })
        {
            var town = new IndustryState { Id = "parity-" + scenario, Type = "town", Position = new(0, 30, 0), Population = 200 };
            double Height(double x, double z) => scenario == "rolling" ? 30 + .02 * x + .01 * z : 30;
            IEnumerable<string> Blockers(TrackVector p, double radius)
            {
                if (scenario == "obstructed" && p.X + radius > 100) yield return "site:mill";
                if (scenario == "obstructed" && p.Z - radius < -100) yield return "track:1";
            }
            foreach (int target in new[] { 200, 500, 1200, 5000 })
            {
                TownGrowth.Ensure(town, target, Height, seaLevel: 0, blockers: Blockers);
                town.Population = Math.Min(target, town.Town!.ResidentialCapacity); town.Town.AssignResidents(town.Population);
                string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(town))));
                fixtures.Add(new(scenario, target, town.Population, town.Town.Buildings.Count, town.Town.Roads.Count, hash));
            }
        }
        if (capture) File.WriteAllText(path, JsonSerializer.Serialize(fixtures, new JsonSerializerOptions { WriteIndented = true }) + "\n");
        else
        {
            var expected = JsonSerializer.Deserialize<Fixture[]>(File.ReadAllText(path))!;
            check(fixtures.SequenceEqual(expected), "Spatial town growth preserves every original road, building, floor and resident assignment across flat, sloped and obstructed layouts");
        }
        RailIndex(check);
    }
    private static void RailIndex(Action<bool, string> check)
    {
        var random = new Random(1805);
        var lines = Enumerable.Range(0, 100).Select(id =>
        {
            var start = new TrackVector(random.Next(-800, 800), 30, random.Next(-800, 800));
            return (Id: id, Points: Enumerable.Range(0, 30).Select(i => start + new TrackVector(i * 8, i, Math.Sin(i * .2) * 30)).ToArray());
        }).ToArray();
        var index = new TownRailIndex(lines);
        var allowed = lines.Where(l => l.Id % 3 != 0).Select(l => l.Id).ToHashSet();
        for (int n = 0; n < 2000; n++)
        {
            var point = new TrackVector(random.Next(-800, 1000), -100, random.Next(-800, 1000));
            double radius = random.Next(1, 40);
            var expected = lines.Where(l => allowed.Contains(l.Id) && IndustrySimulation.DistanceTo(l.Points, point) < radius).Select(l => l.Id).Order();
            check(index.Blockers(point, radius, allowed).SequenceEqual(expected), "Rail clearance index matches complete sampled-polyline scans across negative cells and filtered tracks");
        }
    }
}
