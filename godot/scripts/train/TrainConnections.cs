using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace TransportSandbox;

/// <summary>Connection interfaces, gap ownership and rigid bodies sharing one track support.</summary>
public static class TrainConnections
{
    public static VehicleConnection Port(TrainItem item, bool front) => front == (item.Facing > 0)
        ? item.Definition.FrontConnection : item.Definition.RearConnection;
    public static bool Compatible(TrainItem a, TrainItem b)
    {
        var left = Port(a, false); var right = Port(b, true);
        return left.Type == right.Type && left.SharedBogie == right.SharedBogie && Math.Abs(left.Gap - right.Gap) < 1e-9;
    }
    public static bool Shared(TrainItem a, TrainItem b) => Compatible(a, b) && Port(a, false).SharedBogie;
    public static bool HasShared(IReadOnlyList<TrainItem> items)
    {
        for (int i = 1; i < items.Count; i++) if (Shared(items[i - 1], items[i])) return true;
        return false;
    }
    public static double Gap(TrainItem a, TrainItem b) => Compatible(a, b) ? Port(a, false).Gap : ConsistVisual.CouplerGap;
    public static bool Valid(IReadOnlyList<TrainItem> items)
    {
        for (int i = 1; i < items.Count; i++) if (!Compatible(items[i - 1], items[i])) return false;
        return true;
    }
    public static void Validate(IReadOnlyList<TrainItem> items)
    {
        if (!Valid(items)) throw new InvalidOperationException("These vehicle ends have incompatible connections. Flip the vehicle or choose a compatible coach.");
    }
    public static TrainItem? Insertion(IReadOnlyList<TrainItem> items, TrainItem item, int at)
    {
        if (at < 0 || at > items.Count) return null;
        foreach (int facing in new[] { item.Facing, -item.Facing })
        {
            var candidate = item with { Facing = facing };
            if ((at == 0 || Compatible(items[at - 1], candidate)) && (at == items.Count || Compatible(candidate, items[at]))) return candidate;
        }
        return null;
    }
    public static double Length(IReadOnlyList<TrainItem> items)
    {
        double length = 0;
        for (int i = 0; i < items.Count; i++) length += items[i].Definition.Length + (i > 0 ? Gap(items[i - 1], items[i]) : 0);
        return length;
    }
    public static double[] Offsets(IReadOnlyList<TrainItem> items)
    {
        var offsets = new double[items.Count]; double front = Length(items) / 2;
        for (int i = 0; i < items.Count; i++)
        {
            offsets[i] = front - items[i].Definition.Length / 2;
            front -= items[i].Definition.Length + (i + 1 < items.Count ? Gap(items[i], items[i + 1]) : 0);
        }
        return offsets;
    }
    public static VehiclePose[] Straight(IReadOnlyList<TrainItem> items, Vector3 center, Vector3 direction)
    {
        var offsets = Offsets(items);
        var poses = items.Select((item, i) => PosedVehicleVisual.Straight(item.Definition, center + direction * (float)offsets[i], direction, item.Facing)).ToArray();
        Resolve(items, offsets, poses, d => new(center + direction * (float)d, direction, default));
        return poses;
    }

    // Arc-distance sampling alone shortens the support chord on a curve. Anchor the
    // head support, find the next support at the authored rigid distance, and reuse
    // that exact sample for the next body. Calculations touch no scene objects.
    public static void Resolve(IReadOnlyList<TrainItem> items, double[] offsets, VehiclePose[] poses, Func<double, TrainSample> sample)
    {
        TrainSample? previous = null; double previousOffset = 0;
        for (int i = 0; i < items.Count; i++)
        {
            var item = items[i]; var definition = item.Definition;
            bool joinsFront = i > 0 && Shared(items[i - 1], item);
            bool joinsRear = i + 1 < items.Count && Shared(item, items[i + 1]);
            if (!joinsFront && !joinsRear) { previous = null; continue; }
            var supports = definition.BodySupports ?? new RigidSupports(definition.BogieCenters / 2, -definition.BogieCenters / 2);
            double frontStation = item.Facing > 0 ? supports.Front : -supports.Rear;
            double supportLength = supports.Front - supports.Rear;
            double anchorOffset = joinsFront && previous != null ? previousOffset : offsets[i] + frontStation;
            var anchor = joinsFront && previous != null ? previous.Value : sample(anchorOffset);
            double low = supportLength, high = supportLength * 1.25;
            var rear = sample(anchorOffset - low);
            if (rear.Point.DistanceTo(anchor.Point) < supportLength - .0001)
            {
                if (sample(anchorOffset - high).Point.DistanceTo(anchor.Point) < supportLength)
                    throw new InvalidOperationException("This curve is too tight for the articulated vehicle's support spacing.");
                for (int step = 0; step < 16; step++)
                {
                    double middle = (low + high) / 2;
                    if (sample(anchorOffset - middle).Point.DistanceTo(anchor.Point) < supportLength) low = middle;
                    else high = middle;
                }
                low = (low + high) / 2; rear = sample(anchorOffset - low);
            }
            var frontLocal = item.Facing > 0 ? anchor : rear;
            var rearLocal = item.Facing > 0 ? rear : anchor;
            var direction = (frontLocal.Point - rearLocal.Point).Normalized();
            var origin = frontLocal.Point - direction * (float)supports.Front;
            bool frontVisible = !(joinsFront && item.Facing > 0);
            bool rearVisible = !(joinsFront && item.Facing < 0);
            poses[i] = poses[i] with { Front = frontLocal.Point, Rear = rearLocal.Point,
                FrontDirection = frontLocal.Tangent * item.Facing, RearDirection = rearLocal.Tangent * item.Facing,
                BodyOrigin = origin, FrontBogieVisible = frontVisible, RearBogieVisible = rearVisible };
            previous = rear; previousOffset = anchorOffset - low;
        }
    }
}
