using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceShape;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A lined melting pot, gated tap and interchangeable tipping mold on a common steel bed.</summary>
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

    internal readonly Node3D Pan, PanCoke, PanBars, Crank, FilledMold, Defective, WasteOnGround;
    internal readonly Node3D Mold, MoldLever, MoldLink, FrontWall;
    internal static readonly Vector3 MoldHinge = new(0, .052f, 1.205f), MoldPivot = new(1.21f, .57f, .37f);
    internal static readonly Vector3 MoldGrip = new(0, .499f, -.418f), LinkPin = new(0, .15f, -.38f);
    internal const float MoldAngle = .54f;
    internal const float PanHalfLength = .46f, BarPitch = .148f;
    internal readonly MeshInstance3D[] Bars = new MeshInstance3D[PanSize], PotIngots = new MeshInstance3D[Capacity];
    internal static readonly Vector3 PanHinge = new(-.30f, 1.565f, -.241f), PanGrip = new(-.13f, -.53f, .46f);
    internal static readonly float BarScale = IngotShape.Length / IngotShape.Mesh.GetAabb().Size.X;
    internal static readonly float BarHeight = IngotShape.Mesh.GetAabb().Size.Y * BarScale;
    internal readonly Node3D[] Halves = new Node3D[2];
    internal readonly StandardMaterial3D CastingSteel = CoolingMetal(HeavyCarryProp.BeamSteel), SpillSteel = CoolingMetal(Ash);
    internal readonly CastingMotion Motion = new();
    private readonly MeshInstance3D smallCasting, insert, wheelTray;
    private readonly Node3D beamMold;
    private string? shownMold;
    internal readonly MeshInstance3D Glow, Pool, TapFlow, Gate;
    internal readonly StandardMaterial3D PotSteel = HeatedSteel();
    internal readonly StandardMaterial3D[] IngotSteel = new StandardMaterial3D[Capacity];
    internal readonly MoldFlow Flow;
    internal static readonly Vector3 CrankPivot = new(0, 1.057f, .557f);
    internal const float CrankLift = .42f;
    internal static readonly Vector3 MoldSurface = WorldView.To3(MoldCenter, .10f);
    internal static readonly Vector3 Output = WorldView.To3(OutputCenter);
    internal static readonly Vector3 PourGrip = new(.93f, 0, -.67f);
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
            IngotSteel[i] = HeatedSteel();
            PotIngots[i] = Add(Body, IngotTop, IngotSteel[i], Vector3.Zero);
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

        // The pan tips over the rim. Below it a separate feed takes Coke into the firebox.
        Box(Body, new(.50f, .32f, .56f), new(-.715f, .535f, .271f), Iron);
        Box(Body, new(.48f, .054f, .52f), new(-.715f, .72f, .286f), Plate, new(-12, 0, 0));
        Box(Body, new(.465f, .277f, .42f), new(-.715f, .776f, -.139f), Iron);
        Box(Body, new(.674f, .704f, .55f), new(-.897f, 1.196f, -.241f), Iron);
        for (int side = -1; side <= 1; side += 2)
            Box(Body, new(.225f, .096f, .05f), PanHinge + new Vector3(-.092f, -.032f, side * .281f), Strap);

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

        // Two equal cranks keep the link parallel to the line between the pivots.
        MoldLever = Pivot(Body, MoldPivot);
        Box(Body, new(.077f, .566f, .095f), new(MoldPivot.X, .292f, MoldPivot.Z), Iron);
        Box(Body, new(.585f, .064f, .099f), new(.952f, .054f, MoldPivot.Z), Strap);
        Box(MoldLever, new(.062f, MoldGrip.Length(), .055f), MoldGrip / 2, Plate, new(Mathf.RadToDeg(Mathf.Atan2(MoldGrip.Z, MoldGrip.Y)), 0, 0));
        Box(MoldLever, new(.381f, .062f, .062f), MoldGrip, Wood("b86c37"));
        Box(MoldLever, new(.053f, .054f, LinkPin.Length()), LinkPin / 2, Rim, new(Mathf.RadToDeg(Mathf.Atan2(LinkPin.Y, -LinkPin.Z)), 0, 0));
        var span = MoldHinge - new Vector3(0, MoldPivot.Y, MoldPivot.Z);
        MoldLink = Pivot(Body, MoldPivot + LinkPin);
        Box(MoldLink, new(.043f, .057f, span.Length()), span / 2, Strap, new(Mathf.RadToDeg(Mathf.Atan2(-span.Y, span.Z)), 0, 0));
        for (int i = 0; i < 2; i++) Box(MoldLink, new(.095f, .077f, .077f), span * i, Rim);

        Mold = Pivot(Body, MoldSurface);
        FrontWall = Pivot(Body, MoldHinge);
        beamMold = Pivot(Mold, Vector3.Zero);
        Box(beamMold, new(BeamSize.Length + .14f, .036f, .427f), new(0, -.063f, -.055f), Firebrick);
        for (int side = -1; side <= 1; side += 2) {
            Box(beamMold, new(.052f, .259f, .318f), new(side * (BeamSize.HalfLength + .027f), .075f, 0), Iron);
            var wall = side < 0 ? beamMold : FrontWall;
            var offset = side < 0 ? Vector3.Zero : MoldSurface - MoldHinge;
            Box(wall, new(BeamSize.Length + .12f, .251f, .107f), offset + new Vector3(0, .075f, side * .21f), Plate);
            Box(wall, new(BeamSize.Length + .12f, .013f, .112f), offset + new Vector3(0, .201f, side * .21f), Rim);
            for (int i = -1; i <= 1; i++)
                Box(wall, new(.052f, .269f, .144f), offset + new Vector3(i * 1.49f, .086f, side * .216f), Strap);
        }
        Box(beamMold, new(BeamSize.Length, .035f, BeamSize.Width), new(0, -.031f, 0), Ash);
        var tray = Pivot(Body, Output);
        Box(tray, new(BeamSize.Length + .09f, .045f, .32f), Vector3.Down * .009f, Plate);
        for (int side = -1; side <= 1; side += 2) {
            Box(Body, new(.10f, .070f, .565f), new(side * 1.635f, .015f, 1.48f), Iron);
            Box(tray, new(.047f, .39f, .093f), new(side * 1.616f, -.164f, 0), Rim);
        }
        FilledMold = Pivot(Body, WorldView.To3(MoldCenter, BeamSize.Height / 2));
        HeavyCarryProp.BuildBeam(FilledMold, BeamSize, CastingSteel);
        smallCasting = new MeshInstance3D { MaterialOverride = CastingSteel };
        Body.AddChild(smallCasting);
        smallCasting.Hide();
        insert = new MeshInstance3D { MaterialOverride = Steel, Position = Vector3.Down * MoldSurface.Y };
        Mold.AddChild(insert);
        insert.Hide();
        wheelTray = new MeshInstance3D { MaterialOverride = Plate, Position = new Vector3(0, -.01f, SteamMold.WheelExit) };
        Body.AddChild(wheelTray);
        wheelTray.Hide();
        FilledMold.Hide();

        Pan = Pivot(Body, Vector3.Zero);
        Pan.Transform = CastingMotion.PanAt(0);
        for (int side = -1; side <= 1; side += 2)
            Box(Pan, new(PanHalfLength * 2, .033f, .093f), new(0, -.0165f, side * .219f), Plate);
        for (int side = -1; side <= 1; side += 2)
            Box(Pan, new(PanHalfLength * 2, .084f, .02f), new(0, .025f, side * .269f), Rim);
        Box(Pan, new(PanHalfLength * 2, .033f, .092f), new(0, -.0165f, 0), Plate);
        Box(Pan, new(.023f, .077f, .54f), new(-PanHalfLength, -.04f, 0), Iron);
        Box(Pan, new(.059f, -PanGrip.Y, .042f), new(PanGrip.X, PanGrip.Y / 2, .285f), Strap);
        Box(Pan, new(.053f, .053f, .395f), PanGrip, Wood("865433"));
        PanCoke = Add(Body, BeehiveCokeOvenShape.CokePieces, BeehiveCokeOvenShape.Coke, Vector3.Zero, scale: new(.75f, .72f, .42f));
        PanBars = Pivot(Pan, Vector3.Zero);
        var steel = ModelKit.Metal(GameData.SteelBarColor, .45f, .35f);
        for (int i = 0; i < Bars.Length; i++)
            Bars[i] = Add(PanBars, IngotShape.Mesh, steel, Vector3.Zero, new(0, 90, 0), Vector3.One * BarScale);
        PanCoke.Hide();
        PanBars.Hide();
        Defective = Pivot(Body, MoldSurface);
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

    internal void ShowMold(string id) {
        if (shownMold == id) return;
        shownMold = id;
        (insert.Mesh, smallCasting.Mesh) = id switch {
            SteamEngines.Cylinder => (SteamMold.Cylinder, SteamEngineShape.CylinderMesh),
            SteamEngines.Flywheel => (SteamMold.Flywheel, SteamEngineShape.WheelMesh),
            _ => ((Mesh?)null, (Mesh?)null)
        };
        beamMold.Visible = FrontWall.Visible = id == Beam;
        insert.Visible = id != Beam;
        wheelTray.Visible = id == SteamEngines.Flywheel;
        wheelTray.Mesh = wheelTray.Visible ? SteamMold.Tray : null;
    }

    internal void ShowCasting(bool visible, Transform3D support, float spread, float depth, float top, float tip) {
        FilledMold.Visible = visible && shownMold == Beam;
        smallCasting.Visible = visible && shownMold != Beam;
        if (FilledMold.Visible) {
            var scale = new Vector3(Mathf.Max(.001f, spread), Mathf.Lerp(.028f, 1, depth), 1);
            FilledMold.Transform = support * new Transform3D(Basis.FromScale(scale), Vector3.Up * (top - .15f * scale.Y));
        }
        if (smallCasting.Visible) smallCasting.Transform = SteamMold.Pose(shownMold == SteamEngines.Flywheel, Mold.Transform, depth, tip);
    }

    private static StandardMaterial3D HeatedSteel() => new() {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
    };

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

        Box(Body, new(.088f, .105f, .115f), MoldHinge + Vector3.Right * (side * 1.68f), Strap);
    }

    private static readonly Aabb[] PickVolumes = [
        new(new(-.81f, 0, -1.27f), new(1.62f, .84f, 1.68f)),
        new(new(-.57f, .84f, -.81f), new(1.23f, .68f, 1.18f)),
        new(new(-.79f, .84f, -1.25f), new(1.58f, .57f, .44f)),
        new(new(.26f, 1.41f, -1.19f), new(.35f, Height - 1.41f, .35f)),
        new(new(-1.26f, .84f, -.55f), new(.74f, .87f, .60f)),
        new(new(-1.03f, .77f, .05f), new(.57f, .15f, .65f)),
        new(new(-.25f, .56f, .01f), new(.5f, .59f, .83f)),
        new(new(-1.69f, 0, .73f), new(3.38f, .32f, .64f)),
        new(new(1.11f, .07f, -.09f), new(.19f, 1.052f, .52f)),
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
