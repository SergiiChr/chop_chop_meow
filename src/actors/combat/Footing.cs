namespace ChopChopMeow;

/// <summary>
/// How high each actor's feet are in <paramref name="world"/>: on the ground under it, or as high as its body is drawn
/// while it is off the ground. Blows, shots and bites meet an actor there, so what a player sees lifted off the ground
/// is out of reach of what passes under it.
/// </summary>
public sealed class Footing(World world) {
    /// <summary>A wolf's feet: on its cave floor, on the ground, or as high as its jump over a ledge carries it.</summary>
    public float Of(Wolf wolf) => wolf.CaveFloor ?? (wolf.Jump is { RunUp: WolfRunUp.None } jump ? jump.HeightAt(jump.Progress) : world.WalkingHeight(wolf.Pos));

    /// <summary>A player's feet: on their cave floor, aboard a boat, partway through a crossing, or on the ground under their body.</summary>
    public float Of(PlayerState player) {
        if (player.CaveFloor is float floor) return floor;
        if (player.BoatId != 0) return world.Boats.RiderFeet(player);
        if (player.SurfaceCrossing.Crossing is SurfaceCrossing own)
            return own.BodyAt(world, player.SurfaceCrossing.Phase, player.SurfaceCrossing.TravelOn).Height;
        var range = player.ReportedCrossing;
        if (player.ReportedCrossingWarp == player.Warp && range.Valid && Reported(player, range) is SurfaceCrossing reported)
            return reported.BodyAt(world, range.Phase, range.TravelOn).Height;
        return world.WalkingHeight(world.BodyOf(player));
    }

    /// <summary>A worker's feet: partway through a crossing, on a cabin's ladder or roof, or on the ground where they stand.</summary>
    public float Of(Worker worker) => worker.SurfaceCrossing.Crossing is SurfaceCrossing crossing
        ? crossing.BodyAt(world, worker.SurfaceCrossing.Phase, worker.SurfaceCrossing.TravelOn).Height
        : BarrelHaul.HeightOnLadder(world, worker) ?? world.WalkingHeight(worker.Pos);

    /// <summary>
    /// The crossing a player's machine reports them in, fitted to the ledge here, or null for a range that fits no ledge.
    /// It is fitted once for each new range and kept with the player.
    /// </summary>
    internal SurfaceCrossing? Reported(PlayerState player, CrossingRange range) {
        if (!range.Valid) return null;
        if (player.ReportedPlan.Start != range.Start || player.ReportedPlan.End != range.End)
            player.ReportedPlan = (range.Start, range.End, SurfaceCrossing.Observe(world, range));
        return player.ReportedPlan.Plan;
    }

    /// <summary>
    /// Whether a wolf's jaws reach some part of a body whose feet are <paramref name="feet"/> metres up and whose top is
    /// <paramref name="top"/> metres above them: no higher than it stands reared up, and no lower than its own feet.
    /// </summary>
    public bool WolfReaches(Wolf wolf, float feet, float top) {
        float from = Of(wolf);
        return feet - from <= WolfBodies.RearedTop && feet + top >= from;
    }

    /// <summary>Whether a wolf's jaws reach some part of a player's body.</summary>
    public bool WolfReaches(Wolf wolf, PlayerState player) => WolfReaches(wolf, Of(player), Swings.TopOf(player));
}
