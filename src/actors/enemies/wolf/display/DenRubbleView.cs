using Godot;

namespace ChopChopMeow;

/// <summary>
/// The stones that close a wolf den a blast has brought down: a heap in its mouth above ground and another across the
/// end of its crawl below. They are built with the world and shown once the den is down.
/// </summary>
internal sealed class DenRubbleView {
    /// <summary>Where each stone of the heap in a mouth lies, across the den's own width and up, and how big it is: the mouth is a mine's at half size.</summary>
    private static readonly (float Across, float Up, float Out, float Radius)[] MouthStones = {
        (-.42f, .38f, .5f, .56f), (.44f, .34f, .42f, .52f), (.02f, .3f, .95f, .44f), (-.3f, 1.12f, .3f, .5f), (.36f, 1.05f, .36f, .47f), (.02f, 1.62f, .22f, .4f),
    };
    /// <summary>The same for the heap across a crawl's end, in metres, with how far back from the end each stone lies.</summary>
    private static readonly (float Across, float Up, float Back, float Radius)[] CrawlStones = {
        (-.28f, .18f, .35f, .26f), (.26f, .16f, .3f, .24f), (0, .16f, .75f, .2f), (-.08f, .5f, .25f, .25f), (.28f, .5f, .15f, .2f),
    };

    /// <summary>The den outcrops' own rock, in the middle one of their shades, for the heap in a mouth. The heap below is of the cave's rock.</summary>
    private static readonly StandardMaterial3D Rock = ModelKit.Vertex(Surface.Stone, .95f, tint: "5f5e55");

    private readonly Node3D[] mouths = new Node3D[WolfPatrols.Dens.Length], crawls = new Node3D[WolfPatrols.Dens.Length];

    /// <summary>Builds every den's heaps, hidden: <paramref name="surface"/> holds the valley and <paramref name="below"/> what shows underground.</summary>
    public DenRubbleView(Node3D surface, Node3D below) {
        for (int den = 0; den < mouths.Length; den++) {
            var place = WolfPatrols.Dens[den];
            var mouth = mouths[den] = ModelKit.Pivot(surface, new Vector3(place.Spot.X, 0, place.Spot.Y));
            mouth.Rotation = MineModel.Yaw(place.Face);
            mouth.Scale = Vector3.One * Den.Scale;
            for (int i = 0; i < MouthStones.Length; i++) {
                var stone = MouthStones[i];
                Lay(mouth, Rock, den * 8 + i, new Vector3(stone.Across, stone.Up, MineModel.PortalDepth + stone.Out), stone.Radius);
            }
            var end = WolfPatrols.CrawlEnd(den);
            var crawl = crawls[den] = ModelKit.Pivot(below, end);
            // The heap's own +Z runs back along the crawl, away from the den.
            var back = ValleyCaves.Ground(WolfPatrols.CrawlBefore(den) - end).Normalized();
            crawl.Rotation = MineModel.Yaw(back);
            for (int i = 0; i < CrawlStones.Length; i++) {
                var stone = CrawlStones[i];
                Lay(crawl, CaveBlockageProp.Rock, den * 8 + MouthStones.Length + i, new Vector3(stone.Across, stone.Up, stone.Back), stone.Radius);
            }
            mouth.Visible = crawl.Visible = false;
        }
    }

    private static void Lay(Node3D heap, StandardMaterial3D rock, int variant, Vector3 at, float radius) {
        var turn = new Vector3(Thing.Variation(variant, 7) * 40 - 20, Thing.Variation(variant, 17) * 360, Thing.Variation(variant, 23) * 40 - 20);
        ModelKit.Add(heap, NatureShape.RollingStone(variant % CaveBlockage.Pieces.Length), rock, at, turn, Vector3.One * radius);
    }

    /// <summary>Draws a stone of the heaps in the first frames, behind the ground, so the first den to come down stalls nothing.</summary>
    public static void Warm(Node3D stage) => Lay(stage, Rock, 0, Vector3.Zero, .05f);

    /// <summary>Shows the heaps of the dens that are down: the one in the mouth above ground, the one in the crawl below.</summary>
    public void Update(World world) {
        bool underground = world.Caves.Underground;
        for (int den = 0; den < mouths.Length; den++) {
            bool down = world.WolfPatrols.Destroyed(den);
            if (mouths[den].Visible != (down && !underground)) mouths[den].Visible = down && !underground;
            if (crawls[den].Visible != (down && underground)) crawls[den].Visible = down && underground;
        }
    }
}
