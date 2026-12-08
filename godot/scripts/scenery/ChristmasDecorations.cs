using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>Static colored bulbs, instanced per moving body or tree chunk; no per-bulb lights or animation.</summary>
public static class ChristmasDecorations
{
    private static SphereMesh? _mesh;
    private static SphereMesh Mesh => _mesh ??= new SphereMesh { Radius = .09f, Height = .18f, RadialSegments = 4, Rings = 2, Material = WinterWorld.BulbMaterial() };
    public static MultiMeshInstance3D Bulbs(IEnumerable<(Vector3 Position, int Color)> points, float size = 1)
    {
        var entries = points.ToArray();
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = Mesh, InstanceCount = entries.Length };
        for (int i = 0; i < entries.Length; i++)
        {
            multi.SetInstanceTransform(i, new(Basis.Identity.Scaled(Vector3.One * size), entries[i].Position));
            multi.SetInstanceColor(i, WinterWorld.LightColors[entries[i].Color % WinterWorld.LightColors.Length]);
        }
        return new ChristmasLightBatch { Name = "ChristmasLights", Multimesh = multi,
            VisibilityRangeEnd = 1000, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
    }
    public static void DecorateVehicle(PosedVehicleVisual visual)
    {
        void Add(VehicleDefinition definition, string prefix)
        {
            if (definition.ChristmasLights.Count > 0
                && visual.Vehicle.Model.FindChild(prefix + "body", true, false) is Node3D body && !body.HasNode("ChristmasLights"))
                body.AddChild(Bulbs(VehicleBulbs(definition.ChristmasLights)));
            for (int i = 0; i < definition.Sections.Count; i++) Add(definition.Sections[i].Definition, $"{prefix}section_{i}_");
        }
        Add(visual.Definition, "");
    }
    internal static IReadOnlyList<(Vector3 Position, int Color)> VehicleBulbs(IReadOnlyList<ChristmasLightPath> paths)
    {
        var bulbs = new List<(Vector3, int)>();
        foreach (var path in paths)
        {
            bulbs.Add((path.Points[0], bulbs.Count));
            for (int segment = 1; segment < path.Points.Count; segment++)
            {
                var a = path.Points[segment - 1]; var b = path.Points[segment];
                float length = a.DistanceTo(b);
                if (length < .00001f) continue;
                int intervals = Math.Max(1, (int)Math.Round(length / path.Spacing));
                for (int i = 1; i <= intervals; i++)
                {
                    // Shared segment endpoints are emitted once; closed paths reuse their first bulb.
                    if (segment == path.Points.Count - 1 && i == intervals && b.IsEqualApprox(path.Points[0])) continue;
                    bulbs.Add((a.Lerp(b, (float)i / intervals), bulbs.Count));
                }
            }
        }
        return bulbs;
    }
    public static Node3D ChristmasTree(float height = 14)
    {
        return TreeScenery.Create(new[] { new TreeData(0, 0, 0, height, height * .23f, 1.7f, 1) }, "ChristmasTree");
    }
    public static void DecorateTrees(TreeChunk chunk, TreeData[] trees)
    {
        // Yaw is generated uniformly from a stable world seed. Select a natural variant
        // per tree, independent of chunk population, streaming order and terrain LOD.
        // Explicitly planted trees are always decorated.
        var selected = trees.Where(t => t.Species == 1
            && (chunk.Name == "ChristmasTree" || IsNaturalChristmasTree(t)));
        var points = new List<(Vector3, int)>();
        foreach (var tree in selected)
            for (int ring = 0; ring < 4; ring++)
                for (int i = 0; i < 12; i++)
                {
                    float y = .34f + ring * .15f;
                    double angle = i * Math.Tau / 12 + ring * .4;
                    float radius = tree.Radius * (1.12f - y);
                    points.Add((new(tree.X + (float)Math.Cos(angle) * radius, tree.Y - .8f + tree.Height * y,
                        tree.Z + (float)Math.Sin(angle) * radius), i + ring));
                }
        if (points.Count > 0) chunk.AddChild(Bulbs(points, 1.7f));
    }
    internal static bool IsNaturalChristmasTree(TreeData tree) => tree.Species == 1 && tree.Yaw < Math.Tau * .12;
}
public partial class ChristmasLightBatch : MultiMeshInstance3D
{
    public override void _Ready()
    {
        AddToGroup("christmas_lights");
        Visible = (GetTree().GetFirstNodeInGroup("winter_world") as WinterWorld)?.State.Enabled ?? false;
    }
    public override void _ExitTree() => Multimesh?.Dispose();
}
