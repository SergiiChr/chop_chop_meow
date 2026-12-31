using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceShape;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A brick chamber, tilting ladle and sliding beam mold on a common steel bed.</summary>
internal sealed class IndustrialCokeFurnaceProp : HearthProp {
    internal static readonly StandardMaterial3D Molten = Flat(new Color("ffb336"));
    internal static readonly StandardMaterial3D Ash = Stone("4b4541", .91f);
    private static readonly StandardMaterial3D Mortar = Stone("4e3d36", .98f), Firebrick = Stone("916953", .97f);
    private static readonly StandardMaterial3D Iron = Worn("494746"), Rim = Worn("a09a92");
    private static readonly StandardMaterial3D Plate = Worn("65696d"), Strap = Worn("77655a");
    private static readonly CylinderMesh Bearing = new() { TopRadius = .133f, BottomRadius = .133f, Height = .092f, RadialSegments = 6, Rings = 0 };
    private static readonly CylinderMesh Collar = new() { TopRadius = .073f, BottomRadius = .073f, Height = .045f, RadialSegments = 6, Rings = 0 };
    private static readonly CylinderMesh Axle = new() { TopRadius = .032f, BottomRadius = .032f, Height = 1, RadialSegments = 7, Rings = 0, CapTop = false, CapBottom = false };
    private static readonly CylinderMesh Flow = new() { TopRadius = .031f, BottomRadius = .024f, Height = 1, RadialSegments = 6, Rings = 0 };
    private static readonly HeavyLoad BeamSize = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;

    internal readonly Node3D Pan, PanCoke, PanBars, Ladle, FilledMold, Defective, ReturnLever, ReturnTray, WasteOnGround;
    internal const int Lanes = 3;
    internal readonly MeshInstance3D[] Bars = new MeshInstance3D[Lanes * 2];
    internal static readonly Vector3 PanHinge = new(-.715f, .855f, .05f), PanGrip = new(-.285f, .042f, -.092f);
    internal static readonly float BarScale = IngotShape.Length / IngotShape.Mesh.GetAabb().Size.X;
    internal static readonly float BarHeight = IngotShape.Mesh.GetAabb().Size.Y * BarScale;
    internal readonly Node3D[] Halves = new Node3D[2];
    internal readonly StandardMaterial3D CastingSteel = CoolingMetal(HeavyCarryProp.BeamSteel), SpillSteel = CoolingMetal(Ash);
    internal readonly CastingMotion Motion = new();
    internal readonly MeshInstance3D Glow, Stream, LipFlow, TapFlow;
    internal readonly LadlePool Pool;
    internal readonly MoldSpill Spill;
    internal static readonly Vector3 LadlePivot = new(0, .785f, .53f);
    internal static readonly Vector3 MoldSurface = WorldView.To3(MoldCenter, .10f);
    internal static readonly Vector3 ReturnTravel = new(0, .135f, -.36f);
    internal static readonly Vector3 PourGrip = new(.93f, 0, -.67f), ReturnGrip = new(-.31f, 0, 0);
    private static readonly Vector3 LeverPivot = new(-.63f, .665f, .22f);
    private static readonly Vector3 Across = new(0, 0, 90);

    internal float Heat(Thing furnace, bool live, float dt) {
        var phase = furnace.Casting?.Phase;
        float heat = Burning(live && phase is CastingPhase.Melting or CastingPhase.Molten or CastingPhase.Pouring, dt);
        return phase == CastingPhase.Melting ? heat * Mathf.SmoothStep(0, .045f, furnace.Progress) : heat;
    }

