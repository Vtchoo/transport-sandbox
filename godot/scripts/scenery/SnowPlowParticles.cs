using Godot;
using System;

namespace TransportSandbox;

/// <summary>Bounded, world-space snow spray with additive train velocity and aerodynamic drag.</summary>
public partial class SnowPlowParticles : MultiMeshInstance3D
{
    internal const int Capacity = 640;
    internal const float Drag = 2.2f;
    private const float Lifetime = .7f, Rate = 900;
    public bool Emitting;
    public Vector3 SourcePosition, Forward = Vector3.Forward;
    public float TrainSpeed;
    private readonly Vector3[] _positions = new Vector3[Capacity], _velocities = new Vector3[Capacity];
    private readonly float[] _ages = new float[Capacity], _sizes = new float[Capacity];
    private readonly RandomNumberGenerator _random = new();
    private int _count;
    private float _pending;
    internal int ActiveCount => _count;
    internal Vector3 ParticlePosition(int index) => GlobalPosition + _positions[index];
    internal float ParticleAge(int index) => _ages[index];
    public override void _Ready()
    {
        Name = "SnowPlow";
        _random.Randomize();
        var material = new StandardMaterial3D { AlbedoColor = new(.92f,.96f,1), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new SphereMesh { Radius = .1f, Height = .2f, RadialSegments = 4, Rings = 1, Material = material },
            InstanceCount = Capacity, VisibleInstanceCount = 0 };
        CastShadow = ShadowCastingSetting.Off;
    }
    internal static Vector3 LaunchVelocity(Vector3 forward, float speed, float sideways, float upwards)
        => forward.Normalized() * speed + forward.Cross(Vector3.Up).Normalized() * sideways + Vector3.Up * upwards;
    internal static Vector3 AdvanceVelocity(Vector3 velocity, float dt)
    {
        float decay = MathF.Exp(-Drag * dt);
        return velocity * decay + Vector3.Down * (7 * (1 - decay) / Drag);
    }
    public override void _Process(double delta)
    {
        // Keep live simulation coordinates near their emitter, independently of the floating origin.
        var anchor = new Vector3(Mathf.Floor(SourcePosition.X / 128) * 128, 0, Mathf.Floor(SourcePosition.Z / 128) * 128);
        var offset = GlobalPosition - anchor;
        for (int i = 0; i < _count; i++) _positions[i] += offset;
        GlobalPosition = anchor;
        float dt = (float)Math.Clamp(delta,0,.1);
        for (int i = _count - 1; i >= 0; i--)
        {
            _ages[i] += dt;
            if (_ages[i] >= Lifetime)
            {
                int last = --_count;
                _ages[i]=_ages[last]; _positions[i]=_positions[last]; _velocities[i]=_velocities[last]; _sizes[i]=_sizes[last];
                continue;
            }
            _velocities[i] = AdvanceVelocity(_velocities[i],dt);
            _positions[i] += _velocities[i] * dt;
        }
        if (Emitting)
        {
            _pending += Rate * dt;
            int births = (int)_pending; _pending -= births;
            for (int i=0; i<births && _count<Capacity; i++)
            {
                int index = _count++;
                float sideways = _random.RandfRange(2,6) * (_random.Randf()<.5 ? -1 : 1);
                _positions[index] = SourcePosition - anchor + Forward.Cross(Vector3.Up).Normalized() * _random.RandfRange(-.6f,.6f);
                _velocities[index] = LaunchVelocity(Forward,TrainSpeed * _random.RandfRange(1,1.5f),sideways,_random.RandfRange(2,5));
                _ages[index]=0; _sizes[index]=_random.RandfRange(.7f,1.4f);
            }
        }
        else _pending=0;
        var low = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var high = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
        for (int i=0; i<_count; i++)
        {
            float size = _sizes[i] * Math.Min(1,(Lifetime-_ages[i])/.15f);
            Multimesh.SetInstanceTransform(i,new(Basis.Identity.Scaled(Vector3.One*size),_positions[i]));
            var radius = Vector3.One * (.1f * size);
            low = low.Min(_positions[i] - radius); high = high.Max(_positions[i] + radius);
        }
        if (_count > 0) CustomAabb = Multimesh.CustomAabb = new(low, high - low);
        Multimesh.VisibleInstanceCount=_count;
    }
    public void Rebase(Vector3 shift)
    {
        SourcePosition -= shift;
        GlobalPosition -= shift;
    }
    public void Restart() { _count=0; _pending=0; if (Multimesh!=null) Multimesh.VisibleInstanceCount=0; }
    public override void _ExitTree() { Multimesh?.Dispose(); _random.Dispose(); }
}
