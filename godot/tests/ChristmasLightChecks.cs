using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

/// <summary>Light path contracts, body-space attachment, and repeatable catalog preview captures.</summary>
public static class ChristmasLightChecks
{
    private readonly record struct Triangle(Vector3 A,Vector3 B,Vector3 C,Vector3 Min,Vector3 Max);
    public static async Task Run(Action<bool,string> check,Node parent,Func<Task> frame)
    {
        var catalog=VehicleCatalog.Load();
        var source=JsonNode.Parse(JsonData.Read("res://assets/vehicles/catalog.json").EnumerateArray().First(v=>v.GetProperty("id").GetString()=="flatcar").GetRawText())!;
        source["christmasLights"]=JsonNode.Parse("[{\"points\":[[0,1,0]]},{\"points\":[[0,2,0],[0,2,2.4],[0,2,2.4],[2.4,2,2.4]]}]");
        var example=new VehicleDefinition(JsonSerializer.SerializeToElement(source));
        var bulbs=ChristmasDecorations.VehicleBulbs(example.ChristmasLights);
        check(bulbs.Count==6 && bulbs[0].Position==new Vector3(0,1,0),"Singleton paths emit one bulb; connected segments share endpoints and ignore repeated points");
        check(bulbs.Count(b=>b.Position.IsEqualApprox(new(0,2,2.4f)))==1 && bulbs[^1].Position.IsEqualApprox(new(2.4f,2,2.4f)),
            "Polyline corners and final endpoints remain exact");
        source["christmasLights"]=JsonNode.Parse("[{\"points\":[[0,0,0],[0,0,3]],\"spacing\":0.5}]");
        check(ChristmasDecorations.VehicleBulbs(new VehicleDefinition(JsonSerializer.SerializeToElement(source)).ChristmasLights).Count==7,
            "A path can override the shared bulb spacing");
        foreach(string invalid in new[]{"[{\"points\":[]}]","[{\"points\":[[0,0]]}]","[{\"points\":[[0,0,0]],\"spacing\":0}]"})
        {
            source["christmasLights"]=JsonNode.Parse(invalid);bool rejected=false;
            try { _=new VehicleDefinition(JsonSerializer.SerializeToElement(source)); } catch(ArgumentException) { rejected=true; }
            check(rejected,"Malformed light path metadata is rejected");
        }
        source.AsObject().Remove("christmasLights");
        check(new VehicleDefinition(JsonSerializer.SerializeToElement(source)).ChristmasLights.Count==0,"Omitted light paths leave vehicles undecorated");
        string directory=ProjectSettings.GlobalizePath("res://.godot/christmas-light-previews");System.IO.Directory.CreateDirectory(directory);
        var stage=new Node3D();parent.AddChild(stage);
        var reports=new List<object>();int imageIndex=0;Image? sheet=null;
        try
        {
            WorldLighting.AddTo(stage);
            stage.GetChildren().OfType<WorldEnvironment>().Single().Environment.BackgroundColor=new("152131");
            stage.GetChildren().OfType<WorldEnvironment>().Single().Environment.AmbientLightEnergy=.35f;
            stage.GetChildren().OfType<DirectionalLight3D>().Single().LightEnergy=.7f;
            var camera=new Camera3D { Current=true,Projection=Camera3D.ProjectionType.Orthogonal };stage.AddChild(camera);
            stage.AddChild(new MeshInstance3D { Mesh=new PlaneMesh { Size=new(120,120) },Position=new(0,-.03f,0),
                MaterialOverride=new StandardMaterial3D { AlbedoColor=new("424b55") } });
            var overlay=new CanvasLayer();stage.AddChild(overlay);
            var caption=new Label { Position=new(18,14) };caption.AddThemeFontSizeOverride("font_size",30);overlay.AddChild(caption);
            RenderingServer.GlobalShaderParameterSet("winter_enabled",1f);
            foreach(var definition in catalog.Definitions)
            foreach(int gauge in definition.Models.Keys)
            {
                var visual=new PosedVehicleVisual(definition,gauge);stage.AddChild(visual);
                visual.Apply(PosedVehicleVisual.Straight(definition,Vector3.Zero,Vector3.Back));
                ChristmasDecorations.DecorateVehicle(visual);ChristmasDecorations.DecorateVehicle(visual);
                void Audit(VehicleDefinition part,string prefix)
                {
                    check(part.Sections.Count>0 || part.ChristmasLights.Count>0,part.Id+": catalog provides explicit light paths");
                    var body=visual.Vehicle.Model.FindChild(prefix+"body",true,false) as Node3D;
                    if(body!=null && part.ChristmasLights.Count>0)
                    {
                        var batch=body.GetNode<ChristmasLightBatch>("ChristmasLights");batch.Visible=true;
                        check(body.GetChildren().OfType<ChristmasLightBatch>().Count()==1,part.Id+": decorating repeatedly keeps one body batch");
                        var triangles=new List<Triangle>();
                        foreach(var mesh in body.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>())
                        {
                            var transform=body.GlobalTransform.AffineInverse()*mesh.GlobalTransform;
                            var faces=mesh.Mesh.GetFaces();
                            for(int i=0;i<faces.Length;i+=3)
                            {
                                var a=transform*faces[i];var b=transform*faces[i+1];var c=transform*faces[i+2];
                                if((b-a).Cross(c-a).LengthSquared()<1e-12f)continue;
                                triangles.Add(new(a,b,c,a.Min(b).Min(c),a.Max(b).Max(c)));
                            }
                        }
                        var samples=new List<object>();float worst=0;
                        foreach(var bulb in ChristmasDecorations.VehicleBulbs(part.ChristmasLights))
                        {
                            float best=float.PositiveInfinity;Vector3 nearest=default;
                            foreach(var triangle in triangles)
                            {
                                var clamped=bulb.Position.Clamp(triangle.Min,triangle.Max);
                                if(clamped.DistanceSquaredTo(bulb.Position)>best)continue;
                                var candidate=Closest(bulb.Position,triangle.A,triangle.B,triangle.C);float distance=candidate.DistanceSquaredTo(bulb.Position);
                                if(distance<best) { best=distance;nearest=candidate; }
                            }
                            float gap=MathF.Sqrt(best);worst=Math.Max(worst,gap);
                            samples.Add(new { position=new[]{bulb.Position.X,bulb.Position.Y,bulb.Position.Z},gap,nearest=new[]{nearest.X,nearest.Y,nearest.Z} });
                        }
                        reports.Add(new { id=part.Id,gauge,worst,samples });
                        check(worst<=.12f,$"{part.Id}/{gauge}: light centers stay within 12 cm of the body surface (largest gap {worst:F3} m)");
                    }
                    for(int i=0;i<part.Sections.Count;i++)Audit(part.Sections[i].Definition,$"{prefix}section_{i}_");
                }
                Audit(definition,"");
                caption.Text=$"{definition.Id} / {gauge} mm";
                camera.Size=(float)Math.Max(7,definition.Length*.65);
                camera.Position=new(-35,11,18);camera.LookAt(new(0,2,0));
                await frame();await frame();
                if(DisplayServer.GetName()!="headless")
                {
                    await parent.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var image=parent.GetViewport().GetTexture().GetImage();image.SavePng(System.IO.Path.Combine(directory,$"{definition.Id}-{gauge}.png"));
                    image.Resize(400,250);
                    sheet??=Image.CreateEmpty(1600,750,false,image.GetFormat());
                    sheet.BlitRect(image,new Rect2I(0,0,400,250),new((imageIndex%4)*400,((imageIndex%12)/4)*250));
                    imageIndex++;
                    if(imageIndex%12==0) { sheet.SavePng(System.IO.Path.Combine(directory,$"sheet-{(imageIndex-1)/12}.png"));sheet.Dispose();sheet=null; }
                }
                visual.Free();
            }
            sheet?.SavePng(System.IO.Path.Combine(directory,$"sheet-{imageIndex/12}.png"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(directory,"audit.json"),JsonSerializer.Serialize(reports));
            GD.Print($"Christmas light previews and surface distances: {directory}");
        }
        finally { sheet?.Dispose();stage.Free();RenderingServer.GlobalShaderParameterSet("winter_enabled",0f); }
    }
    private static Vector3 Closest(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
    {
        var ab=b-a;var ac=c-a;var ap=p-a;float d1=ab.Dot(ap),d2=ac.Dot(ap);if(d1<=0&&d2<=0)return a;
        var bp=p-b;float d3=ab.Dot(bp),d4=ac.Dot(bp);if(d3>=0&&d4<=d3)return b;
        float vc=d1*d4-d3*d2;if(vc<=0&&d1>=0&&d3<=0)return a+ab*(d1/(d1-d3));
        var cp=p-c;float d5=ab.Dot(cp),d6=ac.Dot(cp);if(d6>=0&&d5<=d6)return c;
        float vb=d5*d2-d1*d6;if(vb<=0&&d2>=0&&d6<=0)return a+ac*(d2/(d2-d6));
        float va=d3*d6-d5*d4;if(va<=0&&(d4-d3)>=0&&(d5-d6)>=0)return b+(c-b)*((d4-d3)/((d4-d3)+(d5-d6)));
        float inv=1/(va+vb+vc);return a+ab*(vb*inv)+ac*(vc*inv);
    }
}
