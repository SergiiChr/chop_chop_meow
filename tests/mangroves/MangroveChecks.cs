using System;
using ChopChopMeow;
using Godot;
using static Checks;

/// <summary>Checks of the tree models where the sea reaches the grassy shore.</summary>
public static class MangroveChecks {
    private static readonly Vector2 Shore = new(197, 126);

    public static void Run() {
        Test(CheckOnlyTreesWithinReachOfTheHighTideShowMangroveRoots);
        Test(CheckMangrovesFallWhereTheyWereCutAndLeaveTheirRootsInPlace);
    }

    private static void CheckOnlyTreesWithinReachOfTheHighTideShowMangroveRoots() {
        // These two grassy spots are a step apart across the full moon's waterline.
        var flooded = (TreeProp)WorldModels.Build(new Thing { Kind = ThingKind.Tree, Id = 3, Pos = Shore });
        var dry = (TreeProp)WorldModels.Build(new Thing { Kind = ThingKind.Tree, Id = 3, Pos = new Vector2(196, 125) });
        // This birch from the starting forest has its trunk on the wet side of its recorded spot.
        var edge = (TreeProp)WorldModels.Build(new Thing { Kind = ThingKind.Tree, Id = 500, Pos = new Vector2(153, 169) });
        try {
            Require(flooded.MangroveRoots != null && dry.MangroveRoots == null,
                "the tree reached by high tide should have prop roots at its base while the same tree id just inland should have none");
            Require(edge.MangroveRoots != null, "the sea can reach the birch's foot even when the middle of its model is just inland");
            Require(edge.Body.Position == WorldModels.Trunk(500).Seat,
                "the mangrove's trunk should stand where the flooded birch's foot stood");
        } finally {
            flooded.Root.Free();
            dry.Root.Free();
            edge.Root.Free();
        }
    }

    private static void CheckMangrovesFallWhereTheyWereCutAndLeaveTheirRootsInPlace() {
        foreach (int stage in new[] { 0, 41 }) {
            for (int variant = 0; variant < NatureShape.Variants; variant++) {
                int id = variant * World.TreeSpecies + 1;
                var tree = (TreeProp)WorldModels.Build(new Thing { Kind = ThingKind.Tree, Id = id, Pos = Shore, TreeStage = stage });
                var stump = WorldModels.Build(new Thing { Kind = ThingKind.Stump, Id = id + 1, OfTree = id, Pos = Shore, TreeStage = stage });
                try {
                    Require(tree.MangroveRoots is { } roots && stump.MangroveRoots is { } stumpRoots
                        && roots.Mesh == stumpRoots.Mesh && roots.Transform == stumpRoots.Transform && tree.Body.Transform == stump.Body.Transform,
                        "the stump should keep the shape, scale, place and direction of the original roots");
                    int triangles = ModelSteps.Triangles(tree.Body);
                    Require(triangles <= 12_000, $"a mangrove should be under 12,000 triangles including its shadows, found {triangles}");
                    var (wood, _) = MangroveShape.Outline(variant);
                    for (int way = 0; way < 8; way++) {
                        var fall = WorldModels.Topple(tree, way * MathF.Tau / 8);
                        Require(fall.Hinge.Y is > .8f and < 1.1f, "the upper trunk should turn about a cut an axe can reach");
                        while (!fall.Landed) fall.Advance(1 / 60f);
                        var turn = fall.Turn * tree.Swayed(Basis.Identity);
                        float lowest = float.PositiveInfinity;
                        foreach (var corner in wood) lowest = Math.Min(lowest, (turn * corner).Y);
                        Require(Math.Abs(lowest) < .002f, $"the wood should land on the ground when felled in direction {way}, got {lowest:0.000} m");
                    }
                } finally {
                    tree.Root.Free();
                    stump.Root.Free();
                }
            }
        }
    }
}
