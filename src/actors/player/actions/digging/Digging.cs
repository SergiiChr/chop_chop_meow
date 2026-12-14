using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Stumps and bushes: the stump a felled tree leaves, the bushes of the valley, digging either up and building over them.</summary>
public partial class World {
    /// <summary>Wood a stump gives when it is dug up.</summary>
    public const int StumpWood = 3;
    /// <summary>Leaves a bush gives when it is dug up, three oak patches' worth.</summary>
    public const int BushLeaves = 3 * LeavesPerSpot;

    /// <summary>Grows a bush on every scenery spot that is one, away from the clearing and the mountain feet, unless something already stands there.</summary>
    private void GrowBushes() {
        var points = Scenery.Points;
        for (int i = 0; i < points.Count; i++) {
            if (!Scenery.Bush(i)) continue;
            var p = points[i].At;
            if (Terrain.FromMountains(p) >= 3 && p.DistanceTo(Terrain.Spawn) >= 6 && !Caves.InMouth(p) && FreeSpot(p)) Add(ThingKind.Bush, p, BushLeaves);
        }
    }

    /// <summary>How much work has gone into felling the tree. The remaining Wood stays whole until it becomes a Log.</summary>
    private static bool FellingDone(Thing tree) => tree.Progress >= Math.Min(tree.Remaining, TreeWood);

    /// <summary>
    /// Takes a tree whose last wood is gone out of the world and returns the stump it leaves in its place; the tree falls
    /// away from <paramref name="feller"/>, who landed the last blow.
    /// </summary>
    internal Thing Fell(Thing tree, Vector2 feller) => Fell(tree, feller, out _);

    private Thing Fell(Thing tree, Vector2 feller, out Thing? log) {
        LeafSpots.TreeFelled(tree);
        S.Things.Remove(tree);
        var stump = Add(ThingKind.Stump, tree.Pos, StumpWood);
        stump.OfTree = tree.Id;
        stump.TreeStage = tree.TreeStage;
        stump.FellToward = (tree.Pos - feller).Angle();
        log = null;
        if (tree.Remaining > 0) {
            var offset = Vector2.FromAngle(stump.FellToward) * 1.8f;
            var middle = tree.Pos + offset;
            log = Add(ThingKind.Log, CanStandDry(middle) ? middle : tree.Pos, tree.Remaining, stump.FellToward);
            log.OfTree = tree.Id;
        }
        return stump;
    }

    /// <summary>Works one stroke toward felling a tree and returns the Log on the stroke that fells it.</summary>
    internal Thing? ChopTree(Thing tree, Vector2 feller, string? tool) {
        tree.Progress += GatherYield(ThingKind.Tree);
        Chip(tree, tool);
        if (!FellingDone(tree)) return null;
        Fell(tree, feller, out var log);
        return log;
    }

    /// <summary>Whether enough digging has gone into a stump or a bush to bring it out of the ground.</summary>
    internal static bool DugOut(Thing t) => t.Progress >= GatherRules.DigSeconds;

    /// <summary>Lifts a dug out stump or bush into an inventory and takes it out of the world; false while that has no room for all of it.</summary>
    internal bool Unearth(Thing t, Inventory into) {
        string item = ResourceItem(t);
        int taken = into.Add(item, t.Remaining); t.Remaining -= taken;
        if (taken > 0) Got(item);
        if (t.Remaining > 0) return false;
        S.Things.Remove(t); Play("dig_up", t.Pos);
        return true;
    }

    /// <summary>Whether a kind grows low enough to build on: a building or yard goes up over it and clears it away.</summary>
    public static bool BuiltOver(ThingKind kind) => kind is ThingKind.Stump or ThingKind.Bush or ThingKind.Hole;

    /// <summary>Whether a spot is on the ground a building, yard or crate keeps clear of other resources, where it leaves no stump or bush.</summary>
    public static bool Clears(Thing built, Vector2 p) => Within(built, p, Construction.IsZone(built.Kind) ? Construction.YardResourceRoom : Construction.ResourceRoom);

    /// <summary>Whether a spot lies within <paramref name="room"/> metres of a thing's footprint: a square for a yard, a circle for anything else.</summary>
    internal static bool Within(Thing t, Vector2 p, float room) {
        float reach = Footprint(t.Kind) + room;
        return Construction.IsZone(t.Kind) ? Math.Abs(p.X - t.Pos.X) < reach && Math.Abs(p.Y - t.Pos.Y) < reach : p.DistanceTo(t.Pos) < reach;
    }

    /// <summary>
    /// Sets what the acting player has just put down on its ground: on the cave floor for a player underground, and on
    /// the valley's ground, cleared under it, for one outside.
    /// </summary>
    internal void Settle(Thing placed) {
        if (Caves.Underground) Caves.Rest(placed); else ClearGround(placed);
    }

    /// <summary>Clears away the stumps, bushes and pages fallen off trees under a new building, yard or crate.</summary>
    internal void ClearGround(Thing built) {
        foreach (var kind in ClearedKinds) S.Things.RemoveAll(kind, t => Clears(built, t.Pos));
        // A page cleared away can fall for its player again from a later chop.
        S.Things.RemoveAll(ThingKind.FallenPage, t => Clears(built, t.Pos));
    }
    /// <summary>Clears away a stump or bush standing on a tile a gravel path is laid on.</summary>
    internal void ClearTile(Vector2I tile) {
        foreach (var kind in ClearedKinds) S.Things.RemoveAll(kind, t => Terrain.TileAt(t.Pos) == tile);
    }
    private static readonly ThingKind[] ClearedKinds = Array.FindAll(Kinds.All, BuiltOver);
}
