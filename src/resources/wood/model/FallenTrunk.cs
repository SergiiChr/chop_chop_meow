using Godot;

namespace ChopChopMeow;

/// <summary>The trunk left after axing a tree, and the Logs cut from it in place.</summary>
internal static class FallenTrunk {
    internal const float Height = .52f;
    internal const int CutStrokes = 3;
    internal const float WorkReach = .25f;
    private const float CutGap = .34f;
    private static HeavyLoad LogLoad => HeavyLoad.Of(ThingKind.Log)!.Value;
    private static readonly float[] Turns = [0, Mathf.Pi / 8, -Mathf.Pi / 8, Mathf.Pi / 4, -Mathf.Pi / 4, 3 * Mathf.Pi / 8, -3 * Mathf.Pi / 8,
        Mathf.Pi / 2, -Mathf.Pi / 2, 3 * Mathf.Pi / 4, -3 * Mathf.Pi / 4, Mathf.Pi];

    internal static int LogCount(int wood) => wood > World.TreeWood / 2 ? 2 : 1;
    internal static float Length(int wood) => LogCount(wood) * LogLoad.Length;

    internal static Thing Leave(World world, Thing tree, Thing stump) {
        float rotation = stump.FellToward;
        Vector2 center = tree.Pos;
        float half = Length(tree.Remaining) * .5f + .24f;
        bool two = LogCount(tree.Remaining) == 2;
        var clearance = new CarryClearance(world, LogLoad, indexTrees: false);
        bool foundGround = false;
        // Try the fall direction first. Where a bank or building is in the way, lay it along the nearest clear direction.
        foreach (float turn in Turns) {
            float angle = stump.FellToward + turn;
            Vector2 candidate = tree.Pos + Vector2.FromAngle(angle) * half;
            if (!world.CanStand(candidate)) continue;
            if (Fits(clearance, candidate, angle, two)) {
                (center, rotation) = (candidate, angle);
                break;
            }
            if (!foundGround) (center, rotation, foundGround) = (candidate, angle, true);
        }
        var trunk = world.Add(ThingKind.FallenTrunk, center, tree.Remaining, rotation);
        trunk.OfTree = tree.Id;
        return trunk;
    }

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
