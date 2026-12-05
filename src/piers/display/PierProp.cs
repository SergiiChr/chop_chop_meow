using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The pier's landings, plank deck, shed and working dry dock.</summary>
internal sealed class PierProp : Prop {
    internal static readonly Aabb ShedPick = new(new(-4.26f, .43f, 1), new(3.39f, 2.54f, 3.73f));
    internal static readonly Aabb[] DeckPicks = [PickOf(PierSite.MainDeck), PickOf(PierSite.WestApron), PickOf(PierSite.Finger)];
    internal static readonly Aabb PlanPick = new(new(-4.35f, -.05f, -1.4f), new(5.55f, .44f, 2.1f));
    internal const float CradleHeight = PierSite.DeckHeight + .25f;
    private static Material Joist => Wood("745238");
    private static Material Trim => Wood("684b33");
    private static Material RoofMetal => Metal("785044", .83f, .24f);
    private static Material Fastener => Metal("666866", .7f, .45f);
    private static readonly string[] PlankTints = ["bc986e", "b58f66", "aa845e", "b58a60", "c29d74"];
    private readonly Node3D survey, foundations, deck, shed, roof, launch, tools, planFooting;
    private readonly StockPile planks, bricks;
    private readonly BoatModel work;
    private readonly Node3D layingPlank, mallet;
    internal bool ShowsDeck => deck.Visible;
    internal bool ShowsShed => shed.Visible;
    internal readonly LocalClock Building = new(1);
    internal readonly LocalClock BoatWork = new(.10f);
    private PierStage shown = (PierStage)(-1);
    private float planHeight = float.NaN;

    internal PierProp() {
        survey = Pivot(Body, Vector3.Zero);
        planFooting = Pivot(survey, Vector3.Zero);
        Survey(planFooting);
        planks = new StockPile(survey, new(-3.65f, .055f, -.04f), new(1.22f, 1.1f), 110, .82f);
        bricks = new StockPile(survey, new(-1.88f, .055f, -.25f), new(.86f, .76f), 105, 1.05f);
        foundations = Pivot(Body, Vector3.Zero);
        Foundations(foundations);
        deck = Pivot(Body, Vector3.Zero);
        Deck(deck);
        shed = Pivot(Body, Vector3.Zero);
        roof = Pivot(shed, Vector3.Zero);
        launch = Pivot(shed, Vector3.Zero);
        tools = Pivot(shed, Vector3.Zero);
        BuildShed(shed, roof, launch, tools);
        work = new BoatModel();
        Body.AddChild(work);
        layingPlank = Pivot(Body, Vector3.Zero);
        Box(layingPlank, new(.20f, .038f, 2.25f), Vector3.Zero, Wood("c18b59"));
        mallet = ActorRig.Tool("steel_hammer");
        Body.AddChild(mallet);
        work.Hide();
        layingPlank.Hide();
        mallet.Hide();
        survey.Hide();
    }

    private static Vector3 V(float x, float height, float z) => new(x, height + PierSite.DeckHeight, z);

    private static Aabb PickOf(Rect2 deck) => new(
        V(deck.Position.X, -.18f, deck.Position.Y), new Vector3(deck.Size.X, .21f, deck.Size.Y));

    private static void Survey(Node3D stage) {
        var stake = Wood("ab7e46");
        foreach (float x in new[] { -4.26f, 1.09f })
            foreach (float z in new[] { -1.28f, .58f })
                Box(stage, new(.077f, .47f, .077f), new(x, .11f, z), stake);
        foreach (float x in new[] { -4.26f, 1.09f })
            Box(stage, new(.024f, .023f, 1.86f), new(x, .30f, -.35f), Mat("dcb572"));
        foreach (float z in new[] { -1.28f, .58f })
            Box(stage, new(5.35f, .023f, .024f), new(-1.585f, .30f, z), Mat("dcb572"));
    }

