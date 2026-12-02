using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Saltpeter, the pale mineral that crusts the walls of the cave's passages.</summary>
public static class Saltpeter {
    public const string Item = "saltpeter";
    /// <summary>The milestone a world reaches when a player first sees a deposit.</summary>
    internal const string Seen = "saw_saltpeter";
    /// <summary>The least and the most saltpeter a deposit starts with.</summary>
    public const int Least = 10, Most = 200;
    /// <summary>Metres of passage between one deposit and the next, about, and how far from a passage's ends they keep.</summary>
    private const float Apart = 24, FromEnds = 5;
    /// <summary>Metres over the floor at which a deposit's place on the wall is found, and how far from the passage's middle the wall is looked for.</summary>
    internal const float Knee = .5f;
    private const float WallReach = 2.5f;
    /// <summary>Metres out from a deposit's wall at which whoever mines it has to find floor to stand on.</summary>
    internal const float StandOff = .45f;

    /// <summary>
    /// How large a deposit is drawn for what is left in it, against the largest: its bulk follows the amount, so the
    /// smallest is about half as wide as the largest.
    /// </summary>
    public static float Size(int remaining) => .3f + .95f * MathF.Cbrt(Math.Clamp(remaining / (float)Most, 0, 1));

    /// <summary>Notes the first time the acting player, underground, has a deposit in sight.</summary>
    internal static void Look(World world) {
        if (world.Reached(Seen)) return;
        foreach (var deposit in world.ThingsOf(ThingKind.Saltpeter))
            if (world.Caves.Sees(deposit)) { world.S.Milestones.Add(Seen); return; }
    }

    /// <summary>
    /// Sets the deposits of a new world into the walls of the passages where a player can walk or bend, each where there
    /// is floor to stand on in front of it.
    /// Each holds its own amount and faces out of its wall (<see cref="Thing.Rotation"/> points into the rock), and none
    /// fills up again.
    /// </summary>
    internal static void Furnish(World world) {
        var random = new Random(4127);
        foreach (var tunnel in ValleyCaves.Map.Tunnels) {
            if (tunnel.Room || tunnel.Stance == CaveStance.Crawling || tunnel.Length < 2 * FromEnds + 2) continue;
            for (float metres = FromEnds + Next() * Apart * .5f; metres < tunnel.Length - FromEnds; metres += Apart * (.7f + .6f * Next())) {
                int amount = Least + (int)MathF.Round((Most - Least) * Next() * Next());
                var middle = tunnel.At(metres);
                var aside = ValleyCaves.Ground(tunnel.At(metres + .5f) - middle).Normalized().Orthogonal() * (Next() < .5f ? -1 : 1);
                if (!InWall(middle, aside, out var at) && !InWall(middle, aside = -aside, out at)) continue;
                world.Add(ThingKind.Saltpeter, at, amount, aside.Angle()).CaveFloor = middle.Y;
            }
        }

        float Next() => (float)random.NextDouble();
    }

    /// <summary>The point of the wall to one side of a passage's middle that has floor to stand on in front of it.</summary>
    private static bool InWall(Vector3 middle, Vector2 aside, out Vector2 at) =>
        ValleyCaves.Wall(middle, aside, Knee, WallReach, out at) && ValleyCaves.Map.Stand(at - aside * StandOff, middle.Y, out _);
}
