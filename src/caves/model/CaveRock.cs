using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The rock of one part of the cave, broken into flat faces: big blocks a couple of metres across, each cut again into
/// smaller faces.
/// Every face is cut back from the smooth wall of a passage, never forward into the space a player walks in.
/// </summary>
internal sealed class CaveRock {
    /// <summary>Metres over which one face turns into the next, a little more than the mesh can show.</summary>
    private const float Edge = .2f;
    /// <summary>How far a face's middle may sit from the middle of its square, as a share of the square.</summary>
    private const float Scatter = .8f;
    private const float Probe = .12f;
    /// <summary>Metres past the bay's edge that count as the cave's mouth.</summary>
    private const float MouthReach = 2;

    private readonly record struct Cut(Vector3 Middle, Vector3 Normal, float Depth, bool Flat);

    /// <summary>
    /// One size of face over a box: the middles of its faces lie one to a square of a grid, and each point of rock takes
    /// the face whose middle is nearest.
    /// </summary>
    private sealed class Faces {
        private readonly float size;
        private readonly Cut[] cuts;
        private readonly int fromX, fromY, fromZ, wide, tall, deep;

        /// <summary>
        /// Cuts the rock that <paramref name="rock"/> gives into faces <paramref name="size"/> metres apart, each set back by up
        /// to <paramref name="back"/> of the passage's size and leaning by up to <paramref name="tilt"/>.
        /// Passages smaller than <paramref name="least"/> keep the rock as it is.
        /// </summary>
        public Faces(Aabb box, float size, float back, float tilt, float least, int seed, Func<Vector3, (float Rock, CaveBend Near)> rock) {
            this.size = size;
            fromX = Mathf.FloorToInt(box.Position.X / size) - 1;
            fromY = Mathf.FloorToInt(box.Position.Y / size) - 1;
            fromZ = Mathf.FloorToInt(box.Position.Z / size) - 1;
            wide = Mathf.FloorToInt(box.End.X / size) + 2 - fromX;
            tall = Mathf.FloorToInt(box.End.Y / size) + 2 - fromY;
            deep = Mathf.FloorToInt(box.End.Z / size) + 2 - fromZ;
            cuts = new Cut[wide * tall * deep];
            for (int z = 0; z < deep; z++)
                for (int y = 0; y < tall; y++)
                    for (int x = 0; x < wide; x++)
                        cuts[(z * tall + y) * wide + x] = CutIn(fromX + x, fromY + y, fromZ + z);

            Cut CutIn(int x, int y, int z) {
                var middle = new Vector3(
                    x + .5f + (CaveNoise.Hash(x, y, z, seed) - .5f) * Scatter,
                    y + .5f + (CaveNoise.Hash(x, y, z, seed + 1) - .5f) * Scatter,
                    z + .5f + (CaveNoise.Hash(x, y, z, seed + 2) - .5f) * Scatter) * size;
                var (here, near) = rock(middle);
                if (Math.Abs(here) > size * 1.6f) return new Cut(middle, default, 0, false);
                var slope = new Vector3(
                    rock(middle + Vector3.Right * Probe).Rock - rock(middle - Vector3.Right * Probe).Rock,
                    rock(middle + Vector3.Up * Probe).Rock - rock(middle - Vector3.Up * Probe).Rock,
                    rock(middle + Vector3.Back * Probe).Rock - rock(middle - Vector3.Back * Probe).Rock);
                if (slope.LengthSquared() < 1e-6f) return new Cut(middle, default, 0, false);
                slope = slope.Normalized();
                // The floor stays as it is, so feet meet it where the game says they do.
                if (slope.Y < -.6f) return new Cut(middle, default, 0, false);
                float passage = Math.Clamp(Math.Min(near.HalfWidth, near.Ceiling * .6f), .3f, 1.6f);
                if (passage < least) return new Cut(middle, default, 0, false);
                float depth = back * passage * (.15f + .85f * CaveNoise.Hash(x, y, z, seed + 3));
                var lean = new Vector3(CaveNoise.Hash(x, y, z, seed + 4) - .5f, CaveNoise.Hash(x, y, z, seed + 5) - .5f,
                    CaveNoise.Hash(x, y, z, seed + 6) - .5f);
                return new Cut(middle, (slope + lean * (2 * tilt)).Normalized(), here - depth, true);
            }
        }

