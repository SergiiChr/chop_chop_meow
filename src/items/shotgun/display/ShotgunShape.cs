using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// A makeshift break-action shotgun: two steel pipes lashed side by side over a wooden fore-end with nettle rope, hinged to a steel block.
/// A hand-cut stock in one piece is held to the block by two steel straps along its wrist, with two clamps round them.
/// It is gripped at the origin by the right fist, its barrels toward +Z and its top toward +Y.
/// The same model shows in the hands, on a pile and in its icon.
/// </summary>
internal sealed class ShotgunShape {
    /// <summary>Where the barrels hinge on the block, and how far they drop open.</summary>
    public static readonly Vector3 Hinge = new(0, .002f, .13f);
    public const float OpenDegrees = 50;
    /// <summary>Where the left hand holds the fore-end and where the muzzles are, measured from the hinge along the closed barrels.</summary>
    private static readonly Vector3 ForeGripOnBarrels = new(0, .006f, .17f), MuzzleOnBarrels = new(0, BarrelLift, BarrelLength - BreechBehind);
    /// <summary>Where the butt's plate meets the shoulder and where the stock's comb passes the cheek.</summary>
    public static readonly Vector3 Butt = new(0, -.05f, -.36f);
    /// <summary>How far apart the two bores are, how high they run over the hinge, how long the pipes are and how far they reach back past the hinge.</summary>
    private const float BoreApart = .042f, BarrelLift = .042f, BarrelLength = .44f, BreechBehind = .02f;
    public const float PipeRadius = .02f;
    /// <summary>A shell's size: a 12 gauge, a little over two fingers long.</summary>
    public const float ShellRadius = .0145f, ShellLength = .066f;

    public static readonly StandardMaterial3D Pipe = Metal("a9b6bd", .45f, .55f), Block = Metal("6a7176", .5f, .6f),
        Dark = Metal("3c4043", .55f, .6f), Stock = Wood("8a5a32", .8f), ForeEnd = Wood("9a6a3c", .8f), Rope = Cloth("b9b27a", .95f),
        Bore = Mat("15161a", .9f), Brass = Metal("c9a24a", .35f, .85f), Hull = Mat("b5432e", .7f), Primer = Metal("7a7d80", .4f, .7f);
    private static readonly CylinderMesh PipeMesh = new() { TopRadius = PipeRadius, BottomRadius = PipeRadius, Height = BarrelLength, RadialSegments = 10, Rings = 1 };
    // One turn of a lashing, a unit across, which each lashing scales to its own oval.
    private static readonly CylinderMesh TurnMesh = new() { TopRadius = 1, BottomRadius = 1, Height = .011f, RadialSegments = 12, Rings = 1 };
    private static readonly CylinderMesh BoreMesh = new() { TopRadius = PipeRadius * .76f, BottomRadius = PipeRadius * .76f, Height = .004f, RadialSegments = 10, Rings = 1 };
    // One clamp's band, a unit across, which each clamp scales to the stock's oval where it sits.
    private static readonly CylinderMesh BandMesh = new() { TopRadius = 1, BottomRadius = 1, Height = .014f, RadialSegments = StockSides, Rings = 1 };
    private static readonly CylinderMesh HeadMesh = new() { TopRadius = ShellRadius * 1.1f, BottomRadius = ShellRadius * 1.1f, Height = .008f, RadialSegments = 10, Rings = 1 };
    private static readonly CylinderMesh PrimerMesh = new() { TopRadius = ShellRadius * .36f, BottomRadius = ShellRadius * .36f, Height = .003f, RadialSegments = 6, Rings = 1 };

    public Node3D Root { get; } = new() { Name = "Shotgun" };
    /// <summary>The pipes with their fore-end, which swing down about the hinge.</summary>
    public Node3D Barrels { get; }
    // The head of whatever sits in each barrel, seen in the opened breech: left, then right.
    private readonly MeshInstance3D[] heads = new MeshInstance3D[Shotguns.Barrels], primers = new MeshInstance3D[Shotguns.Barrels];
    private readonly bool detailed;
    private (int Shells, int Spent) loaded = (-1, -1);
    private float open;

