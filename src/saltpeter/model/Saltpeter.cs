using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Saltpeter, the pale mineral that crusts the floors of the cave's passages.</summary>
public static class Saltpeter {
    public const string Item = "saltpeter";
    /// <summary>The milestone a world reaches when a player first sees a deposit.</summary>
    internal const string Seen = "saw_saltpeter";
    /// <summary>The least and the most saltpeter a deposit starts with.</summary>
    public const int Least = 10, Most = 200;
    /// <summary>Metres of passage between one deposit and the next, about, and how far from a passage's ends they keep.</summary>
    private const float Apart = 24, FromEnds = 5;
    /// <summary>Metres across the largest deposit's foot, which a spot of floor has to hold.</summary>
    private const float Foot = .6f;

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
    /// Lays the deposits of a new world along the passages where a player can walk or bend, to one side of the floor.
    /// Each holds its own amount, and none fills up again.
    /// </summary>
    internal static void Furnish(World world) {
        var random = new Random(4127);
        foreach (var tunnel in ValleyCaves.Map.Tunnels) {
            if (tunnel.Room || tunnel.Stance == CaveStance.Crawling || tunnel.Length < 2 * FromEnds + 2) continue;
            for (float metres = FromEnds + Next() * Apart * .5f; metres < tunnel.Length - FromEnds; metres += Apart * (.7f + .6f * Next())) {
                int amount = Least + (int)MathF.Round((Most - Least) * Next() * Next());
                var middle = tunnel.At(metres);
                var along = ValleyCaves.Ground(tunnel.At(metres + .5f) - middle).Normalized();
                var at = ValleyCaves.OnFloor(middle, along, 0, Next() < .5f ? -2 : 2, Foot);
                world.Add(ThingKind.Saltpeter, ValleyCaves.Ground(at), amount).CaveFloor = at.Y;
            }
        }

        float Next() => (float)random.NextDouble();
    }
}
