using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The trunk left after axing a tree, and the Logs cut from it in place.</summary>
internal static class FallenTrunk {
    internal const int CutStrokes = 3;
    internal const float WorkReach = .25f;
    private const float CutGap = .34f;
    /// <summary>How far from its tree's spot the trunk's near end lies.</summary>
    private const float FromTree = .24f;
    private static HeavyLoad LogLoad => HeavyLoad.Of(ThingKind.Log)!.Value;
    /// <summary>The furthest a falling tree turns aside. Beyond it the tree would come down on whoever felled it.</summary>
    internal const float FarthestTurn = 3 * Mathf.Pi / 4;
    private static readonly float[] Turns = [0, Mathf.Pi / 8, -Mathf.Pi / 8, Mathf.Pi / 4, -Mathf.Pi / 4, 3 * Mathf.Pi / 8, -3 * Mathf.Pi / 8,
        Mathf.Pi / 2, -Mathf.Pi / 2, FarthestTurn, -FarthestTurn];

    internal static int LogCount(int wood) => wood > World.TreeWood / 2 ? 2 : 1;
    internal static float Length(int wood) => LogCount(wood) * LogLoad.Length;

    /// <summary>Where a trunk comes to lie, and the way it points.</summary>
    internal readonly record struct Spot(Vector2 Center, float Rotation);

    /// <summary>
    /// Where the trunk of a tree that falls toward <paramref name="heading"/> comes to lie.
    /// The fall direction is tried first, then the nearest ones in which the trunk is clear and <paramref name="open"/> allows it.
    /// </summary>
    internal static Spot SpotFor(World world, Thing tree, float heading, Func<float, bool>? open = null) {
        float rotation = heading;
        Vector2 center = tree.Pos;
        float half = Length(tree.Remaining) * .5f + FromTree;
        bool two = LogCount(tree.Remaining) == 2;
        var clearance = new CarryClearance(world, LogLoad, indexTrees: false);
        bool foundGround = false;
        foreach (float turn in Turns) {
            float angle = heading + turn;
            if (open?.Invoke(angle) == false) continue;
            Vector2 candidate = tree.Pos + Vector2.FromAngle(angle) * half;
            if (!world.CanStand(candidate)) continue;
            if (Fits(clearance, candidate, angle, two)) {
                (center, rotation) = (candidate, angle);
                break;
            }
            if (!foundGround) (center, rotation, foundGround) = (candidate, angle, true);
        }
        return new(center, rotation);
    }

    internal static Thing Leave(World world, Thing tree, Spot spot) {
        var trunk = world.Add(ThingKind.FallenTrunk, spot.Center, tree.Remaining, spot.Rotation);
        (trunk.OfTree, trunk.TreeStage) = (tree.Id, tree.TreeStage);
        return trunk;
    }

    /// <summary>Whether the trunk is of a mangrove, which grows where high tide reached its tree.</summary>
    internal static bool OfMangrove(Thing trunk) => trunk.OfTree != 0 && WorldModels.IsMangrove(new Thing {
        Id = trunk.OfTree,
        Kind = ThingKind.Tree,
        Pos = trunk.Pos - Vector2.FromAngle(trunk.Rotation) * (Length(trunk.Remaining) * .5f + FromTree)
    });

    private static float LogOffset => (LogLoad.Length + CutGap) * .5f;

    internal static string? CutBlock(World world, Thing trunk) => trunk.Progress >= CutStrokes - 1 && !TryLayout(world, trunk, out _)
        ? "Clear ground around the fallen trunk to finish the cut." : null;

    private static bool Fits(CarryClearance clearance, Vector2 center, float angle, bool two) {
        if (!two) return clearance.Fits(new(center, angle));
        var offset = Vector2.FromAngle(angle) * LogOffset;
        return clearance.Fits(new(center - offset, angle)) && clearance.Fits(new(center + offset, angle));
    }

    /// <summary>A place beside the point the axe strikes, with room to plant both feet off the wood.</summary>
    internal static Vector2 WorkFrom(World world, Thing wood, Vector2 from) {
        var side = Vector2.FromAngle(wood.Rotation).Orthogonal() * .92f;
        if ((from - wood.Pos).Dot(side) < 0) side = -side;
        Vector2 near = wood.Pos + side, far = wood.Pos - side;
        return world.CanStand(near) ? near : world.CanStand(far) ? far : wood.Pos;
    }

    /// <summary>A stroke works across the trunk. The last stroke replaces it with one or two independent loads.</summary>
    internal static Thing? Cut(World world, Thing trunk) {
        if (trunk.Progress < CutStrokes - 1) { trunk.Progress++; return null; }
        if (!TryLayout(world, trunk, out float angle)) return null;
        int wood = trunk.Remaining;
        bool two = LogCount(wood) == 2;
        Vector2 offset = two ? Vector2.FromAngle(angle) * LogOffset : Vector2.Zero;
        world.S.Things.Remove(trunk);
        // The first Log takes over the removed trunk's empty inventory.
        var first = Drop(world, trunk, trunk.Pos - offset, angle, two ? wood - wood / 2 : wood, trunk.Inventory);
        if (two) Drop(world, trunk, trunk.Pos + offset, angle, wood / 2);
        return first;
    }

    // A building or tide can have reached the trunk while it lay there. Try other ways to set the Logs down around the same cut.
    private static bool TryLayout(World world, Thing trunk, out float angle) {
        var clearance = new CarryClearance(world, LogLoad, indexTrees: false);
        bool two = LogCount(trunk.Remaining) == 2;
        foreach (float turn in Turns) {
            angle = trunk.Rotation + turn;
            if (Fits(clearance, trunk.Pos, angle, two)) return true;
        }
        angle = trunk.Rotation;
        return false;
    }

    private static Thing Drop(World world, Thing trunk, Vector2 position, float angle, int wood, Inventory? inventory = null) {
        var log = world.Add(ThingKind.Log, position, wood, angle, inventory);
        log.OfTree = trunk.OfTree;
        return log;
    }

    internal static bool Valid(Thing thing) => thing.Kind != ThingKind.FallenTrunk
        || thing.CaveFloor == null && thing.OfTree > 0 && thing.Pos.IsFinite() && float.IsFinite(thing.Rotation)
        && thing.Remaining > 0 && thing.Progress is >= 0 and < CutStrokes;
}
