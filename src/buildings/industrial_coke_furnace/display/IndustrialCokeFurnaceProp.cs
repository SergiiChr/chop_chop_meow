using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceShape;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A lined melting pot, gated tap and sliding beam mold on a common steel bed.</summary>
internal sealed class IndustrialCokeFurnaceProp : HearthProp {
    internal static readonly StandardMaterial3D Molten = Flat(new Color("ffb336"));
    internal static readonly StandardMaterial3D Ash = Stone("4b4541", .91f);
    private static readonly StandardMaterial3D Mortar = Stone("4e3d36", .98f), Firebrick = Stone("916953", .97f);
    private static readonly StandardMaterial3D Iron = Worn("494746"), Rim = Worn("a09a92");
    private static readonly StandardMaterial3D Plate = Worn("65696d"), Strap = Worn("77655a");
    private static readonly CylinderMesh Bearing = new() { TopRadius = .133f, BottomRadius = .133f, Height = .092f, RadialSegments = 6, Rings = 0 };
    private static readonly CylinderMesh Collar = new() { TopRadius = .073f, BottomRadius = .073f, Height = .045f, RadialSegments = 6, Rings = 0 };
    private static readonly CylinderMesh Axle = new() { TopRadius = .032f, BottomRadius = .032f, Height = 1, RadialSegments = 7, Rings = 0, CapTop = false, CapBottom = false };
    private static readonly HeavyLoad BeamSize = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;

    internal readonly Node3D Pan, PanCoke, PanBars, Crank, FilledMold, Defective, ReturnLever, ReturnTray, WasteOnGround;
    internal const int Lanes = 3;
    internal readonly MeshInstance3D[] Bars = new MeshInstance3D[PanSize], PotIngots = new MeshInstance3D[PanSize];
    internal static readonly Vector3 PanHinge = new(-.715f, .855f, .05f), PanGrip = new(-.285f, .042f, -.092f);
    internal static readonly float BarScale = IngotShape.Length / IngotShape.Mesh.GetAabb().Size.X;
    internal static readonly float BarHeight = IngotShape.Mesh.GetAabb().Size.Y * BarScale;
    internal readonly Node3D[] Halves = new Node3D[2];
    internal readonly StandardMaterial3D CastingSteel = CoolingMetal(HeavyCarryProp.BeamSteel), SpillSteel = CoolingMetal(Ash);
    internal readonly CastingMotion Motion = new();
    internal readonly MeshInstance3D Glow, Pool, TapFlow, Gate;
    internal readonly StandardMaterial3D PotSteel = new() {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };
    internal readonly StandardMaterial3D IngotSteel = new() {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };
    internal readonly MoldFlow Flow;
    internal static readonly Vector3 CrankPivot = new(0, 1.057f, .557f);
    internal const float CrankLift = .42f;
    internal static readonly Vector3 MoldSurface = WorldView.To3(MoldCenter, .10f);
    internal static readonly Vector3 ReturnTravel = new(0, .135f, -.36f);
    internal static readonly Vector3 PourGrip = new(.93f, 0, -.67f), ReturnGrip = new(-.31f, 0, 0);
    private static readonly Vector3 LeverPivot = new(-.63f, .665f, .22f);
    private static readonly Vector3 Across = new(0, 0, 90);

    internal float Heat(Thing furnace, bool live, float dt) {
        float fire = Burning(live && furnace.CokeSeconds > 0, dt);
        return fire * Mathf.SmoothStep(0, 3.6f, furnace.Heat);
    }