    internal IndustrialCokeFurnaceProp() {
        var core = WorldView.To3(BodyCenter);
        // The bed runs all the way under the chamber and meets the full width of the mold.
        Box(Body, new(1.62f, .09f, 1.985f), new(0, -.008f, -.2625f), Iron);
        Box(Body, new(3.38f, .09f, .64f), new(0, -.008f, 1.05f), Iron);
        Box(Body, new(1.59f, .115f, 1.265f), core + Vector3.Up * .091f, Plate);
        Box(Body, new(1.57f, .056f, 1.22f), core + Vector3.Up * .168f, Rim);
        Box(Body, new(1.484f, 1.35f, 1.153f), core + Vector3.Up * .85f, Mortar);
        Box(Body, new(1.59f, .053f, 1.24f), core + Vector3.Up * 1.5385f, Iron);
        Add(Body, Masonry, Brick, Vector3.Zero);
        Add(Body, Hood, Steel, Vector3.Zero);
        Vent = IndustrialCokeFurnaceShape.Vent;
        Light = WorldModels.Light(Body, new Vector3(0, 1.08f, .28f), 3.6f);
        for (int side = -1; side <= 1; side += 2) BuildSide(side);

        Box(Body, new(.59f, .45f, .064f), new(0, 1.095f, -.006f), Iron);
        Box(Body, new(.499f, .254f, .014f), new(0, 1.11f, .03f), BeehiveCokeOvenShape.Soot);
        Box(Body, new(.61f, .232f, .048f), new(0, 1.341f, .061f), Plate, new(-9, 0, 0));
        Box(Body, new(.244f, .029f, .058f), new(0, 1.322f, .105f), Strap);
        Glow = Box(Body, new(.428f, .082f, .01f), new(0, 1.075f, .04f), Molten);
        Glow.Hide();
        Box(Body, new(.271f, .036f, .30f), new(0, 1.024f, .104f), Rim, new(5, 0, 0));
        Box(Body, new(1.51f, .34f, .14f), new(0, .462f, .019f), Iron);
        Box(Body, new(1.45f, .233f, .04f), new(0, .469f, .084f), BeehiveCokeOvenShape.Soot);

        // A reinforced opening takes three pairs of full-length bars. The pan tips about its sill.
        Box(Body, new(.552f, .74f, .7f), new(-.715f, .86f, -.306f), Iron);
        Box(Body, new(.486f, .38f, .012f), new(-.715f, 1.02f, .046f), BeehiveCokeOvenShape.Soot);
        Box(Body, new(.54f, .056f, .063f), PanHinge + Vector3.Down * .037f, Rim);
        Box(Body, new(.50f, .123f, .159f), new(-.715f, .76f, .62f), Plate);
        for (int side = -1; side <= 1; side += 2)
            Box(Body, new(.053f, .76f, .053f), new(-.715f + side * .216f, .402f, .61f), Strap);
        ReturnLever = Pivot(Body, LeverPivot);
        Box(ReturnLever, new(.31f, .049f, .05f), ReturnGrip * .5f, Rim);
        Box(ReturnLever, new(.038f, .038f, .355f), ReturnGrip, Strap);

        Ladle = Pivot(Body, LadlePivot);
        Add(Ladle, IndustrialCokeFurnaceShape.Ladle, IndustrialCokeFurnaceShape.Steel, Vector3.Zero);
        Pool = new LadlePool(Ladle);
        LipFlow = Box(Ladle, new(.048f, .017f, .05f), Spout + new Vector3(0, .006f, -.026f), Molten);
        LipFlow.Hide();
        TapFlow = Box(Body, new(.117f, .022f, .24f), new(0, 1.049f, .15f), Molten, new(5, 0, 0));
        TapFlow.Hide();
        Add(Ladle, Axle, Rim, new(.602f, 0, 0), Across, new(1, .718f, 1));
        Add(Ladle, Axle, Rim, new(-.355f, 0, 0), Across, new(1, .224f, 1));
        Box(Ladle, new(.043f, .047f, .71f), new(.93f, 0, -.325f), Plate);
        Box(Ladle, new(.048f, .048f, .37f), PourGrip, Wood("805b40"));
        Box(Ladle, new(.035f, .061f, .061f), new(.96f, 0, 0), Strap, new(45, 0, 0));
        Stream = Add(Body, Flow, Molten, Vector3.Zero);
        Stream.Hide();

        ReturnTray = Pivot(Body, MoldSurface);
        Box(ReturnTray, new(BeamSize.Length + .14f, .036f, .56f), Vector3.Down * .045f, Firebrick);
        for (int side = -1; side <= 1; side += 2) {
            Box(ReturnTray, new(.052f, .17f, .318f), new(side * (BeamSize.HalfLength + .027f), .038f, 0), Iron);
            Box(ReturnTray, new(.129f, .078f, .155f), new(side * .587f, .02f, -.299f), Strap);
            Box(ReturnTray, new(BeamSize.Length + .12f, .17f, .107f), new(0, .038f, side * .21f), Plate);
            Box(ReturnTray, new(BeamSize.Length + .12f, .013f, .112f), new(0, .123f, side * .21f), Rim);
            for (int i = -2; i <= 2; i++)
                Box(ReturnTray, new(.052f, .208f, .144f), new(i * .745f, .04f, side * .216f), Strap);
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
        Spill = new MoldSpill(Body);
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
            Box(Body, new(.095f, 1.378f, .091f), new(side * .716f, .842f, z), Iron);
        float corner = side * .728f;
        foreach (float y in new[] { .205f, 1.473f }) {
            Box(Body, new(.113f, .133f, .113f), new(corner, y, -.055f), Strap);
            Box(Body, new(.04f, .04f, .028f), new(corner, y, .014f), Rim, new(0, 0, 45));
        }
        // Louvered side covers and the folded edges of the tap under the hatch.
        Box(Body, new(.057f, .49f, .56f), new(side * .757f, .568f, -.657f), Strap);
        Box(Body, new(.01f, .377f, .452f), new(side * .79f, .568f, -.657f), Iron);
        for (int i = 0; i < 3; i++)
            Box(Body, new(.092f, .024f, .428f), new(side * .808f, .46f + .112f * i, -.657f), Rim, new(0, 0, -side * 25));
        Box(Body, new(.024f, .069f, .295f), new(side * .124f, 1.055f, .104f), Iron, new(5, 0, 0));
        Box(Body, new(.081f, .625f, .083f), new(side * .314f, 1.104f, -.005f), Strap);
        Box(Body, new(.03f, .03f, .027f), new(side * .314f, 1.342f, .05f), Rim, new(0, 0, 45));

        // The cradle attaches to the furnace frame. Its diagonals leave the mold clear as it slides back.
        float x = side * .388f;
        Box(Body, new(.073f, .115f, .579f), new(x, LadlePivot.Y, .243f), Iron);
        Box(Body, new(.066f, .083f, .708f), new(x, .517f, .237f), Plate, new(-43, 0, 0));
        var pin = LadlePivot + Vector3.Right * x;
        Add(Body, Bearing, Strap, pin, Across);
        Add(Body, Collar, Rim, pin + Vector3.Right * (side * .061f), Across);

        // The shoes at the back of the mold slide up these inclined tracks to the return opening.
        float angle = Mathf.RadToDeg(Mathf.Atan2(ReturnTravel.Y, -ReturnTravel.Z));
        var rail = new Vector3(side * .587f, .2055f, .425f);
        Box(Body, new(.106f, .135f, .79f), rail - Vector3.Up * .094f, Iron, new(angle, 0, 0));
        Box(Body, new(.075f, .026f, .79f), rail - Vector3.Up * .009f, Rim, new(angle, 0, 0));
    }

    private static readonly Aabb[] PickVolumes = [
        new(new(-.81f, 0, -1.27f), new(1.62f, 1.57f, 1.28f)),
        new(new(-.50f, 1.57f, -1.15f), new(1.19f, .31f, 1)),
        new(new(.26f, 1.88f, -.76f), new(.35f, Height - 1.88f, .35f)),
        new(new(-.99f, .49f, -.66f), new(.55f, .74f, .71f)),
        new(new(-1.03f, .77f, .05f), new(.57f, .15f, .65f)),
        new(new(-.5f, .56f, .01f), new(1, .42f, .79f)),
        new(new(-1.69f, 0, .73f), new(3.38f, .24f, .64f)),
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
