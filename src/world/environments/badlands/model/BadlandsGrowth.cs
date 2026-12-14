using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// What grows on the Badlands, square by square: grass and reeds to look at, and the birches, rocks and bushes people
/// chop, mine and dig up like the valley's.
/// </summary>
public static class BadlandsGrowth {
    /// <summary>Metres along each side of the squares the ground is drawn and scattered in.</summary>
    internal const int Square = 32;
    /// <summary>Birches are the trees whose id leaves this remainder across the species.</summary>
    internal const int Birch = 2;
    /// <summary>How many of the birches away from the water's green, and of the bushes, have dry leaves.</summary>
    private const float DryTrees = .25f, DryBushes = 1 / 3f;
    /// <summary>Metres a Badlands birch, rock or bush keeps from anything else, as the valley's loose resources do.</summary>
    private const float Room = 1.3f;
    private const float OakSpacing = 3.4f, GroveRadius = 4.6f;
    private const int OaksPerGrove = 4, GroveAttempts = 48;
    private static readonly Vector2[] OakGroves = [new(-25, 23), new(18, 20), new(66, 126), new(54, 194)];

    internal enum Plant { Grass, Reeds, Tree, Rock, Bush }

    /// <summary>A plant on the scatter, with the size, stretch upwards and turn grass and reeds are drawn with.</summary>
    internal readonly record struct Spot(Plant Plant, Vector2 At, float Size = 1, float Stretch = 1, float Turn = 0);

    /// <summary>The rocks, bushes and birches set by hand round the far cave mouth, across and out from it.</summary>
    private static readonly (Plant Plant, float Across, float Outwards)[] AtMouth = [
        (Plant.Rock, -2.7f, 2.8f), (Plant.Rock, 3.05f, 3.4f), (Plant.Rock, -5.4f, 5.1f), (Plant.Rock, 5.6f, 6.6f),
        (Plant.Bush, -4.8f, 6.25f), (Plant.Bush, 5.1f, 9.2f), (Plant.Tree, 13.8f, 35.5f), (Plant.Tree, 18.9f, 37.3f)
    ];

    /// <summary>The corner of every square, across and out from the cave mouth.</summary>
    internal static IEnumerable<(int Across, int Outwards)> Squares() {
        for (int v = BadlandsTerrain.Back; v < BadlandsTerrain.Length; v += Square)
            for (int u = -BadlandsTerrain.HalfWidth; u < BadlandsTerrain.HalfWidth; u += Square) yield return (u, v);
    }

    /// <summary>Fills <paramref name="into"/> with what grows on one square, the same every time.</summary>
    internal static void Scatter(int across, int outwards, List<Spot> into) {
        var random = new Random(8347 + across * 6089 + outwards * 1741);
        int toX = Math.Min(BadlandsTerrain.HalfWidth, across + Square);
        int toZ = Math.Min(BadlandsTerrain.Length, outwards + Square);
        for (int z = Math.Max(0, outwards); z < toZ; z++)
            for (int x = across; x < toX; x++) {
                float u = x + .94f * Next(), v = z + .94f * Next();
                if (v < 5 && (Math.Abs(u) < 1.7f || Math.Abs(u - BadlandsTerrain.CaveAcross) < 1.7f)) continue;
                var p = BadlandsTerrain.Point(u, v);
                var ground = BadlandsTerrain.Sample(x, z);
                if (!BadlandsTerrain.Open(p)) continue;
                float roll = Next(), cover = GrassCover(u, v, ground);
                bool bigger = x % 2 == 0 && z % 2 == 0 && v > 10;
                float height = BadlandsTerrain.Height(p);
                // Reeds stand in the shallows and on the wet edge. Nothing else grows in the water.
                if (ground.Bank > .44f && height < .32f) {
                    if (height > BadlandsTerrain.WaterLevel - .12f && roll < .23f) into.Add(new(Plant.Reeds, p, .8f + Next() * .5f, Turn: Next() * Mathf.Tau));
                    continue;
                }
                // Birches gather in groves on the green ground the water keeps.
                bool grove = ground.Verge > .45f && MathF.Sin(u * .14f + v * .095f) * MathF.Cos(v * .11f) > -.12f;
                if (grove && x % 3 == 0 && z % 3 == 0 && roll < .21f) into.Add(new(Plant.Tree, p));
                else if (bigger && roll < .025f) into.Add(new(Plant.Rock, p));
                else if (bigger && roll < .085f && cover > .35f) into.Add(new(Plant.Bush, p));
                else if (x % 9 == 0 && z % 9 == 0 && roll < .12f && v > 20) into.Add(new(Plant.Tree, p));
                else if (roll < BadlandsTerrain.Transition(.28f, .87f, cover) * .82f)
                    into.Add(new(Plant.Grass, p, .7f + Next() * 1.1f, .8f + Next(), Next() * Mathf.Tau));
            }

        float Next() => (float)random.NextDouble();
    }