    internal IndustrialCokeFurnaceProp() {
        var core = WorldView.To3(BodyCenter);
        // The bed runs all the way under the chamber and meets the full width of the mold.
        Box(Body, new(1.62f, .09f, 1.985f), new(0, -.008f, -.2625f), Iron);
        Box(Body, new(3.38f, .09f, .64f), new(0, -.008f, 1.05f), Iron);
        Box(Body, new(1.59f, .115f, 1.265f), core + Vector3.Up * .091f, Plate);
        Box(Body, new(1.57f, .056f, 1.22f), core + Vector3.Up * .168f, Rim);
        Box(Body, new(1.484f, .615f, 1.153f), core + Vector3.Up * .485f, Mortar);
        Box(Body, new(1.59f, .055f, 1.681f), new(0, .809f, -.425f), Iron);
        Add(Body, Masonry, Brick, Vector3.Zero);
        Box(Body, new(1.535f, .44f, .419f), new(0, 1.05f, -1.037f), Plate);
        Add(Body, Hood, Steel, Vector3.Zero);
        Add(Body, Pot, Steel, Vector3.Zero);
        Pool = Add(Body, SurfaceOfSteel, PotSteel, PotCenter + Vector3.Up * FloorY);
        Pool.Hide();
        for (int i = 0; i < PotIngots.Length; i++) {
            PotIngots[i] = Add(Body, IngotTop, IngotSteel, Vector3.Zero);
            PotIngots[i].Hide();
        }
        Vent = IndustrialCokeFurnaceShape.Vent;
        Light = WorldModels.Light(Body, new Vector3(0, 1.08f, .28f), 3.6f);
        for (int side = -1; side <= 1; side += 2) BuildSide(side);

        Box(Body, new(.493f, .153f, .051f), new(0, .705f, .009f), Iron);
        Glow = Box(Body, new(.41f, .09f, .012f), new(0, .705f, .039f), Molten);
        Glow.Hide();
        for (int i = -2; i <= 2; i++) Box(Body, new(.026f, .118f, .022f), new(i * .075f, .705f, .049f), Strap);
        Box(Body, new(1.51f, .34f, .14f), new(0, .462f, .019f), Iron);
        Box(Body, new(1.45f, .233f, .04f), new(0, .469f, .084f), BeehiveCokeOvenShape.Soot);

        // A reinforced opening takes three pairs of full-length bars. The pan tips about its sill.
        Box(Body, new(.602f, .969f, .7f), new(-.695f, .9745f, -.306f), Iron);
        Box(Body, new(.486f, .38f, .012f), new(-.715f, 1.02f, .046f), BeehiveCokeOvenShape.Soot);
        Box(Body, new(.54f, .056f, .063f), PanHinge + Vector3.Down * .037f, Rim);
        Box(Body, new(.5f, .348f, .50f), new(-.715f, .646f, .303f), Iron);
        Box(Body, new(.50f, .123f, .159f), new(-.715f, .76f, .62f), Plate);
        for (int side = -1; side <= 1; side += 2)
            Box(Body, new(.053f, .76f, .053f), new(-.715f + side * .216f, .402f, .61f), Strap);
        ReturnLever = Pivot(Body, LeverPivot);
        Box(ReturnLever, new(.31f, .049f, .05f), ReturnGrip * .5f, Rim);
        Box(ReturnLever, new(.038f, .038f, .355f), ReturnGrip, Strap);

        // The lever turns a short arm on the same shaft. Its pin lifts the sliding gate at the tap.
        Crank = Pivot(Body, CrankPivot);
        Add(Crank, Axle, Rim, new(.36f, 0, 0), Across, new(1, 1.194f, 1));
        Box(Crank, new(.043f, .047f, .71f), new(.93f, 0, -.325f), Plate);
        Box(Crank, new(.048f, .048f, .37f), PourGrip, Wood("805b40"));
        Box(Crank, new(.048f, .052f, .178f), new(0, 0, -.083f), Strap);
        Gate = Box(Body, new(.184f, .179f, .038f), new(0, .981f, .413f), Rim);
        Box(Body, new(.215f, .05f, .488f), new(0, .837f, .596f), Iron, new(6.7f, 0, 0));
        TapFlow = Box(Body, new(.113f, .028f, .446f), (Tap + Spout) * .5f, Molten, new(6.7f, 0, 0));
        TapFlow.Hide();
        Flow = new MoldFlow(Body);

        ReturnTray = Pivot(Body, MoldSurface);
        Box(ReturnTray, new(BeamSize.Length + .14f, .036f, .56f), Vector3.Down * .045f, Firebrick);
        for (int side = -1; side <= 1; side += 2) {
            Box(ReturnTray, new(.052f, .246f, .318f), new(side * (BeamSize.HalfLength + .027f), .081f, 0), Iron);
            Box(ReturnTray, new(.129f, .078f, .155f), new(side * .587f, .02f, -.299f), Strap);
            Box(ReturnTray, new(BeamSize.Length + .12f, .238f, .107f), new(0, .081f, side * .21f), Plate);
            Box(ReturnTray, new(BeamSize.Length + .12f, .013f, .112f), new(0, .201f, side * .21f), Rim);
            for (int i = -2; i <= 2; i++)
                Box(ReturnTray, new(.052f, .269f, .144f), new(i * .745f, .086f, side * .216f), Strap);
        }
        Box(ReturnTray, new(BeamSize.Length, .035f, BeamSize.Width), new(0, -.031f, 0), Ash);
        FilledMold = Pivot(Body, WorldView.To3(MoldCenter, BeamSize.Height / 2));
        HeavyCarryProp.BuildBeam(FilledMold, BeamSize, CastingSteel);
        FilledMold.Hide();

        Pan = Pivot(Body, Vector3.Zero);
        Pan.Transform = CastingMotion.PanAt(0);
        Box(Pan, new(.49f, .033f, .65f), new(0, -.0165f, 0), Plate);
        for (int side = -1; side <= 1; side += 2)
            Box(Pan, new(.018f, .086f, .65f), new(side * .245f, .026f, 0), Iron);
        Box(Pan, new(.50f, .066f, .022f), new(0, .025f, .314f), Rim);
        Box(Pan, new(.074f, .046f, .385f), PanGrip, Strap);
        PanCoke = Add(Pan, BeehiveCokeOvenShape.CokePieces, BeehiveCokeOvenShape.Coke, Vector3.Zero, scale: new(.75f, .72f, .42f));
        PanBars = Pivot(Pan, Vector3.Zero);
        var steel = ModelKit.Metal(GameData.SteelBarColor, .45f, .35f);
        for (int i = 0; i < Bars.Length; i++)
            Bars[i] = Add(PanBars, IngotShape.Mesh, steel, Vector3.Zero, new(0, 90, 0), Vector3.One * BarScale);
        PanCoke.Hide();
        PanBars.Hide();
        Defective = Pivot(ReturnTray, Vector3.Zero);
        // A cold shut leaves a dark break through both short, misshapen halves of the casting.
        for (int end = -1; end <= 1; end += 2) {
            var half = Halves[(end + 1) / 2] = Pivot(Defective, new Vector3(end * .80f, .04f, 0));
            Box(half, new Vector3(1.37f, .16f, .096f), Vector3.Up * .073f, CastingSteel);
            Box(half, new Vector3(1.40f, .043f, .23f), Vector3.Up * .017f, CastingSteel);
            Box(half, new Vector3(1.21f, .04f, .20f), new Vector3(end * .06f, .161f, .022f), CastingSteel);
        }
        Box(Halves[0], new(.19f, .059f, .105f), new(.692f, .108f, .022f), CastingSteel, new(0, 13, 0));
        Defective.Hide();
        WasteOnGround = Pivot(Body, WorldView.To3(SpillCenter));
        Add(WasteOnGround, Puddle, SpillSteel, Vector3.Zero);
        WasteOnGround.Hide();
    }

