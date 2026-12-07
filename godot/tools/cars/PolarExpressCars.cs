using Godot;
using System;
using System.Linq;
using static TransportSandbox.PassengerCarGeometry;

namespace TransportSandbox;

/// <summary>Matching navy, burgundy and gold passenger cars with warm illuminated windows.</summary>
public static class PolarExpressCars
{
    public static readonly string[] Ids = { "polar-express-coach", "polar-express-hot-chocolate", "polar-express-observation" };
    public static Node3D Build(string id)
    {
        var root = UnionPacificPassengerModels.BuildCar(id,false,false);
        var body = root.GetNode<Node3D>("body");
        foreach (var mesh in root.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>())
        {
            if (mesh.Name.ToString().StartsWith("lettering")) { mesh.GetParent().RemoveChild(mesh); mesh.Free(); continue; }
            if (mesh.MaterialOverride is not StandardMaterial3D paint) continue;
            switch (paint.ResourceName)
            {
                case "paint-up-yellow": paint.AlbedoColor=new("142a42"); break;
                case "paint-up-gray": paint.AlbedoColor=new("242831"); break;
                case "paint-up-red": paint.AlbedoColor=new("d7b56e"); break;
                case "glass-tinted":
                    paint.AlbedoColor=new("edbd65"); paint.EmissionEnabled=true; paint.Emission=new("e7aa48"); paint.EmissionEnergyMultiplier=.65f;
                    break;
            }
        }
        var gold=Paint("polar-gold","ddbd72"); var red=Paint("polar-burgundy","6c2434"); var black=Paint("polar-frame","242831");
        string label=id.EndsWith("hot-chocolate") ? "HOT CHOCOLATE" : id.EndsWith("observation") ? "OBSERVATION" : "NORTH POLE";
        foreach (int side in new[]{-1,1})
        {
            Box(body,"burgundy-waist",new(.04f,.52f,23.9f),new(side*1.55f,2.05f,0),red);
            Box(body,"gold-waistline",new(.045f,.035f,23.9f),new(side*1.56f,2.33f,0),gold);
            Letter(body,"THE POLAR EXPRESS",8.2f,.25f,new(side*1.57f,3.52f,0),side*Mathf.Pi/2,gold);
            Letter(body,label,3.4f,.17f,new(side*1.58f,2.04f,0),side*Mathf.Pi/2,gold);
        }
        if (id.EndsWith("observation"))
        {
            Box(body,"observation-platform",new(2.8f,.12f,1.2f),new(0,1.4f,-12.1f),black);
            foreach (int side in new[]{-1,1})
                Box(body,"platform-side-rail",new(.045f,.045f,1.05f),new(side*1.35f,2.35f,-12.1f),gold);
            Box(body,"platform-rear-rail",new(2.7f,.05f,.05f),new(0,2.35f,-12.65f),gold);
            foreach (float x in new[]{-1.35f,-.9f,-.45f,0,.45f,.9f,1.35f})
                Box(body,"platform-baluster",new(.035f,.9f,.035f),new(x,1.9f,-12.65f),gold);
            var lamp=Paint("polar-tail-lamp","ef3830"); lamp.EmissionEnabled=true; lamp.Emission=new("ff3020");
            foreach (int side in new[]{-1,1}) Box(body,"rear-marker",new(.15f,.22f,.1f),new(side*1.1f,2.5f,-12.67f),lamp);
        }
        return root;
    }
    public static void Export()
    {
        PolarExpressModels.Export();
        foreach (string id in Ids)
        {
            var root=Build(id);
            void Own(Node node) { foreach (var child in node.GetChildren()) { child.Owner=root; Own(child); } }
            Own(root);
            using var scene=new PackedScene(); var error=scene.Pack(root);
            if (error==Error.Ok) error=ResourceSaver.Save(scene,$"res://assets/vehicles/{id}-1435.tscn");
            root.Free();
            if (error!=Error.Ok) throw new InvalidOperationException(error.ToString());
        }
    }
}