        /// <summary>The cut rock at a point where the uncut rock is <paramref name="uncut"/>.</summary>
        public float At(Vector3 p, float uncut) {
            int cx = Mathf.FloorToInt(p.X / size) - fromX, cy = Mathf.FloorToInt(p.Y / size) - fromY, cz = Mathf.FloorToInt(p.Z / size) - fromZ;
            float nearest = float.MaxValue, second = float.MaxValue;
            int first = -1, next = -1;
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int y = cy - 1; y <= cy + 1; y++)
                    for (int x = cx - 1; x <= cx + 1; x++) {
                        if ((uint)x >= (uint)wide || (uint)y >= (uint)tall || (uint)z >= (uint)deep) continue;
                        int index = (z * tall + y) * wide + x;
                        float distance = cuts[index].Middle.DistanceSquaredTo(p);
                        if (distance < nearest) { (second, next) = (nearest, first); (nearest, first) = (distance, index); } else if (distance < second) (second, next) = (distance, index);
                    }
            if (first < 0) return uncut;
            float rock = Cutting(cuts[first], p, uncut);
            if (next < 0) return rock;
            float share = .5f + .5f * Mathf.SmoothStep(0, Edge, MathF.Sqrt(second) - MathF.Sqrt(nearest));
            return Mathf.Lerp(Cutting(cuts[next], p, uncut), rock, share);
        }

        private static float Cutting(Cut cut, Vector3 p, float uncut) =>
            cut.Flat ? Math.Min(uncut, cut.Depth + cut.Normal.Dot(p - cut.Middle)) : uncut;
    }

    private readonly CaveMap map;
    private readonly Faces blocks, chips;

    /// <summary>Prepares the faces for every point of a box.</summary>
    public CaveRock(CaveMap map, Aabb box) {
        this.map = map;
        // Crawls are too narrow for blocks: a block's flat side would open a wide hollow in their wall.
        blocks = new Faces(box, 2.3f, .5f, .32f, .6f, 1, p => { float rock = Smooth(p, out var near); return (rock, near); });
        chips = new Faces(box, .9f, .24f, .55f, 0, 21, p => { float rock = Smooth(p, out var near); return (blocks.At(p, rock), near); });
    }

    /// <summary>The uncut rock: everything but the passages, and outside only what stands behind the face of the bay's walls.</summary>
    public float Smooth(Vector3 p, out CaveBend near) => Math.Min(map.Rock(p, out near), BayWall(p));

    /// <summary>
    /// Metres of rock behind the face of the wall round the cave's bay, negative in the open air in front of it.
    /// The wall stands upright to a little over head height, then a shelf slopes back until the mountain covers it.
    /// </summary>
    private static float BayWall(Vector3 p) {
        var ground = new Vector2(p.X, p.Z);
        float walls = Terrain.CaveBayWalls(ground);
        float up = Math.Max(0, p.Y);
        // Away from the bay the face sinks under the mountain's own slope, and stays there past the bay's walls:
        // rock that ended there would stand up out of the valley's ground as a thin wall round the bay.
        float slope = up / 1.6f + .3f;
        if (walls <= 0) return Math.Min(CaveMap.Solid, -Terrain.FromMountains(ground) - slope);
        float back = up < 2.2f ? .1f * up : .22f + (up - 2.2f) * 2.2f;
        return Math.Min(CaveMap.Solid, -Terrain.FromMountains(ground) - Mathf.Lerp(slope, back, walls));
    }

    /// <summary>Metres of rock at a point, negative in the open.</summary>
    public float At(Vector3 p) {
        float smooth = Smooth(p, out var near);
        if (Math.Abs(smooth) > 1.6f) return smooth;
        return Math.Max(chips.At(p, blocks.At(p, smooth)), Floor(p, near) - p.Y);
    }

    /// <summary>
    /// The height of a passage's drawn floor under a point, given the passage's bend nearest to it.
    /// Negative infinity outside the passage, where the valley's ground is the floor.
    /// </summary>
    public static float Floor(Vector3 p, CaveBend near) {
        float out_ = new Vector2(p.X - near.Floor.X, p.Z - near.Floor.Z).Length(), wide = CaveMap.Widest(near.HalfWidth);
        if (near.HalfWidth <= 0) return float.NegativeInfinity;
        // Rubble builds up along the foot of the walls, and the whole floor is a little uneven.
        float foot = Mathf.SmoothStep(.55f * near.HalfWidth, near.HalfWidth, out_);
        float rise = .03f * CaveNoise.Ground(p.X * 2.3f, p.Z * 2.3f, 11)
            + foot * (.05f + .07f * (CaveNoise.Ground(p.X * 1.1f, p.Z * 1.1f, 12) + 1) * .5f);
        // Inside, the floor goes on level under the walls, as far as a wall left out between two passages reaches.
        if (new Vector2(p.X, p.Z).DistanceTo(Terrain.CaveBay) > Terrain.CaveBayRadius + MouthReach)
            return out_ > wide + CaveMap.ThinWall / 2 + .3f ? float.NegativeInfinity : near.Floor.Y + rise;
        // At the mouth, where the passage's floor runs out into the open, it dips into the valley's ground.
        return out_ > wide + .7f ? float.NegativeInfinity : near.Floor.Y + rise - .45f * Mathf.SmoothStep(wide, wide + .7f, out_);
    }
}
