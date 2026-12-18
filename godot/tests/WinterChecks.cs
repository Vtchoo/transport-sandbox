using Godot;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class WinterChecks
{
    public static async Task Run(Action<bool,string> check, Node parent, Func<Task> frame)
    {
        WinterRailTransitionChecks.Run(check, parent);
        var catalog = VehicleCatalog.Load();
        var launch = SnowPlowParticles.LaunchVelocity(Vector3.Forward,20,4,3);
        check(Math.Abs(launch.Dot(Vector3.Forward)-20)<.001f && launch.Y==3,
            "Plowed snow inherits the complete forward train speed plus independent outward/upward spray");
        var slowed = SnowPlowParticles.AdvanceVelocity(launch,.5f);
        check(slowed.Dot(Vector3.Forward)>0 && slowed.Dot(Vector3.Forward)<launch.Dot(Vector3.Forward)/2,
            "Air resistance slows airborne snow after emission");
        var plume = new SnowPlowParticles { Emitting=true, Forward=Vector3.Forward, TrainSpeed=20 };
        parent.AddChild(plume); plume.SetProcess(false); plume._Process(.1);
        check(plume.Multimesh.VisibleInstanceCount==90,"Dense plowing emits 900 particles per second within a bounded pool");
        var particlePosition = plume.ParticlePosition(0);
        float particleAge = plume.ParticleAge(0);
        plume.Rebase(new(512, 0, -512));
        check(plume.ActiveCount == 90 && plume.Multimesh.VisibleInstanceCount == 90
            && plume.ParticlePosition(0).IsEqualApprox(particlePosition - new Vector3(512, 0, -512))
            && plume.ParticleAge(0) == particleAge,
            "Origin rebasing preserves live plow particles and their ages");
        plume.QueueFree();
        var forest = Enumerable.Range(0,100).Select(i => new TreeData(i*5,0,0,14,3,(float)((i+.5)*Math.Tau/100),1)).ToArray();
        check(forest.Count(ChristmasDecorations.IsNaturalChristmasTree)==3,
            "Three percent of the seeded conifer yaw range selects stable Christmas tree variants");
        check(!ChristmasDecorations.IsNaturalChristmasTree(forest[0] with { Species=0 }),
            "Natural Christmas decorations select conifers rather than deciduous trees");
        var naturalTrees = TreeScenery.Create(forest);
        parent.AddChild(naturalTrees);
        check(naturalTrees.GetChildren().OfType<MultiMeshInstance3D>().Single(n=>n.Name=="ChristmasLights").Multimesh.InstanceCount==3*48,
            "Naturally spawned Christmas trees carry batched static lights");
        naturalTrees.QueueFree(); await frame();
        var logistics = new IndustrySimulation(IndustryCatalog.Load());
        var factory = new IndustryState { Id = "factory", Type = "santas-factory", Position = new(0,10,0) };
        var town = new IndustryState { Id = "town", Type = "town", Position = new(2000,10,0) };
        logistics.Add(factory); logistics.Add(town);
        logistics.SetPlatforms(new[] {
            new StationPolyline(1, new[] {new TrackVector(0,10,-50),new TrackVector(0,10,50)}),
            new StationPolyline(2, new[] {new TrackVector(2000,10,-50),new TrackVector(2000,10,50)}) });
        logistics.Advance(10);
        var train = new TrainConsist { Id = 1 };
        train.Items.Add(new(1,catalog.Get("flatcar")));
        logistics.Service(train,1,2,_=>true);
        check(train.Items[0].Cargo is { Type: CargoTypes.GiftsId, Quantity: > 0 }, "Factory gifts load onto compatible flatcars");
        double loaded = train.Items[0].Cargo!.Quantity;
        logistics.EndVisit(1);
        logistics.Service(train,2,2,_=>true);
        logistics.Advance(200);
        check(IndustrySimulation.Stock(town.Consumed,CargoTypes.GiftsId) == loaded, "Gifts travel through station storage and are delivered to towns");
        town.Population = 6000;
        double previouslyConsumed = IndustrySimulation.Stock(town.Consumed,CargoTypes.GiftsId);
        town.Inputs[CargoTypes.GiftsId] = 100;
        int populationWithoutMaterials = town.Population;
        logistics.Advance(200);
        check(IndustrySimulation.Stock(town.Inputs,CargoTypes.GiftsId) == 0
            && IndustrySimulation.Stock(town.Consumed,CargoTypes.GiftsId) == previouslyConsumed + 100
            && town.Population == populationWithoutMaterials,
            "Towns above the former population cap consume gifts without construction materials or population growth");
        town.Inputs[CargoTypes.ConstructionMaterialsId] = 10;
        town.Inputs[CargoTypes.GiftsId] = 100;
        logistics.Advance(2);
        check(town.Population > populationWithoutMaterials
            && IndustrySimulation.Stock(town.Inputs, CargoTypes.GiftsId) < 100,
            "Construction-driven growth above 5,000 residents and Christmas gift consumption work together");
        town.Town = new();
        logistics.GrowTown = (_, _) => false;
        town.Inputs[CargoTypes.ConstructionMaterialsId] = 10;
        town.Inputs[CargoTypes.GiftsId] = 100;
        int blockedPopulation = town.Population;
        previouslyConsumed = IndustrySimulation.Stock(town.Consumed, CargoTypes.GiftsId);
        logistics.Advance(200);
        check(town.Population == blockedPopulation
            && IndustrySimulation.Stock(town.Inputs, CargoTypes.ConstructionMaterialsId) == 0
            && IndustrySimulation.Stock(town.Inputs, CargoTypes.GiftsId) == 0
            && IndustrySimulation.Stock(town.Consumed, CargoTypes.GiftsId) == previouslyConsumed + 100,
            "Blocked housing allows construction materials and gifts to be consumed without adding residents");
        check(catalog.Definitions.Where(v=>v.Id.Contains("baggage")).All(v=>v.Cargo!.Accepts(CargoTypes.GiftsId)), "Baggage cars accept gifts");
        var game = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>();
        game.MenuPresetOverride=0;
        game.MenuSettingsFile="res://.godot/winter-menu-check.cfg";
        game.HudSettingsFile="res://.godot/winter-hud-check.cfg";
        parent.AddChild(game);
        game.StartWithSettings(new WorldSettings(Christmas:true));
        game.SetProcess(false); game.World.SetProcess(false); game.Trains.SetProcess(false);
        game.Industries.SetProcess(false); game.Camera.SetProcess(false); game.Winter.SetProcess(false);
        var center=game.Camera.Target;
        center.Y=(float)game.Generator.HeightWorld(center.X,center.Z)+1;
        var a=game.TrackNetwork.AddNode(center-new Vector3(0,0,150));
        var b=game.TrackNetwork.AddNode(center+new Vector3(0,0,150));
        var edge=game.TrackNetwork.ConnectNodes(a,b)!;
        game.TrackNetwork.NotifyChanged(); game.TrackRenderer._Process(0);
        var moving=game.Trains.Builder.Create();
        game.Trains.Builder.Add(moving,catalog.Get("ge-dash9"));
        game.Trains.Builder.Add(moving,catalog.Get("flatcar"));
        moving.Items[1]=moving.Items[1] with { Cargo=new(CargoTypes.GiftsId,1500) };
        var position=new TrainPosition(edge.Id,.5);
        var poses=game.Trains.Placement.Poses(moving,position);
        var visuals=moving.Items.Select(item=>new PosedVehicleVisual(item.Definition,1435)).ToArray();
        for(int i=0;i<visuals.Length;i++) {game.Trains.AddChild(visuals[i]);visuals[i].Apply(poses[i]);visuals[i].Vehicle.CargoFill?.SetLoad(moving.Items[i].Cargo);}
        moving.Speed=8;moving.Placed=true;
        game.Trains.Parked.Add(new ParkedTrain { Id=moving.Id,Position=position,Poses=poses,Visuals=visuals,Supported=true });
        game.Camera.Position=center+new Vector3(-30,16,50);game.Camera.LookAt(center+Vector3.Up*3);
        var ground=new MeshInstance3D { Mesh=new PlaneMesh { Size=new(800,800) }, Position=center-Vector3.Up,
            MaterialOverride=new ShaderMaterial { Shader=GD.Load<Shader>("res://shaders/terrain.gdshader") } };
        game.AddChild(ground);
        var workshop=IndustryGeometry.Create("santas-factory");workshop.Position=center+new Vector3(65,0,-30);game.AddChild(workshop);
        game.Winter.State.Hour=15;game.Winter.State.DayNight=false;game.Winter.State.Weather=2;
        game.Winter._Process(.2);
        var snowfallEmitter = game.Winter.Snowfall.Current;
        var snowAnchor = snowfallEmitter.GlobalPosition;
        var originBefore = game.Camera.Space.Origin;
        game.Camera.Space.Rebase(originBefore + new TrackVector(512, 0, 512));
        check(ReferenceEquals(snowfallEmitter, game.Winter.Snowfall.Current)
            && snowfallEmitter.GlobalPosition.IsEqualApprox(snowAnchor - new Vector3(512, 0, 512)),
            "Gameplay origin changes translate the existing snowfall emitter instead of restarting it");
        game.Camera.Space.Rebase(originBefore);
        var rail=game.TrackRenderer.Holders[edge.Id].GetChildren().OfType<WinterRail>().Single();
        rail.Upload();
        int uploads = rail.UploadCount;
        rail.Clear(.5); rail.Upload();
        check(rail.UploadCount == uploads, "Already cleared snow does not upload its texture again");
        rail.Accumulate(.00001f); rail.Upload();
        check(rail.UploadCount == uploads, "Sub-byte snow accumulation preserves precision without uploading an unchanged texture");
        rail.Accumulate(.01f); rail.Upload();
        check(rail.UploadCount == uploads + 1, "Visible snow accumulation uploads a changed R8 mask");
        // The headless dummy renderer retains the initial texture instead of updated pixels.
        if (DisplayServer.GetName() != "headless")
        using (var reference = Image.CreateEmpty(1, 1, false, Image.Format.R8))
        using (var uploaded = ((ImageTexture)((ShaderMaterial)rail.MaterialOverride).GetShaderParameter("coverage").AsGodotObject()).GetImage())
        {
            int centerPixel = (int)Math.Round((rail.Capture().Length - 1) * .5);
            reference.SetPixel(0, 0, new(rail.Capture()[centerPixel], 0, 0));
            check(uploaded.GetPixel(centerPixel, 0) == reference.GetPixel(0, 0),
                $"Bulk snow-mask upload preserves Godot's original R8 pixel conversion: value={rail.Capture()[centerPixel]}, actual={uploaded.GetPixel(centerPixel, 0)}, expected={reference.GetPixel(0, 0)}");
        }
        rail.Clear(.5); rail.Upload();
        check(!rail.Clear(.5),"A moving train clears the snow underneath its occupied track");
        double beyondNose = .5 + (moving.Length/2 + 2)/300;
        double beyondTail = .5 - (moving.Length/2 + 2)/300;
        var clearedMask = rail.Capture();
        check(clearedMask[(int)Math.Round(beyondNose*(clearedMask.Length-1))]>.08f
            && clearedMask[(int)Math.Round(beyondTail*(clearedMask.Length-1))]>.08f,
            "Snow clearing stays beneath the train instead of reaching beyond either end");
        check(rail.Clear(.9),"Untouched rails retain snow away from the train");
        rail.Accumulate(1);check(rail.Clear(.5),"Snow accumulates again on cleared rail during a storm");
        check(visuals[0].Vehicle.Model.FindChildren("ChristmasLights","MultiMeshInstance3D",true,false).Count>0,"Imported vehicle bodies carry colored static bulbs");
        game.Winter.PlantTree();
        var saved=game.CaptureGame();
        var saveOptions = new JsonSerializerOptions { IncludeFields = true };
        var restored=JsonSerializer.Deserialize<GameSave>(JsonSerializer.Serialize(saved,saveOptions),saveOptions)!;
        WorldSaveStore.Validate(restored);
        check(restored.Environment!.RailSnow.ContainsKey(edge.Id),"Cleared rail snow is included in world saves");
        check(restored.Settings.Christmas && restored.Environment!.Enabled && restored.Environment.Trees.Count==1,
            "Christmas preference, environment and planted trees round trip with the world save");
        check(!JsonSerializer.Deserialize<GameSave>("{}")!.Settings.Christmas,"Legacy saves remain opt-in");
        game.Winter.State.Hour=23;game.Winter.State.DayNight=true;
        game.Winter._Process(.25);
        check(game.Winter.State.Hour>23,"The day/night clock advances using game time");
        game.Winter.SetEnabled(false);
        check(game.GetTree().GetNodesInGroup("christmas_lights").OfType<Node3D>().All(n=>!n.Visible),"Disabling Christmas hides decorations immediately");
        game.Winter.SetEnabled(true);game.Winter._Process(.2);
        if(DisplayServer.GetName()!="headless")
        {
            foreach(double hour in new[]{15.0,23.0})
            {
                game.Winter.State.Hour=hour;game.Winter._Process(.2);
                for(int i=0;i<10;i++) await frame();
                await parent.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=parent.GetViewport().GetTexture().GetImage();
                image.SavePng($"res://.godot/christmas-{hour:0}.png");
            }
        }
        game.QueueFree();await frame();await frame();
    }
}