    private static StandardMaterial3D CoolingMetal(StandardMaterial3D cold) {
        var metal = (StandardMaterial3D)cold.Duplicate();
        metal.EmissionEnabled = true;
        metal.Emission = Molten.AlbedoColor;
        metal.EmissionEnergyMultiplier = 0;
        return metal;
    }

    private void BuildSide(int side) {
        foreach (float z in new[] { -.068f, -1.172f })
            Box(Body, new(.095f, .63f, .091f), new(side * .716f, .49f, z), Iron);
        // Two lap joints tie the barrel to its foot ring.
        float seamAngle = side * 45;
        var face = PotCenter + Vector3.Back.Rotated(Vector3.Up, Mathf.DegToRad(seamAngle)) * .634f;
        Box(Body, new(.087f, .632f, .03f), face + Vector3.Up * 1.15f, Strap, new(0, seamAngle, 0));
        foreach (float y in new[] { .891f, 1.29f })
            Box(Body, new(.038f, .038f, .062f), face + Vector3.Up * y, Rim, new(0, seamAngle, 45));

        // Sheet cheeks support the channel. The two guides keep the gate over the outlet.
        Box(Body, new(.036f, .105f, .472f), new(side * .091f, .895f, .604f), Plate, new(6.7f, 0, 0));
        Box(Body, new(.043f, .245f, .078f), new(side * .104f, .995f, .407f), Strap);
        float x = side * .202f;
        Box(Body, new(.066f, .088f, .57f), new(x, .79f, .31f), Iron);
        Box(Body, new(.071f, .268f, .079f), new(x, .92f, .557f), Plate);
        Box(Body, new(.058f, .082f, .576f), new(x, .677f, .278f), Strap, new(-23, 0, 0));
        var pin = CrankPivot + Vector3.Right * x;
        Add(Body, Bearing, Strap, pin, Across, Vector3.One * .62f);
        Add(Body, Collar, Rim, pin + Vector3.Right * (side * .04f), Across, Vector3.One * .76f);

        // The shoes at the back of the mold slide up these inclined tracks to the return opening.
        float angle = Mathf.RadToDeg(Mathf.Atan2(ReturnTravel.Y, -ReturnTravel.Z));
        var rail = new Vector3(side * .587f, .2055f, .425f);
        Box(Body, new(.106f, .135f, .79f), rail - Vector3.Up * .094f, Iron, new(angle, 0, 0));
        Box(Body, new(.075f, .026f, .79f), rail - Vector3.Up * .009f, Rim, new(angle, 0, 0));
    }

