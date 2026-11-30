using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace TransportSandbox;

public sealed record StabilizedVehiclePart(string Node, Vector3 Position);
public interface IVehicleTiltPath
{
    // Distances and tangent orientation are relative to the authored vehicle front.
    bool TrySample(double distance, out TrainSample sample);
}
public readonly record struct VehicleTiltRoutePath(TrainRoute Route, TrainPosition Position, double Offset, int Facing) : IVehicleTiltPath
{
    public bool TrySample(double distance, out TrainSample sample)
    {
        if (!Route.TryPreviewSample(Position, Offset + Facing * distance, out sample)) return false;
        sample = sample with { Tangent = sample.Tangent * Facing };
        return true;
    }
}
public sealed record VehicleTiltDefinition(double MaxAngle, double Rate, double PivotHeight,
    double Compensation, IReadOnlyList<StabilizedVehiclePart> StabilizedParts)
{
    public static VehicleTiltDefinition Read(JsonElement data)
    {
        double angle = data.GetProperty("maxAngleRadians").GetDouble();
        double rate = data.GetProperty("rateRadiansPerSecond").GetDouble();
        double height = data.GetProperty("pivotHeight").GetDouble();
        double compensation = data.TryGetProperty("compensation", out var c) ? c.GetDouble() : 1;
        if (!double.IsFinite(angle) || angle <= 0 || angle > Math.PI / 4 || !double.IsFinite(rate) || rate <= 0
            || !double.IsFinite(height) || height < 0 || !double.IsFinite(compensation) || compensation <= 0 || compensation > 1)
            throw new ArgumentException("Invalid vehicle tilt configuration.");
        var parts = new List<StabilizedVehiclePart>();
        if (data.TryGetProperty("stabilizedParts", out var items)) foreach (var item in items.EnumerateArray())
        {
            string node = item.GetProperty("node").GetString()!;
            Vector3 position = JsonData.Vector(item.GetProperty("position"));
            if (string.IsNullOrWhiteSpace(node) || !position.IsFinite() || parts.Exists(p => p.Node == node))
                throw new ArgumentException("Stabilized tilt parts require unique names and finite positions.");
            parts.Add(new(node, position));
        }
        return new(angle, rate, height, compensation, parts);
    }
}

/// <summary>Pure SI-unit visual suspension calculation; support points and track alignment never roll.</summary>
public static class VehicleTilt
{
    public static double Target(VehicleDefinition definition, VehiclePose pose, double speed)
    {
        if (definition.Tilt is not { } config || !double.IsFinite(speed)) return 0;
        return Target(config, pose.Front, pose.Rear, pose.FrontDirection, pose.RearDirection, speed);
    }
    private static double Target(VehicleTiltDefinition config, Vector3 frontPoint, Vector3 rearPoint, Vector3 frontDirection, Vector3 rearDirection, double speed)
    {
        // Double intermediates avoid tiny float normalization errors creating curvature.
        double fx = frontDirection.X, fz = frontDirection.Z, rx = rearDirection.X, rz = rearDirection.Z;
        double dx = frontPoint.X - rearPoint.X, dz = frontPoint.Z - rearPoint.Z;
        double chord = Math.Sqrt(dx * dx + dz * dz);
        if (chord < .01 || fx * fx + fz * fz < .5 || rx * rx + rz * rz < .5) return 0;
        // Signed turn from rear to front in the vehicle's own forward direction.
        // Positive local Z roll moves the roof towards local -X (the inside of this turn).
        double turn = Math.Atan2(rx * fz - rz * fx, rx * fx + rz * fz);
        double curvature = 2 * Math.Sin(turn / 2) / chord;
        return Math.Clamp(Math.Atan(speed * speed * curvature / TrainPhysics.Gravity) * config.Compensation,
            -config.MaxAngle, config.MaxAngle);
    }
    /// <summary>Preview the selected path and lead the actuator by half its slew time.
    /// This centres a left/right transition around the curve inflection instead of
    /// holding the previous curve's lean after crossing it. No route decisions occur.</summary>
    public static double PreviewTarget<T>(VehicleDefinition definition, VehiclePose pose, double signedSpeed, T path)
        where T : struct, IVehicleTiltPath
    {
        if (definition.Tilt is not { } config || !double.IsFinite(signedSpeed) || Math.Abs(signedSpeed) < .05) return 0;
        double horizon = Math.Clamp(config.MaxAngle / config.Rate, .15, 4);
        int steps = Math.Clamp((int)Math.Ceiling(horizon / .15), 1, 32);
        double interval = horizon / steps;
        Span<double> targets = stackalloc double[33];
        int count = 0;
        for (int i = 0; i <= steps; i++)
        {
            double ahead = signedSpeed * (i * interval);
            if (!path.TrySample(ahead - 2, out var rear) || !path.TrySample(ahead + 2, out var front)) break;
            targets[count++] = Target(config, front.Point, rear.Point, front.Tangent, rear.Tangent, signedSpeed);
        }
        if (count == 0) return Target(definition, pose, signedSpeed);
        double planned = targets[count - 1];
        // Twice the physical rate starts a reversal half a slew-time early, so a
        // sharp S-bend crosses level at its inflection rather than leaning outward.
        double allowance = 2 * config.Rate * interval;
        for (int i = count - 2; i >= 0; i--)
            planned = Math.Clamp(targets[i], planned - allowance, planned + allowance);
        return planned;
    }
    public static VehiclePose Update(VehicleDefinition definition, VehiclePose pose, double speed,
        VehiclePose? previous = null, double dt = double.PositiveInfinity, double? targetAngle = null)
    {
        if (definition.Tilt is not { } config) return pose;
        double target = targetAngle ?? Target(definition, pose, speed);
        double angle = previous == null || double.IsPositiveInfinity(dt) ? target
            : previous.BodyRoll + Math.Clamp(target - previous.BodyRoll, -config.Rate * Math.Max(0, dt), config.Rate * Math.Max(0, dt));
        return angle == pose.BodyRoll ? pose : pose with { BodyRoll = angle };
    }
    public static Transform3D BodyTransform(VehicleDefinition definition, VehiclePose pose)
    {
        var rail = pose.Basis;
        if (definition.Tilt is not { } config || pose.BodyRoll == 0) return new(rail, pose.BodyCenter);
        var rolled = rail * new Basis(Vector3.Back, (float)pose.BodyRoll);
        var pivot = new Vector3(0, (float)config.PivotHeight, 0);
        return new(rolled, pose.BodyCenter + rail * pivot - rolled * pivot);
    }
}
