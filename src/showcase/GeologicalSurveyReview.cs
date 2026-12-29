using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Explored survey zones and coins for an isolated review, with optional staged publication.</summary>
internal static class GeologicalSurveyReview {
    internal static bool Active => Launch.Has("--showcase") && Launch.Has("--geological-survey");
    internal static Cliff InlandIronCliff => Array.Find(Cliff.All, cliff => cliff.Ore == ThingKind.Iron && cliff.DeepOre == ThingKind.Coal);

    internal static void Stage(World world, bool report) {
        var badlands = BadlandsTerrain.Point(9, 35);
        world.Player = badlands;
        world.Look();
        world.Construction.Build(ThingKind.Chest, BadlandsTerrain.Point(10, 33).Round());
        foreach (var cliff in Cliff.All) {
            world.Player = cliff.MineSpot + cliff.Face * 5;
            world.Look();
        }
        var iron = InlandIronCliff;
        world.Player = iron.MineSpot + iron.Face * 5;
        int fee = world.GeologicalSurveys.Price;
        if (report) {
            world.S.Backpack.Add(Inventory.Coins, fee);
            if (!world.GeologicalSurveys.Order(world.Player, fee)
                || world.GeologicalSurveys.Pending is not GeologicalSurveyOrder visit || !world.GeologicalSurveys.Publish(visit))
                throw new InvalidOperationException("Could not stage the geological survey report.");
        }
        var post = world.Add(ThingKind.Signpost, Terrain.Spawn + new Vector2(2, 2));
        post.Wages!.Add(Inventory.Coins, 60);
        world.S.Backpack.Add(Inventory.Coins, LandClaims.At(badlands)!.Price + fee);
        world.Player = badlands;
    }
}
