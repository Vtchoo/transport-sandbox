using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public enum IndustryTab { Viewport, Production, Connections }

/// <summary>Tabbed industry presentation; all quantities come from the live simulation.</summary>
public sealed class IndustryWindow
{
    public GameWindow Window { get; }
    public IndustryTab Tab { get; private set; }
    public readonly Button[] Tabs;
    public readonly VBoxContainer Overview = new(), Production = new(), Connections = new();
    public readonly Label Status, ProductionDetails;
    public readonly SubViewport Viewport;
    public readonly Camera3D Camera;
    private readonly VBoxContainer _stations = new();
    private readonly Action<int> _openStation;
    private int[]? _connections;
    public event Action? Changed;
    public bool Viewing => Window.Visible && !Window.IsCollapsed && Tab == IndustryTab.Viewport;

    public IndustryWindow(GameWindow window, World3D world, Action goTo, Action<int> openStation)
    {
        Window = window; _openStation = openStation;
        var tabs = new HBoxContainer(); window.Body.AddChild(tabs);
        var group = new ButtonGroup();
        Tabs = new[] { TabButton("viewport", "Viewport", IndustryTab.Viewport), TabButton("industry", "Production", IndustryTab.Production), TabButton("station", "Connections", IndustryTab.Connections) };
        Button TabButton(string icon, string title, IndustryTab tab)
        {
            var button = new GameButton { ToggleMode = true, ButtonGroup = group };
            button.SetContent("", icon, title); tabs.AddChild(button); button.Pressed += () => Select(tab); return button;
        }
        window.Body.AddChild(Overview); window.Body.AddChild(Production); window.Body.AddChild(Connections);
        var container = new SubViewportContainer { Stretch = true, CustomMinimumSize = new(0, 195), MouseFilter = Control.MouseFilterEnum.Ignore };
        Overview.AddChild(container);
        Viewport = new() { Size = new(400, 220), World3D = world, HandleInputLocally = false, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled }; container.AddChild(Viewport);
        Camera = new() { Current = true, Fov = 42, Near = .1f, Far = 250 }; Viewport.AddChild(Camera);
        Status = Text(Overview);
        var tools = new HBoxContainer(); Overview.AddChild(tools);
        var go = new GameButton(); go.SetContent("Go to", "waypoint", "Move the world camera to this site"); tools.AddChild(go); go.Pressed += goTo;
        ProductionDetails = Text(Production);
        UiSkin.Label(Connections, "Connections:", 12); Connections.AddChild(_stations);
        window.StateChanged += UpdateViewport;
        Select(IndustryTab.Viewport);
    }
    private static Label Text(Node parent)
    {
        var label = UiSkin.Label(parent, "", 11); label.AutowrapMode = TextServer.AutowrapMode.WordSmart; return label;
    }
    public void Select(IndustryTab tab)
    {
        Tab = tab;
        Overview.Visible = tab == IndustryTab.Viewport;
        Production.Visible = tab == IndustryTab.Production;
        Connections.Visible = tab == IndustryTab.Connections;
        for (int i = 0; i < Tabs.Length; i++) Tabs[i].SetPressedNoSignal(i == (int)tab);
        UpdateViewport();
    }
    private void UpdateViewport()
    {
        Viewport.RenderTargetUpdateMode = Viewing ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        Changed?.Invoke();
    }
    public void Refresh(IndustrySimulation simulation, IndustryState industry)
    {
        var type = simulation.Catalog.Types[industry.Type];
        string Amount(string cargo, double value) => CargoTypes.Get(cargo).FormatQuantity(value);
        string Stock(string cargo, double quantity, double capacity) => $"{CargoTypes.Get(cargo).Name} {Amount(cargo, quantity)}/{CargoTypes.Get(cargo).FormatAmount(capacity)}";
        string Rates(IEnumerable<KeyValuePair<string, double>> rates)
        {
            var lines = rates.Select(c => $"{CargoTypes.Get(c.Key).Name} {CargoTypes.Get(c.Key).FormatAmount(c.Value * 60)}/min").ToArray();
            return lines.Length == 0 ? "None" : string.Join("\n", lines);
        }
        string Outputs(Dictionary<string, double> capacities, Dictionary<string, double> quantities) => string.Join("\n", capacities.Select(c => Stock(c.Key, IndustrySimulation.Stock(quantities, c.Key), c.Value)));
        var storage = type.InputStorage.Concat(type.OutputStorage).GroupBy(c => c.Key).Select(g =>
            Stock(g.Key, IndustrySimulation.Stock(industry.Inputs, g.Key) + IndustrySimulation.Stock(industry.Outputs, g.Key), g.Sum(c => c.Value))).ToArray();
        var consumes = type.Town is { } town
            ? new Dictionary<string, double> { [CargoTypes.ConstructionMaterialsId] = industry.Population * town.ConsumptionPerResidentPerSecond }
            : type.Inputs;
        ProductionDetails.Text = "Storage:\n" + (storage.Length > 0 ? string.Join("\n", storage) : "None")
            + (consumes.Count > 0 ? "\n\nConsumes:\n" + Rates(consumes) : "") + "\n\nProduces:\n" + Rates(type.Outputs);
        if (type.Town is { } definition)
        {
            var buildings = industry.Town?.Buildings ?? new();
            int Count(TownBuildingKind kind) => buildings.Count(b => b.Kind == kind);
            ProductionDetails.Text += $"\n\nPopulation: {industry.Population:N0} / {definition.MaximumPopulation:N0}"
                + $"\nHousing capacity: {industry.Town?.ResidentialCapacity ?? 0:N0}"
                + $"\nHouses: {Count(TownBuildingKind.House)} | Apartments: {Count(TownBuildingKind.Apartments)}"
                + $"\nShops: {Count(TownBuildingKind.Shop)} | Commercial: {Count(TownBuildingKind.Commercial)} | Mixed-use: {Count(TownBuildingKind.MixedUse)}"
                + $"\nFloors: {(buildings.Count > 0 ? buildings.Min(b => b.Floors) : 0)}-{(buildings.Count > 0 ? buildings.Max(b => b.Floors) : 0)}"
                + $"\nStreet segments: {industry.Town?.Roads.Count ?? 0}\nConstruction progress: {industry.ConstructionProgress:P0} toward the next resident"
                + $"\nMaterials consumed: {CargoTypes.ConstructionMaterials.FormatAmount(IndustrySimulation.Stock(industry.Consumed, CargoTypes.ConstructionMaterialsId))}";
            ProductionDetails.Text += $"\nGifts delivered: {IndustrySimulation.Stock(industry.Consumed, CargoTypes.GiftsId):N0}";
            Status.Text = industry.Population >= definition.MaximumPopulation ? "Population limit reached"
                : IndustrySimulation.Stock(industry.Inputs, CargoTypes.ConstructionMaterialsId) <= 0 ? "Waiting for construction materials"
                : (industry.Town?.ResidentialCapacity ?? 0) <= industry.Population ? "Waiting for building space" : "Growing";
        }
        else
        {
            bool waiting = type.Inputs.Any(c => IndustrySimulation.Stock(industry.Inputs, c.Key) < c.Value * .25);
            bool full = type.OutputStorage.Any(c => IndustrySimulation.Stock(industry.Outputs, c.Key) >= c.Value - 1e-8);
            Status.Text = waiting ? "Waiting for inputs" : full ? "Output storage full" : "Producing";
        }
        string output = type.OutputStorage.Count > 0 ? Outputs(type.OutputStorage, industry.Outputs) : Outputs(type.InputStorage, industry.Inputs);
        if (output.Length > 0) Status.Text += "\n" + output;
        var stations = simulation.Connections.Where(c => c.Value.Contains(industry.Id)).Select(c => c.Key).Order().ToArray();
        if (_connections == null || !_connections.SequenceEqual(stations))
        {
            _connections = stations;
            foreach (var child in _stations.GetChildren()) { _stations.RemoveChild(child); child.QueueFree(); }
            if (stations.Length == 0) UiSkin.Label(_stations, "None", 11);
            foreach (int id in stations)
            {
                var button = new GameButton(); button.SetContent($"Station {id}", "station", "Open station");
                _stations.AddChild(button); button.Pressed += () => _openStation(id);
            }
        }
    }
}
