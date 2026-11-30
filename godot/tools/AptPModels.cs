using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>Procedural Class 370 models. All distances are metres; +Z is the authored front.</summary>
public static class AptPModels
{
    public const string Driving = "br-apt-p-dts", Second = "br-apt-p-ts", Restaurant = "br-apt-p-trsb",
        Unclassified = "br-apt-p-tu", First = "br-apt-p-tf", Brake = "br-apt-p-tbf", Motor = "br-apt-p-motor";
    public static readonly string[] Ids = { Driving, Second, Restaurant, Unclassified, First, Brake, Motor };
    public static double Length(string id) => id == Driving ? 21.44 : id == Brake ? 21.10 : id == Motor ? 20.40 : 21;
    public static RigidSupports Supports(string id) => id == Driving ? new(6.68, -10.72)
        : id == Brake ? new(10.55, -6.85) : id == Motor ? new(6.5, -6.5) : new(10.5, -10.5);
    public static ConsistDefinition Formation() => new("apt-p", 1435, new[] {
        new ConsistItem(Driving), new(Second), new(Restaurant), new(Unclassified), new(First), new(Brake), new(Motor),
        new(Motor, true), new(Brake, true), new(First, true), new(Unclassified, true), new(Restaurant, true), new(Second, true), new(Driving, true) });
    private static StandardMaterial3D Paint(string name, string color) => new() {
        ResourceName = name, AlbedoColor = (new Color(color).SrgbToLinear() * .55f) with { A = 1 }, Roughness = .55f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    private static Node3D Group(Node3D parent, string name, Vector3 at = default)
    { var node = new Node3D { Name = name, Position = at }; parent.AddChild(node); return node; }
    private static MeshInstance3D Mesh(Node3D parent, string name, Mesh mesh, Vector3 at, Material material)
    { var node = new MeshInstance3D { Name = name, Mesh = mesh, Position = at, MaterialOverride = material }; parent.AddChild(node, true); return node; }
    private static MeshInstance3D Box(Node3D p, string name, Vector3 size, Vector3 at, Material m)
        => Mesh(p, name, new BoxMesh { Size = size }, at, m);
    private static MeshInstance3D Cylinder(Node3D p, string name, float radius, float height, Vector3 at, Material m)
        => Mesh(p, name, new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = height, RadialSegments = 12 }, at, m);
    private static void Pipe(Node3D p, string name, Vector3 a, Vector3 b, float radius, Material m)
    { var node = Cylinder(p, name, radius, a.DistanceTo(b), (a + b) / 2, m); node.Quaternion = new(Vector3.Up, (b - a).Normalized()); }
    private static void Quad(Node3D p, string name, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Material m)
    {
        using var tool = new SurfaceTool(); tool.Begin(Godot.Mesh.PrimitiveType.Triangles);
        foreach (var triangle in new[] { new[] { a, b, c }, new[] { a, c, d } })
            if ((triangle[1] - triangle[0]).Cross(triangle[2] - triangle[0]).LengthSquared() > 1e-12f)
                foreach (var v in triangle) tool.AddVertex(v);
        tool.GenerateNormals(); Mesh(p, name, tool.Commit(), Vector3.Zero, m);
    }
    private static void Letter(Node3D p, string text, float width, float height, Vector3 at, float yaw, Material m)
    {
        using var source = new TextMesh { Text = text, Font = ThemeDB.FallbackFont, FontSize = 48, PixelSize = .01f, Depth = 0,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var baked = new ArrayMesh(); baked.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, source.SurfaceGetArrays(0));
        var size = baked.GetAabb().Size; var mesh = Mesh(p, "lettering", baked, at, m);
        mesh.Scale = new(width / Math.Max(.001f, size.X), height / Math.Max(.001f, size.Y), 1); mesh.Rotation = new(0, yaw, 0);
    }
    private readonly record struct Section(float Z, float Width, float Bottom, float Shoulder, float Top);
    // Long, full-height cab followed by a short rounded face, rather than a long wedge.
    private static readonly Section[] NoseSections = {
        new(4.8f, 1.36f, .82f, 2.94f, 3.51f), new(6.4f, 1.36f, .80f, 2.97f, 3.51f),
        new(7.4f, 1.35f, .78f, 3.00f, 3.49f), new(7.95f, 1.33f, .76f, 2.98f, 3.43f),
        new(8.45f, 1.31f, .74f, 2.77f, 3.20f), new(9.05f, 1.29f, .72f, 2.32f, 2.72f),
        new(9.55f, 1.27f, .70f, 2.05f, 2.40f), new(10.00f, 1.24f, .69f, 1.91f, 2.23f),
        new(10.35f, 1.19f, .69f, 1.78f, 2.10f), new(10.56f, 1.12f, .72f, 1.68f, 1.99f),
        new(10.64f, 1.07f, .80f, 1.61f, 1.91f) };
    private static Vector3 NosePoint(float u, float z, float lift)
    {
        int i = 0; while (i < NoseSections.Length - 2 && z > NoseSections[i + 1].Z) i++;
        var a = NoseSections[i]; var b = NoseSections[i + 1]; float t = (z - a.Z) / (b.Z - a.Z);
        float width = Mathf.Lerp(a.Width, b.Width, t), top = Mathf.Lerp(a.Top, b.Top, t), shoulder = Mathf.Lerp(a.Shoulder, b.Shoulder, t), q = Mathf.Abs(u);
        float x = u * width;
        float y = shoulder + (top - shoulder) * Mathf.Sqrt(Math.Max(0, 1 - q * q));
        // Match the actual triangulated shell, rather than its bilinear loft:
        // they differ enough to bury a windscreen in the roof on a low-poly nose.
        var ringA = Ring(a); var ringB = Ring(b);
        for (int k = 4; k < 16; k++)
            foreach (var tri in new[] { new[] { ringA[k], ringA[k + 1], ringB[k + 1] }, new[] { ringA[k], ringB[k + 1], ringB[k] } })
            {
                var v0 = new Vector2(tri[1].X - tri[0].X, tri[1].Z - tri[0].Z);
                var v1 = new Vector2(tri[2].X - tri[0].X, tri[2].Z - tri[0].Z);
                var v2 = new Vector2(x - tri[0].X, z - tri[0].Z);
                float determinant = v0.Cross(v1); if (Mathf.Abs(determinant) < 1e-8f) continue;
                float s = v2.Cross(v1) / determinant, r = v0.Cross(v2) / determinant;
                if (s >= -1e-5 && r >= -1e-5 && s + r <= 1.00001f)
                    return new(x, tri[0].Y * (1 - s - r) + tri[1].Y * s + tri[2].Y * r + lift, z);
            }
        return new(x, y + lift, z);
    }
    private static void NosePatch(Node3D body, string name, float halfWidth, float start, float end, float lift, Material material)
    {
        using var tool = new SurfaceTool(); tool.Begin(Godot.Mesh.PrimitiveType.Triangles);
        const int along = 12, across = 8;
        for (int z = 0; z < along; z++) for (int x = 0; x < across; x++)
        {
            float a = Mathf.Lerp(-halfWidth, halfWidth, (float)x / across), b = Mathf.Lerp(-halfWidth, halfWidth, (float)(x + 1) / across);
            float c = Mathf.Lerp(start, end, (float)z / along), d = Mathf.Lerp(start, end, (float)(z + 1) / along);
            foreach (var v in new[] { NosePoint(a, c, lift), NosePoint(b, c, lift), NosePoint(b, d, lift),
                NosePoint(a, c, lift), NosePoint(b, d, lift), NosePoint(a, d, lift) }) tool.AddVertex(v);
        }
        tool.Index(); tool.GenerateNormals(); Mesh(body, name, tool.Commit(), Vector3.Zero, material);
    }
    private static void NoseLetter(Node3D body, Material material)
    {
        using var font = new SystemFont { FontNames = new[] { "Arial", "sans-serif" }, FontItalic = true, FontWeight = 600 };
        using var text = new TextMesh { Text = "InterCity APT", Font = font, FontSize = 48, PixelSize = .01f, Depth = 0,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        using var arrays = text.SurfaceGetArrays(0); var vertices = arrays[(int)Godot.Mesh.ArrayType.Vertex].AsVector3Array();
        var indices = arrays[(int)Godot.Mesh.ArrayType.Index].AsInt32Array(); var size = text.GetAabb().Size;
        using var tool = new SurfaceTool(); tool.Begin(Godot.Mesh.PrimitiveType.Triangles);
        foreach (int i in indices)
        {
            var v = vertices[i]; float u = v.X / size.X * 1.48f, z = 9.83f - v.Y / size.Y * .38f;
            tool.AddVertex(NosePoint(u, z, .035f));
        }
        tool.GenerateNormals(); Mesh(body, "nose-lettering", tool.Commit(), Vector3.Zero, material);
    }
    private static Vector3[] Ring(Section s)
    {
        float waist = Math.Min(1.56f, s.Shoulder - .03f);
        var ring = new List<Vector3> { new(-s.Width * .80f, s.Bottom, s.Z), new(-s.Width * .97f, s.Bottom + .17f, s.Z),
            new(-s.Width, s.Bottom + .38f, s.Z), new(-s.Width, waist, s.Z), new(-s.Width, s.Shoulder, s.Z) };
        for (int i = 1; i <= 12; i++)
        {
            float angle = Mathf.Pi - i * Mathf.Pi / 12;
            ring.Add(new(s.Width * Mathf.Cos(angle), s.Shoulder + (s.Top - s.Shoulder) * Mathf.Sin(angle), s.Z));
        }
        ring.AddRange(new[] { new Vector3(s.Width, waist, s.Z), new(s.Width, s.Bottom + .38f, s.Z),
            new(s.Width * .97f, s.Bottom + .17f, s.Z), new(s.Width * .80f, s.Bottom, s.Z) });
        return ring.ToArray();
    }
    private static void Shell(Node3D p, string name, Section[] sections, Material m, Material? lower = null, Material? roof = null)
    {
        using var main = new SurfaceTool(); main.Begin(Godot.Mesh.PrimitiveType.Triangles);
        using var bottom = new SurfaceTool(); bottom.Begin(Godot.Mesh.PrimitiveType.Triangles);
        using var upper = new SurfaceTool(); upper.Begin(Godot.Mesh.PrimitiveType.Triangles);
        for (int i = 1; i < sections.Length; i++)
        {
            var a = Ring(sections[i - 1]); var b = Ring(sections[i]);
            for (int k = 0; k < a.Length; k++)
            {
                var surface = roof != null && k >= 4 && k < 16 ? upper : lower != null && (k <= 2 || k >= 17) ? bottom : main;
                foreach (var vertex in new[] { a[k], a[(k + 1) % a.Length], b[(k + 1) % a.Length], a[k], b[(k + 1) % a.Length], b[k] })
                    surface.AddVertex(vertex);
            }
        }
        main.Index(); main.GenerateNormals(); Mesh(p, name, main.Commit(), Vector3.Zero, m);
        if (lower != null) { bottom.Index(); bottom.GenerateNormals(); Mesh(p, name + "-lower", bottom.Commit(), Vector3.Zero, lower); }
        if (roof != null) { upper.Index(); upper.GenerateNormals(); Mesh(p, name + "-roof", upper.Commit(), Vector3.Zero, roof); }
        foreach (var end in new[] { sections[0], sections[^1] })
        {
            var ring = Ring(end); var center = new Vector3(0, (end.Bottom + end.Top) / 2, end.Z);
            for (int k = 0; k < ring.Length; k++) Quad(p, name + "-end", center, ring[k], ring[(k + 1) % ring.Length], center,
                lower != null && (ring[k].Y + ring[(k + 1) % ring.Length].Y) / 2 < 1.56f ? lower : m);
        }
    }
    private static void SideShape(Node3D p, string name, int side, float x, Vector2[] outline, float rounding, Material m, bool cab = false)
    {
        var points = new List<Vector2>();
        for (int i = 0; i < outline.Length; i++)
        {
            var corner = outline[i]; var a = corner.Lerp(outline[(i + outline.Length - 1) % outline.Length], rounding);
            var b = corner.Lerp(outline[(i + 1) % outline.Length], rounding);
            for (int k = 0; k < 5; k++) { float t = k / 4f; points.Add(a * ((1 - t) * (1 - t)) + corner * (2 * t * (1 - t)) + b * (t * t)); }
        }
        Vector2 center = points.Aggregate(Vector2.Zero, (sum, point) => sum + point) / points.Count;
        Vector3 Point(Vector2 point)
        {
            if (!cab) return new(side * x, point.Y, point.X);
            int i = 0; while (i < NoseSections.Length - 2 && point.X > NoseSections[i + 1].Z) i++;
            var a = NoseSections[i]; var b = NoseSections[i + 1]; float t = Mathf.Clamp((point.X - a.Z) / (b.Z - a.Z), 0, 1);
            float width = Mathf.Lerp(a.Width, b.Width, t), shoulder = Mathf.Lerp(a.Shoulder, b.Shoulder, t), top = Mathf.Lerp(a.Top, b.Top, t);
            float q = Mathf.Clamp((point.Y - shoulder) / (top - shoulder), 0, .99f);
            return new(side * (width * Mathf.Sqrt(1 - q * q) + x - 1.36f), point.Y, point.X);
        }
        using var tool = new SurfaceTool(); tool.Begin(Godot.Mesh.PrimitiveType.Triangles);
        for (int k = 0; k < points.Count; k++)
        {
            var a = center; var b = points[k]; var c = points[(k + 1) % points.Count];
            int steps = cab ? 3 : 1;
            Vector2 Sample(int row, int col) => a + (b - a) * ((float)row / steps) + (c - a) * ((float)col / steps);
            for (int row = 0; row < steps; row++) for (int col = 0; col < steps - row; col++)
            {
                foreach (var v in new[] { Sample(row, col), Sample(row + 1, col), Sample(row, col + 1) }) tool.AddVertex(Point(v));
                if (row + col < steps - 1)
                    foreach (var v in new[] { Sample(row + 1, col), Sample(row + 1, col + 1), Sample(row, col + 1) }) tool.AddVertex(Point(v));
            }
        }
        tool.GenerateNormals(); Mesh(p, name, tool.Commit(), Vector3.Zero, m);
    }
    private static void SideWindow(Node3D p, string name, int side, float z, float y, float width, float height, Material rim, Material glass)
    {
        Vector2[] Rect(float w, float h) => new[] { new Vector2(z - w / 2, y - h / 2), new(z - w / 2, y + h / 2), new(z + w / 2, y + h / 2), new(z + w / 2, y - h / 2) };
        SideShape(p, name + "-seal", side, 1.379f, Rect(width + .045f, height + .045f), .17f, rim);
        SideShape(p, name + "-glass", side, 1.384f, Rect(width, height), .17f, glass);
    }
    public static Node3D Build(string id)
    {
        if (!Ids.Contains(id)) throw new ArgumentException("Unknown APT-P vehicle.");
        bool driving = id == Driving, motor = id == Motor, brake = id == Brake;
        float half = (float)Length(id) / 2, back = -half + .14f, front = driving ? 4.8f : half - .14f;
        var root = new Node3D { Name = id }; var body = Group(root, "body");
        var silver = Paint("paint-apt-light-grey", "c1c5c3"); var roof = Paint("paint-apt-roof", "737b7e");
        var yellow = Paint("paint-apt-yellow", "f2d345"); var red = Paint("paint-apt-red", "c84135");
        var white = Paint("paint-apt-white", "ecebe1"); var mask = Paint("paint-apt-charcoal", "222a30");
        var frame = Paint("paint-apt-running-gear", "303638"); var steel = Paint("paint-apt-wheel-rim", "8b9294");
        var glass = Paint("glass-tinted", "253a46");
        Shell(body, "shell", new[] { new Section(back, 1.36f, .82f, 2.94f, 3.51f), new Section(front, 1.36f, .82f, 2.94f, 3.51f) }, silver, roof: roof);
        Box(body, "underframe", new(2.1f, .18f, front - back), new(0, .88f, (front + back) / 2), frame);
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * 1.365f, middle = (back + front) / 2, span = front - back;
            Box(body, "red-waist", new(.012f, .16f, span), new(x, 2.015f, middle), red);
            Box(body, "white-waist", new(.016f, .085f, span), new(x + side * .005f, 2.14f, middle), white);
            Box(body, "window-band", new(.014f, .88f, span), new(x, 2.625f, middle), mask);
            Box(body, "upper-white-lining", new(.016f, .035f, span), new(x, 3.075f, middle), white);
            if (motor)
            {
                foreach (float z in new[] { -6.5f, -2.3f, 2.3f, 6.5f })
                {
                    Box(body, "power-vent", new(.04f, 1.31f, 2.9f), new(x + side * .02f, 2.59f, z), frame);
                    for (int slat = 0; slat < 13; slat++) Box(body, "power-vent-slat", new(.048f, .025f, 2.8f), new(x + side * .032f, 2.0f + slat * .095f, z), roof);
                }
                Letter(body, "InterCity APT", 3.3f, .34f, new(x + side * .045f, 1.55f, 0), side * Mathf.Pi / 2, mask);
            }
            else
            {
                int count = id == First ? 8 : id == Restaurant ? 6 : brake ? 5 : driving ? 7 : 10;
                float start = back + 2.3f, end = front - (driving ? 3.8f : 1.9f);
                for (int n = 0; n < count; n++)
                {
                    float z = Mathf.Lerp(start, end, count == 1 ? .5f : (float)n / (count - 1));
                    SideWindow(body, "passenger-window", side, z, 2.65f, 1.19f, .65f, roof, glass);
                }
                // Prototype doors occupy diagonally opposite corners.
                float doorZ = driving || side == 1 ? back + 1.0f : front - .8f;
                Box(body, "plug-door-outline", new(.04f, 2.0f, .91f), new(x + side * .035f, 2.05f, doorZ), frame);
                Box(body, "plug-door", new(.044f, 1.93f, .84f), new(x + side * .04f, 2.05f, doorZ), silver);
                Box(body, "door-window", new(.049f, .62f, .52f), new(x + side * .043f, 2.66f, doorZ), glass);
                Box(body, "door-red-band", new(.05f, .16f, .84f), new(x + side * .044f, 2.015f, doorZ), red);
                Box(body, "door-white-band", new(.052f, .085f, .84f), new(x + side * .045f, 2.14f, doorZ), white);
                if (id == First || brake) Box(body, "first-class-stripe", new(.028f, .04f, span), new(x + side * .024f, 3.04f, middle), yellow);
                if (id == Restaurant) Letter(body, "BUFFET", 1.3f, .18f, new(x + side * .048f, 1.7f, 2.5f), side * Mathf.Pi / 2, mask);
                if (brake) Box(body, "luggage-door", new(.055f, 1.85f, 1.2f), new(x + side * .05f, 2.0f, back + 3.5f), silver);
            }
            for (int n = 0; n < (driving ? 4 : 6); n++)
            {
                float z = back + 2.0f + n * 2.4f;
                Box(body, "underbelly-panel", new(.018f, .35f, 1.95f), new(side * 1.365f, 1.31f, z), roof);
                for (int s = 0; s < 5; s++) Box(body, "underbelly-louvre", new(.024f, .012f, 1.64f), new(side * 1.377f, 1.17f + s * .065f, z), frame);
            }
        }
        if (driving)
        {
            Shell(body, "yellow-cab", NoseSections, yellow, lower: silver);
            // The broad single windscreen and swept black surround define the Class 370 face.
            NosePatch(body, "cab-black-surround", .94f, 7.86f, 9.30f, .035f, mask);
            var windowSeal = Paint("paint-apt-window-seal", "8a9487");
            NosePatch(body, "windscreen-seal", .825f, 8.01f, 9.13f, .047f, windowSeal);
            NosePatch(body, "windscreen", .79f, 8.05f, 9.08f, .051f, glass);
            Pipe(body, "wiper", NosePoint(-.55f, 9.02f, .070f), NosePoint(.14f, 8.22f, .070f), .012f, frame);
            foreach (int side in new[] { -1, 1 })
            {
                SideShape(body, "cab-side-mask", side, 1.39f, new[] { new Vector2(6.88f, 2.42f), new(6.88f, 3.17f), new(7.38f, 3.34f), new(7.95f, 3.20f), new(8.62f, 2.60f), new(8.55f, 2.38f) }, .18f, mask, cab: true);
                SideShape(body, "cab-side-glass", side, 1.405f, new[] { new Vector2(7.04f, 2.55f), new(7.04f, 3.05f), new(7.43f, 3.18f), new(7.84f, 3.08f), new(8.39f, 2.66f), new(8.37f, 2.53f) }, .21f, glass, cab: true);
                SideShape(body, "cab-white-transition", side, 1.385f, new[] { new Vector2(2.60f, 2.12f), new(2.60f, 3.03f), new(3.15f, 3.03f), new(4.45f, 2.12f) }, .03f, white);
                SideShape(body, "cab-red-panel", side, 1.395f, new[] { new Vector2(2.98f, 2.10f), new(2.98f, 3.04f), new(4.81f, 3.04f), new(4.81f, 1.56f) }, .01f, red);
                Box(body, "cab-door-outline", new(.025f, 1.97f, .64f), new(side * 1.375f, 2.15f, 5.68f), roof);
                Box(body, "cab-door", new(.03f, 1.91f, .59f), new(side * 1.38f, 2.15f, 5.68f), yellow);
                Box(body, "cab-door-glass", new(.035f, .48f, .30f), new(side * 1.385f, 2.75f, 5.68f), glass);
                Box(body, "cab-door-handle", new(.045f, .12f, .035f), new(side * 1.405f, 2.04f, 5.45f), steel);
                Box(body, "cab-equipment-grille", new(.027f, .94f, .76f), new(side * 1.41f, 2.55f, 3.83f), frame);
                for (int n = 0; n < 17; n++) Box(body, "cab-equipment-louvre", new(.035f, .018f, .73f), new(side * 1.425f, 2.12f + n * .054f, 3.83f), red);
                Box(body, "nose-light-recess", new(.29f, .15f, .045f), new(side * .75f, 1.44f, 10.645f), frame);
                Box(body, "nose-light", new(.20f, .075f, .052f), new(side * .75f, 1.44f, 10.65f), white);
            }
            NoseLetter(body, mask);
            for (int slot = 0; slot < 3; slot++)
            {
                float z = 9.34f + slot * .105f;
                Quad(body, "nose-air-intake", NosePoint(-.74f, z, .035f), NosePoint(-.45f, z, .035f),
                    NosePoint(-.45f, z + .034f, .035f), NosePoint(-.74f, z + .034f, .035f), mask);
            }
            Box(body, "nose-buffer-recess", new(1.60f, .19f, .045f), new(0, 1.25f, 10.665f), roof);
            Letter(body, "370003", .72f, .15f, new(0, 1.01f, 10.66f), 0, mask);
        }
        else
        {
            foreach (int sign in new[] { -1, 1 })
            {
                Box(body, "gangway-bellows", new(1.48f, 2.1f, .22f), new(0, 2.0f, sign * (half - .10f)), frame);
                Box(body, "gangway-door", new(.70f, 1.75f, .23f), new(0, 1.95f, sign * (half - .10f)), silver);
            }
        }
        if (motor)
        {
            Box(body, "roof-electrical", new(1.55f, .12f, 3.0f), new(0, 3.52f, -1.0f), frame);
            var pantograph = Group(root, "motion_pantograph", new(0, 3.51f, -4.5f));
            foreach (int side in new[] { -1, 1 })
            {
                Box(pantograph, "insulator", new(.17f, .13f, .70f), new(side * .46f, .07f, 0), white);
                Pipe(pantograph, "lower-arm", new(side * .43f, .15f, -.62f), new(side * .40f, .72f, .43f), .035f, frame);
                Pipe(pantograph, "upper-arm", new(side * .40f, .72f, .43f), new(side * .28f, 1.12f, -.10f), .026f, frame);
            }
            Box(pantograph, "contact-strip", new(1.5f, .055f, .19f), new(0, 1.16f, -.10f), steel);
        }
        var supports = Supports(id);
        for (int end = 0; end < 2; end++)
        {
            bool shared = !motor && !(driving && end == 0) && !(brake && end == 1);
            var bogie = Bogie(motor, shared ? 2.65f : 3.5f, frame, steel);
            bogie.Name = "bogie_" + end; bogie.Position = new(0, 0, (float)(end == 0 ? supports.Front : supports.Rear)); root.AddChild(bogie);
        }
        return root;
    }
    private static Node3D Bogie(bool motor, float wheelbase, Material frame, Material steel)
    {
        var bogie = new Node3D(); float radius = motor ? .425f : .39f;
        foreach (int side in new[] { -1, 1 })
        {
            Box(bogie, "side-frame", new(.17f, .22f, wheelbase + .4f), new(side * 1.02f, .61f, 0), frame);
            foreach (float z in new[] { -.40f, .40f }) Cylinder(bogie, "air-spring", .16f, .20f, new(side * .92f, .90f, z), frame);
        }
        Box(bogie, "bolster", new(2.16f, .18f, .48f), new(0, .83f, 0), frame);
        for (int axle = 0; axle < 2; axle++)
        {
            float z = (axle == 0 ? 1 : -1) * wheelbase / 2;
            var wheelset = Group(bogie, "motion_wheel_" + axle, new(0, radius, z)); wheelset.SetMeta("wheel_radius", radius);
            var shaft = Cylinder(wheelset, "axle", .07f, 1.9f, Vector3.Zero, steel); shaft.Rotation = new(0, 0, Mathf.Pi / 2);
            foreach (int side in new[] { -1, 1 })
            {
                var wheel = Cylinder(wheelset, "wheel", radius, .12f, new(side * .7775f, 0, 0), frame); wheel.Rotation = new(0, 0, Mathf.Pi / 2);
                var rim = Cylinder(wheelset, "rim", radius, .025f, new(side * .844f, 0, 0), steel); rim.Rotation = wheel.Rotation;
                Box(bogie, "axlebox", new(.22f, .20f, .26f), new(side * 1.04f, radius, z), frame);
                Pipe(bogie, "radius-link", new(side * 1.12f, radius + .05f, z), new(side * 1.12f, .74f, z * .48f), .035f, steel);
                Pipe(bogie, "suspension-damper", new(side * 1.12f, .73f, z * .65f), new(side * 1.12f, .97f, z * .45f), .045f, frame);
                Box(bogie, "brake-shoe", new(.12f, .19f, .12f), new(side * .81f, radius, z + (axle == 0 ? -.40f : .40f)), frame);
            }
        }
        foreach (int side in new[] { -1, 1 })
        {
            Pipe(bogie, "brake-pipe", new(side * 1.14f, .82f, -wheelbase * .48f), new(side * 1.14f, .82f, wheelbase * .48f), .018f, steel);
            for (int coil = 0; coil < 5; coil++)
                Cylinder(bogie, "suspension-coil", .115f, .025f, new(side * 1.04f, .69f + coil * .036f, 0), steel);
        }
        return bogie;
    }
    public static void Export()
    {
        DirAccess.MakeDirRecursiveAbsolute(ProjectSettings.GlobalizePath("res://assets/vehicles/ai/apt-p"));
        foreach (string id in Ids)
        {
            var root = Build(id);
            void Own(Node node) { foreach (var child in node.GetChildren()) { child.Owner = root; Own(child); } }
            Own(root); using var packed = new PackedScene(); var error = packed.Pack(root);
            if (error == Error.Ok) error = ResourceSaver.Save(packed, $"res://assets/vehicles/ai/apt-p/{id}-1435.tscn");
            root.Free(); if (error != Error.Ok) throw new InvalidOperationException(error.ToString());
            GD.Print("Authored " + id);
        }
    }
}
