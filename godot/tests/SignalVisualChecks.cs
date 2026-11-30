using Godot;
using System;
using System.Linq;

namespace TransportSandbox.Tests;

public static class SignalVisualChecks
{
    public static void Run(Action<bool, string> check, Node root)
    {
        var network = new TrackNetwork();
        var renderer = new SignalRenderer { Network = network, DirectionVisibility = () => true };
        root.AddChild(renderer);
        try
        {
            foreach (var kind in Enum.GetValues<RailSignalKind>())
            {
                var node = network.AddNode(new((int)kind * 30, 10, 100));
                var end = network.AddNode(new((int)kind * 30, 10, 200));
                network.ConnectNodes(node, end);
                network.SetSignal(node.Id, 1, kind);
                network.SetSignal(node.Id, -1, kind);
            }
            renderer._Process(0);
            renderer.SetProcess(false);
            var visuals = renderer.GetChildren().OfType<SignalVisual>().ToArray();
            var positions = visuals.Select(v => network.Space.ToWorld(v.GlobalPosition)).ToArray();
            var arrows = visuals.Select(v => network.Space.ToWorld(v.DirectionArrow.GlobalPosition)).ToArray();
            check(visuals.Length == 6, "All signal kinds and both directions have persistent visuals");
            void CheckInstances(string context)
            {
                var parts = visuals.SelectMany(v => v.Parts.Where(p => p.GetParent() != v.DirectionArrow || v.DirectionArrow.Visible)).ToArray();
                var batches = renderer.Instances.GetChildren().OfType<MultiMeshInstance3D>().ToArray();
                check(parts.All(p => !p.Visible) && renderer.Instances.InstanceCount == parts.Length,
                    context + ": only instances render; every original part is present once");
                // The headless dummy renderer does not retain MultiMesh transforms.
                // Native signal-visuals runs below validate the actual GPU-facing data.
                if (DisplayServer.GetName() == "headless") return;
                foreach (var part in parts)
                    check(batches.Any(b => b.Multimesh.Mesh == part.Mesh && b.MaterialOverride == part.MaterialOverride
                        && Enumerable.Range(0, b.Multimesh.InstanceCount).Any(i =>
                        {
                            var actual = b.GlobalTransform * b.Multimesh.GetInstanceTransform(i);
                            var expected = part.GlobalTransform;
                            return actual.Origin.DistanceTo(expected.Origin) < .001 && actual.Basis.IsEqualApprox(expected.Basis);
                        })), context + ": instanced geometry, material and transform match original");
            }
            CheckInstances("Initial signals");
            int uploads = renderer.Instances.Uploads;
            renderer._Process(0);
            check(renderer.Instances.Uploads == uploads, "Unchanged signals do not upload instance buffers every frame");
            foreach (var eye in new[] { new TrackVector(512, 0, 512), new TrackVector(-512, 0, -512), new TrackVector(0, 0, 0) })
            {
                // No renderer process tick follows the shift: this is the late-camera
                // ordering that previously left signals in the old coordinates for a frame.
                network.Space.Rebase(eye);
                check(visuals.Select((v, i) => (network.Space.ToWorld(v.GlobalPosition) - positions[i]).Length < .001).All(x => x),
                    "Signal poles and heads rebase synchronously before another process tick");
                check(visuals.Select((v, i) => (network.Space.ToWorld(v.DirectionArrow.GlobalPosition) - arrows[i]).Length < .001).All(x => x),
                    "Signal direction arrows retain their world placement during origin shifts");
                check(renderer.GetChildren().OfType<SignalVisual>().SequenceEqual(visuals), "Rebasing retains signal visual objects");
                CheckInstances("Late origin shift");
            }
            foreach (var signal in network.Signals.Values) signal.Aspect = RailSignalAspect.Green;
            renderer._Process(0); CheckInstances("Green aspects");
            renderer.DirectionVisibility = () => false;
            renderer._Process(0); CheckInstances("Direction arrows hidden");
            renderer.DirectionVisibility = () => true;
            renderer._Process(0); CheckInstances("Direction arrows restored");
            var camera = new Camera3D(); root.AddChild(camera);
            try
            {
                var keyToPick = network.Signals.Keys.First();
                var selected = visuals[0];
                var target = selected.GlobalPosition + Vector3.Up * 3.05f;
                camera.GlobalPosition = target - selected.GlobalBasis.Z * 10; camera.LookAt(target);
                check(renderer.Pick(camera, camera.UnprojectPosition(target)) == keyToPick,
                    "Instanced signals retain precise mesh picking for the signal window");
            }
            finally { camera.Free(); }
            var key = network.Signals.Keys.First(); network.Signals.Remove(key); renderer._Process(0);
            check(renderer.Instances.InstanceCount == visuals.Where(v => v.GetParent() == renderer).Sum(v => v.Parts.Count),
                "Deleting a signal removes its instances immediately");
        }
        finally { renderer.Free(); }
        network.Space.Rebase(new(1024, 0, 1024)); // Freed renderers must unsubscribe.
    }
}
