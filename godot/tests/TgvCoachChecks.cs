using Godot;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace TransportSandbox.Tests;

public static class TgvCoachChecks
{
    public static async Task Run(Action<bool, string> check, Func<Task> frame, Node parent)
    {
        var catalog = VehicleCatalog.Load(); var coach = catalog.Get("tgv-sud-est-end-coach-sketchup");
        var power = catalog.Get("tgv-sud-est-power-sketchup");
        check(coach.BodySupports is { Front: 7.7775, Rear: -10.9225 } && Math.Abs(coach.Length - 21.845) < 1e-8, "End coach retains its prototype support and coupling datums");
        var builder = new TrainBuilder(); var train = builder.Create();
        builder.Add(train, power); builder.Add(train, coach); builder.Add(train, coach); builder.Add(train, power);
        check(train.Items.Select(i => i.Facing).SequenceEqual(new[] { 1, 1, -1, -1 }), "Appending automatically orients both closing vehicles toward their compatible ends");
        check(Math.Abs(train.Length - 87.99) < 1e-8, "Authored coupling envelopes and shared joints do not acquire extra coupler gaps");
        check(TrainConnections.Insertion(train.Items, new TrainItem(0, coach), 1) == null, "Insertion checks both neighbouring connection interfaces");
        bool refused = false;
        try { builder.Flip(train.Id, train.Items[1].Id); } catch (InvalidOperationException) { refused = true; }
        check(refused && train.Items[1].Facing == 1, "Incompatible flips leave the train intact");
        refused = false;
        try { builder.Move(train.Id, train.Items[1].Id, train.Id, train.Items.Count); } catch (InvalidOperationException) { refused = true; }
        check(refused && TrainConnections.Valid(train.Items), "Incompatible drag/reorder is rejected without changing the consist");
        var poses = TrainConnections.Straight(train.Items, Vector3.Zero, Vector3.Back);
        check(poses[1].Rear.DistanceTo(poses[2].Rear) < .0001f, "Opposite-facing end coaches use exactly the same shared support");
        check(poses[1].RearBogieVisible && !poses[2].RearBogieVisible, "Only one coach owns the visible bogie at the shared joint");
        var intermediate = catalog.Get("tgv-sud-est-intermediate-coach-sketchup");
        check(intermediate.BodySupports is { Front: 9.35, Rear: -9.35 } && Math.Abs(intermediate.Length - 18.7) < 1e-9,
            "Imported intermediate coach retains 18.700 m pitch and symmetric shared supports");
        check(intermediate.FrontConnection.SharedBogie && intermediate.RearConnection.SharedBogie,
            "Intermediate coach uses shared articulated connections at both ends");
        var rake = new TrainConsist(); rake.Items.Add(new(1, power)); rake.Items.Add(new(2, coach));
        for (int i = 0; i < 6; i++) rake.Items.Add(new(3 + i, intermediate));
        rake.Items.Add(new(9, coach, -1)); rake.Items.Add(new(10, power, -1));
        check(Math.Abs(rake.Length - 200.19) < 1e-8, "Imported intermediate coaches preserve the full-set 200.190 m envelope");
        const double radius = 150;
        TrainSample Circle(double distance)
        {
            double angle = distance / radius;
            return new(new((float)(radius * (1 - Math.Cos(angle))), 0, (float)(radius * Math.Sin(angle))),
                new((float)Math.Sin(angle), 0, (float)Math.Cos(angle)), default);
        }
        var curved = rake.Items.Select((item, i) => PosedVehicleVisual.Straight(item.Definition, Circle(rake.Offsets[i]).Point, Circle(rake.Offsets[i]).Tangent, item.Facing)).ToArray();
        TrainConnections.Resolve(rake.Items, rake.Offsets, curved, Circle);
        for (int i = 1; i < 9; i++)
        {
            check(Math.Abs(curved[i].Front.DistanceTo(curved[i].Rear) - 18.7) < .001, "Coach " + i + " retains rigid support spacing on curves");
            if (i < 8) check(curved[i].Rear.DistanceTo(i == 7 ? curved[i + 1].Rear : curved[i + 1].Front) < .0001, "Shared joint " + i + " remains coincident on curves");
        }
        check(curved.Sum(p => (p.FrontBogieVisible ? 1 : 0) + (p.RearBogieVisible ? 1 : 0)) == 13, "Complete set has 13 visible bogies, not two private bogies per coach");
        var network = new TrackNetwork(); var a = network.AddNode(Vector3.Zero); var b = network.AddNode(new(0, 0, 1000)); var edge = network.ConnectNodes(a, b)!;
        using var placement = new TrainPlacement(network);
        var placed = placement.Poses(train, new(edge.Id, .5));
        check(placed[1].Rear.DistanceTo(placed[2].Rear) < .0001, "Production track placement applies shared-support solving");
        var visuals = new PosedVehicleVisual[train.Items.Count]; var batches = new TrainInstances(); parent.AddChild(batches);
        try
        {
            for (int i = 0; i < visuals.Length; i++) { visuals[i] = new(train.Items[i].Definition, 1435); parent.AddChild(visuals[i]); visuals[i].Apply(placed[i]); }
            check(visuals[1].Vehicle.Model.FindChild("bogie_1", true, false) is Node3D { Visible: true }
                && visuals[2].Vehicle.Model.FindChild("bogie_1", true, false) is Node3D { Visible: false }, "Native model suppresses duplicate shared bogie");
            var paint = visuals[1].Vehicle.Model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()
                .SelectMany(m => Enumerable.Range(0, m.Mesh.GetSurfaceCount()).Select(m.GetActiveMaterial)).OfType<StandardMaterial3D>().Where(m => m.ResourceName == coach.LiveryMaterial).ToArray();
            check(paint.Length > 0 && paint.All(m => m.AlbedoTexture == GD.Load<Texture2D>(coach.Liveries[0].Texture)), "Coach uses generated livery through native material overrides");
            batches.Sync(visuals);
            int instances = batches.GetChildren().OfType<MultiMeshInstance3D>().Sum(m => m.Multimesh.InstanceCount);
            check(instances == 11, "Instancing renders four bodies and seven bogies without a duplicate joint bogie");
            var moved = placement.Poses(train, new(edge.Id, .55));
            for (int i = 0; i < visuals.Length; i++) visuals[i].Apply(moved[i]);
            batches.Sync(visuals);
            check(moved[1].Rear.DistanceTo(moved[2].Rear) < .0001 && batches.GetChildren().OfType<MultiMeshInstance3D>().Sum(m => m.Multimesh.InstanceCount) == 11,
                "Moving and republishing instances retains joint coincidence and one shared bogie");
            var blended = TrainEditor.BlendPose(placed[2], placed[2], .5f);
            check(!blended.RearBogieVisible, "Rendering interpolation retains shared bogie ownership");
            var space = new WorldSpace(); space.Rebase(new(1000, 0, 1000));
            var shiftedA = TrainEditor.ShiftPose(placed[1], default, space);
            var shiftedB = TrainEditor.ShiftPose(placed[2], default, space);
            check(shiftedA.Rear.DistanceTo(shiftedB.Rear) < .0001 && !shiftedB.RearBogieVisible, "Origin rebasing retains joint position and ownership");
            var legacy = new TrainConsist(); legacy.Items.Add(new(1, catalog.Get("tgv-sud-est-coach"))); legacy.Items.Add(new(2, catalog.Get("tgv-sud-est-coach")));
            check(Math.Abs(legacy.Length - (2 * legacy.Items[0].Definition.Length + .12)) < 1e-8, "Existing conventional vehicles retain their original gap behaviour");
            var formation = ConsistVisual.Create(catalog, new ConsistDefinition("imported-tgv-set", 1435,
                rake.Items.Select(i => new ConsistItem(i.Definition.Id, i.Facing < 0)).ToArray()), posed: true);
            var formationBatches = new TrainInstances();
            parent.AddChild(formation); parent.AddChild(formationBatches);
            try
            {
                formationBatches.Sync(formation.PosedVehicles);
                check(formationBatches.GetChildren().OfType<MultiMeshInstance3D>().Sum(m => m.Multimesh.InstanceCount) == 23,
                    "Ten imported vehicles render ten bodies and thirteen bogies");
                var middle = formation.PosedVehicles[2];
                check(middle.Vehicle.Model.FindChild("bogie_0", true, false) is Node3D { Visible: false }
                    && middle.Vehicle.Model.FindChild("bogie_1", true, false) is Node3D { Visible: true },
                    "Intermediate coach shares its front bogie and owns its rear joint bogie");
                var materials = middle.Vehicle.Model.FindChildren("*", "MeshInstance3D", true, false).Cast<MeshInstance3D>()
                    .SelectMany(m => Enumerable.Range(0, m.Mesh.GetSurfaceCount()).Select(m.GetActiveMaterial)).OfType<StandardMaterial3D>();
                check(materials.Any(m => m.ResourceName == intermediate.LiveryMaterial && m.AlbedoTexture == GD.Load<Texture2D>(intermediate.Liveries[0].Texture)),
                    "Imported intermediate coach uses its independent native livery texture");
                var onTrack = placement.Poses(rake, new(edge.Id, .5));
                for (int i = 1; i < 8; i++)
                    check(onTrack[i].Rear.DistanceTo(i == 7 ? onTrack[i + 1].Rear : onTrack[i + 1].Front) < .0001,
                        "Production placement keeps imported joint " + i + " coincident");
            }
            finally { formationBatches.QueueFree(); formation.QueueFree(); }
            await frame();
        }
        finally { foreach (var visual in visuals) visual?.QueueFree(); batches.QueueFree(); await frame(); }
    }
}
