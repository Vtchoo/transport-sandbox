using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public partial class IndustryWorld
{
    private double _crossingTimer, _crossingClock;
    private Dictionary<int, List<(double From, double To)>> _crossingApproaches = new();
    private void UpdateCrossings(double delta)
    {
        _crossingTimer -= delta; _crossingClock += delta;
        var visible = _visuals.Where(pair => Simulation.Industries.TryGetValue(pair.Key, out var site) && site.Town?.Crossings.Count > 0).ToArray();
        if (visible.Length == 0) return;
        if (_crossingTimer <= 0) { _crossingTimer = .2; _crossingApproaches = TownCrossingTraffic.ApproachSpans(Trains); }
        foreach (var (id, visual) in visible)
        {
            var layout = Simulation.Industries[id].Town!;
            foreach (var gate in visual.GetChildren().OfType<TownCrossingVisual>())
                if (layout.Crossings.FirstOrDefault(c => c.Id == gate.CrossingId) is { } crossing)
                    gate.Update(TownCrossingTraffic.Closed(crossing, _crossingApproaches), delta, _crossingClock);
        }
    }
    private void RepairCrossings(IndustryState town)
    {
        var layout = town.Town!;
        foreach (var crossing in layout.Crossings.ToArray())
        {
            _crossingPlanner ??= new(Network);
            bool Clear(TrackVector p, double radius) => !Simulation.Industries.Values.Any(site => site.Id != town.Id && (site.Type == "town"
                ? site.Town?.Buildings.Any(h => Math.Abs(p.X - h.Position.X) < radius + 9 && Math.Abs(p.Z - h.Position.Z) < radius + 9) == true
                : Math.Abs(p.X - site.Position.X) < radius + 42 && Math.Abs(p.Z - site.Position.Z) < radius + 40));
            var plan = _crossingPlanner.Plan(town, crossing.Start, crossing.End, Generator.HeightWorld, Generator.SeaLevel, Clear, crossing.Id, extend: false);
            var oldRoads = layout.Roads.Where(r => r.Crossing == crossing.Id).ToArray();
            if (plan != null && plan.Crossing.Tracks.Length == crossing.Tracks.Length
                && plan.Crossing.Tracks.Zip(crossing.Tracks).All(pair => pair.First.Edge == pair.Second.Edge && pair.First.Gauge == pair.Second.Gauge
                    && Math.Abs(pair.First.U - pair.Second.U) < 1e-6 && (pair.First.Point - pair.Second.Point).Length < .001)
                && plan.Roads.Length == oldRoads.Length && plan.Roads.Zip(oldRoads).All(pair => pair.First.Points.Length == pair.Second.Points.Length
                    && pair.First.Points.Zip(pair.Second.Points).All(p => (p.First - p.Second).Length < .001))) continue;
            layout.Crossings.Remove(crossing);
            if (plan != null)
            {
                layout.Roads.RemoveAll(r => r.Crossing == crossing.Id);
                layout.Roads.AddRange(plan.Roads); layout.Crossings.Add(plan.Crossing);
            }
            else if (oldRoads.All(road => road.Points.All(p => !_crossingPlanner.BlockingTracks(p, 5).Any())))
            {
                // Removing the railway leaves a usable ordinary road and no orphan barriers.
                foreach (var road in oldRoads) layout.Roads[layout.Roads.IndexOf(road)] = road with { Crossing = 0 };
            }
            else layout.Roads.RemoveAll(r => r.Crossing == crossing.Id);
            layout.Revision++; layout.BlockedPlots.SyncLayout(layout); _townRetry.Remove(town.Id);
            _connectionsDirty = true; _sceneryDirty = true;
        }
    }
}
