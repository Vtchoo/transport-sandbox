using Godot;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Simple original industry scenery, shared by the world and isolated industry viewports.</summary>
public static class IndustryGeometry
{
    private static readonly Dictionary<string, StandardMaterial3D> Materials = new();
    private static Material Material(string color)
    {
        if (!Materials.TryGetValue(color, out var material)) Materials[color] = material = new() { AlbedoColor = new(color), Roughness = .9f, EmissionEnabled = color == "ffdc78", Emission = new(color), EmissionEnergyMultiplier = .8f };
        return material;
    }
    public static Node3D Create(string type, int population = 200)
    {
        if (type == "town")
        {
            var town = new IndustryState { Id = "town-preview", Type = "town", Population = population };
            TownGrowth.Ensure(town, population); return TownGeometry.Create(town);
        }
        var root = new Node3D();
        void Box(string name, Vector3 size, Vector3 position, string color)
            => root.AddChild(new MeshInstance3D { Name = name, Mesh = new BoxMesh { Size = size }, MaterialOverride = Material(color), Position = position });
        void Stack(float x, float z, float height)
            => root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.8f, BottomRadius = 2.5f, Height = height, RadialSegments = 12 }, MaterialOverride = Material("725f4c"), Position = new(x, height / 2, z) });
        Box("foundation", new(70, 2, 65), new(0, -1, 0), "68675a");
        if (type == "santas-factory")
        {
            Box("Workshop", new(40, 14, 28), new(0, 7, 0), "a52e38");
            Box("SnowyRoof", new(43, 1.2f, 31), new(0, 14.6f, 0), "edf4fa");
            Box("Door", new(9, 8, .4f), new(0, 4, 14.2f), "265139");
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 4; i++) Box("Window", new(3, 4, .3f), new(-15 + i * 10, 8, side * 14.2f), "ffdc78");
            for (int i = 0; i < 8; i++)
            {
                float x = -25 + i % 4 * 7, z = 22 + i / 4 * 7;
                Box("Gift", new(4, 3, 4), new(x, 1.5f, z), i % 2 == 0 ? "b91e37" : "24774d");
                Box("Ribbon", new(.4f, 3.05f, 4.1f), new(x, 1.5f, z), "efc746");
            }
            var bulbs = new List<(Vector3, int)>();
            for (int i = 0; i < 40; i++) bulbs.Add((new(-20 + i, 14.5f, 15.5f), i));
            root.AddChild(ChristmasDecorations.Bulbs(bulbs, 2));
            var tree = ChristmasDecorations.ChristmasTree(17); tree.Position = new(28, 0, 0); root.AddChild(tree);
            var sign = new Label3D { Text = "SANTA'S FACTORY", FontSize = 72, PixelSize = .025f, Position = new(0, 17, 14.3f), Modulate = new("ffdf80") };
            root.AddChild(sign);
        }
        else if (type == "quarry")
        {
            Box("crusher", new(16, 12, 20), new(-17, 6, -13), "9b9884");
            Box("conveyor", new(32, 2, 4), new(0, 8, -13), "4a5550");
            for (int i = 0; i < 3; i++) root.AddChild(new MeshInstance3D { Name = "stone_pile_" + i,
                Mesh = new CylinderMesh { TopRadius = 1, BottomRadius = 9, Height = 6, RadialSegments = 10 },
                MaterialOverride = Material("9c9d91"), Position = new(14, 3, -15 + i * 17) });
        }
        else if (type == "cement-works")
        {
            Box("kiln_house", new(32, 12, 20), new(-12, 6, 0), "b2afa0");
            Box("kiln", new(40, 5, 6), new(0, 5, -20), "797d78");
            for (int i = 0; i < 3; i++) root.AddChild(new MeshInstance3D { Name = "cement_silo_" + i,
                Mesh = new CylinderMesh { TopRadius = 4, BottomRadius = 4, Height = 24, RadialSegments = 16 },
                MaterialOverride = Material("c7c5b4"), Position = new(10 + i * 10, 12, 10) });
            Stack(-20, -20, 32);
        }
        else if (type == "construction-materials-plant")
        {
            Box("factory", new(38, 14, 28), new(-6, 7, -8), "8c9c8e");
            Box("roof", new(40, 1, 30), new(-6, 14.5f, -8), "58675e");
            for (int i = 0; i < 6; i++) Box("pallet_" + i, new(8, 2, 6), new(-20 + i % 3 * 16, 1, 18 + i / 3 * 8), "b6ad91");
        }
        else if (type == "steel-mill")
        {
            Box("mill", new(38, 18, 28), new(-7, 9, 0), "78634d");
            Box("roof", new(40, 1, 30), new(-7, 18.5f, 0), "535d59");
            Box("office", new(12, 8, 15), new(20, 4, 12), "b7ad8d");
            Stack(18, -17, 35); Stack(26, -17, 30);
            for (int i = 0; i < 6; i++) Box("steel_" + i, new(20, .8f, 1), new(6, 1 + i * .9f, 25), "707c83");
        }
        else
        {
            bool coal = type == "coal-mine";
            Box("processing_house", new(20, 15, 24), new(-15, 7.5f, -10), coal ? "756951" : "956445");
            Box("headframe_left", new(1, 25, 1), new(-23, 12.5f, -10), "485651");
            Box("headframe_right", new(1, 25, 1), new(-7, 12.5f, -10), "485651");
            Box("headframe_top", new(18, 2, 3), new(-15, 24, -10), "485651");
            Box("conveyor", new(32, 2, 4), new(1, 10, -9), "484d48");
            for (int i = 0; i < 3; i++)
                root.AddChild(new MeshInstance3D { Name = "stockpile_" + i, Mesh = new CylinderMesh { TopRadius = 1, BottomRadius = 10, Height = 7, RadialSegments = 10 },
                    MaterialOverride = Material(coal ? "272e2d" : "a36e49"), Position = new(13, 3.5f, -15 + i * 16) });
        }
        return root;
    }
}
