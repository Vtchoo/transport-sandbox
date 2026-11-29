using Godot;
using System;
using System.Collections.Generic;
using static TransportSandbox.PassengerCarGeometry;

namespace TransportSandbox;

/// <summary>UP-inspired lightweight cars. Nominal envelopes, not replicas of individual fleet numbers.</summary>
public static class UnionPacificPassengerModels
{
    public const float Length = 25.908f, BodyLength = 24.054f, Width = 3.048f, BogieCenters = 18.1356f;
    public static readonly string[] Ids = { UnionPacificCoach.Id, UnionPacificDome.Id, UnionPacificBaggage.Id };

    internal static Node3D BuildCar(string id, bool dome, bool baggage)
    {
        var root = new Node3D { Name = id };
        var body = new Node3D { Name = "body" }; root.AddChild(body);
        var yellow = Paint("paint-up-yellow", "eebc26");
        var gray = Paint("paint-up-gray", "626970");
        var red = Paint("paint-up-red", "b62630");
        var black = Paint("metal-frame", "292c30");
        var steel = Paint("metal-stainless", "c4c9cb");
        var glass = Paint("glass-tinted", "263e49");
        const float half = BodyLength / 2, w = Width / 2;
        Box(body, "underframe", new(2.8f, .25f, BodyLength - .2f), new(0, 1.12f, 0), black);
        Box(body, "body-shell", new(Width, 2.57f, BodyLength), new(0, 2.645f, 0), yellow);
        Roof(body, "rounded-roof", -half, half, w, 3.82f, 4.11f, gray);
        Box(body, "battery-box", new(1.55f, .47f, 3.1f), new(0, .8f, -2.5f), black);
        Cylinder(body, "reservoir", .23f, 1.35f, new(0, .85f, 2.9f), gray);
        foreach (int end in new[] { -1, 1 })
        {
            float z = end * half;
            Box(body, "end-door", new(.8f, 1.92f, .04f), new(0, 2.36f, z + end * .024f), gray);
            Box(body, "end-window", new(.5f, .52f, .045f), new(0, 2.86f, z + end * .05f), glass);
            Box(body, "gangway", new(1.18f, 2.24f, .28f), new(0, 2.4f, z + end * .16f), black);
            Box(body, "gangway-door", new(.81f, 1.94f, .29f), new(0, 2.39f, z + end * .17f), gray);
            Box(body, "coupler-shank", new(.18f, .17f, .7f), new(0, .88f, end * (Length / 2 - .36f)), black);
            Box(body, "coupler", new(.36f, .22f, .22f), new(0, .88f, end * (Length / 2 - .11f)), black);
        }
        foreach (int side in new[] { -1, 1 })
        {
            float x = side * (w + .015f);
            Box(body, "gray-skirt", new(.035f, .38f, BodyLength - .05f), new(x, 1.43f, 0), gray);
            Box(body, "lower-red-stripe", new(.045f, .045f, BodyLength), new(x, 1.65f, 0), red);
            Box(body, "upper-red-stripe", new(.045f, .045f, BodyLength), new(x, 3.76f, 0), red);
            Letter(body, "U N I O N   P A C I F I C", 7.6f, .24f, new(side * (w + .041f), 3.52f, 0), side * Mathf.Pi / 2, red);
            Letter(body, baggage ? "BAGGAGE" : dome ? "DOME COACH" : "UNION PACIFIC", 2.4f, .15f, new(side * (w + .042f), 1.93f, 0), side * Mathf.Pi / 2, red);
            if (baggage)
            {
                foreach (float z in new[] { -6.3f, 6.3f })
                {
                    Box(body, "baggage-door-rim", new(.05f, 1.94f, 2.6f), new(x, 2.58f, z), gray);
                    Box(body, "baggage-door", new(.055f, 1.84f, 2.45f), new(x + side * .012f, 2.58f, z), yellow);
                    for (int j = 0; j < 2; j++) Box(body, "baggage-window", new(.065f, .48f, .7f), new(x + side * .02f, 2.95f, z + (j == 0 ? -.6f : .6f)), glass);
                    Box(body, "door-seam", new(.07f, 1.8f, .025f), new(x + side * .02f, 2.58f, z), gray);
                    Box(body, "door-handle", new(.065f, .24f, .04f), new(x + side * .025f, 2.39f, z + .18f), steel);
                }
            }
            else
            {
                for (int i = 0; i < 13; i++)
                {
                    float z = -9.6f + i * 1.6f;
                    // The dome's central lower level has shorter glazing beneath the raised saloon.
                    bool belowDome = dome && Math.Abs(z) < 3.4f;
                    Window(body, "passenger-window", side, z, belowDome ? 2.55f : 2.91f, belowDome ? .57f : .76f, 1.18f, glass, gray);
                }
            }
            foreach (int end in new[] { -1, 1 })
            {
                float z = end * (half - .68f);
                Box(body, "vestibule-rim", new(.05f, 2.07f, .88f), new(x, 2.48f, z), gray);
                Box(body, "vestibule-door", new(.06f, 1.98f, .78f), new(x + side * .01f, 2.48f, z), yellow);
                Window(body, "vestibule-window", side, z, 2.94f, .55f, .46f, glass, gray);
                for (int step = 0; step < 3; step++) Box(body, "vestibule-step", new(.25f, .055f, .87f), new(side * (w - .12f), .65f + step * .24f, z), black);
            }
        }
        if (dome)
        {
            Box(body, "dome-base", new(2.76f, .4f, 7.5f), new(0, 4.05f, 0), yellow);
            Roof(body, "dome-roof", -3.72f, 3.72f, 1.4f, 4.72f, 4.92f, gray);
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 0; i < 8; i++)
                {
                    float z = -3.18f + i * .91f;
                    Box(body, "dome-window", new(.045f, .59f, .8f), new(side * 1.405f, 4.46f, z), glass);
                    var skylight = Box(body, "dome-skylight", new(.56f, .035f, .8f), new(side * 1.1f, 4.81f, z), glass);
                    skylight.Rotation = new(0, 0, -side * .23f);
                }
            }
            foreach (int end in new[] { -1, 1 })
                Box(body, "dome-end-window", new(2.4f, .55f, .04f), new(0, 4.46f, end * 3.73f), glass);
        }
        for (int i = 0; i < 2; i++)
        {
            var bogie = Bogie(black, steel); bogie.Name = $"bogie_{i}";
            bogie.Position = new(0, 0, (i == 0 ? 1 : -1) * BogieCenters / 2); root.AddChild(bogie);
        }
        return root;
    }

    private static void Window(Node3D body, string name, int side, float z, float y, float height, float width, Material glass, Material rim)
    {
        Box(body, name + "-rim", new(.055f, height + .075f, width + .075f), new(side * (Width / 2 + .022f), y, z), rim);
        Box(body, name, new(.06f, height, width), new(side * (Width / 2 + .036f), y, z), glass);
    }

    private static void Roof(Node3D parent, string name, float start, float end, float width, float shoulder, float top, Material material)
    {
        var surface = new SurfaceTool(); surface.Begin(Godot.Mesh.PrimitiveType.Triangles);
        Vector3 Point(int step, float z)
        {
            float angle = Mathf.Pi * step / 10;
            return new(-Mathf.Cos(angle) * width, shoulder + Mathf.Sin(angle) * (top - shoulder), z);
        }
        void Triangle(Vector3 a, Vector3 b, Vector3 c) { surface.AddVertex(a); surface.AddVertex(b); surface.AddVertex(c); }
        for (int i = 0; i < 10; i++)
        {
            var a = Point(i, start); var b = Point(i + 1, start); var c = Point(i, end); var d = Point(i + 1, end);
            Triangle(a, b, c); Triangle(b, d, c);
            Triangle(new(0, shoulder, start), b, a); Triangle(new(0, shoulder, end), c, d);
        }
        surface.GenerateNormals(); Mesh(parent, name, surface.Commit(), Vector3.Zero, material);
    }

    public static void Export()
    {
        foreach (var build in new Func<Node3D>[] { UnionPacificCoach.Build, UnionPacificDome.Build, UnionPacificBaggage.Build })
        {
            var root = build();
            void Own(Node node) { foreach (var child in node.GetChildren()) { child.Owner = root; Own(child); } }
            Own(root); var packed = new PackedScene();
            var error = packed.Pack(root);
            if (error == Error.Ok) error = ResourceSaver.Save(packed, $"res://assets/vehicles/{root.Name}-1435.tscn");
            root.Free();
            if (error != Error.Ok) throw new InvalidOperationException(error.ToString());
        }
    }
}
