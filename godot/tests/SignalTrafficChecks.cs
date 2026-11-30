using Godot;
using System;
using System.Linq;

namespace TransportSandbox.Tests;

/// <summary>Check indexed traffic clearances, cache invalidation and reservation ownership.</summary>
public static class SignalTrafficChecks
{
    public static void Run(Action<bool, string> check)
    {
        var network = new TrackNetwork();
        TrackEdge Edge(Vector3 a, Vector3 b, int gauge = 1435) =>
            network.ConnectNodes(network.AddNode(a, gauge), network.AddNode(b, gauge))!;
        // Negative cells, a cell boundary, narrow parallel clearances, crossings,
        // vertical separation, broad gauges and control points outside the chord.
        var parallels = new[] { -128.1f, -124.5f, -.1f, 3.4f, 128.1f }
            .Select(x => Edge(new(x, 0, -90), new(x, 0, 90), 1676)).ToArray();
        var crossings = new[] { 0f, 4.49f, 4.51f }
            .Select(y => Edge(new(-160, y, 0), new(160, y, 0))).ToArray();
        var curved = Edge(new(-140, 0, 200), new(140, 0, 200));
        network.Nodes[curved.A].Axis = new(0, 0, -1); curved.LengthA = 260;
        network.Nodes[curved.B].Axis = new(0, 0, 1); curved.LengthB = 260;
        var junction = network.AddNode(new(300, 0, 0));
        var branches = new[] { new Vector3(300, 0, -100), new Vector3(300, 0, 100), new Vector3(400, 0, 100) }
            .Select(end => network.ConnectNodes(junction, network.AddNode(end))!).ToArray();
        // A huge diagonal uses the bounded-memory fallback, far from this fixture.
        var wide = Edge(new(10000, 0, 10000), new(20000, 0, 20000));
        var wideCrossing = Edge(new(14990, 0, 15010), new(15010, 0, 14990));
        using (var emptyPlacement = new TrainPlacement(network))
        using (var emptyControl = new RailInterlocking(network, emptyPlacement))
        {
            emptyControl.Update(Array.Empty<SignalTrain>());
            check(network.Edges.Keys.All(id => emptyControl.DetourEdgeClear(id, 1)),
                "A world without signals or traffic needs no conflict topology to report clear track");
        }
        network.SetSignal(curved.A, 1, RailSignalKind.Normal);
        using var placement = new TrainPlacement(network);
        using var indexed = new RailInterlocking(network, placement);
        SignalTrain Train(int id, TrackEdge edge)
        {
            var p = new TrainPosition(edge.Id, .5);
            var route = new TrainRoute(placement, p, (uint)id);
            route.SetPath(p, 1, new[] { RailRouter.StateId(edge.Id, 1) });
            return new(id, route, p, 10, 1);
        }
        void Clearance(TrackEdge query, TrackEdge occupied, bool blocked, string label)
        {
            var holder = Train(1, occupied);
            indexed.Update(new[] { holder, Train(2, occupied) });
            check(indexed.DetourEdgeClear(query.Id, 0) == !blocked
                && indexed.DetourEdgeClear(query.Id, 1) == !blocked, label + ": other owners block conflicts only");
            indexed.Update(new[] { holder });
            check(indexed.DetourEdgeClear(query.Id, 1)
                && indexed.DetourEdgeClear(query.Id, 2) == !blocked, label + ": ignore only the requesting owner");
        }
        Clearance(parallels[0], parallels[0], true, "Occupied segment");
        Clearance(parallels[0], parallels[1], true, "Wide-gauge clearance across negative cell boundary");
        Clearance(parallels[2], parallels[3], true, "Nearby parallel tracks across zero cell boundary");
        Clearance(parallels[2], parallels[4], false, "Separated parallel tracks");
        Clearance(crossings[0], parallels[2], true, "At-grade crossing");
        Clearance(crossings[1], parallels[2], true, "Crossing inside vertical clearance");
        Clearance(crossings[2], parallels[2], false, "Grade-separated crossing");
        Clearance(curved, parallels[2], true, "Curved controls extend beyond endpoint bounds");
        Clearance(wide, wideCrossing, true, "Wide-query fallback");
        Clearance(wideCrossing, wide, true, "Wide-edge fallback");
        Clearance(branches[0], branches[1], true, "Unsignalled junction");
        network.Space.Rebase(new(4096, 0, -4096));
        Clearance(curved, parallels[2], true, "Origin shift preserves absolute bounds");
        network.SetSignal(junction.Id, 1, RailSignalKind.Chain);
        Clearance(branches[0], branches[1], false, "Signal separates opposite junction halves");
        Clearance(branches[1], branches[2], true, "Signal retains conflict on the same junction half");
        foreach (int node in new[] { curved.A, curved.B })
            network.MoveNode(network.Nodes[node], network.Nodes[node].Position + new Vector3(0, 20, 0));
        Clearance(curved, parallels[2], false, "Geometry edits invalidate cached neighbours");

        // Two leases from one owner overlap a distant edge: releasing the pending
        // one must retain the entered lease, even with no physical train nearby.
        var edges = network.Edges.Values.ToArray();
        var holder = Train(1, edges[0]);
        var key = new SignalKey(curved.A, 1);
        var saved = new[] {
            new SavedLease(1, key, new[] { edges[0].Id, curved.Id }, true),
            new SavedLease(1, key, new[] { curved.Id }, false) };
        indexed.RestoreReservations(saved, new[] { holder });
        indexed.ReleasePending(1);
        check(!indexed.DetourEdgeClear(curved.Id, 2)
            && indexed.DetourEdgeClear(curved.Id, 1), "Overlapping leases retain the last owner and ignore that owner only");
        indexed.RestoreReservations(Array.Empty<SavedLease>(), new[] { holder });
        check(indexed.DetourEdgeClear(curved.Id, 2), "Restoring no leases immediately removes reservation ownership");
        network.DeleteNode(curved.B);
        indexed.Update(new[] { holder });
        check(indexed.DetourEdgeClear(curved.Id, 2)
            && !indexed.DetourEdgeClear(edges[0].Id, 2), "Deletion removes stale neighbours and retains live occupancy");
    }
}
