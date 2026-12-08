using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>World-anchored snow. Moving the emission region never moves or restarts existing flakes.</summary>
public partial class WorldSnowfall : Node3D
{
    private readonly List<(CpuParticles3D Node, double Remaining)> _retiring = new();
    private readonly Vector3[] _offsets = new Vector3[1024], _points = new Vector3[1024];
    internal CpuParticles3D Current { get; private set; } = null!;
    internal int EmitterCount => 1 + _retiring.Count;
    public Vector3 SourcePosition;
    private Vector3 _published;
    private int _amount = 1800;
    private bool _emitting;
    public int Amount
    {
        get => _amount;
        set { if (_amount == value) return; _amount = value; if (IsInstanceValid(Current)) Current.Amount = value; }
    }
    public bool Emitting
    {
        get => _emitting;
        set { _emitting = value; if (IsInstanceValid(Current)) Current.Emitting = value; }
    }
    public override void _Ready()
    {
        using var random = new RandomNumberGenerator { Seed = 20261225 };
        for (int i = 0; i < _offsets.Length; i++)
            _offsets[i] = new(random.RandfRange(-45, 45), random.RandfRange(-22, 22), random.RandfRange(-45, 45));
        CreateEmitter(6);
    }
    private void CreateEmitter(double preprocess)
    {
        Current = WinterWorld.Particles(_amount, 12, .055f);
        Current.Name = "Snowfall";
        Current.LocalCoords = true;
        Current.EmissionShape = CpuParticles3D.EmissionShapeEnum.Points;
        Current.Direction = Vector3.Down;
        Current.InitialVelocityMin = 3; Current.InitialVelocityMax = 5;
        Current.Gravity = new(.5f, -1, .25f);
        Current.Preprocess = preprocess;
        AddChild(Current);
        Current.GlobalPosition = new(Mathf.Floor(SourcePosition.X / 512) * 512,
            Mathf.Floor(SourcePosition.Y / 128) * 128, Mathf.Floor(SourcePosition.Z / 512) * 512);
        PublishSource();
        Current.Emitting = _emitting;
    }
    private void PublishSource()
    {
        var center = SourcePosition - Current.GlobalPosition;
        for (int i = 0; i < _points.Length; i++) _points[i] = center + _offsets[i];
        Current.EmissionPoints = _points;
        _published = SourcePosition;
    }
    public override void _Process(double delta)
    {
        // Retire an old anchor naturally on long journeys instead of accumulating large float coordinates.
        if (SourcePosition.DistanceSquaredTo(Current.GlobalPosition) > 768 * 768)
        {
            Current.Emitting = false;
            _retiring.Add((Current, Current.Lifetime));
            CreateEmitter(0);
        }
        else if (SourcePosition.DistanceSquaredTo(_published) >= .25f) PublishSource();
        for (int i = _retiring.Count - 1; i >= 0; i--)
        {
            var item = _retiring[i];
            item.Remaining -= Math.Clamp(delta, 0, .25);
            // Large teleports may leave obsolete clouds far outside the snow volume.
            if (item.Remaining <= 0 || (_retiring.Count > 2 && i == 0))
            { item.Node.QueueFree(); _retiring.RemoveAt(i); }
            else _retiring[i] = item;
        }
    }
    public void Rebase(Vector3 shift)
    {
        SourcePosition -= shift; _published -= shift;
        Current.GlobalPosition -= shift;
        foreach (var item in _retiring) item.Node.GlobalPosition -= shift;
    }
}
