using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Explored survey zones and a sample quote for an isolated review, with optional staged publication.</summary>
internal static class GeologicalSurveyReview {
    internal const int SamplePrice = 100;
    internal static Cliff InlandIronCliff => Array.Find(Cliff.All, cliff => cliff.Ore == ThingKind.Iron && cliff.DeepOre == ThingKind.Coal);

    internal static void Stage(World world, bool report) {
        world.Player = BadlandsTerrain.Point(9, 35);
        world.Look();
        world.Construction.Build(ThingKind.Chest, BadlandsTerrain.Point(10, 33).Round());
        foreach (var cliff in Cliff.All) {
            world.Player = cliff.MineSpot + cliff.Face * 5;
            world.Look();
        }
        var iron = InlandIronCliff;
        world.Player = iron.MineSpot + iron.Face * 5;
        world.S.Backpack.Add(Inventory.Coins, SamplePrice * 2);
        if (report && (!world.GeologicalSurveys.Order(world.Player, SamplePrice)
            || world.GeologicalSurveys.Pending is not GeologicalSurveyOrder visit || !world.GeologicalSurveys.Publish(visit)))
            throw new InvalidOperationException("Could not stage the geological survey report.");
    }
}
