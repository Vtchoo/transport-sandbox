using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>All town lamp geometry is instanced. A spatial grid supplies only nearby lamp candidates.</summary>
public partial class TownStreetLamps : Node3D
{
    public readonly record struct Lamp(TrackVector World, Vector3 Head);
    public string TownId { get; }
    public IReadOnlyList<Lamp> Lamps => _lamps;
    private readonly List<Lamp> _lamps = new();
    private readonly Dictionary<(int, int), List<int>> _cells = new();
    private static int Cell(float value) => (int)MathF.Floor(value / 64);
    public TownStreetLamps(IndustryState town)
    {
        Name = "StreetLamps"; TownId = town.Id;
        var poles = new List<Transform3D>(); var arms = new List<Transform3D>(); var heads = new List<Transform3D>(); var bulbs = new List<Transform3D>();
        var used = new HashSet<(long, long)>();
        foreach (var road in town.Town?.Roads ?? Enumerable.Empty<TownRoad>())
        {
            if (road.Crossing != 0 || road.Points.Length < 2) continue; // Keep poles away from crossing decks and barriers.
            foreach (var (fraction, sign) in new[] { (.25, -1), (.75, 1) })
            {
                double index = fraction * (road.Points.Length - 1); int first = (int)index;
                var point = road.Points[first] + (road.Points[first + 1] - road.Points[first]) * (index - first);
                var forward = (road.Points[^1] - road.Points[0]).Float(); forward.Y = 0;
                if (forward.LengthSquared() < .01) continue;
                var side = forward.Normalized().Cross(Vector3.Up) * sign;
                var basePoint = (point - town.Position).Float() + side * 4.1f + Vector3.Up * .09f;
                if (!used.Add(((long)Math.Round(basePoint.X * 100), (long)Math.Round(basePoint.Z * 100)))) continue;
                float angle = Mathf.Atan2(side.X, side.Z);
                poles.Add(new(Basis.FromScale(new Vector3(.14f, 6.5f, .14f)), basePoint + Vector3.Up * 3.25f));
                arms.Add(new(new Basis(Vector3.Up, angle) * Basis.FromScale(new(.12f, .12f, 1.05f)), basePoint + Vector3.Up * 6.35f - side * .45f));
                var head = basePoint + Vector3.Up * 6.3f - side * .9f;
                heads.Add(new(new Basis(Vector3.Up, angle) * Basis.FromScale(new(.4f, .18f, .7f)), head + Vector3.Up * .08f));
                bulbs.Add(new(new Basis(Vector3.Up, angle) * Basis.FromScale(new(.32f, .05f, .55f)), head - Vector3.Up * .04f));
                var cell = (Cell(head.X), Cell(head.Z));
                if (!_cells.TryGetValue(cell, out var bucket)) _cells[cell] = bucket = new();
                bucket.Add(_lamps.Count); _lamps.Add(new(town.Position + TrackVector.From(head), head));
            }
        }
        void Batch(string name, List<Transform3D> poses, Mesh mesh, Material material)
        {
            if (poses.Count == 0) return;
            var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = poses.Count };
            for (int i = 0; i < poses.Count; i++) multi.SetInstanceTransform(i, poses[i]);
            AddChild(new MultiMeshInstance3D { Name = name, Multimesh = multi, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        var metal = new StandardMaterial3D { AlbedoColor = new("485451"), Roughness = .8f };
        Batch("Poles", poles, new CylinderMesh { TopRadius = .5f, BottomRadius = .65f, Height = 1, RadialSegments = 6 }, metal);
        Batch("Arms", arms, new BoxMesh { Size = Vector3.One }, metal);
        Batch("Heads", heads, new BoxMesh { Size = Vector3.One }, metal);
        Batch("Bulbs", bulbs, new BoxMesh { Size = Vector3.One }, TownIllumination.Material("ffdfa3", true));
    }
    internal IEnumerable<Lamp> Nearby(Vector3 eye, float radius)
    {
        var local = ToLocal(eye);
        for (int x = Cell(local.X - radius); x <= Cell(local.X + radius); x++)
            for (int z = Cell(local.Z - radius); z <= Cell(local.Z + radius); z++)
                if (_cells.TryGetValue((x, z), out var bucket)) foreach (int index in bucket)
                    if (_lamps[index].Head.DistanceSquaredTo(local) < radius * radius) yield return _lamps[index];
    }
    public override void _ExitTree()
    {
        foreach (var batch in GetChildren().OfType<MultiMeshInstance3D>()) batch.Multimesh.Dispose();
    }
}