    private static void Foundations(Node3D stage) {
        float fingerEnd = PierSite.Finger.End.Y;
        foreach (var point in new Vector2[] { new(-4.0f, -.34f), new(.76f, -.34f), new(-4.0f, 4.39f), new(.76f, 4.39f), new(.76f, 8.44f),
            new(.76f, fingerEnd - .56f), new(-1.24f, fingerEnd - .56f) }) {
            Box(stage, new(.54f, 1.28f, .54f), V(point.X, -.84f, point.Y), Joist);
            if (point.X < 0 || point.Y > 5) continue;
            for (int row = 0; row < 2; row++) {
                for (int across = -1; across <= 1; across += 2) {
                    var p = point + (row == 0 ? Vector2.Right : Vector2.Down) * (across * .16f);
                    StoneBrickShape.AddMasonryBrick(stage, V(p.X, -.21f - row * .14f, p.Y),
                        new(.311f, .139f, .55f), row * Mathf.Pi / 2);
                }
            }
        }
        foreach (float x in new[] { -4.04f, -.97f, .75f }) {
            float end = x < -2 ? 5.16f : fingerEnd - .04f;
            Box(stage, new(.19f, .19f, end + 1.29f), V(x, -.155f, (end - 1.29f) / 2), Joist);
        }
        foreach (float z in new[] { -.35f, 4.39f, 8.44f, fingerEnd - .56f }) {
            float start = z > 5.2f ? -1.66f : -4.36f;
            Box(stage, new(1.16f - start, .20f, .20f), V((1.16f + start) / 2, -.185f, z), Joist);
        }
    }

    private static void Deck(Node3D stage) {
        PlankRun(stage, PierSite.MainDeck, 16);
        PlankRun(stage, PierSite.WestApron, 1);
        // The long finger's planks run along it, eight wide, which takes fewer boards than laying them across.
        PlankRun(stage, PierSite.Finger, 8, lengthwise: true);
        for (int step = 0; step < PierSite.StairCount; step++)
            Box(stage, new(PierSite.StairWidth, PierSite.StairThickness, PierSite.StairDepth),
                new(PierSite.Shed.X, PierSite.StairTop(step) - PierSite.StairThickness / 2, PierSite.StairCenter(step)), Joist);

        // Rub rails below the three mooring cleats keep the hulls off the edges of the planks.
        foreach (var rail in PierSite.RubRails) {
            var at = rail.GetCenter();
            Box(stage, new(rail.Size.X, .28f, rail.Size.Y), V(at.X, -.095f, at.Y), Trim);
        }
        foreach (var cleat in new Vector2[] { new(1.04f, 2.15f), new(1.04f, 6.55f), new(1.04f, 10.95f) }) {
            Box(stage, new(.073f, .13f, .12f), V(cleat.X, .056f, cleat.Y), Fastener);
            Box(stage, new(.11f, .058f, .31f), V(cleat.X, .122f, cleat.Y), Fastener);
        }
        foreach (float z in new[] { -.65f, 1.02f, 4.9f }) {
            Box(stage, new(.115f, .95f, .115f), V(-4.34f, .40f, z), Joist);
            if (z < 2) Box(stage, new(.072f, .112f, z < 0 ? 1.73f : 3.91f),
                V(-4.34f, .74f, z + (z < 0 ? .83f : 1.95f)), Trim);
        }
    }

    private static void PlankRun(Node3D root, Rect2 deck, int count, bool lengthwise = false) {
        float spacing = (lengthwise ? deck.Size.X : deck.Size.Y) / count;
        for (int i = 0; i < count; i++) {
            var tint = Wood(PlankTints[(i * 3) % PlankTints.Length]);
            if (lengthwise) Box(root, new(spacing - .018f, .081f, deck.Size.Y), V(deck.Position.X + (i + .5f) * spacing, -.0405f, deck.GetCenter().Y), tint);
            else Box(root, new(deck.Size.X, .081f, spacing - .018f), V(deck.GetCenter().X, -.0405f, deck.Position.Y + (i + .5f) * spacing), tint);
        }
    }

    private static void ShedWall(Node3D stage, float start, float end, float across, int bricks, bool alongSlip) {
        const float course = .249f, depth = .19f, joint = .009f;
        float span = (end - start) / bricks;
        for (int row = 0; row < 3; row++) {
            bool staggered = row == 1;
            for (int i = 0; i < bricks + (staggered ? 1 : 0); i++) {
                float left = start + (i - (staggered ? .5f : 0)) * span;
                float right = Mathf.Min(end, left + span);
                left = Mathf.Max(start, left);
                float middle = (left + right) / 2, height = (row + .5f) * course;
                var center = alongSlip ? V(across, height, middle) : V(middle, height, across);
                StoneBrickShape.AddMasonryBrick(stage, center, new(right - left - joint, course - joint, depth),
                    alongSlip ? Mathf.Pi / 2 : 0);
            }
        }
    }

