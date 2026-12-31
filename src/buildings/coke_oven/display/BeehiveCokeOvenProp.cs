using System;
using Godot;
using static ChopChopMeow.BeehiveCokeOvenShape;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The oven's brickwork, Coal pan and the light down in the loading hatch.</summary>
internal sealed class BeehiveCokeOvenProp : HearthProp {
    // Ankle height and distance from the hatch center. Both boots finish on the landing.
    internal static readonly Vector2[] Treads = [
        new(.24f, 2.135f), new(.48f, 1.89f), new(.72f, 1.645f), new(.96f, 1.40f),
        new(1.20f, 1.155f), new(1.44f, .815f), new(1.44f, .76f),
    ];
    internal static Vector2 Apron => Treads[^1];
    private static readonly StandardMaterial3D Tread = Stone("968772", .95f);
    private static readonly StandardMaterial3D DarkIron = Metal("393534", .77f, .55f);
    internal readonly MeshInstance3D Glow;
    internal readonly CokeOvenPan Pan;

    internal BeehiveCokeOvenProp() {
        Add(Body, Masonry, Brick, Vector3.Zero);
        var floor = new Vector3(2.2f, 1, 2.2f);
        Add(Body, Bed, Soot, new Vector3(0, .177f, 0), scale: floor);
        Glow = Add(Body, Embers, FurnaceShape.Flame, new Vector3(0, .2f, 0), scale: floor);
        Glow.Hide();
        Vent = new Vector3(0, BeehiveCokeOven.HatchHeight, 0);
        Light = WorldModels.Light(Body, Vent - Vector3.Up * .14f, 2.1f);

        BuildSteps();
        BuildRakingDoor();
        Pan = new CokeOvenPan(Body);
        Pan.Root.Hide();
    }

    private void BuildSteps() {
        var bed = Stone("5b5247");
        // The caps slightly overhang the masonry below them.
        for (int i = 0; i < 5; i++) Step(Treads[i].X, Treads[i].Y - .10f, i == 0 ? .33f : .27f);
        Step(Apron.X, .756f, .405f);
        void Step(float height, float center, float depth) {
            Box(Body, new Vector3(.68f, height - .066f, depth - .018f), new Vector3(0, (height - .066f) / 2, center - .014f), bed);
            Box(Body, new Vector3(.72f, .07f, depth), new Vector3(0, height - .035f, center), Tread);
        }
    }

    private void BuildRakingDoor() {
        void Fit(Vector3 size, Vector3 center, Material material) =>
            Box(Body, 1.5f * size, Vector3.Right * .13f + 1.5f * center, material);
        // The frame stands proud of the curved wall, with an air gap below the iron door.
        Fit(new Vector3(.275f, .083f, .85f), new Vector3(1.045f, .045f, 0), Tread);
        Fit(new Vector3(.138f, .46f, .59f), new Vector3(1.028f, .301f, 0), Soot);
        Fit(new Vector3(.025f, .385f, .531f), new Vector3(1.113f, .318f, 0), DarkIron);
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 2; i++)
                Fit(new Vector3(.26f, .172f, .134f), new Vector3(1.02f, .17f + .176f * i, side * .338f), Tread);
        foreach (float height in (ReadOnlySpan<float>)[.194f, .393f]) {
            Fit(new Vector3(.034f, .039f, .487f), new Vector3(1.138f, height, -.08f), Iron);
            Fit(new Vector3(.044f, .087f, .041f), new Vector3(1.16f, height, -.29f), DarkIron);
        }
        Fit(new Vector3(.036f, .132f, .036f), new Vector3(1.163f, .261f, .19f), Iron);
        Fit(new Vector3(.042f, .033f, .203f), new Vector3(1.147f, .315f, .26f), Iron);
    }

    internal static Node3D EmptyPan(Node3D parent) {
        var pan = Pivot(parent, Vector3.Zero);
        Box(pan, new Vector3(.32f, .01f, .34f), new Vector3(0, -.012f, 0), Iron);
        for (int side = -1; side <= 1; side += 2) {
            Box(pan, new Vector3(.011f, .085f, .34f), new Vector3(side * .16f, .032f, 0), Iron, new Vector3(0, 0, -side * 7));
            Box(pan, new Vector3(.09f, .03f, .032f), new Vector3(side * .192f, 0, -.119f), DarkIron);
        }
        Box(pan, new Vector3(.32f, .085f, .011f), new Vector3(0, .032f, -.161f), Iron);
        return pan;
    }
}
