using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class PolarExpressChecks
{
    public static async Task Run(Action<bool,string> check,Node parent,Func<Task> frame)
    {
        var catalog=VehicleCatalog.Load();
        var locomotive=catalog.Get(PolarExpressModels.Engine);
        check(locomotive.Sections.Count==2 && locomotive.Physics.PowerW>0,"Polar Express includes a powered Berkshire and independently posed tender");
        check(locomotive.RunningGearWheelRadius==.8763 && locomotive.Exhausts.Count==1,"Driver circumference and steam exhaust are configured");
        var stage=new Node3D(); parent.AddChild(stage);
        try
        {
            WorldLighting.AddTo(stage);
            var camera=new Camera3D { Position=new(-75,32,90),Current=true,Fov=48 };stage.AddChild(camera);camera.LookAt(new(0,2,0));
            stage.AddChild(new MeshInstance3D { Mesh=new PlaneMesh { Size=new(240,240) },Position=new(0,-.03f,0),
                MaterialOverride=new StandardMaterial3D { AlbedoColor=new("b5bfc1") } });
            var builder=new TrainBuilder();var train=builder.Create(); builder.Add(train,locomotive);
            foreach(string id in PolarExpressCars.Ids) builder.Add(train,catalog.Get(id));
            var network=new TrackNetwork();
            var edge=network.ConnectNodes(network.AddNode(new(0,0,-180)),network.AddNode(new(0,0,180)))!;
            using var placement=new TrainPlacement(network);
            var poses=placement.Poses(train,new(edge.Id,.5));
            var visuals=new List<PosedVehicleVisual>();
            for(int i=0;i<train.Items.Count;i++)
            {
                var definition=train.Items[i].Definition;
                var visual=new PosedVehicleVisual(definition,1435);stage.AddChild(visual);visual.Apply(poses[i]);visuals.Add(visual);
                if(i==0)
                {
                    var engine=visual.Vehicle.Model.GetNode<Node3D>("section_0");
                    check(engine.FindChildren("motion_driver_*","Node3D",true,false).Count==8,"Berkshire has eight driving wheels");
                    check(engine.FindChildren("pilot-wheel-*","Node3D",true,false).Count==2
                        && engine.FindChildren("trailing-wheel-*","Node3D",true,false).Count==4,"Berkshire has the correct 2-8-4 wheel arrangement");
                    var tender=visual.Vehicle.Model.GetNode<Node3D>("section_1");
                    check(tender.FindChildren("tender-wheel-*","Node3D",true,false).Count==12,"Tender has two six-wheel trucks");
                    var wheel=engine.GetNode<Node3D>("section_0_body/motion_driver_1_0");
                    var rod=engine.GetNode<Node3D>("section_0_body/motion_coupling_rod_1");var initial=rod.Position;
                    visual.AdvanceRunningGear(Math.Tau*definition.RunningGearWheelRadius/4);
                    check(Math.Abs(wheel.Rotation.X-Mathf.Pi/2)<.01 && rod.Position.DistanceTo(initial)>.3,"Berkshire drivers and rods animate using gameplay distance");
                }
                else
                {
                    check(definition.Cargo!.Accepts("passengers") && definition.Physics.PowerW==0,definition.Id+" carries passengers without traction");
                    check(visual.Vehicle.Model.GetNodeOrNull("body")!=null && visual.Vehicle.Model.GetNodeOrNull("bogie_0")!=null,
                        definition.Id+" uses independently posed body and bogies");
                }
                check(visual.Vehicle.Model.FindChildren("*","MeshInstance3D",true,false).Cast<MeshInstance3D>().All(m=>m.Mesh is not TextMesh),"Lettering is baked for vehicle instancing");
            }
            var instances=new TrainInstances();stage.AddChild(instances);instances.Sync(visuals);
            check(instances.BatchCount>0,"Complete Polar Express formation uses gameplay batching");
            for(int i=0;i<6;i++) await frame();
            if(DisplayServer.GetName()!="headless")
            {
                await parent.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=parent.GetViewport().GetTexture().GetImage();image.SavePng("res://.godot/polar-express.png");
            }
        }
        finally { stage.Free(); }
        var menuDefinitions=ConsistDefinition.LoadMenuConsists();
        var polar=menuDefinitions.Single(d=>d.Id=="polar-express");
        var ordinary=menuDefinitions.First(d=>d.Id!="polar-express");
        var pair=new[]{polar,ordinary};
        var menu=new MenuDiorama { Preset=0,Definitions=pair,SoundSettings=new() { MasterVolume=0 } };
        parent.AddChild(menu);menu.SetProcess(false);menu.Smoke.SetProcess(false);
        try
        {
            check(menu.ChristmasScene && menu.Winter!=null,"An initial Polar Express selects the Christmas menu backdrop");
            check(menu.Winter!.Snowfall.Emitting && menu.Winter.Snowfall.Amount==1800,"Christmas menu has falling snow");
            check(menu.Track.Holders.Values.All(h=>h.GetChildren().OfType<WinterRail>().Any()),"Christmas menu has snowy station, approach and departure rails");
            check(menu.Winter.FindChildren("ChristmasTree*","Node3D",true,false).Count==3,"Christmas menu contains decorated trees");
            check(menu.GetChildren().OfType<DirectionalLight3D>().Single().LightEnergy<.3f
                && menu.GetChildren().OfType<WorldEnvironment>().Single().Environment.BackgroundMode==Godot.Environment.BGMode.Sky,
                "Christmas menu starts with nighttime lighting and the starry sky");
            menu.UpdateArrival(180);
            check(menu.Arrived,"Polar Express arrives and stops in its seasonal menu scene");
            var originalScenery=menu.Scenery;var originalWinter=menu.Winter;var cameraPosition=menu.Camera.Position;
            for(int i=0;i<10;i++)await frame();
            if(DisplayServer.GetName()!="headless")
            {
                await parent.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=parent.GetViewport().GetTexture().GetImage();image.SavePng("res://.godot/polar-express-menu.png");
            }
            menu.DispatchTrain();menu.UpdateArrival(1000);
            check(menu.Composition.Id==ordinary.Id && menu.ChristmasScene && ReferenceEquals(menu.Winter,originalWinter)
                && ReferenceEquals(menu.Scenery,originalScenery),"Seasonal backdrop stays fixed when another train is dispatched");
            menu.UpdateCamera(0,16.0/9);
            check(menu.Camera.Position.IsEqualApprox(cameraPosition),"Seasonal backdrop preserves menu camera framing");
        }
        finally { menu.Free(); }
        menu=new MenuDiorama { Preset=1,Definitions=pair,SoundSettings=new() { MasterVolume=0 } };
        parent.AddChild(menu);menu.SetProcess(false);menu.Smoke.SetProcess(false);
        try
        {
            menu.UpdateArrival(180);menu.DispatchTrain();menu.UpdateArrival(1000);
            check(menu.Composition.Id==polar.Id && !menu.ChristmasScene && menu.Winter==null,
                "Polar Express arriving later does not change a backdrop chosen by another first train");
            check(menu.GetChildren().OfType<DirectionalLight3D>().Single().LightEnergy>1,
                "A subsequent ordinary menu retains daylight after leaving the Christmas backdrop");
            menu.UpdateArrival(180);
            for(int i=0;i<6;i++)await frame();
            if(DisplayServer.GetName()!="headless")
            {
                await parent.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=parent.GetViewport().GetTexture().GetImage();image.SavePng("res://.godot/polar-express-menu-day.png");
            }
        }
        finally { menu.Free(); }
    }
}
