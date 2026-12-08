using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace TransportSandbox;

/// <summary>A fixed pool of shadowless lights; batched emissive lamps remain visible outside the pool.</summary>
public partial class TownLighting : Node3D
{
    public const int MaximumLights = 8;
    public const float FullDistance = 60, EndDistance = 220;
    public WorldSpace Space = null!;
    public Func<IEnumerable<TownStreetLamps>> Sources = () => Enumerable.Empty<TownStreetLamps>();
    public Func<IEnumerable<Camera3D>> Cameras = () => Enumerable.Empty<Camera3D>();
    public Func<float> Night = () => 0;
    private readonly record struct Key(string Town, long X, long Z);
    private sealed record Candidate(Key Key, TrackVector Position, float Distance);
    private sealed class Slot
    {
        public Candidate? Binding;
        public readonly SpotLight3D Light = new() { Visible = false, ShadowEnabled = false, LightColor = new("ffdfa3"),
            LightEnergy = 0, SpotRange = 22, SpotAngle = 65, SpotAttenuation = 1.3f, RotationDegrees = new(-90, 0, 0) };
    }
    private readonly Slot[] _slots = Enumerable.Range(0, MaximumLights).Select(_ => new Slot()).ToArray();
    private readonly Dictionary<Key, Candidate> _wanted = new();
    private readonly List<Vector3> _eyes = new();
    private double _refresh;
    internal IEnumerable<SpotLight3D> ActiveLights => _slots.Select(s => s.Light).Where(l => l.Visible);
    public static float Darkness(float daylight) => 1 - Mathf.SmoothStep(.12f, .55f, daylight);
    public static float DistanceFade(float distance) => 1 - Mathf.SmoothStep(FullDistance, EndDistance, distance);
    public override void _Ready()
    {
        ProcessPriority = 150; // Read the final camera pose after following/panning and origin rebasing.
        foreach (var slot in _slots) AddChild(slot.Light);
        Space.Rebased += Rebase;
    }
    private void Select(float night)
    {
        _wanted.Clear();
        if (night <= .001f || _eyes.Count == 0) return;
        var candidates = new Dictionary<Key, Candidate>();
        foreach (var source in Sources())
        {
            if (!IsInstanceValid(source) || !source.IsInsideTree() || !source.IsVisibleInTree()) continue;
            foreach (var eye in _eyes) foreach (var lamp in source.Nearby(eye, EndDistance))
            {
                var key = new Key(source.TownId, (long)Math.Round(lamp.World.X * 100), (long)Math.Round(lamp.World.Z * 100));
                float distance = Space.ToLocal(lamp.World).DistanceTo(eye);
                if (!candidates.TryGetValue(key, out var prior) || distance < prior.Distance) candidates[key] = new(key, lamp.World, distance);
            }
        }
        var held = _slots.Where(s => s.Binding != null).Select(s => s.Binding!.Key).ToHashSet();
        foreach (var candidate in candidates.Values.OrderBy(c => c.Distance * (held.Contains(c.Key) ? .85f : 1)).Take(MaximumLights))
            _wanted[candidate.Key] = candidate;
    }
    public override void _Process(double delta)
    {
        float dt = (float)Math.Clamp(delta, 0, .25), night = Math.Clamp(Night(), 0, 1);
        _eyes.Clear(); foreach (var camera in Cameras()) if (IsInstanceValid(camera) && camera.IsInsideTree()) _eyes.Add(camera.GlobalPosition);
        _refresh -= dt;
        if (_refresh <= 0) { Select(night); _refresh = .15; }
        foreach (var slot in _slots)
        {
            float target = 0;
            if (slot.Binding is { } binding && _wanted.TryGetValue(binding.Key, out var selected))
            {
                slot.Binding = selected;
                slot.Light.GlobalPosition = Space.ToLocal(selected.Position);
                float distance = _eyes.Select(eye => eye.DistanceTo(slot.Light.GlobalPosition)).DefaultIfEmpty(EndDistance).Min();
                target = night * DistanceFade(distance) * 2.8f;
            }
            slot.Light.LightEnergy = Mathf.Lerp(slot.Light.LightEnergy, target, 1 - MathF.Exp(-dt * 8));
            if (target == 0 && slot.Light.LightEnergy < .005f) { slot.Light.LightEnergy = 0; slot.Light.Visible = false; slot.Binding = null; }
        }
        foreach (var candidate in _wanted.Values)
        {
            if (_slots.Any(s => s.Binding?.Key == candidate.Key)) continue;
            var free = _slots.FirstOrDefault(s => s.Binding == null);
            if (free == null) break;
            free.Binding = candidate; free.Light.GlobalPosition = Space.ToLocal(candidate.Position); free.Light.Visible = true;
        }
    }
    private void Rebase(TrackVector shift)
    {
        foreach (var slot in _slots) if (slot.Binding != null)
        { slot.Light.GlobalPosition = Space.ToLocal(slot.Binding.Position); slot.Light.ResetPhysicsInterpolation(); }
        _refresh = 0;
    }
    public override void _ExitTree() => Space.Rebased -= Rebase;
}
