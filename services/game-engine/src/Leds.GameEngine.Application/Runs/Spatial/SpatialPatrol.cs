using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public delegate SpatialPatrol SpatialPatrolFactory(string seed, Guid room, bool landing);

/// <summary>Distance before the currently stored walk. Only the server reconstructs earned steps.</summary>
public sealed record SpatialPatrol(string Mood, int Limit, int Used, double Distance, int Threshold, bool Pending = false)
{
    public static SpatialPatrol Begin(string seed, Guid room, bool landing)
    {
        var mood = Palace.PalaceLife.Select(seed).Id;
        return new SpatialPatrol(mood, (landing ? 2 : 3) + Draw(room, -1, 3), 0, 0, 0).Roll(room);
    }

    private static int Draw(Guid room, int index, int size)
    {
        uint h = 2166136261;
        foreach (var b in room.ToByteArray()) h = unchecked((h ^ b) * 16777619);
        h = unchecked((h ^ (uint)index) * 16777619);
        return (int)(h % size);
    }

    private SpatialPatrol Roll(Guid room)
    {
        var (min, max) = Mood switch
        {
            "hostile" => (20, 45), "assoupi" => (60, 110), "curieux" => (30, 65),
            "bienveillant" => (60, 100), "oublie" => (25, 90), "deuil" => (40, 80),
            "fete" => (35, 75), "melancolique" => (35, 80), _ => (40, 90)
        };
        return this with { Threshold = min + Draw(room, Used, max - min + 1) };
    }

    public SpatialPatrol Consumed(Guid room) =>
        (this with { Used = Used + 1, Distance = 0, Pending = false }).Roll(room);

    public static NodeId Site(int index) => new(new Guid(0x530ac210 + index, 0x3212, 0x4531, 132, 45, 37, 54, 124, 101, 193, 109));
    public static bool IsPatrol(NodeId id) => Enumerable.Range(0, 5).Any(i => Site(i) == id);
    public static NodeId Resolve(Run run, Guid? combat = null)
    {
        var fallback = SpatialRunHallCombatStart.WatcherSiteId;
        return Enumerable.Range(0, 5).Select(Site).Append(fallback)
            .Select(site => (site, receipt: run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, site)))
            .Where(x => x.receipt != null && (!combat.HasValue || x.receipt.CombatId.Value == combat))
            .OrderByDescending(x => x.receipt!.ExpectedRunRevision).Select(x => x.site).FirstOrDefault(fallback);
    }

    private static bool Safe(SpatialCell at, SpatialPreviewLayout layout)
    {
        bool Near(SpatialCell cell, double radius) =>
            Math.Pow(at.Column - cell.Column, 2) + Math.Pow(at.Row - cell.Row, 2) <= Math.Pow(radius / layout.CellSize, 2);
        return Near(layout.Entry, 1.6) || new[] { layout.Merchant, layout.Campfire, layout.Register, layout.GatePost,
            layout.MainThreshold, layout.CrackedTrayServant, layout.Watcher }.Any(site => site != null && Near(site.Anchor, site.RangeInWorldUnits + .35));
    }

    private static double Steps(SpatialCell a, SpatialCell b, SpatialPreviewLayout layout) =>
        Safe(b, layout) ? 0 : (a.Column == b.Column || a.Row == b.Row ? 1 : Math.Sqrt(2)) * layout.CellSize * layout.WorldScale * 2;

    public SpatialPatrol Travelled(SpatialPreviewWalk? previous, SpatialCell reached, SpatialPreviewLayout layout)
    {
        if (previous == null || Used >= Limit) return this;
        var distance = Distance;
        for (var i = 1; i < previous.Path.Length && previous.Path[i-1] != reached; i++)
            distance += Steps(previous.Path[i-1], previous.Path[i], layout);
        return this with { Distance = distance, Pending = false };
    }

    public int StopAt(IReadOnlyList<SpatialCell> path, SpatialPreviewLayout layout)
    {
        if (Used >= Limit) return -1;
        var total = Distance;
        for (var i = 1; i < path.Count; i++)
        {
            var steps = Steps(path[i-1], path[i], layout);
            total += steps;
            if (steps > 0 && total >= Threshold) return i;
        }
        return -1;
    }
}
