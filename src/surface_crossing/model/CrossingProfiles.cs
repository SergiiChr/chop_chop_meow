using Godot;

namespace ChopChopMeow;

/// <summary>
/// The keyed movement of each kind of crossing, as shares of its time: where the body travels between the two supports
/// and how its weight, trunk, arms and boots move on the way.
/// The game moves a walker along the body's path (<see cref="SurfaceCrossing.BodyAt"/>), and the view poses them from
/// the same keys, so a walker is drawn where the game has them.
/// </summary>
internal static class CrossingProfiles {
    /// <summary>The share of a hand landing at which the lower boot touches down, and from which the body rises out of its crouch.</summary>
    internal const float Touchdown = .53f, RiseFrom = .70f;
    /// <summary>How far toward the landing's support the body travels in a hand landing's crouch, from -1 at the start to 1 at the end.</summary>
    internal const float CrouchTravel = .62f;

    internal static float Ramp(float t, float from, float to) => Mathf.Clamp((t - from) / (to - from), 0, 1);

    internal static float Window(float t, float start, float hold, float release, float end) =>
        Mathf.SmoothStep(start, hold, t) * (1 - Mathf.SmoothStep(release, end, t));

    internal static Body At(Body[] keys, float t) {
        for (int i = 1; i < keys.Length; i++) {
            var a = keys[i - 1];
            var b = keys[i];
            if (t > b.Time) continue;
            float u = Ramp(t, a.Time, b.Time);
            float pose = u * u * (3 - 2 * u);
            return new Body(t, Mathf.Lerp(a.Travel, b.Travel, u), Mathf.Lerp(a.Level, b.Level, pose), Mathf.Lerp(a.Hips, b.Hips, pose),
                Mathf.Lerp(a.Lean, b.Lean, pose), Mathf.Lerp(a.Head, b.Head, pose), Mathf.Lerp(a.Side, b.Side, pose),
                Mathf.Lerp(a.Arm, b.Arm, pose), Mathf.Lerp(a.Counter, b.Counter, pose), Mathf.Lerp(a.Out, b.Out, pose), Mathf.Lerp(a.Elbow, b.Elbow, pose));
        }
        return keys[^1];
    }

    internal static Foot At(Foot[] keys, float t) {
        for (int i = 1; i < keys.Length; i++) {
            var a = keys[i - 1];
            var b = keys[i];
            if (t > b.Time) continue;
            float u = Mathf.SmoothStep(a.Time, b.Time, t);
            return new Foot(t, Mathf.Lerp(a.Across, b.Across, u), Mathf.Lerp(a.Level, b.Level, u),
                Mathf.Lerp(a.Clearance, b.Clearance, u), Mathf.Lerp(a.Toe, b.Toe, u), Mathf.Lerp(a.Aside, b.Aside, u));
        }
        return keys[^1];
    }

    // Travel is relative to the lip (-1 at Start, 1 at End). Level moves from the starting surface to the destination.
    internal readonly record struct Body(float Time, float Travel, float Level, float Hips = .77f,
        float Lean = 0, float Head = 0, float Side = 0, float Arm = 10, float Counter = 13, float Out = 9, float Elbow = 18);

    // The sole may stay on one surface, arc clear over the lip, or turn about the toe while it pushes.
    internal readonly record struct Foot(float Time, float Across, float Level, float Clearance = 0, float Toe = 0, float Aside = 0);

    internal readonly record struct Profile(Body[] Body, Foot[] Lead, Foot[] Trail, int Hands = 0,
        float HandPlant = 0, float HandRelease = 0, float FlightStart = 0, float FlightEnd = 0, float LaunchLift = 0);

