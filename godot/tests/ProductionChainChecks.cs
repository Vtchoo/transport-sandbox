using Godot;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class ProductionChainChecks
{
    private static IndustryState Site(string id, string type, int station) => new() { Id = id, Type = type, Position = new(0, 10, station * 1000 + 50) };
    private static StationPolyline Platform(int id) => new(id, new[] { new TrackVector(0, 0, id * 1000), new TrackVector(0, 0, id * 1000 + 100) });
    private static void Chain(Action<bool, string> check)
    {
        var catalog = IndustryCatalog.Load(); var vehicles = VehicleCatalog.Load(); var sim = new IndustrySimulation(catalog);
        string[] types = { "coal-mine", "iron-mine", "quarry", "steel-mill", "cement-works", "construction-materials-plant", "town" };
        for (int i = 0; i < types.Length; i++) sim.Add(Site(types[i], types[i], i + 1));
        sim.SetPlatforms(Enumerable.Range(1, 7).Select(Platform).ToArray());
        check(sim.Connections.All(p => p.Value.Count == 1), "Each stage has its own station catchment");
        var town = sim.Industries["town"];
        sim.Advance(300); check(town.Population == 200, "Town does not gain residents without construction materials");
        var builder = new TrainBuilder();
        void Ship(string cargo, double quantity, int from, int to, string wagon)
        {
            var train = builder.Create(); var car = builder.Add(train, vehicles.Get(wagon)); builder.AssignCargo(train.Id, car.Id, cargo);
            for (int i = 0; i < 4000 && (train.Items[0].Cargo?.Quantity ?? 0) < quantity - 1e-8; i++)
            { sim.Service(train, from, .5, _ => true); sim.Advance(.5); }
            check(Math.Abs((train.Items[0].Cargo?.Quantity ?? 0) - quantity) < 1e-8, $"{wagon} loads {quantity} units of {cargo} at station {from}");
            sim.EndVisit(train.Id);
            for (int i = 0; i < 4000 && train.Items[0].Cargo != null; i++) { sim.Service(train, to, .5, _ => true); sim.Advance(.5); }
            check(train.Items[0].Cargo == null, $"{cargo} unloads at stage {to}"); sim.EndVisit(train.Id);
        }
        Ship("coal", 35, 1, 4, "open-hopper"); Ship("iron-ore", 70, 2, 4, "open-hopper");
        Ship("coal", 20, 1, 5, "open-hopper"); Ship("stone", 70, 3, 5, "open-hopper");
        Ship("steel", 24, 4, 6, "flatcar"); Ship("cement", 48, 5, 6, "covered-hopper"); Ship("stone", 48, 3, 6, "open-hopper");
        Ship("construction-materials", 60, 6, 7, "flatcar");
        sim.Advance(120);
        double consumed = IndustrySimulation.Stock(town.Consumed, "construction-materials");
        double stored = IndustrySimulation.Stock(town.Inputs, "construction-materials") + IndustrySimulation.Stock(sim.Stations[7].Inbound, "construction-materials");
        check(town.Population > 200 && town.Town!.ResidentialCapacity >= town.Population, "Delivered construction materials grow population within actual housing capacity");
        check(Math.Abs(stored + consumed - 60) < 1e-7 && Math.Abs((town.Population - 200 + town.ConstructionProgress) * .5 - consumed) < 1e-7,
            "Town storage, consumption and resident construction progress account for all delivered material");
        var encoded = JsonSerializer.Serialize(town.Copy()); var restored = JsonSerializer.Deserialize<IndustryState>(encoded)!;
        check(restored.Population == town.Population && restored.ConstructionProgress == town.ConstructionProgress && restored.Consumed.SequenceEqual(town.Consumed), "Town growth and material accounting survive saves");
        var ordered = builder.Create(); ordered.Orders.Add(TrainOrderKind.Station, 7); ordered.Orders.Add(TrainOrderKind.Empty); ordered.Orders.Add(TrainOrderKind.Wait, seconds: 15);
        var copied = new TrainOrders(); copied.Append(ordered.Orders.Copy().Items);
        check(copied.Items.Select(o => o.Kind).SequenceEqual(ordered.Orders.Items.Select(o => o.Kind)), "Copy/paste preserves wait-until-empty orders with other route commands");
    }
    private static void Handling(Action<bool, string> check)
    {
        var catalog = IndustryCatalog.Load(); var vehicles = VehicleCatalog.Load();
        foreach (string mode in new[] { "finite", "locomotion" })
        {
            var sim = new IndustrySimulation(catalog, mode); var mill = Site("mill", "steel-mill", 1); sim.Add(mill); sim.SetPlatforms(new[] { Platform(1) });
            mill.Inputs["iron-ore"] = 1000; mill.Inputs["coal"] = 500; mill.Outputs["steel"] = 500; sim.Stations[1].Outbound["steel"] = 1000;
            var builder = new TrainBuilder(); var train = builder.Create(); var car = builder.Add(train, vehicles.Get("open-hopper")); builder.SetCargo(train.Id, car.Id, new("iron-ore", 70));
            sim.Service(train, 1, 100, _ => true);
            check(mode == "finite" ? train.Items[0].Cargo?.Quantity == 70 && sim.ServiceMessages.ContainsKey(train.Id) : train.Items[0].Cargo == null,
                mode + " implements its selected full-destination unloading behavior");
            if (mode == "locomotion") check(sim.Stations[1].Discarded["iron-ore"] == 70 && sim.Stations[1].Delivered["iron-ore"] == 70 && sim.Stations[1].Inbound["iron-ore"] == 0,
                "Locomotion-style overflow is accounted without growing station queues");
        }
        check(JsonSerializer.Deserialize<WorldSettings>("{\"Seed\":\"old\"}")!.CargoHandling == "finite", "Old saved settings retain finite storage");
        var settings = new WorldSettings(CargoHandling: "locomotion");
        check(JsonSerializer.Deserialize<WorldSettings>(JsonSerializer.Serialize(settings))!.CargoHandling == "locomotion", "Chosen unloading mode survives a settings save roundtrip");
        var a = IndustryGeneration.Generate(new("production-town-seed", 400, 2), 0, 0);
        var b = IndustryGeneration.Generate(new("production-town-seed", 400, 2), 0, 0);
        check(a.Select(i => (i.Id, i.Position, i.Name)).SequenceEqual(b.Select(i => (i.Id, i.Position, i.Name))) && a.Any(i => i.Type == "town"), "Town sites and names are deterministic with the world seed");
    }
    public static async Task Run(Action<bool, string> check, Func<Task> frame, Node parent)
    {
        Chain(check); Handling(check);
        var catalog = VehicleCatalog.Load();
        foreach (string id in new[] { "flatcar", "covered-hopper" })
        {
            var definition = catalog.Get(id); var visual = new PosedVehicleVisual(definition, 1435); parent.AddChild(visual);
            check(!definition.AiCreated && new[] { "body", "bogie_0", "bogie_1" }.All(n => visual.Vehicle.Model.GetNodeOrNull<Node3D>(n) != null), id + " is always available and exposes the normal body/bogie parts");
            visual.Apply(PosedVehicleVisual.Straight(definition, Vector3.Zero, Vector3.Back));
            if (id == "flatcar") { visual.Vehicle.CargoFill!.SetLoad(new("steel", 60)); check(visual.Vehicle.CargoFill.FillHeight == 1, "Steel load appears on the flatcar"); }
            visual.QueueFree();
        }
        var ui = new MenuUI { SettingsFile = "res://.godot/production-menu.cfg" }; parent.AddChild(ui);
        check(ui.ChosenSettings().CargoHandling == "locomotion", "Recommended new games default to always accepting deliveries");
        ui.Custom.ButtonPressed = true; ui.CargoHandling.Select(1);
        check(ui.ChosenSettings().CargoHandling == "finite", "Advanced setup can select finite storage");
        ui.Free(); await frame();
    }
}
