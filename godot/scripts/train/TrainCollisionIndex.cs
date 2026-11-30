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
    /// <summary>Conservative rejection only; candidates still use the original point envelope.</summary>
    public bool MayBlock(TrackCurve curve, double width, int ignoreTrain)
    {
        var bounds = curve.Bounds;
        float radius = (float)(width / 2) + .01f;
        int x0 = Cell((float)bounds.Min.X - radius), x1 = Cell((float)bounds.Max.X + radius);
        int z0 = Cell((float)bounds.Min.Z - radius), z1 = Cell((float)bounds.Max.Z + radius);
        // Avoid an enormous empty-grid walk for unusual, very long splines.
        if (((long)x1 - x0 + 1) * ((long)z1 - z0 + 1) > 4096)
        {
            for (int i = 0; i < _count; i++)
            {
                var body = _bodies[i];
                if (body.Train != ignoreTrain && body.MinX <= x1 && body.MaxX >= x0
                    && body.MinZ <= z1 && body.MaxZ >= z0) return true;
            }
            return false;
        }
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++)
                if (_cells.TryGetValue((x, z), out var bodies))
                    foreach (var body in bodies) if (body.Train != ignoreTrain) return true;
        return false;
    }
    public double Clearance(TrainRoute route, TrainPosition position, int direction, double halfLength,
        double free, double width, int ignoreTrain)
    {
        int previousEdge = -1;
        bool mayBlock = true;
        for (double d = 0; d < free; d += 4)
        {
            var location = route.LocateOnCurve(position, direction * (halfLength + d));
            if (location.Position.Edge != previousEdge)
            {
                previousEdge = location.Position.Edge;
                mayBlock = MayBlock(location.Curve, width, ignoreTrain);
            }
            if (!mayBlock)
            {
                double available = location.Curve.Length * (location.Position.Facing * direction > 0
                    ? 1 - location.Position.U : location.Position.U);
                // Skip only steps strictly inside this proven-clear curve. Keep
                // the original 4 m lattice and recheck the next edge against the
                // live index, including earlier trains' commits in this tick.
                d += Math.Floor(Math.Max(0, available - .00001) / 4) * 4;
                continue;
            }
            var point = location.Curve.PointAt(location.Position.U).Float();
            if (Blocked(point, width, ignoreTrain)) return Math.Min(free, Math.Max(0, d - 5));
        }
        return free;
    }
}