    /// <summary>Irregular stands of bunchgrass and the open animal tracks and washes between them, from none to full cover.</summary>
    internal static float GrassCover(float u, float v, BadlandsTerrain.Ground at) {
        if (v < 0) return 0;
        float stands = .51f + .23f * MathF.Sin(u * .22f + v * .096f) * MathF.Cos(v * .15f - u * .041f);
        stands += .17f * MathF.Sin(u * .059f - v * .19f) * MathF.Sin(v * .13f + u * .057f + 1.7f);
        stands += .11f * MathF.Cos(v * .49f + u * .47f) * MathF.Sin(u * .28f);
        float path = Math.Abs(u - 1.2f * MathF.Sin(v * .26f));
        float track = Mathf.Lerp(BadlandsTerrain.Transition(.72f, 2.1f, path), 1, BadlandsTerrain.Transition(12, 23, v));
        return Math.Clamp((stands + at.Verge * .32f) * track - at.Rock * .09f, 0, 1);
    }

    /// <summary>
    /// Sets every birch, rock and bush of the Badlands into a new world, each on dry ground clear of the tunnel entrance and
    /// as far from anything already there as the valley keeps its loose resources.
    /// </summary>
    internal static void Sow(World world) {
        // What stands in the Badlands, by the 2-metre square it is in, so each spot looks only at its neighbours.
        var taken = new Dictionary<Vector2I, List<Vector2>>();
        foreach (var t in world.Things) if (BadlandsTerrain.Contains(t.Pos)) Take(t.Pos);
        foreach (var (plant, across, outwards) in AtMouth) Add(plant, BadlandsTerrain.Point(across, outwards));
        var spots = new List<Spot>();
        foreach (var (across, outwards) in Squares()) {
            spots.Clear();
            Scatter(across, outwards, spots);
            foreach (var spot in spots) Add(spot.Plant, spot.At);
        }
        var random = new Random(42257);
        var oaks = new List<Thing>();
        foreach (var center in OakGroves) {
            var grove = BadlandsTerrain.Point(center.X, center.Y);
            int planted = 0;
            for (int i = 0; i < GroveAttempts && planted < OaksPerGrove; i++) {
                var direction = Vector2.FromAngle(random.NextSingle() * Mathf.Tau);
                var at = grove + direction * (GroveRadius * MathF.Sqrt(random.NextSingle()));
                if (!BadlandsTerrain.Open(at) || BadlandsTerrain.InWater(at) || InTunnelApproach(at) || Crowded(at, OakSpacing)) continue;
                world.S.NextId += (World.TreeSpecies - world.S.NextId % World.TreeSpecies) % World.TreeSpecies;
                oaks.Add(world.Add(ThingKind.Tree, at, World.TreeWood));
                Take(at);
                planted++;
            }
        }
        foreach (var oak in oaks) world.LeafSpots.PlaceBeside(oak);

        void Add(Plant plant, Vector2 at) {
            if (plant is Plant.Grass or Plant.Reeds || BadlandsTerrain.InWater(at) || InTunnelApproach(at) || Crowded(at)) return;
            switch (plant) {
                case Plant.Tree:
                    world.S.NextId += (Birch - world.S.NextId % World.TreeSpecies + World.TreeSpecies) % World.TreeSpecies;
                    world.Add(ThingKind.Tree, at, World.TreeWood);
                    break;
                case Plant.Rock: world.Add(ThingKind.Stone, at, World.StonePile); break;
                case Plant.Bush: world.Add(ThingKind.Bush, at, World.BushLeaves); break;
            }
            Take(at);
        }

        static bool InTunnelApproach(Vector2 at) {
            float pastMouth = TunnelTerrain.Along(at) - TunnelTerrain.Length;
            return pastMouth is >= -1 and < 10 && Math.Abs(TunnelTerrain.Across(at)) < TunnelTerrain.WideHalfWidth + 1;
        }

        bool Crowded(Vector2 at, float spacing = Room) {
            var min = Cell(at - Vector2.One * spacing);
            var max = Cell(at + Vector2.One * spacing);
            for (int y = min.Y; y <= max.Y; y++)
                for (int x = min.X; x <= max.X; x++)
                    if (taken.TryGetValue(new Vector2I(x, y), out var near))
                        foreach (var p in near) if (p.DistanceSquaredTo(at) < spacing * spacing) return true;
            return false;
        }

        void Take(Vector2 at) {
            if (!taken.TryGetValue(Cell(at), out var list)) taken[Cell(at)] = list = new();
            list.Add(at);
        }

        static Vector2I Cell(Vector2 at) => new(Mathf.FloorToInt(at.X / 2), Mathf.FloorToInt(at.Y / 2));
    }

    /// <summary>
    /// Whether a birch or bush of the Badlands has dry leaves: some of each, though never a birch on the water's green
    /// ground, nor an oak a player planted there.
    /// </summary>
    public static bool Dry(Thing t) {
        bool plant = t.Kind == ThingKind.Bush || t.Kind == ThingKind.Tree && t.Id % World.TreeSpecies == Birch;
        if (!plant || !BadlandsTerrain.Contains(t.Pos)) return false;
        float share = t.Kind == ThingKind.Bush ? DryBushes : BadlandsTerrain.Green(t.Pos) ? 0 : DryTrees;
        return Thing.Variation(t.Id, 11) < share;
    }
}
