using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// The ferry: a welded steel workboat with a flat plank deck, a plywood cabin under a corrugated roof at the stern, an
/// outboard motor, tyres hung over the sides for fenders, and a ramp at the bow that drops onto the landing.
/// Its origin is the middle of the deck. The bow points along +Z, as a rowing boat's does.
/// </summary>
internal sealed class FerryModel {
    internal readonly Node3D Root = new();
    /// <summary>The hull and all it carries, which rides the waves about the middle of the deck.</summary>
    private readonly Node3D hull;
    private readonly Node3D ramp;
    /// <summary>Degrees the ramp stands up from level while the ferry sails.</summary>
    private const float RampRaised = 72;
    /// <summary>How much of the waves' slope under the hull a boat this long and heavy takes up.</summary>
    private const float Sway = .4f;
    private const float Draft = .32f, Bulwark = .52f, Plate = .05f;
    private const float Length = 2 * FerryPlan.HalfLength, Beam = 2 * FerryPlan.HalfBeam;
    private static Material Steel => Metal("5d7079", .62f, .35f);
    private static Material SteelDark => Metal("3f4a50", .7f, .3f);
    private static Material Rail => Metal("c7b36a", .55f, .3f);
    private static Material Plywood => Wood("c7a66e");
    private static Material Frame => Wood("74593b");
    private static Material RoofMetal => Metal("7d8a8f", .8f, .3f);
    private static Material Rubber => Mat("26282a", .95f);
    private static Material Glass => Mat("23323a", .25f);
    private static Material Dark => Mat("1b1c1d", .95f);
    private static PlaneMesh? opening;
    private static readonly string[] PlankTints = ["b99569", "ae8a61", "a37f5a", "b28a5f", "be9a70"];

    internal FerryModel() {
        hull = Pivot(Root, Vector3.Zero);
        Hull(hull);
        Deck(hull);
        Cabin(hull);
        Motor(hull);
        // The water is kept off the deck between the sides, as it is out of a rowing boat.
        WaterMask.Add(hull, opening ??= new PlaneMesh { Size = new Vector2(Beam, Length) }, Vector3.Up * Bulwark);
        ramp = Pivot(hull, new Vector3(0, 0, FerryPlan.HalfLength));
        Ramp(ramp);
        BuildShaders(Root);
    }

    private static void Hull(Node3D stage) {
        // The steel stops just under the planks, so the two never share a face.
        float depth = FerryPlan.Freeboard + Draft - .03f, middle = -.03f - depth / 2;
        // The pontoon's flat bottom rakes up under the bow and the stern.
        Box(stage, new(Beam, depth, Length - 1.4f), new(0, middle, 0), Steel);
        foreach (int end in new[] { -1, 1 }) {
            Box(stage, new(Beam, depth * .62f, .74f), new(0, middle + depth * .19f, end * (FerryPlan.HalfLength - .35f)), Steel);
            Box(stage, new(Beam - .02f, .06f, .98f), new(0, -depth + .21f, end * (FerryPlan.HalfLength - .49f)), SteelDark, new(end * -29, 0, 0));
        }
        foreach (int side in new[] { -1, 1 }) {
            float x = side * (FerryPlan.HalfBeam - Plate / 2);
            Box(stage, new(Plate, Bulwark, Length), new(x, Bulwark / 2, 0), Steel);
            Box(stage, new(.09f, .05f, Length + .04f), new(x, Bulwark + .025f, 0), Rail);
            Box(stage, new(.07f, .11f, Length), new(side * (FerryPlan.HalfBeam + .035f), -.07f, 0), SteelDark);
            // Old tyres hang over each side to take the knocks of coming alongside.
            foreach (float z in new[] { -2.9f, -.9f, 1.1f, 3.1f }) {
                // A plain disc with a dark middle reads as a tyre from the game's distance at a tenth of a ring's triangles.
                Cylinder(stage, .27f, .27f, .16f, new(side * (FerryPlan.HalfBeam + .1f), .04f, z), Rubber, new(0, 0, 90), 10);
                Cylinder(stage, .12f, .12f, .17f, new(side * (FerryPlan.HalfBeam + .1f), .04f, z), Dark, new(0, 0, 90), 6);
                Box(stage, new(.02f, .42f, .02f), new(side * (FerryPlan.HalfBeam + .05f), .31f, z), Dark);
            }
            Post(stage, .05f, .05f, .2f, new(side * (FerryPlan.HalfBeam - .2f), 0, FerryPlan.HalfLength - .3f), SteelDark, 8);
        }
        // The stern is closed by a plate with the motor's bracket on it.
        Box(stage, new(Beam, Bulwark, Plate), new(0, Bulwark / 2, -FerryPlan.HalfLength + Plate / 2), Steel);
        Box(stage, new(Beam, .05f, .09f), new(0, Bulwark + .025f, -FerryPlan.HalfLength + .045f), Rail);
    }

