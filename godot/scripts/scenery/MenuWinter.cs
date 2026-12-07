using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>A seasonal backdrop chosen once on menu entry, retained when trains change.</summary>
public partial class MenuWinter : Node3D
{
    public MenuDiorama Diorama = null!;
    public CpuParticles3D Snowfall { get; private set; } = null!;
    private readonly Dictionary<int,WinterRail> _rails = new();
    private SnowPlowParticles _plow = null!;
    public override void _Ready()
    {
        Name = "ChristmasBackdrop";
        RenderingServer.GlobalShaderParameterSet("winter_enabled",1f);
        RenderingServer.GlobalShaderParameterSet("winter_snow",1f);
        RenderingServer.GlobalShaderParameterSet("winter_daylight",.02f);
        RenderingServer.GlobalShaderParameterSet("winter_sun",new Vector3(-.7f,.8f,-.4f).Normalized());
        var sun=Diorama.GetChildren().OfType<DirectionalLight3D>().Single();
        sun.LightEnergy=.18f; sun.LightColor=new(.63f,.72f,1);sun.ShadowEnabled=false;
        var environment=Diorama.GetChildren().OfType<WorldEnvironment>().Single().Environment;
        environment.AmbientLightEnergy=.22f;
        environment.BackgroundMode=Godot.Environment.BGMode.Sky;
        environment.Sky=new Sky { SkyMaterial=WorldLighting.GameplaySkyMaterial() };
        foreach(var (id,holder) in Diorama.Track.Holders)
        {
            var edge=Diorama.Network.Edges[id];
            var rail=new WinterRail(new TrackCurve(Diorama.Network.Controls(edge)),edge.Gauge/1000f);
            holder.AddChild(rail);_rails.Add(id,rail);
        }
        float front=(float)(Diorama.Train.Length/2);
        foreach(var offset in new[]{new Vector3(14,-.65f,front-12),new Vector3(-12,-.65f,front-30),new Vector3(17,-.65f,front-45)})
        {
            var tree=ChristmasDecorations.ChristmasTree(12);tree.Position=offset;AddChild(tree,true);
        }
        foreach(var lights in Diorama.FindChildren("*","MultiMeshInstance3D",true,false).OfType<ChristmasLightBatch>()) lights.Visible=true;
        Snowfall=WinterWorld.Particles(1800,10,.055f);
        Snowfall.Name="MenuSnowfall";
        Snowfall.EmissionShape=CpuParticles3D.EmissionShapeEnum.Box;
        Snowfall.EmissionBoxExtents=new(35,16,45);
        Snowfall.Direction=Vector3.Down;Snowfall.InitialVelocityMin=3;Snowfall.InitialVelocityMax=5;
        Snowfall.Gravity=new(.5f,-1,.25f);Snowfall.Preprocess=6;
        Snowfall.Position=Diorama.Camera.Position+Vector3.Up*13;
        AddChild(Snowfall);Snowfall.Emitting=true;
        _plow=new();AddChild(_plow);
        // A warm station pool helps retain the menu's readable train silhouette at night.
        AddChild(new OmniLight3D { Position=new(4,4,front-8),LightColor=new("ffce83"),LightEnergy=2,OmniRange=22,ShadowEnabled=false });
    }
    public void DecorateTrain()
    {
        foreach(var visual in Diorama.Train.PosedVehicles) ChristmasDecorations.DecorateVehicle(visual);
        foreach(var lights in Diorama.Train.FindChildren("*","MultiMeshInstance3D",true,false).OfType<ChristmasLightBatch>()) lights.Visible=true;
    }
    public override void _Process(double delta) => Snowfall.Position=Diorama.Camera.Position+Vector3.Up*13;
    public void UpdateSnow(TrainPlacement placement,TrainPosition position,double length,double speed)
    {
        bool cleared=false;
        for(double offset=-length/2+Math.Min(4,length/4);offset<=length/2-Math.Min(4,length/4);offset+=2)
        {
            var sample=placement.Sample(position,offset);
            if(_rails.TryGetValue(sample.Position.Edge,out var rail)) cleared|=rail.Clear(sample.Position.U);
        }
        foreach(var rail in _rails.Values)rail.Upload();
        var visual=Diorama.Train.PosedVehicles[0];var pose=visual.Pose!;
        var facing=(pose.Front-pose.Rear).Normalized()*(Diorama.Composition.Vehicles[0].Reversed?-1:1);
        _plow.SourcePosition=pose.Center+facing*(float)(visual.Definition.Length/2)+Vector3.Up*.3f;
        // A composition's nose is on the first rigid section, not its overall centre.
        if(pose.Sections.Length>0)
            _plow.SourcePosition=pose.Sections[0].BodyCenter+facing*(float)(visual.Definition.Sections[0].Definition.Length/2)+Vector3.Up*.3f;
        _plow.Forward=facing;_plow.TrainSpeed=(float)speed;_plow.Emitting=cleared&&speed>1;
    }
    public override void _ExitTree()
    {
        // Main removes the menu before creating the gameplay environment.
        RenderingServer.GlobalShaderParameterSet("winter_enabled",0f);
        RenderingServer.GlobalShaderParameterSet("winter_snow",0f);
        RenderingServer.GlobalShaderParameterSet("winter_daylight",1f);
        RenderingServer.GlobalShaderParameterSet("winter_sun",new Vector3(-.7f,.8f,-.4f).Normalized());
    }
}
