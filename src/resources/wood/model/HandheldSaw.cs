using System;
using Godot;

namespace ChopChopMeow;

/// <summary>One person rips a grounded Log lengthwise into loose Wood planks.</summary>
internal static class HandheldSaw {
    internal const string Item = "handheld_saw";
    internal const string Planks = "planks";
    internal const string NoDryEnd = "There is no dry space to saw at either end of this Log.";
    internal const float Seconds = 8;
    private const int FullLogPlanks = 20;
    private const int FullLogWood = World.TreeWood / 2;
    internal const float StandReach = .10f;
    internal const float ServerReach = .29f;
    private const float BeyondEnd = .34f, ToLeft = .30f;

    internal static bool Selected(Thing log, string selected) => log.Kind == ThingKind.Log && selected == Item;

    internal static int Yield(Thing log) =>
        (int)Math.Clamp(((long)log.Remaining * FullLogPlanks + FullLogWood - 1) / FullLogWood, 1, FullLogPlanks);

    /// <summary>How the player faces along the Log from their nearest end.</summary>
    internal static Vector2 Along(Thing log, Vector2 from) {
        var axis = Vector2.FromAngle(log.Rotation);
        return axis.Dot(from - log.Pos) > 0 ? -axis : axis;
    }

    internal static Vector2? Stand(World world, Thing log, Vector2 from) {
        var along = Along(log, from);
        var offset = -along * (HeavyLoad.Of(ThingKind.Log)!.Value.HalfLength + BeyondEnd) + along.Orthogonal() * ToLeft;
        var near = log.Pos + offset;
        if (DryFooting(world, near) && world.CanStandDry(near)) return near;
        var far = log.Pos - offset;
        return DryFooting(world, far) && world.CanStandDry(far) ? far : null;
    }

    internal static bool DryFooting(World world, Vector2 at) => world.WaterDepth(at) <= .04f;

    internal static bool AtStand(World world, Thing log, Vector2 stand, float reach) =>
        world.Near(log, reach, stand) && DryFooting(world, world.Player);

    internal static void Work(World world, Thing log, float dt) {
        var player = world.S.Actor;
        if (Stand(world, log, world.Player) is not Vector2 at || !AtStand(world, log, at, ServerReach)) {
            player.Sawing = default;
            return;
        }
        float seconds = player.Sawing.Log == log.Id ? player.Sawing.Seconds + dt : dt;
        if (seconds < Seconds) {
            player.Sawing = (log.Id, seconds);
            return;
        }
        world.Add(ThingKind.LoosePlanks, log.Pos, Yield(log), log.Rotation);
        world.S.Things.Remove(log);
        world.ResetGather();
    }

    internal static bool Valid(Thing thing) => thing.Kind != ThingKind.LoosePlanks
        || thing.CaveFloor == null && float.IsFinite(thing.Rotation) && thing.Pos.IsFinite() && thing.Remaining > 0;
}
