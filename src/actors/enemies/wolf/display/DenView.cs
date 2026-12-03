using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The wolf dens as the valley shows them: each one's rock and dark mouth while it stands, and once a blast has
/// brought it down the hollow left in the mountain's foot and the rock fall that closes its crawl below.
/// </summary>
internal sealed class DenView {
    /// <summary>The stones of a fall are this much bigger than an even fit to the crawl, so they press into each other and the rock round them.</summary>
    private const float Packed = 1.3f;
    /// <summary>How far to each side of the middle, and how high, the stones of <see cref="CaveBlockage.Pieces"/> reach.</summary>
    private const float PiecesHalfWidth = 1.48f, PiecesHeight = 2.74f;

    /// <summary>The far exit's stone in the brown of the cave's walls, so a fall is not taken for the pale saltpeter.</summary>
    private static readonly StandardMaterial3D FallRock = WallBrown();
    private static StandardMaterial3D WallBrown() {
        var rock = (StandardMaterial3D)CaveBlockageProp.Rock.Duplicate();
        rock.AlbedoColor = new Color("8d7766");
        return rock;
    }

    private readonly TerrainView terrain;
    private readonly Node3D[] standing = new Node3D[WolfPatrols.Dens.Length], falls = new Node3D[WolfPatrols.Dens.Length];
    private readonly bool[] hollowed = new bool[WolfPatrols.Dens.Length];

    /// <summary>Builds every den and, hidden, the fall in its crawl: <paramref name="surface"/> holds the valley and <paramref name="below"/> what shows underground.</summary>
    public DenView(Node3D surface, Node3D below, TerrainView terrain) {
        this.terrain = terrain;
        for (int den = 0; den < standing.Length; den++) {
            standing[den] = Build(surface, WolfPatrols.Dens[den]);
            standing[den].Name = $"Den{den + 1}";
            falls[den] = BuildFall(below, den);
        }
    }

    /// <summary>A wolf den: a mine's rock outcrop and dark tunnel at half size, with no timber, rails or cart, so the mouth is about a wolf's height.</summary>
    private static Node3D Build(Node3D parent, Den den) {
        // The outcrop is built around a cliff's mine spot; this cliff puts that spot at the den's.
        var rock = new Cliff(ThingKind.Stone, den.Spot - den.Face * Cliff.MineOut, den.Face, 0);
        var cave = ModelKit.Pivot(parent, new Vector3(den.Spot.X, 0, den.Spot.Y));
        cave.Rotation = MineModel.Yaw(den.Face);
        cave.Scale = Vector3.One * Den.Scale;
        ModelKit.Add(cave, MineRockShape.Mesh(rock, new[] { "5b5a52", "66645a", "4f4f48" }, Den.Scale), MineRockShape.Rock, Vector3.Zero);
        ModelKit.Add(ModelKit.Pivot(cave, new Vector3(0, 0, MineModel.PortalDepth)), MineShape.Tunnel, MineShape.Unlit, Vector3.Zero);
        return cave;
    }

    /// <summary>The rock fall across a den's crawl: the stones of the far exit's deposit, fitted to the crawl's width and roof.</summary>
    private static Node3D BuildFall(Node3D parent, int den) {
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
        var at = crawl.At(WolfPatrols.CrawlFall);
        var bend = crawl.Bends[Math.Min((int)(WolfPatrols.CrawlFall / crawl.Step), crawl.Bends.Length - 1)];
        var fall = ModelKit.Pivot(parent, at);
        // The fall's own +Z runs back along the crawl, away from the den.
        fall.Rotation = MineModel.Yaw(ValleyCaves.Ground(crawl.At(WolfPatrols.CrawlFall - 1) - at).Normalized());
        float across = bend.HalfWidth / PiecesHalfWidth, up = bend.Ceiling / PiecesHeight;
        for (int i = 0; i < CaveBlockage.Pieces.Length; i++) {
            var piece = CaveBlockage.Pieces[i];
            var seat = new Vector3(piece.Seat.X * across, piece.Seat.Y * up, piece.Seat.Z * across);
            var turn = new Vector3(Thing.Variation(den * 32 + i, 7) * 40 - 20, Thing.Variation(den * 32 + i, 17) * 360, Thing.Variation(den * 32 + i, 23) * 40 - 20);
            ModelKit.Add(fall, NatureShape.RollingStone(i), FallRock, seat, turn, Vector3.One * (piece.Radius * Math.Max(across, up) * Packed));
        }
        fall.Visible = false;
        return fall;
    }

    /// <summary>
    /// Shows each den as it is: standing, or brought down, with its rock gone and a hollow in the mountain's foot above
    /// ground, and the fall in its crawl below. A den stands again when the world is replaced by one where it does.
    /// </summary>
    public void Update(World world) {
        bool underground = world.Caves.Underground;
        for (int den = 0; den < standing.Length; den++) {
            bool down = world.WolfPatrols.Destroyed(den);
            if (hollowed[den] != down) terrain.HollowDen(WolfPatrols.Dens[den], hollowed[den] = down);
            if (standing[den].Visible == down) standing[den].Visible = !down;
            if (falls[den].Visible != (down && underground)) falls[den].Visible = down && underground;
        }
    }
}
