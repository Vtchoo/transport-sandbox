using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

// Direction is body-local in the catalog and world-space after posing the vehicle.
// LaunchSpeed is the idle exit speed in metres/second; effort adds the exhaust blast.
public sealed record ExhaustOutlet(Vector3 Position, bool Steam, double? IdleRate = null, double Effort = 0,
    Vector3? Direction = null, double? LaunchSpeed = null)
{
    public Vector3 EmissionDirection => Direction is { } direction && direction.IsFinite() && direction.LengthSquared() > .000001f
        ? direction.Normalized() : Vector3.Up;
}
public sealed class SmokeParticle
{
    public Vector3 Position, Velocity;
    public double Age, Life, Radius, Density, Shade, Growth, Phase;
    public bool Steam;
}
public partial class MenuSmoke : Node3D
{
    public readonly List<ExhaustOutlet> Outlets = new();
    public readonly List<SmokeParticle> Particles = new();
    public Camera3D Camera = null!;
    private readonly List<double> _carry = new();
    private readonly List<double> _effort = new();
    private readonly List<Vector3> _positions = new();
    private uint _sequence = 1;
    public void Rebase(Vector3 shift)
    {
        // Keep the already-uploaded mesh correct even if the camera rebases after our process tick.
        if (IsInstanceValid(_visual)) _visual.GlobalPosition -= shift;
        foreach (var particle in Particles) particle.Position -= shift;
        for (int i = 0; i < _positions.Count; i++) _positions[i] -= shift;
        for (int i = 0; i < Outlets.Count; i++) Outlets[i] = Outlets[i] with { Position = Outlets[i].Position - shift };
    }
    private MeshInstance3D _visual = null!;
    private double RandomValue()
    {
        _sequence = unchecked(_sequence * 1664525 + 1013904223);
        return _sequence / 4294967296.0;
    }
    public override void _Ready()
    {
        foreach (var outlet in Outlets)
            _carry.Add(0);
        _visual = new()
        {
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/menu_smoke.gdshader") },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(_visual);
    }
    public void Advance(double delta)
    {
        while (_carry.Count < Outlets.Count)
            _carry.Add(0);
        if (_carry.Count > Outlets.Count)
            _carry.RemoveRange(Outlets.Count, _carry.Count - Outlets.Count);
        while (_effort.Count < Outlets.Count) { _positions.Add(Outlets[_effort.Count].Position); _effort.Add(0); }
        if (_effort.Count > Outlets.Count) { _effort.RemoveRange(Outlets.Count, _effort.Count - Outlets.Count); _positions.RemoveRange(Outlets.Count, _positions.Count - Outlets.Count); }
        double dt = Math.Clamp(delta, 0, 0.1);
        for (int i = Particles.Count - 1; i >= 0; i--)
        {
            var p = Particles[i];
            p.Age += dt;
            if (p.Age >= p.Life)
            {
                Particles.RemoveAt(i);
                continue;
            }
            p.Velocity = new((float)(p.Velocity.X + (0.65 - p.Velocity.X) * dt * 0.6), (float)(p.Velocity.Y + (1.8 - p.Velocity.Y) * dt * 0.4), (float)(p.Velocity.Z + (0.25 - p.Velocity.Z) * dt * 0.6));
            p.Position += p.Velocity * (float)dt;
        }
        for (int i = 0; i < Outlets.Count; i++)
        {
            var outlet = Outlets[i];
            var position = outlet.Position;
            bool steam = outlet.Steam;
            _effort[i] += (Math.Clamp(outlet.Effort, 0, 1) - _effort[i]) * (1 - Math.Exp(-dt * 10));
            double effort = _effort[i];
            var velocity = (position - _positions[i]) / (float)Math.Max(dt, .001);
            if (velocity.LengthSquared() > 80 * 80) velocity = Vector3.Zero;
            _positions[i] = position;
            if (position.DistanceSquaredTo(Camera.GlobalPosition) >= 2500 * 2500)
            {
                _carry[i] = 0;
                continue;
            }
            // Keep per-locomotive outlet balancing (including Big Boy's two stacks),
            // but give every steam engine a continuous, substantial plume even at idle.
            double idleRate = (outlet.IdleRate ?? (steam ? 2.2 : 1.2)) * (steam ? 6 : 1);
            _carry[i] += dt * Math.Max(0, idleRate + effort * (steam ? 56 : 18));
            int amount = (int)Math.Floor(_carry[i]);
            _carry[i] -= amount;
            for (int puff = 0; puff < amount; puff++)
            {
                if (Particles.Count >= 256)
                    break;
                var p = new SmokeParticle { Position = position, Steam = steam };
                p.Position.X += (float)((RandomValue() - 0.5) * 0.14);
                p.Position.Z += (float)((RandomValue() - 0.5) * 0.14);
                p.Velocity = velocity * .12f;
                p.Velocity.X += (float)((RandomValue() - 0.5) * 0.5);
                // Launch away from the stack, then let the existing drag gradually
                // blend this momentum into the ambient wind and buoyant rise.
                double exitSpeed = Math.Max(0, outlet.LaunchSpeed ?? (steam ? 4.5 : 1));
                p.Velocity += outlet.EmissionDirection * (float)(exitSpeed + effort * (steam ? 6 : 1.8) + RandomValue() * .5);
                p.Velocity.Z += (float)((RandomValue() - 0.5) * 0.5);
                p.Life = (steam ? 4.2 : 2.4) + effort * (steam ? 1.2 : .7) + RandomValue() * (steam ? 1.6 : 1.2);
                p.Radius = (steam ? .28 : .12) + effort * (steam ? .16 : .09) + RandomValue() * (steam ? .16 : .1);
                p.Density = (steam ? .62 : .065) + effort * (steam ? .30 : .24);
                p.Shade = (steam ? .30 : .32) - effort * (steam ? .15 : .14);
                p.Growth = (steam ? .65 : .18) + effort * (steam ? .5 : .3);
                p.Phase = RandomValue() * Math.Tau;
                Particles.Add(p);
            }
        }
    }
    public override void _Process(double delta)
    {
        Advance(delta);
        Particles.Sort((a, b) => b.Position.DistanceSquaredTo(Camera.GlobalPosition).CompareTo(a.Position.DistanceSquaredTo(Camera.GlobalPosition)));
        if (Particles.Count == 0)
        {
            _visual.Hide();
            return;
        }
        _visual.Show();
        var point = Particles[0].Position;
        var anchor = new Vector3(Mathf.Floor(point.X / 128) * 128, 0, Mathf.Floor(point.Z / 128) * 128);
        var vertices = new Vector3[Particles.Count * 4];
        var uvs = new Vector2[vertices.Length];
        var appearances = new Vector2[vertices.Length];
        var colors = new Color[vertices.Length];
        var indices = new int[Particles.Count * 6];
        var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
        for (int index = 0; index < Particles.Count; index++)
        {
            var p = Particles[index];
            double age = p.Age / p.Life, size = p.Radius + p.Age * p.Growth;
            double depth = Math.Max(0.1, -(Camera.GlobalTransform.AffineInverse() * p.Position).Z), pixelScale = GetViewport().GetVisibleRect().Size.Y / Math.Tan(Camera.Fov * Math.PI / 360) / depth;
            // The previous close-camera cap made expanding steam puffs look tiny.
            size = Math.Min(size, (p.Steam ? 384 : 128) / pixelScale);
            double alpha = p.Density * Math.Min(1, p.Age / 0.1) * Math.Pow(1 - age, 1.6), shade = p.Shade + age * 0.25;
            int start = index * 4;
            for (int c = 0; c < 4; c++)
            {
                var corner = corners[c];
                vertices[start + c] = p.Position - anchor + Camera.GlobalBasis.X * corner.X * (float)size + Camera.GlobalBasis.Y * corner.Y * (float)size;
                uvs[start + c] = new(corner.X * 0.5f + 0.5f, -corner.Y * 0.5f + 0.5f);
                appearances[start + c] = new((float)(p.Phase + p.Age * 0.3), (float)alpha);
                colors[start + c] = new((float)shade, (float)shade, (float)shade);
            }
            int[] faces = { start, start + 2, start + 1, start + 1, start + 2, start + 3 };
            Array.Copy(faces, 0, indices, index * 6, 6);
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.TexUV2] = appearances;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        _visual.Mesh = mesh;
        _visual.CustomAabb = mesh.GetAabb();
        _visual.GlobalPosition = anchor;
    }
}