    private static void Deck(Node3D stage) {
        const int planks = 24;
        float spacing = Length / planks, width = Beam - 2 * Plate;
        for (int i = 0; i < planks; i++)
            Box(stage, new(width, .04f, spacing - .014f), new(0, -.02f, -FerryPlan.HalfLength + (i + .5f) * spacing), Wood(PlankTints[(i * 3) % PlankTints.Length]));
        // Two steel runners keep a cart's wheels in its lane.
        foreach (float x in new[] { FerryPlan.CartLane - .42f, FerryPlan.CartLane + .42f })
            Box(stage, new(.045f, .03f, FerryPlan.HalfLength - FerryPlan.CabinFront - .5f), new(x, .012f, (FerryPlan.HalfLength + FerryPlan.CabinFront) / 2), SteelDark);
    }

    private static void Cabin(Node3D stage) {
        float back = -FerryPlan.HalfLength + .22f, front = FerryPlan.CabinFront, depth = front - back, middle = (front + back) / 2;
        float half = FerryPlan.CabinHalfWidth, height = FerryPlan.CabinHeight, door = FerryPlan.WalkLane;
        const float wall = .06f, doorHalf = .42f, doorHeight = 1.72f;
        foreach (int side in new[] { -1, 1 }) {
            float x = side * (half - wall / 2);
            Box(stage, new(wall, .86f, depth), new(x, .43f, middle), Plywood);
            Box(stage, new(wall, height - 1.4f, depth), new(x, (height + 1.4f) / 2, middle), Plywood);
            Box(stage, new(wall * .5f, .54f, depth - .5f), new(x, 1.13f, middle), Glass);
            foreach (float z in new[] { back + .13f, front - .13f })
                Box(stage, new(wall + .02f, height, .25f), new(x, height / 2, z), Plywood);
        }
        Box(stage, new(2 * half, height, wall), new(0, height / 2, back + wall / 2), Plywood);
        // The front wall leaves a doorway in the walkers' lane, dark inside.
        float left = -half, right = half, doorLeft = door - doorHalf, doorRight = door + doorHalf;
        Box(stage, new(doorLeft - left, height, wall), new((doorLeft + left) / 2, height / 2, front - wall / 2), Plywood);
        Box(stage, new(right - doorRight, height, wall), new((doorRight + right) / 2, height / 2, front - wall / 2), Plywood);
        Box(stage, new(2 * doorHalf, height - doorHeight, wall), new(door, (height + doorHeight) / 2, front - wall / 2), Plywood);
        Box(stage, new(2 * doorHalf, doorHeight, .02f), new(door, doorHeight / 2, front - .5f), Dark);
        Box(stage, new(.62f, .5f, .02f), new((doorLeft + left) / 2, 1.15f, front + .005f), Glass);
        foreach (float x in new[] { doorLeft - .035f, doorRight + .035f })
            Box(stage, new(.07f, doorHeight + .07f, wall + .03f), new(x, (doorHeight + .07f) / 2, front - wall / 2), Frame);
        Box(stage, new(2 * doorHalf + .14f, .07f, wall + .03f), new(door, doorHeight + .035f, front - wall / 2), Frame);
        // A corrugated roof slopes back from over the door, with a lifebuoy on the wall under it.
        var slope = new Vector3(-6, 0, 0);
        Box(stage, new(2 * half + .3f, .05f, depth + .62f), new(0, height + .07f, middle + .12f), RoofMetal, slope);
        for (int i = 0; i < 9; i++)
            Box(stage, new(.035f, .03f, depth + .64f), new(-half - .08f + i * (2 * half + .16f) / 8, height + .108f, middle + .12f), SteelDark, slope);
        var buoy = Torus(stage, .13f, .23f, new(half - .5f, 1.2f, front + .06f), Mat("d9622b", .7f));
        buoy.RotationDegrees = new(90, 0, 0);
    }

