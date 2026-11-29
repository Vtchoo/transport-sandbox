using Godot;
using System;

namespace TransportSandbox;

/// <summary>Static metre-scale primitives shared by procedural passenger-car authoring.</summary>
internal static class PassengerCarGeometry
{
    internal static StandardMaterial3D Paint(string role, string hex) => new()
    {
        ResourceName = role, AlbedoColor = new(hex), Roughness = .65f,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };

    internal static MeshInstance3D Mesh(Node3D parent, string name, Mesh mesh, Vector3 position, Material material)
    {
        var node = new MeshInstance3D { Name = name, Mesh = mesh, Position = position, MaterialOverride = material };
        parent.AddChild(node, true);
        return node;
    }

    internal static MeshInstance3D Box(Node3D parent, string name, Vector3 size, Vector3 position, Material material)
        => Mesh(parent, name, new BoxMesh { Size = size }, position, material);

    internal static void Cylinder(Node3D parent, string name, float radius, float length, Vector3 position, Material material)
        => Mesh(parent, name, new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = length, RadialSegments = 12 }, position, material)
            .Rotation = new(0, 0, Mathf.Pi / 2);

    internal static Node3D Bogie(Material frame, Material steel)
    {
        var root = new Node3D();
        Box(root, "bolster", new(2.2f, .22f, .45f), new(0, .95f, 0), frame);
        foreach (int end in new[] { -1, 1 })
        {
            float z = end * 1.3716f;
            Cylinder(root, "axle", .085f, 1.95f, new(0, .4572f, z), frame);
            foreach (int side in new[] { -1, 1 })
            {
                Cylinder(root, "wheel", .4572f, .12f, new(side * .7775f, .4572f, z), frame);
                Cylinder(root, "wheel-hub", .2f, .13f, new(side * .79f, .4572f, z), steel);
                Box(root, "axle-box", new(.25f, .25f, .32f), new(side * 1.02f, .51f, z), steel);
            }
        }
        foreach (int side in new[] { -1, 1 })
        {
            Box(root, "side-frame", new(.18f, .24f, 3.22f), new(side * 1.02f, .77f, 0), frame);
            Box(root, "spring-cradle", new(.2f, .18f, .8f), new(side * 1.02f, .51f, 0), steel);
            for (int i = 0; i < 4; i++) Box(root, "leaf-spring", new(.18f, .028f, 1.1f - i * .13f), new(side * 1.04f, .64f + i * .04f, 0), frame);
        }
        return root;
    }

    internal static void Letter(Node3D parent, string text, float width, float height, Vector3 position, float yaw, Material material)
    {
        var source = new TextMesh { Text = text, Font = ThemeDB.FallbackFont, FontSize = 48, PixelSize = .01f,
            Depth = 0, CurveStep = .5f, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var baked = new ArrayMesh();
        baked.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, source.SurfaceGetArrays(0));
        var size = baked.GetAabb().Size;
        var node = Mesh(parent, "lettering", baked, position, material);
        node.Scale = new(width / Math.Max(.001f, size.X), height / Math.Max(.001f, size.Y), 1);
        node.Rotation = new(0, yaw, 0);
    }
}
