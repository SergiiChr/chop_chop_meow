using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A brick furnace with a side loading chute, pivoted ladle and an open mold with inserts for smaller castings.</summary>
internal sealed class IndustrialCokeFurnaceProp : HearthProp {
    internal static readonly StandardMaterial3D Molten = Flat(new Color("ff9a31"));
    internal static readonly StandardMaterial3D Ash = Stone("4b4541", .91f);
    private static readonly StandardMaterial3D Brick = Stone("a86b56", .94f), BrickShade = Stone("8d5443", .95f);
    private static readonly StandardMaterial3D Mortar = Stone("6d6056", .98f), Firebrick = Stone("c6976e", .97f);
    private static readonly StandardMaterial3D Iron = Metal("484a49", .74f, .43f), Rim = Metal("77746d", .64f, .46f);
    private static readonly StandardMaterial3D DefectiveSteel = Metal("504e52", .85f, .31f);
    private static readonly HeavyLoad BeamSize = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;

    internal readonly Node3D Pan, PanStock, Ladle, Defective, ReturnLever, ReturnTray, ReturnFrame, WasteOnGround;
    internal readonly MeshInstance3D Glow, Stream, FilledMold;
    private readonly MeshInstance3D insert, cracked;
    private readonly Mesh beamFill, cylinderFill, flywheelFill, frameCastingFill;
    private string? lastMold;
    internal static readonly Vector3 LadlePivot = new(0, .88f, .35f);
    internal static readonly Vector3 MoldSurface = new(0, .10f, 1.05f);
    internal static readonly Vector3 Spout = new(0, .18f, .57f);
    internal static readonly Vector3 LeverPivot = new(-.75f, .63f, -.05f);