    private static readonly Aabb[] PickVolumes = [
        new(new(-.81f, 0, -1.27f), new(1.62f, .84f, 1.68f)),
        new(new(-.57f, .84f, -.81f), new(1.23f, .68f, 1.18f)),
        new(new(-.79f, .84f, -1.25f), new(1.58f, .57f, .44f)),
        new(new(.26f, 1.41f, -1.19f), new(.35f, Height - 1.41f, .35f)),
        new(new(-.99f, .49f, -.66f), new(.6f, .97f, .71f)),
        new(new(-1.03f, .77f, .05f), new(.57f, .15f, .65f)),
        new(new(-.25f, .56f, .01f), new(.5f, .59f, .83f)),
        new(new(-1.69f, 0, .73f), new(3.38f, .32f, .64f)),
        new(new(-.81f, 0, 0), new(1.62f, .09f, .73f)),
    ];

    internal bool Pick(Vector3 origin, Vector3 direction, out float distance) {
        var into = Body.GlobalTransform.AffineInverse();
        origin = into * origin;
        direction = into.Basis * direction;
        distance = float.MaxValue;
        foreach (var bounds in PickVolumes)
            if (WorldView.RayBox(origin, direction, bounds, out float hit) && hit < distance) distance = hit;
        return distance < float.MaxValue;
    }

    internal static Mesh WasteMesh => NatureShape.Lumps(1, 0);
    internal static Node3D WasteIcon() {
        var root = new Node3D();
        Add(root, WasteMesh, Ash, Vector3.Zero);
        return root;
    }
}
