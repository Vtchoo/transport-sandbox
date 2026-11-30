using Godot;
using System;
using System.Linq;

namespace TransportSandbox.Tests;

public static class TrackEditChecks
{
    public static void Run(Action<bool, string> check, TrackNetwork graph, TrackEditor editor, TrackRenderer renderer, WorldCamera camera, TrackNode a, TrackNode pa)
    {
        editor.SetGridSpacing(0);
        int changes = 0;
        void Changed() => changes++;
        graph.Changed += Changed;
        try
        {
            var locked = editor.ConstrainPlacementPoint(new(15, 8, 25), true, new Vector2(100, 100));
            var raised = editor.ConstrainPlacementPoint(new(99, 3, 99), true, new Vector2(200, 50));
            check(raised.X == locked.X && raised.Z == locked.Z && raised.Y > locked.Y, "Shift locks X/Z and upward mouse motion raises the new node");
            check(editor.ConstrainPlacementPoint(new(99, 3, 99), false) == new Vector3(99, 3, 99), "Releasing Shift returns the uncommitted node to the current ground position");
            var original = a.Position; var sibling = pa.Position;
            var edit = new TrackEditPreview(graph, a.Id);
            var target = original + new Vector3(8, 4, 3);
            edit.Update(target);
            check(changes == 0 && a.Position == original && pa.Position == sibling, "Preview operations do not notify or mutate the live graph");
            check(edit.Edges.Length == 2 && edit.Graph.Nodes[pa.Id].Position.IsEqualApprox(sibling + target - original), "Moving a group previews every attached parallel track");
            var edge = graph.Incident(a.Id).First();
            var handle = new TrackEditPreview(graph, a.Id, edge.Id);
            var controls = graph.Controls(edge);
            handle.Update(controls[1] + new Vector3(15, 8, 0));
            check(changes == 0 && graph.Controls(edge).SequenceEqual(controls) && handle.Graph.Nodes[pa.Id].Axis == handle.Graph.Nodes[a.Id].Axis,
                "Curve-handle preview preserves live geometry and propagates to parallel siblings");
            // Exercise the real mouse lifecycle, including cancellation followed by release.
            void Down() => editor._UnhandledInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = camera.UnprojectPosition(a.Position) });
            void Move() => editor._Input(new InputEventMouseMotion { Position = camera.UnprojectPosition(a.Position + new Vector3(12, 0, 8)) });
            void Up() => editor._Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false });
            Down(); Move(); editor._Process(0);
            check(changes == 0 && a.Position == original && renderer.Preview.Visible, "Mouse drag shows the preview without a live graph update");
            editor._Input(new InputEventKey { Keycode = Key.Escape, Pressed = true }); Up();
            check(changes == 0 && a.Position == original && !renderer.Preview.Visible && !editor.IsDragging, "Esc cancels the drag and a later release cannot commit it");
            Down(); Move(); Up();
            check(changes == 1 && a.Position != original && pa.Position.IsEqualApprox(sibling + a.Position - original), "Mouse release commits the parallel-group edit with exactly one invalidation");
            Down(); Up();
            check(changes == 1, "A click without dragging does not invalidate the graph");
            edit.Update(target);
            graph.Space.Rebase(new TrackVector(1024, 0, 1024));
            edit.Rebase(new Vector3(1024, 0, 1024));
            edit.Apply(graph);
            check(a.WorldPosition == TrackVector.From(target), "Committing a pending preview after an origin shift preserves its absolute destination");
            graph.Space.Rebase(new TrackVector(0, 0, 0));
            graph.MoveNode(a, original);
        }
        finally { graph.Changed -= Changed; }
    }
}
