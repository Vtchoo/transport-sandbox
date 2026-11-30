using Godot;
using System;
using System.Collections.Generic;

namespace TransportSandbox;

/// <summary>Shared signal meshes, grouped in stable 256 m cells for camera/shadow culling.</summary>
public partial class SignalInstances : Node3D
{
    private readonly record struct Key(ulong Mesh, ulong Material, int X, int Z, uint Layers, bool Shadow);
    private sealed class Batch(Mesh mesh, Material material, bool shadow)
    {
        public readonly List<Transform3D> Transforms = new();
        public readonly MultiMesh Multi = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh };
        public readonly MultiMeshInstance3D Node = new() { MaterialOverride = material,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
        public readonly Aabb Bounds = mesh.GetAabb();
        public Vector3 Origin;
    }
    private readonly Dictionary<Key, Batch> _batches = new();
    private readonly List<Key> _removed = new();
    internal int Uploads { get; private set; }
    internal int InstanceCount { get; private set; }

    public void Rebase(Vector3 shift)
    {
        foreach (var batch in _batches.Values) { batch.Origin -= shift; batch.Node.Position = batch.Origin; }
    }

    public void Sync(IEnumerable<SignalVisual> signals, WorldSpace space)
    {
        foreach (var batch in _batches.Values) batch.Transforms.Clear();
        InstanceCount = 0;
        foreach (var signal in signals)
        {
            uint layers = signal.RenderLayers ?? RenderViews.MainLayer;
            if (layers == 0) continue;
            var world = space.ToWorld(signal.Position);
            int x = (int)Math.Floor(world.X / 256), z = (int)Math.Floor(world.Z / 256);
            var origin = space.ToLocal(new TrackVector(x * 256.0, 0, z * 256.0));
            foreach (var part in signal.Parts)
            {
                if (part.GetParent() == signal.DirectionArrow && !signal.DirectionArrow.Visible) continue;
                bool shadow = part.CastShadow != GeometryInstance3D.ShadowCastingSetting.Off;
                var key = new Key(part.Mesh.GetInstanceId(), part.MaterialOverride.GetInstanceId(), x, z, layers, shadow);
                if (!_batches.TryGetValue(key, out var batch))
                {
                    _batches[key] = batch = new(part.Mesh, part.MaterialOverride, shadow);
                    batch.Node.Multimesh = batch.Multi; batch.Node.Layers = layers; AddChild(batch.Node);
                }
                batch.Origin = origin; batch.Node.Position = origin;
                var transform = part.GlobalTransform; transform.Origin -= origin;
                batch.Transforms.Add(transform); InstanceCount++;
            }
        }
        _removed.Clear();
        foreach (var (key, batch) in _batches)
        {
            int count = batch.Transforms.Count;
            if (count == 0) { _removed.Add(key); continue; }
            if (batch.Multi.InstanceCount != count) batch.Multi.InstanceCount = count;
            var bounds = batch.Transforms[0] * batch.Bounds;
            for (int i = 0; i < count; i++)
            {
                batch.Multi.SetInstanceTransform(i, batch.Transforms[i]);
                if (i > 0) bounds = bounds.Merge(batch.Transforms[i] * batch.Bounds);
            }
            // Publish synchronously: automatic bounds can lag an origin shift by a frame.
            batch.Multi.CustomAabb = bounds;
        }
        foreach (var key in _removed)
        {
            var batch = _batches[key]; RemoveChild(batch.Node); batch.Node.QueueFree(); batch.Multi.Dispose(); _batches.Remove(key);
        }
        Uploads++;
    }

    public override void _ExitTree()
    {
        foreach (var batch in _batches.Values) batch.Multi.Dispose();
        _batches.Clear();
    }
}
