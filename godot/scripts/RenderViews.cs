using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Rendering interest only. Never limits simulation, routing or occupancy.</summary>
public sealed class RenderViews
{
    public const uint MainLayer = 1, RemoteLayer = 1u << 19;
    private readonly Camera3D _camera;
    private readonly Func<float> _distance;
    private Vector3 _eye;
    private float _range;
    private int _revision;
    private sealed class Remote(Camera3D camera, Func<bool> active, Func<float> radius)
    {
        public readonly Camera3D Camera = camera;
        public readonly Func<bool> Active = active;
        public readonly Func<float> Radius = radius;
        public Vector3 Eye;
        public float Range;
        public bool Enabled;
    }
    private readonly List<Remote> _remote = new();
    public RenderViews(Camera3D camera, Func<float> distance)
    { _camera = camera; _distance = distance; Refresh(); }
    public int Refresh()
    {
        var eye = _camera.GlobalPosition; float range = _distance();
        bool changed = eye != _eye || range != _range;
        _eye = eye; _range = range;
        foreach (var view in _remote)
        {
            bool enabled = GodotObject.IsInstanceValid(view.Camera) && view.Active();
            var point = enabled ? view.Camera.GlobalPosition : default;
            float radius = enabled ? view.Radius() : 0;
            changed |= enabled != view.Enabled || point != view.Eye || radius != view.Range;
            view.Enabled = enabled; view.Eye = point; view.Range = radius;
        }
        if (changed) _revision++;
        return _revision;
    }
    public void Register(Camera3D view, Func<bool> active, Func<float>? radius = null)
    {
        _remote.RemoveAll(v => !GodotObject.IsInstanceValid(v.Camera));
        view.CullMask = MainLayer | RemoteLayer;
        _remote.Add(new(view, active, radius ?? (() => 100)));
    }
    private static float DistanceSquared(Aabb bounds, Vector3 point)
        => point.DistanceSquaredTo(point.Clamp(bounds.Position, bounds.End));
    public uint Layers(Vector3 center, float radius = 0)
        => Layers(new Aabb(center - Vector3.One * radius, Vector3.One * radius * 2));
    public uint Layers(Aabb bounds)
    {
        if (DistanceSquared(bounds, _eye) <= _range * _range) return MainLayer;
        foreach (var view in _remote)
            if (view.Enabled && DistanceSquared(bounds, view.Eye) <= view.Range * view.Range) return RemoteLayer;
        return 0;
    }
    public Vector3 NearestEye(Vector3 point)
    {
        var nearest = _eye; float best = nearest.DistanceSquaredTo(point);
        foreach (var view in _remote)
            if (view.Enabled)
            {
                var eye = view.Eye; float d = eye.DistanceSquaredTo(point);
                if (d < best) { nearest = eye; best = d; }
            }
        return nearest;
    }
    public static void SetLayers(Node root, uint layers)
    {
        if (root is VisualInstance3D visual) visual.Layers = layers;
        foreach (var child in root.GetChildren()) SetLayers(child, layers);
    }
}