    private static void BuildShed(Node3D stage, Node3D canopy, Node3D slip, Node3D rack) {
        foreach (float z in new[] { 1.06f, 4.75f }) {
            foreach (float x in new[] { -4.19f, -.96f }) {
                float socket = z > 3 ? .29f : 0;
                Box(stage, new(.135f, 2.17f - socket, .135f), V(x, 1.07f + socket / 2, z), Joist);
                if (socket == 0) continue;
                StoneBrickShape.AddMasonryBrick(stage, V(x, .073f, z), new(.365f, .145f, .434f));
                StoneBrickShape.AddMasonryBrick(stage, V(x, .214f, z), new(.352f, .145f, .368f), Mathf.Pi / 2);
            }
            Box(canopy, new(3.35f, .15f, .143f), V(-2.58f, 2.12f, z), Joist);
        }
        foreach (float x in new[] { -4.19f, -.96f })
            Box(canopy, new(.135f, .16f, 3.8f), V(x, 2.13f, 2.91f), Joist);

        // The low stone wall backs the bench without closing off the window or the slip.
        ShedWall(stage, 1.12f, 4.52f, -4.19f, 6, alongSlip: true);
        ShedWall(stage, -2.01f, -.98f, 1.07f, 2, alongSlip: false);
        Box(stage, new(1.15f, .09f, .205f), V(-1.48f, .787f, 1.07f), Joist);

        var roofSlope = new Vector3(0, 0, 7);
        Box(canopy, new(3.62f, .062f, 4.02f), V(-2.58f, 2.27f, 2.92f), RoofMetal, roofSlope);
        for (int i = 0; i < 8; i++)
            Box(canopy, new(.034f, .032f, 4.04f), V(-4.24f + i * .474f, 2.113f + i * .0582f, 2.92f),
                Metal("946559", .79f, .24f), roofSlope);
        Box(canopy, new(.087f, .16f, 4.05f), V(-4.36f, 2.055f, 2.92f), Trim, roofSlope);
        Box(canopy, new(.087f, .16f, 4.05f), V(-.80f, 2.49f, 2.92f), Trim, roofSlope);

        // The flat cradle turns down at the end of the deck and leads into the water.
        foreach (float x in PierSite.SlipRailX) {
            BoatShape.BeamBetween(slip, V(x, PierSite.SlipRailCrestRise, PierSite.SlipStart), V(x, PierSite.SlipRailCrestRise, PierSite.SlipCrest), PierSite.SlipRailWidth, Joist);
            BoatShape.BeamBetween(slip, V(x, PierSite.SlipRailCrestRise, PierSite.SlipCrest), new(x, PierSite.SlipRailFootHeight, PierSite.SlipFoot), PierSite.SlipRailWidth, Joist);
        }
        foreach (float z in PierSite.SlipTieZ) {
            float down = Mathf.Max(0, (z - PierSite.SlipCrest) / (PierSite.SlipFoot - PierSite.SlipCrest));
            float y = Mathf.Lerp(PierSite.DeckHeight + .018f, -.11f, down);
            Box(slip, new(PierSite.SlipTieWidth, .096f, PierSite.SlipTieDepth), new(PierSite.Shed.X, y, z), Joist);
        }

        Box(stage, new(.70f, .082f, 1.42f), V(-3.79f, .84f, 3.89f), Wood("bd9a6d"));
        Box(stage, new(.63f, .077f, 1.36f), V(-3.79f, .22f, 3.89f), Joist);
        foreach (float x in new[] { -4.052f, -3.53f })
            foreach (float z in new[] { 3.29f, 4.48f })
                Box(stage, new(.10f, .83f, .11f), V(x, .415f, z), Trim);
        Box(stage, new(.22f, .095f, .24f), V(-3.54f, .924f, 4.39f), Fastener);
        Box(stage, new(.058f, .073f, .27f), V(-3.42f, .97f, 4.39f), Fastener);
        Box(stage, new(.049f, .08f, .27f), V(-3.53f, .97f, 4.39f), Fastener);
        AddTool(rack, "steel_hammer", V(-3.76f, .934f, 3.49f), new(84, -12, 0));
        AddTool(stage, "steel_chisel", V(-3.86f, .907f, 3.93f), new(90, 32, 0));
    }

