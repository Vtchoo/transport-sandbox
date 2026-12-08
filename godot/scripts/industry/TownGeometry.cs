using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>Original street/building models batched by material; no node per house or window.</summary>
public static class TownGeometry
{
    private static readonly Dictionary<string, StandardMaterial3D> Materials = new();
    private static StandardMaterial3D Material(string color)
    {
        if (!Materials.TryGetValue(color, out var result)) Materials[color] = result = new() { AlbedoColor = new(color), Roughness = .92f };
        return result;
    }
    public static Node3D Create(IndustryState town)
    {
        var root = new Node3D { Name = "town" };
        var layout = town.Town ?? new();
        var boxes = new Dictionary<string, List<Transform3D>>();
        var litWindows = new Dictionary<string, List<Transform3D>>();
        var roofs = new Dictionary<string, List<Transform3D>>();
        void Part(Dictionary<string, List<Transform3D>> batches, string color, Vector3 size, Vector3 p, float angle = 0)
        {
            if (!batches.TryGetValue(color, out var list)) batches[color] = list = new();
            list.Add(new(new Basis(Vector3.Up, angle) * Basis.FromScale(size), p));
        }
        void Box(string color, Vector3 size, Vector3 p, float angle = 0) => Part(boxes, color, size, p, angle);
        var road = new SurfaceTool(); road.Begin(Mesh.PrimitiveType.Triangles);
        var pavement = new SurfaceTool(); pavement.Begin(Mesh.PrimitiveType.Triangles);
        var shoulders = new SurfaceTool(); shoulders.Begin(Mesh.PrimitiveType.Triangles); int shoulderCount = 0;
        int sections = 0;
        void Strip(SurfaceTool surface, Vector3 a, Vector3 b, float left, float right, float lift)
        {
            var side = (b - a).Cross(Vector3.Up).Normalized();
            var v = new[] { a + side * left + Vector3.Up * lift, b + side * left + Vector3.Up * lift,
                b + side * right + Vector3.Up * lift, a + side * right + Vector3.Up * lift };
            foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) { surface.SetNormal(Vector3.Up); surface.AddVertex(v[i]); }
        }
        foreach (var street in layout.Roads)
            for (int i = 1; i < street.Points.Length; i++)
            {
                var a = (street.Points[i - 1] - town.Position).Float(); var b = (street.Points[i] - town.Position).Float();
                Strip(road, a, b, -3.2f, 3.2f, 0);
                var crossing = layout.Crossings.FirstOrDefault(c => c.Id == street.Crossing);
                var midpoint = (street.Points[i - 1] + street.Points[i]) * .5;
                bool deck = crossing != null && IndustrySimulation.DistanceTo(new[] { crossing.DeckStart, crossing.DeckEnd }, midpoint) < .1;
                if (!deck)
                {
                    Strip(pavement, a, b, -4.6f, -3.2f, .09f); Strip(pavement, a, b, 3.2f, 4.6f, .09f);
                    if (street.GroundHeights is { } ground && ground.Length == street.Points.Length)
                    {
                        var side = (b - a).Cross(Vector3.Up).Normalized();
                        foreach (int sign in new[] { -1, 1 })
                        {
                            float ha = Math.Max(0, (float)(street.Points[i - 1].Y - ground[i - 1]));
                            float hb = Math.Max(0, (float)(street.Points[i].Y - ground[i]));
                            var vertices = new[] { a + side * (sign * 4.6f), b + side * (sign * 4.6f),
                                b + side * (sign * (4.6f + hb * 2)) - Vector3.Up * hb,
                                a + side * (sign * (4.6f + ha * 2)) - Vector3.Up * ha };
                            foreach (int index in new[] { 0, 1, 2, 0, 2, 3 }) { shoulders.SetNormal(Vector3.Up); shoulders.AddVertex(vertices[index]); }
                            shoulderCount++;
                        }
                    }
                }
                sections++;
            }
        if (sections > 0)
        {
            root.AddChild(new MeshInstance3D { Name = "streets", Mesh = road.Commit(), MaterialOverride = Material("535c59") });
            root.AddChild(new MeshInstance3D { Name = "sidewalks", Mesh = pavement.Commit(), MaterialOverride = Material("a8a99b") });
            if (shoulderCount > 0) root.AddChild(new MeshInstance3D { Name = "crossing_approaches", Mesh = shoulders.Commit(), MaterialOverride = Material("898977") });
        }
        string[] walls = { "d2bda0", "b7c0b0", "be9275", "d4d1bc", "9aaeb3" };
        string[] roof = { "86584a", "59665e", "685f59", "716957", "4f5e65" };
        foreach (var home in layout.Buildings)
        {
            var p = (home.Position - town.Position).Float(); float angle = home.Direction * Mathf.Pi / 2;
            float height = home.Floors * 3.1f;
            Vector3 Offset(float x, float y, float z) => p + new Basis(Vector3.Up, angle) * new Vector3(x, y, z);
            void Window(int floor, int pane, Vector3 size, Vector3 position)
            {
                string? color = TownIllumination.WindowColor(town.Id, home.Position, floor, pane);
                if (color == null) Box("65848d", size, position, angle);
                else Part(litWindows, color, size, position, angle);
            }
            Box("77796c", new(11.8f, 2, 11.8f), p + new Vector3(0, -.96f, 0));
            Box(home.Kind == TownBuildingKind.Commercial ? "929f9d" : walls[home.Style], new(10, height, 9), Offset(0, height / 2, 0), angle);
            if (home.Kind != TownBuildingKind.House || home.Style == 3)
            {
                Box(roof[home.Style], new(10.7f, .45f, 9.7f), Offset(0, height + .22f, 0), angle);
                if (home.Floors > 3) Box("7f8a84", new(2, 1.2f, 2.5f), Offset(-2, height + 1, 0), angle);
            }
            else Part(roofs, roof[home.Style], new(11, 2.4f, 10), Offset(0, height + 1.2f, 0), angle);
            Box("6e6050", new(1.4f, 2.3f, .15f), Offset(0, 1.15f, 4.55f), angle);
            for (int floor = 0; floor < home.Floors; floor++)
                foreach (float x in new[] { -3f, 3f }) foreach (float z in new[] { -4.56f, 4.56f })
                    Window(floor, (x > 0 ? 1 : 0) + (z > 0 ? 2 : 0), new(home.Kind == TownBuildingKind.Commercial ? 2.7f : 1.8f, 1.6f, .1f), Offset(x, 1.9f + floor * 3.1f, z));
            if (home.Kind is TownBuildingKind.Shop or TownBuildingKind.MixedUse)
            {
                Window(0, 4, new(7.5f, 2.2f, .2f), Offset(0, 1.4f, 4.65f));
                Box(roof[home.Style], new(9, .25f, 1.8f), Offset(0, 2.85f, 5.1f), angle);
                Box("ddd2a1", new(6, .6f, .22f), Offset(0, 2.9f, 4.7f), angle);
                Box("c4c8b3", new(.15f, 2.4f, .3f), Offset(0, 1.2f, 4.75f), angle);
            }
            if (home.Kind == TownBuildingKind.Apartments)
                for (int floor = 1; floor < home.Floors; floor++)
                {
                    Box("aaa99c", new(8, .2f, 1), Offset(0, floor * 3.1f + .4f, 4.9f), angle);
                    Box("828f85", new(8, .65f, .1f), Offset(0, floor * 3.1f + .8f, 5.4f), angle);
                }
            if (home.Kind == TownBuildingKind.House && home.Style % 2 == 0) Box("786c61", new(.8f, 2, .8f), Offset(-2.8f, height + 1.4f, -1.5f), angle);
        }
        void Batch(Dictionary<string, List<Transform3D>> batches, Mesh mesh, string prefix, bool lit = false)
        {
            foreach (var (color, transforms) in batches)
            {
                var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = transforms.Count };
                for (int i = 0; i < transforms.Count; i++) mm.SetInstanceTransform(i, transforms[i]);
                root.AddChild(new MultiMeshInstance3D { Name = prefix + color, Multimesh = mm, MaterialOverride = lit ? TownIllumination.Material(color) : Material(color) });
            }
        }
        Batch(boxes, new BoxMesh { Size = Vector3.One }, "buildings_");
        Batch(roofs, new PrismMesh { Size = Vector3.One }, "roofs_");
        Batch(litWindows, new BoxMesh { Size = Vector3.One }, "lit_windows_", true);
        root.AddChild(new TownStreetLamps(town));
        foreach (var crossing in layout.Crossings) root.AddChild(new TownCrossingVisual(crossing, town.Position));
        return root;
    }
    public static double Radius(IndustryState town) => town.Town?.Buildings.Select(h => (h.Position - town.Position).Length).DefaultIfEmpty(35).Max() + 15 ?? 50;
    public static bool Contains(IndustryState town, TrackVector point) => town.Town?.Buildings.Any(h => Math.Abs(h.Position.X - point.X) < 7 && Math.Abs(h.Position.Z - point.Z) < 7) == true
        || town.Town?.Roads.Any(r => IndustrySimulation.DistanceTo(r.Points, point) < 5) == true;
    public static double? RayDistance(IndustryState town, TrackVector origin, TrackVector direction)
    {
        double best = double.PositiveInfinity;
        bool Axis(double p, double d, double min, double max, ref double near, ref double far)
        {
            if (Math.Abs(d) < 1e-12) return p >= min && p <= max;
            double a = (min - p) / d, b = (max - p) / d;
            near = Math.Max(near, Math.Min(a, b)); far = Math.Min(far, Math.Max(a, b)); return near <= far;
        }
        foreach (var b in town.Town?.Buildings ?? Enumerable.Empty<TownBuilding>())
        {
            double near = 0, far = best;
            if (Axis(origin.X, direction.X, b.Position.X - 6, b.Position.X + 6, ref near, ref far)
                && Axis(origin.Z, direction.Z, b.Position.Z - 6, b.Position.Z + 6, ref near, ref far)
                && Axis(origin.Y, direction.Y, b.Position.Y - 1, b.Position.Y + b.Floors * 3.1 + 3, ref near, ref far)) best = near;
        }
        return double.IsFinite(best) ? best : null;
    }
}
