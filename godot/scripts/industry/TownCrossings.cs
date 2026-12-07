using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public sealed record CrossingTrack(int Edge, double U, int Gauge, TrackVector Point, TrackVector Forward);
public sealed record TownLevelCrossing(int Id, TrackVector Start, TrackVector End, TrackVector DeckStart, TrackVector DeckEnd, CrossingTrack[] Tracks);
public sealed record TownCrossingPlan(TownRoad[] Roads, TownLevelCrossing Crossing);

/// <summary>World-coordinate spatial index. Crossing candidates never change the railway graph.</summary>
public sealed class TownCrossingPlanner
{
    public const double MinimumSpacing = 180, MaximumGrade = .08;
    internal string LastFailure { get; private set; } = "";
    internal int LastTrackCount { get; private set; }
    private TownCrossingPlan? Reject(string reason) { LastFailure = reason; return null; }
    private readonly TrackNetwork _network;
    private readonly Dictionary<(long, long), HashSet<int>> _cells = new();
    private readonly Dictionary<int, TrackCurve> _curves = new();
    private readonly Dictionary<int, TrackVector[]> _lines = new();
    public TownCrossingPlanner(TrackNetwork network)
    {
        _network = network;
        foreach (var edge in network.Edges.Values)
        {
            var curve = new TrackCurve(network.WorldControls(edge)); _curves[edge.Id] = curve;
            int samples = Math.Max(2, (int)Math.Ceiling(curve.Length / 3));
            _lines[edge.Id] = Enumerable.Range(0, samples + 1).Select(i => curve.PointAt((double)i / samples)).ToArray();
            var points = curve.Controls;
            for (long x = Cell(points.Min(p => p.X) - 20); x <= Cell(points.Max(p => p.X) + 20); x++)
                for (long z = Cell(points.Min(p => p.Z) - 20); z <= Cell(points.Max(p => p.Z) + 20); z++)
                {
                    if (!_cells.TryGetValue((x, z), out var bucket)) _cells[(x, z)] = bucket = new();
                    bucket.Add(edge.Id);
                }
        }
    }
    private static long Cell(double x) => (long)Math.Floor(x / 128);
    private IEnumerable<int> Nearby(TrackVector a, TrackVector b)
    {
        var ids = new HashSet<int>();
        for (long x = Cell(Math.Min(a.X, b.X) - 20); x <= Cell(Math.Max(a.X, b.X) + 20); x++)
            for (long z = Cell(Math.Min(a.Z, b.Z) - 20); z <= Cell(Math.Max(a.Z, b.Z) + 20); z++)
                if (_cells.TryGetValue((x, z), out var bucket)) ids.UnionWith(bucket);
        return ids.Order();
    }
    private static double Distance(TrackVector a, TrackVector b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Z - b.Z, 2));
    private static double Dot(TrackVector a, TrackVector b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    public IEnumerable<int> BlockingTracks(TrackVector point, double radius)
    {
        foreach (int id in Nearby(point, point))
            if (IndustrySimulation.DistanceTo(_lines[id], point) < radius + 8) yield return id;
    }
    public TownCrossingPlan? Plan(IndustryState town, TrackVector a, TrackVector b, Func<double, double, double> height,
        double seaLevel, Func<TrackVector, double, bool> siteClear, int replacing = 0, bool extend = true)
    {
        LastFailure = "No complete railway corridor"; LastTrackCount = 0;
        if (town.Town == null) return null;
        var direction = new TrackVector(b.X - a.X, 0, b.Z - a.Z).Unit();
        double distance = Distance(a, b);
        if (distance < 1) return null;
        int sections = extend ? 1 : Math.Max(1, (int)Math.Round(distance / TownGrowth.StreetLength));
        double step = extend ? distance : distance / sections;
        for (int count = sections; count <= (extend ? 4 : sections); count++)
        {
            double length = step * count; var end = a + direction * length;
            var hits = new List<(double Distance, CrossingTrack Track)>();
            foreach (int id in Nearby(a, end))
            {
                var edge = _network.Edges[id]; var curve = _curves[id];
                var line = _lines[id]; int samples = line.Length - 1;
                var previous = line[0];
                for (int i = 1; i <= samples; i++)
                {
                    var next = line[i];
                    double sx = next.X - previous.X, sz = next.Z - previous.Z;
                    double determinant = direction.X * sz - direction.Z * sx;
                    if (Math.Abs(determinant) > 1e-9)
                    {
                        double qx = previous.X - a.X, qz = previous.Z - a.Z;
                        double d = (qx * sz - qz * sx) / determinant;
                        double t = (qx * direction.Z - qz * direction.X) / determinant;
                        if (d >= 0 && d <= length && t >= 0 && t <= 1 && hits.All(h => h.Track.Edge != id))
                        {
                            double u = (i - 1 + t) / samples;
                            hits.Add((d, new(id, u, edge.Gauge, curve.PointAt(u), curve.FrameAt(u).Forward)));
                        }
                    }
                    previous = next;
                }
            }
            if (hits.Count == 0) continue;
            LastTrackCount = hits.Count;
            hits.Sort((x, y) => x.Distance.CompareTo(y.Distance));
            double left = hits[0].Distance - 4, right = hits[^1].Distance + 4;
            // Do not stop half way across a multi-track corridor. Leave room for barriers and ramps.
            if (right + 10 >= length) continue;
            if (left < 10 || right - left > 50) return Reject("Insufficient approach space or corridor too wide");
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i]; var edge = _network.Edges[hit.Track.Edge]; var curve = _curves[edge.Id];
                if (edge.Station != 0 || edge.Platforms.Count > 0 || edge.Support != TrackSupport.Fill) return Reject("Station or bridge");
                double sine = Math.Abs(direction.X * hit.Track.Forward.Z - direction.Z * hit.Track.Forward.X);
                if (sine < Math.Sin(Math.PI / 4)) return Reject("Shallow crossing angle");
                double du = 6 / Math.Max(1, curve.Length);
                if (Dot(curve.FrameAt(Math.Max(0, hit.Track.U - du)).Forward, curve.FrameAt(Math.Min(1, hit.Track.U + du)).Forward) < .995) return Reject("Track too curved");
                foreach (var endpoint in new[] { (edge.A, hit.Track.U * curve.Length), (edge.B, (1 - hit.Track.U) * curve.Length) })
                    if (endpoint.Item2 < 20 && (_network.Incident(endpoint.Item1).Count > 2 || _network.Incident(endpoint.Item1).Any(e => e.Station != 0))) return Reject("Junction or station entrance");
                if (i > 0 && hit.Distance - hits[i - 1].Distance > 20) return Reject("Separate railway corridors");
            }
            var center = a + direction * ((left + right) / 2);
            if (town.Town.Crossings.Any(c => c.Id != replacing && Distance(center, (c.DeckStart + c.DeckEnd) * .5) < MinimumSpacing)) return Reject("Another crossing nearby");
            int idCrossing = replacing != 0 ? replacing : town.Town.Crossings.Select(c => c.Id).DefaultIfEmpty(0).Max() + 1;
            var levels = new List<(double D, double Y)> { (0, a.Y), (left, hits[0].Track.Point.Y - .025) };
            levels.AddRange(hits.Select(h => (h.Distance, h.Track.Point.Y - .025)));
            levels.Add((right, hits[^1].Track.Point.Y - .025)); levels.Add((length, height(end.X, end.Z) + .12));
            for (int i = 1; i < levels.Count; i++)
                if (Math.Abs(levels[i].Y - levels[i - 1].Y) > MaximumGrade * (levels[i].D - levels[i - 1].D) + .001) return Reject("Approach or inter-track grade too steep");
            double Elevation(double d)
            {
                int i = 1; while (i < levels.Count - 1 && levels[i].D < d) i++;
                var first = levels[i - 1]; var last = levels[i];
                return first.Y + (last.Y - first.Y) * Math.Clamp((d - first.D) / Math.Max(.001, last.D - first.D), 0, 1);
            }
            var roads = new List<TownRoad>(); bool valid = true;
            for (int section = 0; section < count && valid; section++)
            {
                var points = new List<TrackVector>(); var ground = new List<double>();
                // Include profile breaks so the mesh cannot cut a corner across the railway deck.
                var distances = Enumerable.Range(0, 17).Select(i => section * step + step * i / 16)
                    .Concat(levels.Select(l => l.D).Where(d => d > section * step && d < (section + 1) * step)).Distinct().Order();
                foreach (double d in distances)
                {
                    var p = a + direction * d; double y = Elevation(d), natural = height(p.X, p.Z);
                    double shoulder = 4.6 + 2 * Math.Max(0, y - natural);
                    if (natural <= seaLevel + 1 || y < natural + .015 || !siteClear(p, Math.Max(5, shoulder))
                        || town.Town.Buildings.Any(h => Distance(h.Position, p) < Math.Max(13, shoulder + 7))
                        || town.Town.Roads.Where(r => r.Crossing != replacing || replacing == 0).Any(r =>
                            IndustrySimulation.DistanceTo(r.Points, p) < 7 && Distance(r.Points[0], a) > 1 && Distance(r.Points[^1], a) > 1
                                && Distance(r.Points[0], end) > 1 && Distance(r.Points[^1], end) > 1))
                    { valid = false; break; }
                    // Every nearby rail must belong to this crossing; no clearance bypass for other lines.
                    foreach (int nearby in Nearby(p, p))
                        if (hits.All(h => h.Track.Edge != nearby) && IndustrySimulation.DistanceTo(_lines[nearby], p) < 13) { valid = false; break; }
                    points.Add(new(p.X, y, p.Z)); ground.Add(natural);
                }
                roads.Add(new(points.ToArray(), idCrossing, ground.ToArray()));
            }
            if (!valid) return Reject("Approach obstructed or below terrain");
            var deckA = a + direction * left; deckA = new(deckA.X, Elevation(left), deckA.Z);
            var deckB = a + direction * right; deckB = new(deckB.X, Elevation(right), deckB.Z);
            end = new(end.X, Elevation(length), end.Z);
            return new(roads.ToArray(), new(idCrossing, a, end, deckA, deckB, hits.Select(h => h.Track).ToArray()));
        }
        return null;
    }
}