    private static void AddTool(Node3D stage, string item, Vector3 at, Vector3 euler) {
        var tool = ActorRig.Tool(item);
        tool.Position = at; tool.RotationDegrees = euler;
        stage.AddChild(tool);
    }

    internal void WarmConstruction() {
        survey.Show();
        work.Show();
        layingPlank.Show();
        mallet.Show();
    }

    internal void Sync(Thing pier, GameData data, bool live, float buildShare, float boatShare, float seaLevel) {
        var stage = pier.PierStage;
        if (shown != stage || planHeight != buildShare) {
            shown = stage; planHeight = buildShare;
            survey.Visible = stage != PierStage.Open;
            planFooting.Visible = stage < PierStage.Supplied;
            foundations.Visible = stage == PierStage.Open || stage == PierStage.Supplied && buildShare > 0;
            foundations.Scale = new Vector3(1, stage == PierStage.Supplied ? Mathf.Clamp(buildShare / .16f, .05f, 1) : 1, 1);
            deck.Visible = stage == PierStage.Open || stage == PierStage.Supplied && buildShare >= .16f;
            shed.Visible = stage == PierStage.Open || stage == PierStage.Supplied && buildShare >= .54f;
            roof.Visible = launch.Visible = stage == PierStage.Open || stage == PierStage.Supplied && buildShare >= .84f;
        }
        if (stage != PierStage.Open) {
            planks.Show("planks", stage == PierStage.Supplied ? Mathf.CeilToInt(data.PierMaterials["planks"] * (1 - buildShare)) : pier.Inventory["planks"], data);
            bricks.Show("stone_brick", stage == PierStage.Supplied ? Mathf.CeilToInt(data.PierMaterials["stone_brick"] * (1 - buildShare)) : pier.Inventory["stone_brick"], data);
        }
        bool hasBoat = live && stage == PierStage.Open && pier.BoatBerth != 0;
        work.Visible = hasBoat;
        tools.Visible = !hasBoat || pier.BoatBuilder == 0 || pier.BoatStage != BoatStage.Planking;
        if (!hasBoat || pier.BoatBuilder == 0) {
            layingPlank.Hide(); mallet.Hide();
        }
        if (!hasBoat) return;
        work.ShowWork(pier.BoatStage, boatShare);
        work.Transform = WorkHullPose(pier, boatShare, seaLevel);
    }

    internal static Transform3D WorkHullPose(Thing pier, float progress, float seaLevel) {
        var rest = new Vector3(PierSite.Shed.X, CradleHeight, PierSite.Shed.Y);
        if (pier.BoatStage != BoatStage.Launch) return new Transform3D(Basis.Identity, rest);
        float intoSea = Mathf.SmoothStep(.79f, 1, progress);
        float slope = Mathf.Clamp((CradleHeight - seaLevel) * .48f, .21f, .38f);
        float pitch = slope * Mathf.SmoothStep(.57f, .94f, progress);
        var at = PierSite.Shed + Vector2.Down * PierSite.PushDistance(progress);
        var slip = new Transform3D(new Basis(Vector3.Right, pitch), new Vector3(at.X, CradleHeight, at.Y));
        if (intoSea == 0) return slip;
        var afloat = BoatModel.FloatingPose(pier.ToWorld(at), PierSite.Seaward(pier).Angle(), seaLevel, false);
        afloat.Origin += new Vector3(at.X, 0, at.Y);
        return slip.InterpolateWith(afloat, intoSea);
    }

    internal void HoldRib(int rib, Transform3D pose) => work.HoldRib(rib, pose);

    internal void SetPlanking(bool visible, Transform3D piece, Transform3D tool) {
        layingPlank.Visible = mallet.Visible = visible;
        if (!visible) return;
        layingPlank.GlobalTransform = piece;
        mallet.GlobalTransform = tool;
    }
}
