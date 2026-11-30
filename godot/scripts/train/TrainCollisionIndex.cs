using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Reusable broad phase for the existing point-versus-car braking envelope.</summary>
internal sealed class TrainCollisionIndex
{
    private const float CellSize = 64;
    private sealed class Body
    {
        public int Train, Car, MinX, MaxX, MinZ, MaxZ;
        public Vector3 Center;
        public Basis Inverse;
        public double Width, Height, HalfLength;
        public VehiclePose? Pose;
        public VehicleDefinition? Definition;
        public Aabb OverlapBounds;
        public int Visit;
    }
    private readonly Dictionary<(int X, int Z), List<Body>> _cells = new();
    private readonly Stack<List<Body>> _lists = new();
    private readonly List<Body> _bodies = new();
    private readonly Dictionary<int, (int Start, int Count)> _trains = new();
    private int _count;
    private int _visit;
    private static int Cell(float value) => (int)Math.Floor(value / CellSize);

    public void Begin()
    {
        foreach (var list in _cells.Values) { list.Clear(); _lists.Push(list); }
        _cells.Clear(); _trains.Clear(); _count = 0;
    }
    public void Add(TrainConsist train, VehiclePose[] poses)
    {
        _trains[train.Id] = (_count, poses.Length);
        for (int i = 0; i < poses.Length; i++)
        {
            if (_count == _bodies.Count) _bodies.Add(new Body());
            var body = _bodies[_count++]; body.Train = train.Id; body.Car = i;
            Set(body, train.Items[i].Definition, poses[i]); Insert(body);
        }
    }
    private static void Set(Body body, VehicleDefinition definition, VehiclePose pose)
    {
        if (ReferenceEquals(body.Pose, pose) && ReferenceEquals(body.Definition, definition)) return;
        body.Pose = pose; body.Definition = definition;
        var basis = pose.Basis;
        body.Center = pose.BodyCenter; body.Inverse = basis.Inverse();
        body.Width = definition.Width; body.Height = definition.Height; body.HalfLength = definition.Length / 2 + 5;
        var extent = basis.X.Abs() * (float)(body.Width / 2) + basis.Y.Abs() * (float)body.Height + basis.Z.Abs() * (float)body.HalfLength;
        body.OverlapBounds = Bounds(definition, pose);
        // Include a small tolerance so the broad phase remains conservative at float cell boundaries.
        body.MinX = Cell(Math.Min(body.Center.X - extent.X, body.OverlapBounds.Position.X) - .01f);
        body.MaxX = Cell(Math.Max(body.Center.X + extent.X, body.OverlapBounds.End.X) + .01f);
        body.MinZ = Cell(Math.Min(body.Center.Z - extent.Z, body.OverlapBounds.Position.Z) - .01f);
        body.MaxZ = Cell(Math.Max(body.Center.Z + extent.Z, body.OverlapBounds.End.Z) + .01f);
    }
    private static Aabb Bounds(VehicleDefinition definition, VehiclePose pose)
    {
        if (pose.Sections.Length > 0)
        {
            var bounds = Bounds(definition.Sections[0].Definition, pose.Sections[0]);
            for (int i = 1; i < pose.Sections.Length; i++) bounds = bounds.Merge(Bounds(definition.Sections[i].Definition, pose.Sections[i]));
            return bounds;
        }
        var forward = pose.Front - pose.Rear; forward.Y = 0; forward = forward.Normalized();
        var right = new Vector3(forward.Z, 0, -forward.X);
        var extent = forward.Abs() * (float)(definition.Length / 2) + right.Abs() * (float)(definition.Width / 2)
            + Vector3.Up * (float)definition.Height;
        return new(pose.BodyCenter - extent, extent * 2);
    }
    public bool Overlaps(TrainConsist train, VehiclePose[] poses, double margin = .08)
    {
        for (int i = 0; i < poses.Length; i++)
        {
            var definition = train.Items[i].Definition;
            var bounds = Bounds(definition, poses[i]).Grow((float)(2 * Math.Abs(margin) + .01));
            if (_visit == int.MaxValue) { foreach (var body in _bodies) body.Visit = 0; _visit = 0; }
            int visit = ++_visit;
            for (int x = Cell(bounds.Position.X); x <= Cell(bounds.End.X); x++)
                for (int z = Cell(bounds.Position.Z); z <= Cell(bounds.End.Z); z++)
                    if (_cells.TryGetValue((x, z), out var bodies))
                        foreach (var body in bodies)
                        {
                            if (body.Train == train.Id || body.Visit == visit) continue;
                            body.Visit = visit;
                            if (bounds.Intersects(body.OverlapBounds)
                                && TrainPlacement.Overlap(definition, poses[i], body.Definition!, body.Pose!, margin)) return true;
                        }
        }
        return false;
    }
    private void Insert(Body body)
    {
        for (int x = body.MinX; x <= body.MaxX; x++)
            for (int z = body.MinZ; z <= body.MaxZ; z++)
            {
                if (!_cells.TryGetValue((x, z), out var list)) _cells[(x, z)] = list = _lists.Count > 0 ? _lists.Pop() : new();
                list.Add(body);
            }
    }
    public void Update(TrainConsist train, VehiclePose[] poses)
    {
        // Train movement is applied sequentially: later trains see the new poses in this same substep.
        if (!_trains.TryGetValue(train.Id, out var range)) return;
        for (int i = range.Start; i < range.Start + range.Count; i++)
        {
            var body = _bodies[i];
            for (int x = body.MinX; x <= body.MaxX; x++)
                for (int z = body.MinZ; z <= body.MaxZ; z++) _cells[(x, z)].Remove(body);
            Set(body, train.Items[body.Car].Definition, poses[body.Car]); Insert(body);
        }
    }
    public bool Blocked(Vector3 point, double width, int ignoreTrain)
    {
        float radius = (float)(width / 2) + .01f;
        for (int x = Cell(point.X - radius); x <= Cell(point.X + radius); x++)
            for (int z = Cell(point.Z - radius); z <= Cell(point.Z + radius); z++)
                if (_cells.TryGetValue((x, z), out var bodies))
                    foreach (var body in bodies)
                    {
                        if (body.Train == ignoreTrain) continue;
                        var delta = body.Inverse * (point - body.Center);
                        if (Math.Abs(delta.X) < (body.Width + width) / 2 && Math.Abs(delta.Y) < body.Height && Math.Abs(delta.Z) < body.HalfLength) return true;
                    }
        return false;
    }
}
