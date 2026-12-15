using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static GatheringSteps;

internal static class HandheldSawChecks {
    internal static void Run(GameData data) {
        Test(CheckBuyingASawAndSawingAFelledLog, data);
        Test(CheckSawWaitsForCarriersAndUsesTheRemainingWood, data);
    }

    private static void CheckBuyingASawAndSawingAFelledLog(GameData data) {
        var world = EmptyWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        SetCoins(world, 100);
        Require(world.Buy(post, "handheld_saw", 1), "Town should sell one handheld saw at a time");
        Require(world.Coins == 51, "the order should reserve 49 coins");
        Require(post.Output!["handheld_saw"] == 0 && world.Orders.Count == 1, "the saw should still be on order before the cart returns");
        UntilCartsReturn(world);
        Require(world.Transfer(post.Output!, world.Backpack, "handheld_saw", 1) == 1, "the cart should deliver the saw to market output");

        Give(world, "steel_axe");
        var tree = world.Add(ThingKind.Tree, Terrain.Spawn + new Vector2(4, 0), 42);
        HoldGather(world, tree, 20);
        var trunk = world.ThingsOf(ThingKind.FallenTrunk).Single();
        HoldGather(world, trunk, 6);
        var logs = world.ThingsOf(ThingKind.Log).ToArray();
        Require(logs.Length == 2, "an adult tree should leave two full Logs");

        world.Me.Selected = "handheld_saw";
        world.Player = HandheldSaw.Stand(world, logs[0], world.Player)!.Value;
        world.Gather(logs[0], 1);
        Require(world.Find(logs[0].Id) != null && world.ThingsOf(ThingKind.LoosePlanks).Count == 0, "a short hold should leave the Log in place and produce no planks");
        world.ResetGather();
        world.Gather(logs[0], 7.5f);
        Require(world.Find(logs[0].Id) != null, "releasing the saw should clear unfinished work");
        world.Gather(logs[0], .6f);
        var planks = world.ThingsOf(ThingKind.LoosePlanks).Single();
        Require(world.Find(logs[0].Id) == null && planks.Pos == logs[0].Pos && planks.Remaining == 20 && world.Backpack["wood"] == 0,
            "the saw should turn a full Log into twenty Wood planks where the Log lay");

        world.Deserialize(world.Serialize());
        var loaded = world.Find(planks.Id)!;
        Require(loaded.Kind == ThingKind.LoosePlanks && loaded.Pos == planks.Pos && loaded.Rotation == planks.Rotation && loaded.Remaining == 20,
            "the finished boards should stay where they were sawn after loading");
        world.Gather(loaded, 0);
        Require(world.Find(planks.Id) == null && world.Backpack["planks"] == 20, "picking up the boards should move them into the backpack");

        world.Me.Selected = "steel_axe";
        HoldGather(world, world.Find(logs[1].Id)!, 10);
        Require(world.Find(logs[1].Id) == null && world.Backpack["wood"] == 21 && world.Backpack["planks"] == 20, "the axe should still split the second Log into Wood");
    }

    private static void CheckSawWaitsForCarriersAndUsesTheRemainingWood(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Spawn + Vector2.Right * 4;
        var log = world.Add(ThingKind.Log, at, 21);
        Give(world, "steel_axe");
        HoldGather(world, log, 1.2f);
        Require(world.Backpack["wood"] == 8 && log.Remaining == 13, "the fixture axe strokes should leave thirteen Wood in the Log");

        Give(world, HandheldSaw.Item);
        world.Me.Selected = HandheldSaw.Item;
        world.Player = HandheldSaw.Stand(world, log, world.Player)!.Value;
        AddWorker(world, at + Vector2.Left * 2);
        AddWorker(world, at + Vector2.Right * 2);
        Require(world.HeavyCarry.Start(log, at + Vector2.Down * 3, withPlayer: false), "the two workers should accept the carry order");
        world.Gather(log, 9);
        Require(world.Find(log.Id) != null && world.ThingsOf(ThingKind.LoosePlanks).Count == 0, "a reserved Log should be left intact by the saw");

        world.HeavyCarry.Stop(log.Id);
        world.Gather(log, 9);
        var boards = world.ThingsOf(ThingKind.LoosePlanks).Single();
        Require(world.Find(log.Id) == null && boards.Remaining == 13 && world.Backpack["wood"] == 8,
            "the saw should convert just the unsplit share of the Log after the carry is cancelled");
    }
}
