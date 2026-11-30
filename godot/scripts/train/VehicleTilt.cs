using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace TransportSandbox;

public sealed record StabilizedVehiclePart(string Node, Vector3 Position);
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
        var front = new Vector2(pose.FrontDirection.X, pose.FrontDirection.Z).Normalized();
        var rear = new Vector2(pose.RearDirection.X, pose.RearDirection.Z).Normalized();
        double chord = new Vector2(pose.Front.X - pose.Rear.X, pose.Front.Z - pose.Rear.Z).Length();
        if (chord < .01 || front.LengthSquared() < .5 || rear.LengthSquared() < .5) return 0;
        // Signed turn from rear to front in the vehicle's own forward direction.
        // Positive local Z roll moves the roof towards local -X (the inside of this turn).
        double turn = Math.Atan2(rear.X * front.Y - rear.Y * front.X, rear.Dot(front));
        double curvature = 2 * Math.Sin(turn / 2) / chord;
        return Math.Clamp(Math.Atan(speed * speed * curvature / TrainPhysics.Gravity) * config.Compensation,
            -config.MaxAngle, config.MaxAngle);
    }
    public static VehiclePose Update(VehicleDefinition definition, VehiclePose pose, double speed,
        VehiclePose? previous = null, double dt = double.PositiveInfinity)
    {
        if (definition.Tilt is not { } config) return pose;
        double target = Target(definition, pose, speed);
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
