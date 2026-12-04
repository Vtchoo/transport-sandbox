using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

public sealed record TrainItem(int Id, VehicleDefinition Definition, int Facing = 1, string? Livery = null, CargoLoad? Cargo = null, string? CargoAssignment = null)
{
    public double MassKg => Definition.Physics.MassKg + (Cargo?.MassKg ?? 0);
    public VehiclePhysics Physics => Cargo == null ? Definition.Physics : Definition.Physics with { MassKg = MassKg };
}
public sealed class TrainConsist
{
    public int Id;
    public string Name = "";
    public List<TrainItem> Items = new();
    public bool Placed, Running;
    public double Speed;
    public int TravelDirection = 1;
    public TrainOrders Orders = new();
    public bool Stopped => !Running && double.IsFinite(Speed) && Math.Abs(Speed) <= .001;
    public TrainConsist Copy() => new() { Id = Id, Name = Name, Items = new(Items), Placed = Placed, Running = Running, Speed = Speed, TravelDirection = TravelDirection, Orders = Orders.Copy() };
    public double Length => TrainConnections.Length(Items);
    private TrainItem[] _offsetItems = Array.Empty<TrainItem>();
    private double[] _offsets = Array.Empty<double>();
    public double[] Offsets
    {
        get
        {
            bool changed = _offsetItems.Length != Items.Count;
            for (int i = 0; !changed && i < Items.Count; i++) changed = _offsetItems[i].Definition != Items[i].Definition || _offsetItems[i].Facing != Items[i].Facing;
            if (changed)
            {
                _offsetItems = Items.ToArray(); _offsets = TrainConnections.Offsets(Items);
            }
            return _offsets;
        }
    }
}
public sealed class TrainBuilder
{
    public readonly List<TrainConsist> Trains = new();
    public TrainConsist? Selected;
    private int _nextTrain = 1, _nextItem = 1;
    public int NextTrainId => _nextTrain;
    public int NextItemId => _nextItem;
    public void RestoreCounters(int nextTrain, int nextItem)
    { _nextTrain = Math.Max(_nextTrain, nextTrain); _nextItem = Math.Max(_nextItem, nextItem); }
    public static int[] Gauges(IEnumerable<VehicleDefinition> definitions)
    {
        var items = definitions.ToArray();
        return items.Length == 0 ? Array.Empty<int>() : items[0].Models.Keys.Order().Where(g => items.All(d => d.Models.ContainsKey(g))).ToArray();
    }
    public static void RequireStopped(TrainConsist train)
    {
        if (!train.Stopped) throw new InvalidOperationException("Train must be stopped first.");
    }
    public TrainConsist Create()
    {
        var train = new TrainConsist { Id = _nextTrain++, Name = $"Train {_nextTrain - 1}" };
        Trains.Add(train);
        return Selected = train;
    }
    public TrainConsist Get(int id) => Trains.FirstOrDefault(t => t.Id == id) ?? throw new InvalidOperationException("Choose an existing train.");
    public TrainConsist Duplicate(int id)
    {
        var source = Get(id);
        if (source.Items.Count == 0) throw new InvalidOperationException("Add vehicles before copying this train.");
        var copy = Create();
        copy.Items = source.Items.Select(item => item with { Id = _nextItem++, Cargo = null }).ToList();
        copy.Orders.Append(source.Orders.Items);
        return copy;
    }
    public TrainItem Add(TrainConsist train, VehicleDefinition definition, int? index = null)
    {
        RequireStopped(train);
        int at = index ?? train.Items.Count;
        if (at < 0 || at > train.Items.Count) throw new InvalidOperationException("Choose a valid insertion position.");
        if (Gauges(train.Items.Select(i => i.Definition).Append(definition)).Length == 0) throw new InvalidOperationException("These vehicles have no compatible gauge in common.");
        var item = TrainConnections.Insertion(train.Items, new TrainItem(_nextItem, definition, Livery: definition.ResolveLivery(null)), at)
            ?? throw new InvalidOperationException("This vehicle cannot connect at the selected position.");
        _nextItem++;
        train.Items.Insert(at, item);
        Selected = train;
        return item;
    }
    public bool Move(int sourceId, int itemId, int targetId, int index)
    {
        var source = Get(sourceId); var target = Get(targetId);
        RequireStopped(source); RequireStopped(target);
        int from = source.Items.FindIndex(i => i.Id == itemId);
        if (from < 0 || index < 0 || index > target.Items.Count) throw new InvalidOperationException("Choose a valid vehicle and insertion position.");
        if (source == target && (from == index || from + 1 == index)) return false;
        var item = source.Items[from];
        if (source != target && Gauges(target.Items.Select(i => i.Definition).Append(item.Definition)).Length == 0) throw new InvalidOperationException("These vehicles have no compatible gauge in common.");
        var sourceItems = source.Items.ToList(); sourceItems.RemoveAt(from);
        var targetItems = source == target ? sourceItems : target.Items.ToList();
        targetItems.Insert(source == target && from < index ? index - 1 : index, item);
        TrainConnections.Validate(targetItems);
        if (source != target) TrainConnections.Validate(sourceItems);
        source.Items = sourceItems; target.Items = targetItems;
        Selected = target;
        return true;
    }
    public void Remove(int trainId, int itemId)
    {
        var train = Get(trainId); RequireStopped(train);
        var remaining = train.Items.Where(i => i.Id != itemId).ToList();
        TrainConnections.Validate(remaining); train.Items = remaining; Selected = train;
    }
    public void Delete(int trainId)
    {
        var train=Get(trainId);RequireStopped(train);
        Trains.Remove(train);
        if(Selected==train)Selected=Trains.LastOrDefault();
    }
    public void Flip(int trainId, int itemId)
    {
        var train = Get(trainId); RequireStopped(train);
        int at = train.Items.FindIndex(i => i.Id == itemId);
        if (at >= 0)
        {
            var items = train.Items.ToList(); items[at] = items[at] with { Facing = -items[at].Facing };
            TrainConnections.Validate(items); train.Items = items;
        }
        Selected = train;
    }
    public void SetCargo(int trainId, int itemId, CargoLoad? load)
    {
        var train = Get(trainId);
        if (!double.IsFinite(train.Speed) || Math.Abs(train.Speed) > .001) throw new InvalidOperationException("Train must be stationary to transfer cargo.");
        int at = train.Items.FindIndex(i => i.Id == itemId);
        if (at < 0) throw new InvalidOperationException("Choose an existing vehicle.");
        var item = train.Items[at];
        if (load != null && item.Definition.Cargo == null) throw new InvalidOperationException("This vehicle cannot carry cargo.");
        item.Definition.Cargo?.Validate(load);
        train.Items[at] = item with { Cargo = load };
    }
    public void AssignCargo(int trainId, int itemId, string? type)
    {
        var train = Get(trainId); RequireStopped(train);
        int at = train.Items.FindIndex(i => i.Id == itemId);
        if (at < 0) throw new InvalidOperationException("Choose an existing vehicle.");
        var item = train.Items[at];
        if (type != null && item.Definition.Cargo?.Accepts(type) != true) throw new InvalidOperationException("This car cannot carry that cargo.");
        if (type != null && item.Cargo != null && item.Cargo.Type != type) throw new InvalidOperationException("Unload this car before changing its cargo assignment.");
        train.Items[at] = item with { CargoAssignment = type };
    }
    public void Merge(TrainConsist target, TrainConsist source, bool front, bool reverse)
    {
        if (target == source || source.Placed || !Trains.Contains(source) || !Trains.Contains(target)) throw new InvalidOperationException("Choose two different trains, with an unplaced incoming train.");
        RequireStopped(target); RequireStopped(source);
        var incoming = reverse ? source.Items.AsEnumerable().Reverse().Select(i => i with { Facing = -i.Facing }).ToList() : source.Items;
        var combined = front ? incoming.Concat(target.Items).ToList() : target.Items.Concat(incoming).ToList();
        if (Gauges(combined.Select(i => i.Definition)).Length == 0) throw new InvalidOperationException("These trains have no compatible gauge in common.");
        TrainConnections.Validate(combined);
        target.Items = combined;
        Trains.Remove(source); Selected = target;
    }
    public void Restore(IEnumerable<TrainConsist> trains, int? selected)
    {
        Trains.Clear(); Trains.AddRange(trains.Select(t => t.Copy()));
        Selected = Trains.FirstOrDefault(t => t.Id == selected);
        _nextTrain = Math.Max(_nextTrain, Trains.Select(t => t.Id + 1).DefaultIfEmpty(1).Max());
        _nextItem = Math.Max(_nextItem, Trains.SelectMany(t => t.Items).Select(i => i.Id + 1).DefaultIfEmpty(1).Max());
    }
}