    /// <summary>
    /// Builds the shotgun.
    /// One that is not <paramref name="detailed"/> is for a heap seen from afar: each lashing is a single band, the stock has one clamp and no straps, and it has no bores, hammer pads or knots, and nothing in its barrels.
    /// </summary>
    public ShotgunShape(bool detailed = true) {
        this.detailed = detailed;
        // The steel block the barrels hinge on, as wide as both pipes where they shut against it and narrower at the wrist, with two hammer spurs, the trigger and its guard.
        Box(Root, new Vector3(.086f, .074f, .05f), new Vector3(0, .032f, .085f), Block);
        Box(Root, new Vector3(.062f, .068f, .07f), new Vector3(0, .029f, .03f), Block);
        Box(Root, new Vector3(.034f, .014f, .08f), new Vector3(0, .062f, -.012f), Block, new Vector3(14, 0, 0));
        foreach (float side in Sides) {
            Box(Root, new Vector3(.01f, .034f, .012f), new Vector3(side * .021f, .076f, .028f), Dark, new Vector3(-32, 0, 0));
            if (detailed) Box(Root, new Vector3(.012f, .008f, .018f), new Vector3(side * .021f, .09f, .014f), Dark, new Vector3(-12, 0, 0));
        }
        Box(Root, new Vector3(.008f, .028f, .008f), new Vector3(0, -.02f, .05f), Dark, new Vector3(20, 0, 0));
        Box(Root, new Vector3(.01f, .005f, .085f), new Vector3(0, -.04f, .045f), Dark);
        Box(Root, new Vector3(.01f, .034f, .005f), new Vector3(0, -.024f, .087f), Dark);
        // The stock, in one piece from the block to the butt: a straight wrist for the fist, deepening back to the butt's plate.
        // A heel under the back of the block covers its end.
        Box(Root, new Vector3(.062f, .018f, .028f), new Vector3(0, -.013f, .009f), Block);
        Add(Root, detailed ? StockMesh : LightStockMesh, Stock, Vector3.Zero);
        // Two steel straps run back from the block along the top and the bottom of the wrist, and two clamps behind the fist hold the wood between them.
        if (detailed)
            foreach (float side in Sides) {
                var (front, back) = (StockAt(StrapFrom), StockAt(StrapTo));
                Vector3 from = new(0, front.Middle + side * (front.HalfHeight + .002f), -StrapFrom), to = new(0, back.Middle + side * (back.HalfHeight + .002f), -StrapTo);
                Box(Root, new Vector3(.02f, .005f, from.DistanceTo(to)), (from + to) / 2, Block, new Vector3(Mathf.RadToDeg(MathF.Atan2(to.Y - from.Y, StrapTo - StrapFrom)), 0, 0));
            }
        foreach (float behind in Clamps) {
            var ring = StockAt(behind);
            Add(Root, BandMesh, Dark, new Vector3(0, ring.Middle, -behind), new Vector3(90, 0, 0), new Vector3(ring.HalfWidth + .005f, 1, ring.HalfHeight + .0085f));
            if (!detailed) break;
            // The clamp's lug on the right side, with the bolt that draws it tight.
            Box(Root, new Vector3(.012f, .016f, .016f), new Vector3(ring.HalfWidth + .009f, ring.Middle, -behind), Dark);
            Cylinder(Root, .0035f, .0035f, .028f, new Vector3(ring.HalfWidth + .009f, ring.Middle, -behind), Pipe, sides: 6);
        }

        Barrels = Pivot(Root, Hinge);
        float middle = BarrelLength / 2 - BreechBehind;
        for (int i = 0; i < Shotguns.Barrels; i++) {
            float x = Sides[i] * BoreApart / 2;
            Add(Barrels, PipeMesh, Pipe, new Vector3(x, BarrelLift, middle), new Vector3(90, 0, 0));
            if (!detailed) continue;
            Add(Barrels, BoreMesh, Bore, new Vector3(x, BarrelLift, BarrelLength - BreechBehind), new Vector3(90, 0, 0));
            heads[i] = Add(Barrels, HeadMesh, Brass, new Vector3(x, BarrelLift, -BreechBehind - .003f), new Vector3(90, 0, 0));
            primers[i] = Add(Barrels, PrimerMesh, Primer, new Vector3(x, BarrelLift, -BreechBehind - .008f), new Vector3(90, 0, 0));
        }
        // The fore-end hangs under the pipes, slimmer toward the muzzles, with a lug down to the hinge pin.
        Cylinder(Barrels, .034f, .027f, .22f, new Vector3(0, .008f, .17f), ForeEnd, new Vector3(90, 0, 0), 8).Scale = new Vector3(1, 1, .62f);
        Box(Barrels, new Vector3(.036f, .04f, .05f), new Vector3(0, .012f, .02f), Block);
        // Rope lashings hold it all together: two round the pipes and the fore-end, one round the pipes near the muzzles.
        Lash(.09f, .0255f, .052f, .048f);
        Lash(.25f, .0255f, .05f, .046f);
        Lash(.37f, BarrelLift, .046f, .027f);
        if (detailed) Box(Barrels, new Vector3(.008f, .01f, .008f), new Vector3(0, BarrelLift + PipeRadius + .003f, BarrelLength - BreechBehind - .02f), Brass);
        Load(0, 0);
    }

