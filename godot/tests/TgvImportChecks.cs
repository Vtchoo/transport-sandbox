using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class TgvImportChecks
{
    public static async Task Run(Action<bool,string> check,Func<Task> frame,Node parent)
    {
        var catalog=VehicleCatalog.Load();var definition=catalog.Get("tgv-sud-est-power-sketchup");
        var original=catalog.Get("tgv-sud-est-power");
        check(definition.DisplayName=="TGV SketchUp" && definition.Models[1435]!=original.Models[1435] && Math.Abs(original.Length-19)<1e-9,"TGV SketchUp is a separate catalog item and preserves the existing TGV");
        check(definition.Physics==original.Physics,"New TGV inherits the existing power car physics");
        check(Math.Abs(definition.Length-22.15)<1e-9 && Math.Abs(definition.BogieCenters-14)<1e-9,"TGV preserves its full coupling envelope and prototype bogie spacing");
        check(definition.BodySupports is { } s && Math.Abs(s.Front-6.055)<1e-9 && Math.Abs(s.Rear+7.945)<1e-9,"TGV keeps asymmetric supports about the coupling-envelope centre");
        var visual=new PosedVehicleVisual(definition,1435);parent.AddChild(visual);
        var batches=new TrainInstances();parent.AddChild(batches);
        try
        {
            var pose=PosedVehicleVisual.Straight(definition,Vector3.Zero,Vector3.Back);visual.Apply(pose);
            var model=visual.Vehicle.Model;
            check(model.FindChild("body",true,false) is Node3D,"TGV exposes the imported body for independent placement");
            var front=model.FindChild("bogie_0",true,false) as Node3D;
            var rear=model.FindChild("bogie_1",true,false) as Node3D;
            check(front!=null && rear!=null,"TGV retains both independently posed default bogies");
            var originalVisual=new VehicleVisual(original,1435);
            try
            {
                string[] Palette(Node node)=>node.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>()
                    .SelectMany(m=>Enumerable.Range(0,m.Mesh.GetSurfaceCount()).Select(m.GetActiveMaterial)).OfType<StandardMaterial3D>()
                    .Select(m=>$"{m.AlbedoColor.ToHtml()}:{m.Metallic:R}:{m.Roughness:R}").Distinct().OrderBy(s=>s).ToArray();
                int Triangles(Node node)=>node.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>()
                    .Sum(m=>m.Mesh.GetFaces().Length/3);
                foreach(var name in new[]{"bogie_0","bogie_1"})
                {
                    var expected=originalVisual.Model.FindChild(name,true,false)!;
                    var actual=model.FindChild(name,true,false)!;
                    check(Palette(actual).SequenceEqual(Palette(expected)),name+" uses the original TGV wheel/frame colours, metallic and roughness");
                    check(Triangles(actual)==Triangles(expected),name+" retains the original TGV geometry");
                }
            }
            finally{originalVisual.Free();}
            check(front!=null && front.GlobalPosition.DistanceTo(pose.Front)<.001f && rear!=null && rear.GlobalPosition.DistanceTo(pose.Rear)<.001f,"Default bogies use the asymmetric track supports");
            var surfaces=model.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>()
                .SelectMany(m=>Enumerable.Range(0,m.Mesh.GetSurfaceCount()).Select(m.GetActiveMaterial)).OfType<StandardMaterial3D>().ToArray();
            var paint=surfaces.Where(m=>m.ResourceName==definition.LiveryMaterial).ToArray();
            check(paint.Length>0 && paint.All(m=>m.AlbedoTexture==GD.Load<Texture2D>(definition.Liveries[0].Texture)),"Manual TGV UVs use the generated orange livery");
            check(surfaces.Where(m=>m.ResourceName=="glass-tinted").All(m=>m.AlbedoColor==new Color("263e49") && m.AlbedoTexture==null),"TGV glazing uses the game's glass material");
            check(surfaces.Where(m=>m.ResourceName=="metal-stainless").All(m=>m.Metallic==.75f),"TGV hardware uses shared game material settings");
            batches.Sync(new[]{visual});check(batches.BatchCount==3,"Imported TGV body and default bogies support production instancing");
            var reversed=PosedVehicleVisual.Straight(definition,new(10,0,20),Vector3.Back,-1);visual.Apply(reversed);
            check(front!=null && front.GlobalPosition.DistanceTo(reversed.Front)<.001f && rear!=null && rear.GlobalPosition.DistanceTo(reversed.Rear)<.001f,"Reversing the TGV preserves independent bogie alignment");
            await frame();
        }
        finally{batches.QueueFree();visual.QueueFree();await frame();}
    }
}