    internal static readonly Profile[] Profiles = [
        // Step up. No separate crouch. The higher foot takes the weight of an otherwise ordinary stride.
        new(
            [new(0, -1, 0), new(.32f, -.35f, .1f, .756f, 5), new(.52f, -.04f, .56f, .765f, 7),
                new(.72f, .42f, .99f, .767f, 3), new(1, 1, 1)],
            [new(0, -.74f, 0), new(.22f, -.20f, 1, .07f, -9), new(.38f, .20f, 1), new(.73f, .20f, 1, 0, 16), new(1, .79f, 1)],
            [new(0, -.64f, 0), new(.48f, -.38f, 0), new(.58f, -.38f, 0, 0, 31), new(.70f, -.19f, 1, .08f, 18), new(.89f, .64f, 1), new(1, .64f, 1)]),
        // Push step. Dwell over the upper boot and extend the lower leg to push through the raised heel.
        new(
            [new(0, -1, 0), new(.22f, -.63f, 0, .68f, 13, 6), new(.37f, -.32f, .08f, .72f, 22, 8, -4, 17),
                new(.57f, -.04f, .57f, .75f, 26, 8, -5, 26), new(.78f, .48f, 1, .77f, 10), new(1, 1, 1)],
            [new(0, -.76f, 0), new(.25f, -.20f, 1, .11f, -13), new(.38f, .22f, 1), new(.80f, .22f, 1, 0, 14), new(1, .81f, 1)],
            [new(0, -.68f, 0), new(.28f, -.44f, 0), new(.52f, -.44f, 0, 0, 27), new(.60f, -.44f, 0, 0, 42),
                new(.72f, -.18f, 1, .105f, 7), new(.88f, .65f, 1), new(1, .65f, 1)]),
        // Hand step. One low, forward shoulder loads over the opposite knee and palm.
        new(
            [new(0, -1, 0), new(.19f, -.61f, 0, .65f, 42, 13, 5, 30, 16, 18, 29),
                new(.36f, -.44f, .06f, .64f, 56, 16, 8, 38, 12, 23, 44),
                new(.52f, -.22f, .27f, .60f, 60, 19, 9, 32, 18, 25, 44),
                new(.66f, .12f, .72f, .66f, 48, 15, 7), new(.82f, .50f, 1, .73f, 23, 8), new(1, 1, 1)],
            [new(0, -.73f, 0), new(.28f, -.13f, 1, .08f, -10), new(.41f, .23f, 1), new(.75f, .23f, 1),
                new(.84f, .23f, 1, 0, 24), new(1, .81f, 1)],
            [new(0, -.68f, 0), new(.25f, -.49f, 0), new(.51f, -.49f, 0, 0, 38),
                new(.62f, -.36f, .49f, .085f, 29), new(.74f, -.15f, 1, .13f), new(.89f, .64f, 1), new(1, .64f, 1)],
            Hands: 1, HandPlant: .25f, HandRelease: .56f),
        // Leg over. The raised knee goes out around its hand, then the hips follow the sole onto the top.
        new(
            [new(0, -1, 0), new(.18f, -.53f, .04f, .65f, 46, 13, 2, 40, 0, 21, 34),
                new(.34f, -.39f, .19f, .63f, 57, 17, -5, 50, 0, 26, 52),
                new(.52f, -.25f, .38f, .54f, 60, 19, -14, 50, 0, 28, 54),
                new(.67f, .03f, .65f, .48f, 62, 13, -13), new(.79f, .31f, .94f, .62f, 33, 9, -5), new(1, 1, 1)],
            [new(0, -.72f, 0), new(.23f, -.30f, .46f, .06f, -22, .20f), new(.48f, -.18f, 1, .18f, -8, .36f),
                new(.61f, .25f, 1, 0, 0, .29f), new(.79f, .25f, 1, 0, 16, .29f), new(1, .83f, 1)],
            [new(0, -.69f, 0), new(.29f, -.40f, 0, 0, 24), new(.44f, -.40f, 0, 0, 48),
                new(.57f, -.24f, .65f, .09f, 13), new(.70f, -.15f, 1, .14f, 7), new(.88f, .57f, 1), new(1, .57f, 1)],
            Hands: 2, HandPlant: .22f, HandRelease: .68f),
        // Muscle up. Take off into a high grip, pull chest past the edge, then press while the boots tuck.
        new(
            [new(0, -1, 0), new(.12f, -.65f, 0, .64f, 3, -8, 0, 58, 0, 16, 22),
                new(.25f, -.42f, .25f, .62f, -6, -20, 0, 135, 0, 18, 23),
                new(.42f, -.30f, .42f, .60f, 2, -11, 0, 145, 0, 22, 52),
                new(.55f, -.26f, .57f, .58f, 38, 5, 0, 75, 0, 23, 71),
                new(.68f, -.19f, .77f, .49f, 62, 16, 0, 46, 0, 24, 52),
                new(.81f, .11f, .94f, .46f, 48, 15, -5), new(.91f, .53f, 1, .63f, 24, 10), new(1, 1, 1)],
            [new(0, -.67f, 0), new(.13f, -.43f, 0, 0, 27), new(.29f, -.175f, .23f, 0, -82),
                new(.43f, -.175f, .23f, 0, -77), new(.58f, -.27f, .56f, .04f, 10), new(.73f, -.18f, 1, .12f, 21, .12f),
                new(.83f, .27f, 1, 0, 0, .12f), new(1, .83f, 1)],
            [new(0, -.72f, 0), new(.17f, -.42f, 0, 0, 38), new(.36f, -.175f, .41f, 0, -76),
                new(.53f, -.24f, .45f, .07f, 32), new(.79f, -.16f, 1, .14f, 22), new(.95f, .65f, 1), new(1, .65f, 1)],
            Hands: 2, HandPlant: .24f, HandRelease: .74f),
        // Step down. Lower on the upper stance leg and catch the lower ground with the other boot.
        new(
            [new(0, -1, 0), new(.24f, -.44f, .16f, .69f, 9, 7, 1), new(.44f, -.10f, .61f, .72f, 12, 8, 3),
                new(.63f, .40f, 1, .69f, 10, 3), new(.82f, .70f, 1, .75f, 4), new(1, 1, 1)],
            [new(0, .64f, 1), new(.22f, .10f, 1, .06f, 8), new(.33f, -.20f, .58f, .02f, 21),
                new(.47f, -.47f, 0, 0, 8), new(.76f, -.47f, 0), new(1, -.86f, 0)],
            [new(0, .73f, 1), new(.23f, .19f, 1), new(.47f, .19f, 1, 0, 35), new(.56f, .19f, 1, 0, 46),
                new(.67f, -.08f, 1, .08f, 19), new(.86f, -.65f, 0), new(1, -.65f, 0)]),
        // Hop down. A little air between a one-foot takeoff and an almost staggered landing.
        new(
            [new(0, -1, 0), new(.22f, -.22f, 0, .73f, 7, 6, 0, 21, 16, 16, 32),
                new(.34f, .06f, 0, .71f, 10, 5, 0, 36, 13, 23, 48), new(.55f, .51f, 1, .73f, 10, 9, 0, 45, 8, 23, 55),
                new(.67f, .60f, 1, .60f, 19, 8, 0, 46, 7, 22, 53), new(.82f, .77f, 1, .73f, 8), new(1, 1, 1)],
            [new(0, .64f, 1), new(.25f, -.06f, 1, .12f, 5), new(.40f, -.31f, .79f, .04f, 18),
                new(.57f, -.53f, 0, 0, 11), new(.76f, -.53f, 0), new(1, -.91f, 0)],
            [new(0, .72f, 1), new(.18f, .19f, 1), new(.26f, .19f, 1, 0, 38), new(.40f, -.20f, .84f, .09f, 17),
                new(.62f, -.43f, 0), new(.74f, -.43f, 0, 0, 14), new(.92f, -.81f, 0), new(1, -.81f, 0)],
            FlightStart: .26f, FlightEnd: .57f, LaunchLift: .055f),
        // Jump down. More flight and a two-foot catch before the knees and arms absorb the landing.
        new(
            [new(0, -1, 0), new(.14f, -.43f, 0, .63f, 17, 5, 0, -18, 5, 19, 31),
                new(.26f, -.10f, 0, .76f, 5, 6, 0, 39, 11, 23, 36), new(.48f, .37f, 1, .68f, 12, 10, 0, 53, 4, 24, 52),
                new(.60f, .57f, 1, .74f, 12, 10, 0, 58, 3, 22, 46), new(.73f, .62f, 1, .48f, 41, 19, 0, 79, 5, 22, 64),
                new(.87f, .73f, 1, .64f, 20, 8, 0, 42, 8, 17, 37), new(1, 1, 1)],
            [new(0, .65f, 1), new(.25f, -.08f, 1, .13f, -6), new(.42f, -.31f, .83f, .14f, 27),
                new(.60f, -.55f, 0, 0, 13), new(.81f, -.55f, 0), new(1, -.98f, 0)],
            [new(0, .72f, 1), new(.17f, .19f, 1), new(.25f, .19f, 1, 0, 45), new(.42f, -.23f, .81f, .17f, 18),
                new(.60f, -.48f, 0, 0, 14), new(.80f, -.48f, 0, 0, 12), new(.97f, -.81f, 0), new(1, -.81f, 0)],
            FlightStart: .25f, FlightEnd: .60f, LaunchLift: .084f),
        // Hand landing. Catch the fall in a low split stance, then leave the floor by the leading boot.
        new(
            [new(0, -1, 0), new(.12f, -.40f, 0, .68f, 13, 5, 0, -5, 7, 21, 24),
                new(.21f, -.05f, 0, .75f, 8, 4, 0, 27, 8, 24, 34),
                new(.38f, .31f, .8f, .70f, 12, 8, 0, 49, 9, 36, 34),
                new(Touchdown, .56f, 1, .69f, 23, 15, 7, 62, 14, 27, 40),
                new(.59f, .60f, 1, .38f, 47, 22, 22, 36, 11, 31, 33),
                new(.65f, CrouchTravel, 1, .32f, 55, 28, 24, 20, 10, 33, 29),
                new(RiseFrom, CrouchTravel, 1, .34f, 51, 25, 22, 20, 9, 30, 28),
                new(.79f, .73f, 1, .52f, 34, 18, 12, 24, 9, 28, 33),
                new(.90f, .90f, 1, .73f, 14, 8, 4, 21, 8, 18, 29), new(1, 1, 1)],
            [new(0, .65f, 1), new(.22f, -.08f, 1, .11f, -3), new(.36f, -.33f, .76f, .14f, 20),
                new(.46f, -.65f, .39f, .05f, 10), new(Touchdown, -1.04f, 0), new(1, -1.04f, 0)],
            [new(0, .71f, 1), new(.15f, .19f, 1), new(.22f, .19f, 1, 0, 43), new(.36f, -.21f, .78f, .12f, 25),
                new(.48f, -.42f, .28f, .06f, 39), new(Touchdown, -.49f, 0, 0, 30),
                new(.62f, -.49f, 0, 0, 54), new(.76f, -.49f, 0, 0, 54), new(1, -.49f, 0, 0, 54)],
            FlightStart: .21f, FlightEnd: Touchdown, LaunchLift: .034f)
    ];
}
