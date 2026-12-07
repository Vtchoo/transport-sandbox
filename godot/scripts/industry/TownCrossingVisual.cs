using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>One pair of barriers for the complete railway corridor.</summary>
public partial class TownCrossingVisual : Node3D
{
    public int CrossingId { get; }
    public bool Closed { get; private set; }
    public float Closure { get; private set; }
    private readonly List<Node3D> _arms = new();
    private readonly List<(StandardMaterial3D A, StandardMaterial3D B)> _lights = new();
    public TownCrossingVisual(TownLevelCrossing crossing, TrackVector townOrigin)
    {
        CrossingId = crossing.Id; Name = $"crossing_{crossing.Id}";
        var center = (crossing.DeckStart + crossing.DeckEnd) * .5;
        Position = (center - townOrigin).Float();
        var forward = new Vector3((float)(crossing.End.X - crossing.Start.X), 0, (float)(crossing.End.Z - crossing.Start.Z)).Normalized();
        Basis = new(Vector3.Up.Cross(forward), Vector3.Up, forward);
        double half = (crossing.DeckEnd - crossing.DeckStart).Length / 2;
        static StandardMaterial3D Material(string color) => new() { AlbedoColor = new(color), Roughness = .8f };
        void Box(Node3D parent, Vector3 size, Vector3 position, StandardMaterial3D material)
            => parent.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, Position = position, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        var white = Material("eeeecc"); var red = Material("c4352c"); var dark = Material("333d3b");
        foreach (int sign in new[] { -1, 1 })
        {
            var post = new Node3D { Position = new(sign * 4.2f, (float)((sign < 0 ? crossing.DeckEnd.Y : crossing.DeckStart.Y) - center.Y), (float)(-sign * (half + 4))), Rotation = new(0, sign < 0 ? Mathf.Pi : 0, 0) };
            AddChild(post);
            Box(post, new(.22f, 1.2f, .22f), new(0, .6f, 0), dark);
            var pivot = new Node3D { Position = new(0, 1.1f, 0) }; post.AddChild(pivot); _arms.Add(pivot);
            for (int stripe = 0; stripe < 12; stripe++) Box(pivot, new(.35f, .16f, .13f), new(-.175f - stripe * .35f, 0, 0), stripe % 2 == 0 ? white : red);
            Box(post, new(.08f, 2.4f, .08f), new(.55f, 1.2f, 0), dark);
            Box(post, new(1.05f, .45f, .14f), new(.55f, 2, 0), dark);
            var first = Material("38100e"); var second = Material("38100e"); _lights.Add((first, second));
            foreach (var (offset, light) in new[] { (-.25f, first), (.25f, second) })
                post.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = .14f, Height = .28f }, Position = new(.55f + offset, 2, -.12f), MaterialOverride = light, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
            var cross = new Node3D { Position = new(.55f, 2.6f, 0) }; post.AddChild(cross);
            foreach (int tilt in new[] { -1, 1 })
            {
                var beam = new Node3D { Rotation = new(0, 0, tilt * Mathf.Pi / 4) }; cross.AddChild(beam);
                Box(beam, new(.95f, .12f, .07f), Vector3.Zero, white);
            }
        }
        Update(false, 0, 0);
    }
    public void Update(bool closed, double delta, double clock)
    {
        Closure = Mathf.MoveToward(Closure, closed ? 1 : 0, (float)delta / 3); Closed = closed || Closure > .001f;
        foreach (var arm in _arms) arm.Rotation = new(0, 0, -(1 - Closure) * Mathf.Pi / 2);
        bool flash = (int)(clock * 2) % 2 == 0;
        foreach (var lights in _lights)
            foreach (var (material, active) in new[] { (lights.A, Closed && flash), (lights.B, Closed && !flash) })
            {
                material.AlbedoColor = new(active ? "ff3020" : "38100e");
                material.EmissionEnabled = active; material.Emission = new("ff1808"); material.EmissionEnergyMultiplier = .8f;
            }
    }
}

public static class TownCrossingTraffic
{
    // A crossing stays closed until all physical train spans and approach spans have cleared it.
    public static Dictionary<int, List<(double From, double To)>> ApproachSpans(TrainEditor editor)
    {
        var occupied = new Dictionary<int, List<(double, double)>>();
        foreach (var parked in editor.Parked)
        {
            var train = editor.Builder.Get(parked.Id);
            if (parked.Route == null) continue;
            var route = parked.Route.Copy();
            foreach (int direction in new[] { -1, 1 })
            {
                double lookahead = direction == train.TravelDirection && Math.Abs(train.Speed) > .01 ? Math.Max(30, Math.Abs(train.Speed) * 10) : 0;
                foreach (var span in route.Trace(parked.Position, direction, train.Length / 2 + lookahead + 8))
                {
                    double u = span.Position.U, end = Math.Clamp(u + span.Direction * span.Length / Math.Max(.001, editor.Placement.Curve(span.Edge).Length), 0, 1);
                    if (!occupied.TryGetValue(span.Edge.Id, out var ranges)) occupied[span.Edge.Id] = ranges = new();
                    ranges.Add((Math.Min(u, end), Math.Max(u, end)));
                }
            }
        }
        return occupied;
    }
    public static bool Closed(TownLevelCrossing crossing, IReadOnlyDictionary<int, List<(double From, double To)>> spans)
        => crossing.Tracks.Any(track => spans.TryGetValue(track.Edge, out var ranges) && ranges.Any(range => track.U >= range.From && track.U <= range.To));
}
