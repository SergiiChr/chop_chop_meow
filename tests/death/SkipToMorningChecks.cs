using System;
using System.Collections.Generic;
using Godot;
using ChopChopMeow;
using static Checks;
using static SetupSteps;
using static WorkerSteps;
using static WorldSteps;

/// <summary>Skipping to morning while downed without a cabin: who may skip, and what the world does on the way to dawn.</summary>
public static class SkipToMorningChecks {
    public static void Run(GameData data) {
        Test(CheckSkipToMorningNeedsNoCabinAndNoOtherLivingPlayer, data);
        Test(CheckSkipAdvancesWorld, data);
        Test(CheckGuestSkipsTheNightOnlyOnceEveryoneIsDown, data);
    }

    private static void CheckSkipToMorningNeedsNoCabinAndNoOtherLivingPlayer(GameData data) {
        var world = new World(data, false);
        world.Deaths.Die();
        Require(world.Deaths.CanSkipMorning, "a downed player without a cabin should be able to skip to morning");
        world.Add(ThingKind.Hut, Terrain.Spawn + new Vector2(40, 0));
        Require(!world.Deaths.CanSkipMorning, "a cabin anywhere in the world should block the no-shelter skip");

        RemoveThings(world, t => t.Kind == ThingKind.Hut);
        var other = world.Arrive("other", 2);
        Require(!world.Deaths.CanSkipMorning, "another living player should prevent skipping the shared night");
        SetRespawn(other, 20);
        Require(world.Deaths.CanSkipMorning, "the skip should be available once every other player is downed");
    }

    private static void CheckSkipAdvancesWorld(GameData data) {
        var world = new World(data, false);
        RunUntilPhase(world, data.NightStarts + .01f);
        float timeToDawn = data.DaySeconds - world.Time % data.DaySeconds + 1;
        SetRespawn(world, timeToDawn / 2);
        SetNeeds(world, 90, 90);
        var sign = world.Add(ThingKind.Signpost, Terrain.Spawn + new Vector2(4, 0));
        var worker = AddWorker(world, sign.Pos);
        worker.Wage = 5;
        PlaceOrder(world, new TradeOrder {
            Goods = new Dictionary<string, int> { ["berries"] = 1 },
            Value = 20,
            Signpost = sign.Id,
            Back = true
        });
        var furnace = world.Add(ThingKind.Furnace, Terrain.Spawn + new Vector2(-4, 0));
        // The player is waiting to respawn, too busy to pick a recipe.
        furnace.Keep = "iron_bar";
        furnace.Inventory.Add("iron_ore", 2); furnace.Burner!.Add("wood", 1);
        furnace.Processing = true; furnace.Progress = data.Recipes["iron_bar"].Seconds - .1f;

        float priorTime = world.Time;
        world.Deaths.SkipMorning();

        Require(world.Time > priorTime && world.Hour >= 6,
                "skipping should advance normal world time to dawn");
        Require(!world.Dead, "a skipped night should end the respawn");
        Require(world.Health == 100, "the player should wake at full health");
        Require(world.RespawnIn == 0, "the respawn timer should be cleared after the skip");
        Require(world.Hunger < 65 && world.Thirst < 65,
                "survival needs should keep draining after the ordinary respawn during the skip");
        Require(world.Orders.Count == 0 && sign.Wages![Inventory.Coins] == 15,
                "a returning trade should settle during the skip and fund dawn wages");
        Require(worker.WageDebt == 0 && sign.Wages![Inventory.Coins] == 15,
                "dawn should charge wages through the regular wage slot");
        Require(furnace.Inventory["iron_bar"] > 0,
                "furnace production should continue while the night advances");
    }

    private static void CheckGuestSkipsTheNightOnlyOnceEveryoneIsDown(GameData data) {
        var (world, guest, _) = Hosted(data);
        RunUntilPhase(world, .9f); SetRespawn(guest, 20);
        float time = world.Time;
        world.Run(guest, new Command(Verb.SkipMorning, 0, 0, "", 0, default));
        Require(world.Time == time, "a guest must not skip the night while the host lives");
        world.Deaths.Die();
        world.Run(guest, new Command(Verb.SkipMorning, 0, 0, "", 0, default));
        Require(world.Time > time, "a downed guest's skip should advance the world");
        Require(guest.RespawnIn == 0, "a downed guest's skip should finish that guest's respawn");
        Require(world.RespawnIn == 0, "a downed guest's skip should finish the host's respawn too");
    }
}