    private static void Motor(Node3D stage) {
        float z = -FerryPlan.HalfLength - .14f;
        Box(stage, new(.34f, .3f, .1f), new(0, .34f, -FerryPlan.HalfLength - .03f), SteelDark);
        Box(stage, new(.3f, .34f, .44f), new(0, .62f, z - .08f), Mat("2c3033", .5f, .2f));
        Box(stage, new(.31f, .05f, .45f), new(0, .47f, z - .08f), Mat("b23a2e", .6f));
        Box(stage, new(.1f, .95f, .14f), new(0, -.02f, z - .04f), SteelDark);
        Box(stage, new(.05f, .05f, .5f), new(0, .68f, z + .36f), Dark);
    }

    private static void Ramp(Node3D pivot) {
        float width = 2 * FerryPlan.RampHalfWidth, length = FerryPlan.RampLength;
        Box(pivot, new(width, .05f, length), new(0, -.025f, length / 2), Steel);
        foreach (int side in new[] { -1, 1 })
            Box(pivot, new(.06f, .13f, length), new(side * (FerryPlan.RampHalfWidth - .03f), .04f, length / 2), SteelDark);
        // Welded bars across the plate give boots and wheels something to bite on.
        for (int i = 0; i < 6; i++)
            Box(pivot, new(width - .16f, .02f, .035f), new(0, .008f, .16f + i * (length - .3f) / 5), SteelDark);
        Cylinder(pivot, .045f, .045f, width + .1f, Vector3.Zero, SteelDark, new(0, 0, 90), 8);
    }

    /// <summary>
    /// Puts the ferry on the sea at a spot with its bow along <paramref name="bow"/>, riding the waves under it, and
    /// sets its ramp <paramref name="down"/> of the way from raised to resting with its tip <paramref name="tipHeight"/> above the valley floor.
    /// </summary>
    internal void Float(Vector2 at, Vector2 bow, float seaLevel, bool still, float down, float tipHeight) {
        var side = bow.Orthogonal();
        float fore = LakeAppearance.SeaHeight(at + bow * 3, still), aft = LakeAppearance.SeaHeight(at - bow * 3, still);
        float right = LakeAppearance.SeaHeight(at + side * 1.2f, still), left = LakeAppearance.SeaHeight(at - side * 1.2f, still);
        float deck = seaLevel - LakeAppearance.Level + FerryPlan.Freeboard + (fore + aft + left + right) / 4;
        Root.Position = new Vector3(at.X, deck, at.Y);
        Root.Rotation = new Vector3(0, MathF.Atan2(bow.X, bow.Y), 0);
        hull.Rotation = new Vector3(Sway * MathF.Atan2(aft - fore, 6), 0, Sway * MathF.Atan2(right - left, 2.4f));
        float resting = Mathf.RadToDeg(MathF.Asin(Math.Clamp((deck - tipHeight) / FerryPlan.RampLength, -.6f, .6f)));
        ramp.RotationDegrees = new Vector3(Mathf.Lerp(-RampRaised, resting, Mathf.SmoothStep(0, 1, down)), 0, 0);
    }

    /// <summary>Where a point of the ferry's plan lies on the deck as drawn, in the scene the ferry floats in.</summary>
    internal Vector3 OnDeck(Vector2 plan) => Root.Transform * hull.Transform * new Vector3(plan.Y, 0, plan.X);

    /// <summary>Where a point of the plan past the bow lies on the ramp as drawn.</summary>
    internal Vector3 OnRamp(Vector2 plan) =>
        Root.Transform * hull.Transform * ramp.Transform * new Vector3(plan.Y, 0, Math.Max(0, plan.X - FerryPlan.HalfLength));
}