    /// <summary>One oval cross-section of the stock: how far behind the grip it is, how high its middle, and half its height and width.</summary>
    private readonly record struct StockRing(float Behind, float Middle, float HalfHeight, float HalfWidth);

    /// <summary>The stock's cross-sections from the block back to the butt.</summary>
    private static readonly StockRing[] StockRings = [
        new(-.01f, .014f, .032f, .028f), new(.06f, -.002f, .034f, .027f), new(.12f, -.016f, .036f, .026f),
        new(.2f, -.033f, .047f, .026f), new(.29f, -.048f, .058f, .027f), new(.36f, -.054f, .062f, .027f),
    ];
    private const int StockSides = 8;
    /// <summary>How far behind the grip the straps start and end, and where the two clamps sit.</summary>
    private const float StrapFrom = -.005f, StrapTo = .12f;
    private static readonly float[] Clamps = [.068f, .104f];
    private static readonly ArrayMesh StockMesh = BuildStock(StockRings), LightStockMesh = BuildStock([StockRings[0], StockRings[2], StockRings[^1]]);

    /// <summary>The stock's cross-section so far behind the grip, between the two it is built from.</summary>
    private static StockRing StockAt(float behind) {
        int next = Math.Clamp(Array.FindIndex(StockRings, ring => ring.Behind >= behind), 1, StockRings.Length - 1);
        var (a, b) = (StockRings[next - 1], StockRings[next]);
        float t = (behind - a.Behind) / (b.Behind - a.Behind);
        return new(behind, Mathf.Lerp(a.Middle, b.Middle, t), Mathf.Lerp(a.HalfHeight, b.HalfHeight, t), Mathf.Lerp(a.HalfWidth, b.HalfWidth, t));
    }

    /// <summary>One skin over oval cross-sections, closed by the butt's plate; its front end is inside the block.</summary>
    private static ArrayMesh BuildStock(StockRing[] rings) {
        var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        for (int ring = 0; ring < rings.Length - 1; ring++)
            for (int side = 0; side < StockSides; side++) {
                Corner(ring, side); Corner(ring + 1, side); Corner(ring + 1, side + 1);
                Corner(ring, side); Corner(ring + 1, side + 1); Corner(ring, side + 1);
            }
        for (int side = 1; side < StockSides - 1; side++) {
            Plate(0); Plate(side + 1); Plate(side);
        }
        return surface.Commit();

        Vector3 Point(int ring, int side) {
            float angle = side * Mathf.Tau / StockSides;
            return new(rings[ring].HalfWidth * MathF.Sin(angle), rings[ring].Middle + rings[ring].HalfHeight * MathF.Cos(angle), -rings[ring].Behind);
        }
        void Corner(int ring, int side) {
            float angle = side * Mathf.Tau / StockSides;
            surface.SetNormal(new Vector3(MathF.Sin(angle) / rings[ring].HalfWidth, MathF.Cos(angle) / rings[ring].HalfHeight, 0).Normalized());
            surface.AddVertex(Point(ring, side));
        }
        void Plate(int side) {
            surface.SetNormal(Vector3.Forward);
            surface.AddVertex(Point(rings.Length - 1, side));
        }
    }

