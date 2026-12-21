using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Where a den's guard holds a player it drags, and where it stands to hold them there, measured on the drawn models:
/// the boot or wrist of the player as they are drawn dragged (<see cref="CaveDrag"/>), and the jaws of the wolf as it
/// is drawn tugging (<see cref="WolfModel.Tug"/>). The game stands the guard where its jaws reach that grip, so the guard
/// is drawn where the game has it with its jaws on the boot or the wrist.
/// </summary>
internal static class DenDrag {
    /// <summary>Metres of drag over one cycle of the player's bracing, catching at the wall and giving way.</summary>
    internal const float Stride = .63f;
    /// <summary>Seconds of one cycle of the guard's three tugs.</summary>
    internal const float TugSeconds = 2.16f;

    /// <summary>
    /// Where the boot the guard holds by the leg is at each ninth of <see cref="Stride"/>, with the leg still and with it
    /// kicked fully out: across the pull, up from the floor and along the pull from the place the game has the player at,
    /// in metres. Across counts to the left of one facing the way they are pulled.
    /// </summary>
    private static readonly Vector3[] LegStill = [new(-.090f, .344f, .155f), new(-.088f, .361f, .164f), new(-.103f, .388f, .178f),
        new(-.117f, .397f, .182f), new(-.118f, .394f, .179f), new(-.115f, .377f, .163f), new(-.078f, .332f, .133f), new(-.069f, .323f, .135f), new(-.088f, .342f, .153f)];
    private static readonly Vector3[] LegKicked = [new(-.090f, .184f, .167f), new(-.100f, .201f, .167f), new(-.149f, .234f, .172f),
        new(-.185f, .251f, .177f), new(-.183f, .247f, .176f), new(-.160f, .223f, .172f), new(-.071f, .175f, .165f), new(-.050f, .166f, .165f), new(-.087f, .182f, .167f)];
    /// <summary>The same for the wrist the guard holds by the arm, which a punch with the other hand leaves where it is.</summary>
    private static readonly Vector3[] Arm = [new(-.070f, .181f, 1.023f), new(-.065f, .182f, 1.022f), new(-.065f, .198f, .996f),
        new(-.065f, .198f, .996f), new(-.065f, .193f, 1.005f), new(-.069f, .186f, 1.023f), new(-.085f, .176f, .980f), new(-.077f, .179f, 1.000f), new(-.070f, .182f, 1.023f)];

    /// <summary>
    /// Where the guard holds a player it drags <paramref name="pulled"/> metres so far, by the arm or by the leg with that
    /// leg <paramref name="kick"/> of the way out in a kick: across the pull, up and along it, as <see cref="LegStill"/>.
    /// </summary>
    internal static Vector3 Grip(bool byArm, float pulled, float kick) {
        float at = Mathf.PosMod(pulled / Stride, 1) * LegStill.Length;
        int below = (int)at % LegStill.Length, above = (below + 1) % LegStill.Length;
        Vector3 Between(Vector3[] keys) => keys[below].Lerp(keys[above], at - (int)at);
        return byArm ? Between(Arm) : Between(LegStill).Lerp(Between(LegKicked), kick);
    }

    /// <summary>
    /// How far ahead of its middle a tugging guard's jaws reach, with its jaws each twentieth of a metre higher from
    /// 0.15 m in the model's own height: at rest between heaves, and at the height of a heave.
    /// </summary>
    private static readonly (float Still, float Heave)[] Bites = [(.187f, .137f), (.033f, -.099f), (.196f, -.019f), (.380f, .147f),
        (.510f, .284f), (.595f, .378f), (.651f, .443f), (.690f, .487f)];
    private const float LowestBite = .15f, BiteStep = .05f;

    /// <summary>
    /// How high a guard holds its jaws for a grip <paramref name="up"/> metres off the floor, in its own height: a wolf
    /// keeps low in a crawl (<see cref="CaveDens.CrawlHeight"/>).
    /// </summary>
    internal static float JawsUp(float up) => Math.Max(.07f, up / CaveDens.CrawlHeight);

    /// <summary>How far ahead of its middle a guard's jaws reach, holding them <paramref name="jawsUp"/> up, <paramref name="done"/> of the way through its tugs.</summary>
    internal static float Bite(float jawsUp, float done) {
        float at = Math.Clamp((jawsUp - LowestBite) / BiteStep, 0, Bites.Length - 1);
        int below = Math.Min((int)at, Bites.Length - 2);
        var (low, high) = (Bites[below], Bites[below + 1]);
        float heave = DoorTug.HeavePulse(DoorTug.TugPhase(done).U);
        return Mathf.Lerp(Mathf.Lerp(low.Still, low.Heave, heave), Mathf.Lerp(high.Still, high.Heave, heave), at - below);
    }

    /// <summary>
    /// Where a guard stands to hold a player at <paramref name="player"/> who is pulled along <paramref name="pull"/>, a
    /// unit vector toward the den, and how far through its tugs it is after <paramref name="tugging"/> seconds of them.
    /// </summary>
    internal static Vector2 GuardAt(Vector2 player, Vector2 pull, bool byArm, float pulled, float kick, float tugging) {
        var grip = Grip(byArm, pulled, kick);
        var across = new Vector2(pull.Y, -pull.X);
        return player + across * grip.X + pull * (grip.Z + Bite(JawsUp(grip.Y), TugDone(tugging)));
    }

    /// <summary>How far through its cycle of tugs a guard is after so many seconds of them, from 0 to 1.</summary>
    internal static float TugDone(float tugging) => Mathf.PosMod(tugging, TugSeconds) / TugSeconds;
}
