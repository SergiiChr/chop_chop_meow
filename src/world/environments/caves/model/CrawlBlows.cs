using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Where a player has their boot or fist as they kick or punch at a den's guard, as the player is drawn
/// (<see cref="CavePoses"/>, <see cref="CaveDrag"/>): on hands and knees the limb reaches for the wolf, its muzzle for a
/// punch and its chest for a kick, as far as the arm or leg stretches. The game lands the blow where the limb meets the
/// wolf's body as drawn (<see cref="WolfBodies.GapTo"/>). Points are in the player's frame from their place on the
/// floor: to their left, up and ahead, in metres.
/// </summary>
internal static class CrawlBlows {
    /// <summary>How far round its middle a boot and a fist reach, in metres.</summary>
    internal const float BootRadius = .06f, FistRadius = .05f;

    /// <summary>Where the heel of a boot drawn up to kick back rests, and the furthest back, lowest and highest it reaches.</summary>
    private static readonly Vector3 BootRest = new(.118f, .11f, -.30f);
    private const float BootBack = -.68f, BootLow = .11f, BootHigh = .40f;
    /// <summary>Where a fist drawn back to punch rests, its height and how far ahead it reaches at most, and how high.</summary>
    private const float FistSide = .09f, FistRestUp = .29f, FistRestAhead = .56f, FistAhead = 1.02f, FistHigh = .70f;
    /// <summary>How far to either side of its rest a limb reaches across.</summary>
    private const float Across = .2f;
    /// <summary>
    /// Where on a guard's body a punch goes for and a kick goes for: its muzzle and its chest, ahead of its middle and up
    /// from its feet as it stands full height, in metres.
    /// </summary>
    private const float MuzzleAhead = .7f, MuzzleUp = .75f, ChestAhead = .25f, ChestUp = .3f;

    /// <summary>
    /// The point on a guard's body a player at <paramref name="player"/> facing <paramref name="ahead"/>, a unit vector,
    /// with their feet at <paramref name="feet"/>, strikes at: its muzzle for a punch in front, its chest for a kick behind.
    /// </summary>
    internal static Vector3 Target(Wolf guard, Vector2 player, Vector2 ahead, float feet, float wolfFeet, bool front) {
        var facing = Vector2.FromAngle(guard.Facing);
        float tall = WolfBodies.Tall(guard);
        var at = guard.Pos + facing * (front ? MuzzleAhead : ChestAhead) - player;
        var left = BodySide.Out(ahead, BodySide.Left);
        return new Vector3(at.Dot(left), wolfFeet - feet + (front ? MuzzleUp : ChestUp) * tall, at.Dot(ahead));
    }

    /// <summary>
    /// The heel of a boot kicked back by a player on hands and knees, <paramref name="kick"/> of the way out toward
    /// <paramref name="target"/>, as far as the leg stretches; straight back with no wolf to kick at.
    /// </summary>
    internal static Vector3 Boot(float kick, Vector3? target) {
        var reach = target is Vector3 aim
            ? new Vector3(Math.Clamp(aim.X, BootRest.X - Across, BootRest.X + Across), Math.Clamp(aim.Y, BootLow, BootHigh), Math.Clamp(aim.Z, BootBack, BootRest.Z))
            : new Vector3(BootRest.X, .22f, BootBack);
        return BootRest.Lerp(reach, kick);
    }

    /// <summary>
    /// The fist a player on hands and knees drives at a wolf in front, <paramref name="punch"/> of the way out toward
    /// <paramref name="target"/>, as far as the arm stretches: the left one when it holds a light, else the right.
    /// </summary>
    internal static Vector3 Fist(float punch, bool left, Vector3? target) {
        var rest = new Vector3(left ? FistSide : -FistSide, FistRestUp, FistRestAhead);
        var reach = target is Vector3 aim
            ? new Vector3(Math.Clamp(aim.X, rest.X - Across, rest.X + Across), Math.Clamp(aim.Y, FistRestUp, FistHigh), Math.Clamp(aim.Z, FistRestAhead, FistAhead))
            : rest with { Z = FistAhead };
        return rest.Lerp(reach, punch);
    }

    /// <summary>
    /// The free fist of a player a guard drags by the other arm, <paramref name="punch"/> of the way out at its muzzle:
    /// across the pull to the left of one facing along it, up and along it from the player's place, as they are drawn.
    /// </summary>
    internal static Vector3 HeldPunch(float punch) => new Vector3(.256f, .155f, .821f).Lerp(new Vector3(.141f, .212f, .957f), punch);
}