    /// <summary>
    /// Three turns of rope round the barrels at a spot along them, an oval so wide and so high to either side of its middle, with the knot on top.
    /// </summary>
    private void Lash(float along, float middle, float halfWidth, float halfHeight) {
        if (!detailed) {
            Add(Barrels, TurnMesh, Rope, new Vector3(0, middle, along), new Vector3(90, 0, 0), new Vector3(halfWidth, 3, halfHeight));
            return;
        }
        for (int turn = -1; turn <= 1; turn++) {
            // The middle turn lies over the edges of the other two.
            float over = turn == 0 ? 1.05f : 1;
            Add(Barrels, TurnMesh, Rope, new Vector3(0, middle, along + turn * .0115f), new Vector3(90, 0, 0), new Vector3(halfWidth * over, 1, halfHeight * over));
        }
        Sphere(Barrels, .011f, new Vector3(halfWidth * .35f, middle + halfHeight, along), Rope, new Vector3(1.5f, .7f, 1), 6);
    }

    private static readonly float[] Sides = [-1, 1];

    /// <summary>How far the barrels hang open, from 0 shut to 1 dropped all the way.</summary>
    public float Open {
        get => open;
        set { open = value; Barrels.RotationDegrees = new Vector3(OpenDegrees * value, 0, 0); }
    }

    /// <summary>Shows what sits in the barrels: live shells have a bright primer, spent casings a struck one, and an empty barrel shows its bore.</summary>
    public void Load(int shells, int spent) {
        if (!detailed || (shells, spent) == loaded) return;
        loaded = (shells, spent);
        for (int i = 0; i < Shotguns.Barrels; i++) {
            // Casings sit in the barrels fired first: the right one, then the left.
            bool live = i < shells, fired = !live && Shotguns.Barrels - 1 - i < spent;
            heads[i].Visible = primers[i].Visible = live || fired;
            primers[i].MaterialOverride = fired ? Bore : null;
        }
    }

    /// <summary>Where the left hand holds the fore-end, from the grip, with the barrels as far open as they hang now.</summary>
    public Vector3 ForeGrip => Barrels.Transform * ForeGripOnBarrels;
    /// <summary>Where the muzzles are, from the grip, with the barrels shut.</summary>
    public static readonly Vector3 Muzzle = Hinge + MuzzleOnBarrels;
    /// <summary>Where the fore-end is held with the barrels shut.</summary>
    public static readonly Vector3 ShutForeGrip = Hinge + ForeGripOnBarrels;
    /// <summary>Where the back of a barrel is with the gun open, from the grip: where a casing leaves it and a shell goes in.</summary>
    public Vector3 Breech(int barrel) => Barrels.Transform * new Vector3(Sides[barrel] * BoreApart / 2, BarrelLift, -BreechBehind);
    /// <summary>The way out of the back of the open barrels, from the grip.</summary>
    public Vector3 BreechWay => Barrels.Transform.Basis * Vector3.Forward;

    /// <summary>
    /// The shotgun as a tool swung butt first: gripped at the origin with its butt down along -Y, as the hand tools have their heads, and its top toward the target.
    /// </summary>
    public static Node3D AsTool() {
        var tool = new Node3D();
        var gun = new ShotgunShape().Root;
        gun.Basis = ToTool;
        tool.AddChild(gun);
        return tool;
    }
    private static readonly Basis ToTool = new(Vector3.Right, Vector3.Forward, Vector3.Up);
    /// <summary>Where the butt's plate is in that tool, and how far up it from the grip the other hand holds the fore-end.</summary>
    public static readonly Vector3 ButtAsTool = ToTool * Butt;
    public static readonly float ForeGripAsTool = (ToTool * ShutForeGrip).Y;

    /// <summary>
    /// One shell or casing standing on the origin: a steel tube with a rim, and for a shell a wax-red crimped top and a brass primer in its foot.
    /// </summary>
    public static Node3D Shell(bool live) {
        var shell = new Node3D();
        Cylinder(shell, ShellRadius, ShellRadius, ShellLength, new Vector3(0, ShellLength / 2, 0), Pipe, sides: 8);
        Cylinder(shell, ShellRadius * 1.12f, ShellRadius * 1.12f, .006f, new Vector3(0, .003f, 0), live ? Brass : Pipe, sides: 8);
        if (live) Cylinder(shell, ShellRadius * 1.02f, ShellRadius * .8f, ShellLength * .3f, new Vector3(0, ShellLength * .86f, 0), Hull, sides: 8);
        else Cylinder(shell, ShellRadius * .8f, ShellRadius * .8f, .003f, new Vector3(0, ShellLength, 0), Bore, sides: 8);
        return shell;
    }
}