    internal IndustrialCokeFurnaceProp() {
        var core = WorldView.To3(BodyCenter);
        Box(Body, new Vector3(1.46f, .22f, 1.11f), core + Vector3.Up * .11f, Firebrick);
        Box(Body, new Vector3(1.44f, .85f, 1.08f), core + Vector3.Up * .58f, Mortar);
        for (int row = 0; row < 5; row++) {
            float y = .29f + row * .165f;
            int columns = row % 2 == 0 ? 5 : 4;
            float width = 1.46f / columns;
            for (int i = 0; i < columns; i++) {
                var material = (row + i) % 3 == 0 ? BrickShade : Brick;
                float x = -.73f + (i + .5f) * width;
                for (int side = -1; side <= 1; side += 2)
                    Box(Body, new Vector3(width - .013f, .15f, .049f), core + new Vector3(x, y, side * .55f), material);
            }
            for (int i = 0; i < 3; i++)
                for (int side = -1; side <= 1; side += 2)
                    Box(Body, new Vector3(.048f, .15f, .347f), core + new Vector3(side * .73f, y, (i - 1) * .36f), i == row % 3 ? BrickShade : Brick);
        }
        Box(Body, new Vector3(1.53f, .09f, 1.18f), core + Vector3.Up * 1.055f, Iron);
        Cylinder(Body, .155f, .194f, .59f, core + new Vector3(.32f, 1.38f, -.19f), Iron, Vector3.Zero, 12);
        Cylinder(Body, .203f, .203f, .055f, core + new Vector3(.32f, 1.65f, -.19f), Rim, Vector3.Zero, 12);
        Vent = core + new Vector3(.32f, 1.69f, -.19f);
        Light = WorldModels.Light(Body, new Vector3(0, .78f, .02f), 3.6f);

        // Dark opening in the front, with a refractory sill and a short lip over the ladle.
        Box(Body, new Vector3(.60f, .52f, .076f), new Vector3(0, .71f, -.037f), Iron);
        Box(Body, new Vector3(.48f, .34f, .11f), new Vector3(0, .71f, -.018f), Ash);
        Box(Body, new Vector3(.48f, .06f, .28f), new Vector3(0, .56f, .055f), Rim);
        Glow = Box(Body, new Vector3(.375f, .22f, .013f), new Vector3(0, .72f, .041f), Molten);
        Glow.Hide();
        // The tray on the left reaches the loader, clear of the pivoted ladle on the right.
        Box(Body, new Vector3(.39f, .058f, .40f), new Vector3(-.73f, .81f, .14f), Rim).RotationDegrees = new(0, 0, -17);
        Box(Body, new Vector3(.058f, .24f, .45f), new Vector3(-.53f, .84f, .13f), Iron);
        for (int i = -1; i <= 1; i += 2)
            Box(Body, new Vector3(.41f, .065f, .035f), new Vector3(-.73f, .86f, .14f + i * .20f), Iron).RotationDegrees = new(0, 0, -17);

        var mold = Pivot(Body, MoldSurface);
        Box(mold, new Vector3(BeamSize.Length + .24f, .075f, .63f), Vector3.Up * -.065f, Firebrick);
        for (int side = -1; side <= 1; side += 2) {
            Box(mold, new Vector3(BeamSize.Length + .16f, .13f, .12f), new Vector3(0, -.019f, side * .226f), Iron);
            for (int i = -3; i <= 3; i++)
                Box(mold, new Vector3(.068f, .064f, .20f), new Vector3(i * .48f, .017f, side * .24f), Rim);
        }
        Box(mold, new Vector3(BeamSize.Length, .035f, BeamSize.Width), new Vector3(0, -.031f, 0), Ash);
        FilledMold = Box(mold, new Vector3(BeamSize.Length, .024f, BeamSize.Width), new Vector3(0, -.009f, 0), Molten);
        beamFill = FilledMold.Mesh;
        cylinderFill = new BoxMesh { Size = new(.34f, .022f, .33f) };
        flywheelFill = new CylinderMesh { BottomRadius = .25f, TopRadius = .25f, Height = .024f, RadialSegments = 12, Rings = 1 };
        frameCastingFill = new BoxMesh { Size = new(.35f, .026f, .48f) };
        FilledMold.Hide();
        insert = Box(mold, new Vector3(.72f, .056f, .53f), new Vector3(0, -.041f, 0), Rim);
        insert.Hide();

        Ladle = Pivot(Body, LadlePivot);
        Cylinder(Ladle, .27f, .19f, .15f, new Vector3(0, .058f, .28f), Iron, Vector3.Zero, 12);
        Cylinder(Ladle, .249f, .249f, .011f, new Vector3(0, .136f, .28f), Ash, Vector3.Zero, 12);
        Box(Ladle, new Vector3(.14f, .058f, .18f), new Vector3(0, .11f, .53f), Rim);
        Box(Ladle, new Vector3(.93f, .038f, .05f), new Vector3(.47f, .08f, -.13f), Rim);
        Box(Ladle, new Vector3(.058f, .05f, .32f), new Vector3(.93f, .08f, -.13f), Iron);
        ReturnLever = Pivot(Body, LeverPivot);
        Box(ReturnLever, new Vector3(.37f, .039f, .040f), new Vector3(-.184f, 0, 0), Rim);
        Box(ReturnLever, new Vector3(.046f, .041f, .32f), new Vector3(-.375f, 0, 0), Iron);

        Pan = BeehiveCokeOvenProp.CreatePan(Body, out var coal);
        coal.Hide();
        PanStock = Pivot(Pan, new Vector3(0, .014f, .01f));
        Add(PanStock, BeehiveCokeOvenShape.CokePieces, BeehiveCokeOvenShape.Coke, new Vector3(-.056f, .029f, .01f), scale: Vector3.One * .62f);
        for (int i = 0; i < 3; i++)
            Box(PanStock, new Vector3(.16f, .027f, .052f), new Vector3(.05f, .023f, i * .067f - .06f), Rim);
        Pan.Hide();
        Stream = Cylinder(Body, .021f, .027f, 1, Vector3.Zero, Molten, Vector3.Zero, 7);
        Stream.Hide();
        ReturnTray = Pivot(Body, MoldSurface);
        ReturnFrame = Pivot(ReturnTray, Vector3.Zero);
        for (int side = -1; side <= 1; side += 2) {
            Box(ReturnFrame, new Vector3(BeamSize.Length, .06f, .043f), new Vector3(0, -.025f, side * .119f), Rim);
            Box(ReturnFrame, new Vector3(.115f, .056f, .39f), new Vector3(side * 1.03f, -.026f, -.066f), Iron);
        }
        ReturnFrame.Hide();
        Defective = Pivot(ReturnTray, Vector3.Zero);
        // A cold shut leaves a dark break through both short, misshapen halves of the casting.
        for (int end = -1; end <= 1; end += 2) {
            var half = Pivot(Defective, new Vector3(end * .80f, .04f, 0));
            half.Rotation = new(0, end * .022f, end * .036f);
            Box(half, new Vector3(1.37f, .16f, .096f), Vector3.Up * .073f, DefectiveSteel);
            Box(half, new Vector3(1.40f, .043f, .23f), Vector3.Up * .017f, Iron);
            Box(half, new Vector3(1.21f, .04f, .20f), new Vector3(end * .06f, .161f, .022f), Rim);
        }
        Box(Defective, new Vector3(.35f, .07f, .083f), new Vector3(.04f, .046f, .047f), DefectiveSteel).RotationDegrees = new(0, 17, 0);
        Defective.Hide();
        cracked = Box(ReturnTray, new Vector3(.37f, .08f, .14f), new Vector3(-.07f, .02f, 0), DefectiveSteel, new Vector3(9, 31, 9));
        cracked.Hide();
        WasteOnGround = Pivot(Body, WorldView.To3(SpillCenter, .022f));
        Add(WasteOnGround, WasteMesh, Ash, Vector3.Zero, scale: new Vector3(1.7f, .21f, 1.4f));
        WasteOnGround.Hide();
    }

    internal void ShowMold(string item, bool defect) {
        bool beam = item == Beam;
        Defective.Visible = beam && defect;
        cracked.Visible = !beam && defect;
        if (lastMold == item) return;
        lastMold = item;
        insert.Visible = !beam;
        FilledMold.Mesh = item switch {
            SteamEngines.Cylinder => cylinderFill,
            Automatons.FrameCasting => frameCastingFill,
            SteamEngines.Flywheel => flywheelFill,
            _ => beamFill
        };
    }

    private static readonly Aabb[] PickVolumes = [
        new(new Vector3(-.78f, 0, -1.22f), new Vector3(1.56f, 1.11f, 1.2f)),
        new(new Vector3(.10f, 1.08f, -1.02f), new Vector3(.43f, .62f, .42f)),
        new(new Vector3(-.96f, .76f, -.06f), new Vector3(.46f, .20f, .42f)),
        new(new Vector3(-1.73f, 0, .71f), new Vector3(3.46f, .15f, .68f)),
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
