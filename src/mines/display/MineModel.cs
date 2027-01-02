using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Builds a mine's model and the outcrop every cliff has for a mine's tunnel to run into.</summary>
internal static class MineModel {
    /// <summary>Turns a mine's local +Z outward along its cliff's <paramref name="face"/>.</summary>
    public static Vector3 Yaw(Vector2 face) => new(0, MathF.Atan2(face.X, face.Y), 0);

    public const float PortalDepth = -MinePassage.MouthOffset;
    // The fixed shell is shared with the smaller wolf dens.
    public const float TunnelLength = 3;

    /// <summary>
    /// The rock site beside a cliff, built in that cliff's face-aligned mine frame: rock to both sides of and over a cave mouth, so a mine's tunnel can run into it.
    /// Part of the scenery, so every cliff has one whether or not it is mined.
    /// </summary>
    public static MeshInstance3D Outcrop(Node3D parent, Cliff cliff, string[] rock) {
        var spot = cliff.MineSpot;
        var outcrop = Pivot(parent, new Vector3(spot.X, 0, spot.Y));
        outcrop.Rotation = Yaw(cliff.Face);
        return Add(outcrop, MineRockShape.Mesh(cliff, rock), MineRockShape.Rock, Vector3.Zero);
    }

    /// <summary>A framed opening with an excavated passage behind it.</summary>
    public static MineProp Build() {
        var prop = new MineProp();
        var body = prop.Body;
        // The marking: a see-through green footprint and portal, shown until the mine is finished.
        var outline = Pivot(body, Vector3.Zero);
        var green = Flat(new Color(.45f, .95f, .4f, .45f));
        Add(outline, MineShape.Outline, green, Vector3.Zero);
        prop.Outline = outline;
        var passage = new MinePassageView();
        passage.Position = new Vector3(0, 0, PortalDepth);
        body.AddChild(passage);
        prop.Passage = passage;
        // Delivered materials wait beside the entrance: a log pile, stones and a few iron bars.
        var supplies = Pivot(body, Vector3.Zero);
        var timber = Pivot(body, Vector3.Zero);
        prop.SupplyTimber = timber;
        for (int i = 0; i < 5; i++) Cylinder(timber, .11f, .11f, .9f, new Vector3(1.3f + (i % 3) * .23f + (i > 2 ? .11f : 0), .11f + (i > 2 ? .19f : 0), -.6f), Wood(i % 2 == 0 ? "8a5f3c" : "7a5235"), new Vector3(90, 0, 0), 7);
        for (int i = 0; i < 4; i++) Sphere(supplies, .17f, new Vector3(-1.35f + (i % 2) * .26f, .1f + (i / 2) * .18f, -.2f + (i % 2) * .1f), Stone("a3a7a3", .9f), new Vector3(1.2f, .7f, 1), 6);
        for (int i = 0; i < 3; i++) Box(supplies, new Vector3(.12f, .06f, .5f), new Vector3(-1.3f, .03f + i * .06f, -1f), Metal("c2c9c9", .4f, .6f), new Vector3(0, i * 12, 0));
        prop.Supplies = supplies;
        // A timber frame with a plank hood and a board beside the portal.
        var frame = Pivot(body, new Vector3(0, 0, PortalDepth));
        Add(frame, MineShape.Portal, MineShape.Timber, Vector3.Zero);
        var board = Pivot(frame, new Vector3(-1.35f, 0, .68f));
        var wood = Wood("805c42");
        Box(board, new Vector3(.08f, 1.22f, .08f), new Vector3(0, .61f, 0), wood);
        Box(board, new Vector3(1.13f, .52f, .06f), new Vector3(0, 1.15f, .05f), wood);
        Box(board, new Vector3(1.03f, .42f, .02f), new Vector3(0, 1.15f, .082f), Mat("313831"));
        prop.IncidentBoard = new Label3D {
            Text = MineCaveIns.BoardText(0, onBoard: true),
            Position = new Vector3(0, 1.15f, .097f),
            FontSize = 42,
            PixelSize = .00245f,
            OutlineSize = 0,
            Modulate = new Color("fff0cf"),
            Shaded = true
        };
        board.AddChild(prop.IncidentBoard);
        // A lantern hangs from the header on a hook; its flame and light burn only while someone works.
        var lantern = Pivot(frame, new Vector3(.55f, 1.46f, .32f));
        var iron = Metal("2f3134", .5f, .6f);
        Box(lantern, new Vector3(.03f, .3f, .03f), new Vector3(0, .3f, -.08f), iron);
        Box(lantern, new Vector3(.03f, .03f, .14f), new Vector3(0, .44f, -.02f), iron);
        Cylinder(lantern, .04f, .1f, .07f, new Vector3(0, .2f, 0), iron, null, 6);
        Cylinder(lantern, .1f, .1f, .04f, new Vector3(0, -.02f, 0), iron, null, 6);
        Box(lantern, new Vector3(.13f, .18f, .13f), new Vector3(0, .08f, 0), Mat("6d6658", .3f));
        var flame = Pivot(lantern, Vector3.Zero);
        Box(flame, new Vector3(.135f, .185f, .135f), new Vector3(0, .08f, 0), Flat(new Color("ffcf6a")));
        prop.Fire = flame;
        prop.Light = WorldModels.Light(lantern, new Vector3(0, .08f, .2f), 5);
        prop.Frame = frame;
        return prop;
    }
}
