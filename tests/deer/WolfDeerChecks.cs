using System;
using System.Linq;
using System.Text.Json.Nodes;
using ChopChopMeow;
using Godot;
using static Checks;
using static DeerSteps;
using static SetupSteps;
using static WorldSteps;
using static WolfDeerSteps;

internal static class WolfDeerChecks {
    internal static void Run(GameData data) {
        Test(CheckAPatrollingWolfCanBringDownAValleyDeer, data);
        Test(CheckAFeedingWolfDefendsAPlayersKillAndReturnsAfterTheyRetreat, data);
        Test(CheckTheSavedNightRecordsActualFeedingAndAnEatenDeerYieldsNoMeat, data);
        Test(CheckADeerMealInDaylightResetsTheOpeningAtDawn, data);
        Test(CheckAPlayerCanRecoverTheMeatFromAnUnguardedDeer, data);
        Test(CheckDeerFeedingSavesRequireTheNewVersion, data);
        Test(CheckClearingOneOfFiveSavedCarcassesLetsADeerVisitAtDawn, data);
    }

    private static void CheckAPatrollingWolfCanBringDownAValleyDeer(GameData data) {
        var world = NightWorld(data);
        var (deer, _) = DeerOnOpenGround(world, Field, 24);
        PatrolWolf(world, new Wolf { Pos = Field - Vector2.Right * 8 });
        SafeTick(world, 18, until: () => deer.Activity == DeerActivity.Downed);
        Require(world.Deer.Find(deer.Id) == deer && deer.Activity == DeerActivity.Downed && deer.Health == 0 && deer.DownedByWolf,
            "a patrolling wolf should catch and bring down the same deer it hunted");
        Require(world.WolfPatrols.LastDeerFeedingNight == 0, "bringing a deer down should not count as eating it");
    }

    private static void CheckAFeedingWolfDefendsAPlayersKillAndReturnsAfterTheyRetreat(GameData data) {
        var world = NightWorld(data);
        var deer = PlayerDownedDeer(world);
        var wolf = WolfAtDeer(world);
        SafeTick(world, 8, step: .05f, until: () => wolf.Feeding);
        Require(wolf.Feeding && wolf.DeerId == deer.Id && !deer.DownedByWolf,
            "a wolf should claim the same downed deer the player shot");
        world.Player = deer.Pos + Vector2.Down * 1.5f;
        world.Deer.RecoverMeat(deer.Id);
        Require(world.Backpack["raw_meat"] == 0, "a guarded carcass should give the player no meat");
        SafeTick(world, 3, step: .05f, until: () => world.Health < 100);
        Require(wolf.Target == world.Me.Id && world.Health < 100 && !wolf.Feeding,
            "the feeder should stop eating and bite the player who came for the deer");
        world.Player = WolfMealSteps.FarAway;
        SafeTick(world, 8, step: .05f, until: () => wolf.Feeding);
        Require(wolf.Feeding && wolf.DeerId == deer.Id && wolf.Target == 0,
            "once the player retreats the wolf should go back to feeding at the deer");
    }

    private static void CheckTheSavedNightRecordsActualFeedingAndAnEatenDeerYieldsNoMeat(GameData data) {
        var world = NightWorld(data);
        var deer = PlayerDownedDeer(world);
        var wolf = WolfAtDeer(world);
        SafeTick(world, 8, step: .05f, until: () => deer.MeatRemoved > 0);
        int night = world.Day, id = deer.Id;
        Require(wolf.Feeding && deer.MeatRemoved > 0 && world.WolfPatrols.LastDeerFeedingNight == night,
            "tonight should count once a wolf has eaten some meat from the player's kill");

        float eaten = deer.MeatRemoved;
        world.Deserialize(world.Serialize());
        Require(world.Deer.Find(id)?.MeatRemoved == eaten && world.WolfPatrols.LastDeerFeedingNight == night,
            "opening the save should keep the meat removed and the night on which a wolf fed");
        var restored = world.Deer.Find(id)!;
        var feeder = world.Wolves.Single();
        Require(feeder.DeerId == id && feeder.Feeding, "the same wolf should still have its claim and be feeding after loading");
        SafeTick(world, data.HourSeconds + 2, step: .05f, until: () => restored.MeatLeft == 0);
        Require(restored.MeatLeft == 0 && feeder.Mode == WolfMode.Home && world.WolfPatrols.LastDeerFeedingNight == night,
            "finishing the deer should send the wolf home and leave tonight's feeding record in place");
        world.Player = restored.Pos + Vector2.Down;
        world.Deer.RecoverMeat(id);
        Require(world.Backpack["raw_meat"] == 0, "a fully eaten carcass should yield no meat");
        RunUntilMorning(world);
        Require(world.WolfPatrols.LastDeerFeedingNight == night, "a later morning should still know which night the wolves last fed");
    }

    private static void CheckAPlayerCanRecoverTheMeatFromAnUnguardedDeer(GameData data) {
        var world = EmptyWorld(data);
        var deer = PlayerDownedDeer(world);
        world.Deer.RecoverMeat(deer.Id);
        Require(world.Backpack["raw_meat"] == 0 && deer.MeatLeft == 4, "the player should have to step up to the carcass");
        world.Player = deer.Pos + Vector2.Down;
        world.Deer.RecoverMeat(deer.Id);
        world.Deer.RecoverMeat(deer.Id);
        Require(world.Backpack["raw_meat"] == 4 && deer.MeatLeft == 0 && world.WolfPatrols.LastDeerFeedingNight == 0,
            "the player should get the carcass's meat once, and a player recovering meat should never count as a wolf meal");
    }

    private static void CheckDeerFeedingSavesRequireTheNewVersion(GameData data) {
        var world = EmptyWorld(data);
        var save = JsonNode.Parse(world.Serialize())!.AsObject();
        Require(save["Version"]!.GetValue<int>() > 44, "deer feeding saves need a version older builds will refuse");
        save["Version"] = 43;
        bool refused = false;
        try { world.Deserialize(save.ToJsonString()); } catch (InvalidOperationException e) when (e.Message.Contains("another version", StringComparison.Ordinal)) { refused = true; }
        Require(refused, "the game should refuse a version 43 save until it is brought forward");
    }

    private static void CheckClearingOneOfFiveSavedCarcassesLetsADeerVisitAtDawn(GameData data) {
        var world = EmptyWorld(data);
        OccupyEveryDeerRoute(world, Field);
        var scratchSave = world.Serialize();
        Require(!scratchSave.Contains("MeatRemoved") && !scratchSave.Contains("MeatDepletedDay"),
            "a save of freshly downed deer should use the same fields as the original deer hunting save");
        world.Deserialize(scratchSave);
        RunUntilDawn(world);
        Require(world.Deer.Herd.Count == 5 && world.Deer.Herd.All(deer => deer is { Activity: DeerActivity.Downed, MeatLeft: 4 }),
            "all five saved carcasses should still occupy their routes after dawn while their meat remains");

        world.Player = Field + Vector2.Down;
        world.Deer.RecoverMeat(1);
        Require(world.Backpack["raw_meat"] == 4 && world.Deer.Find(1) is { Activity: DeerActivity.Downed, MeatLeft: 0 },
            "recovering the meat should leave the empty body visible until dawn");
        world.Deserialize(world.Serialize());
        Require(world.Deer.Find(1) is { Activity: DeerActivity.Downed, MeatLeft: 0 } empty && empty.MeatDepletedDay == world.Day,
            "loading should keep the body empty and due to clear at dawn");
        var untouched = world.Deer.Find(2)!;
        var position = untouched.Pos;
        RunUntilDawn(world);
        Require(world.Deer.Find(1) is { Activity: DeerActivity.Entering, Health: > 0 } visitor && visitor.Pos.DistanceTo(Field) > 5,
            "a new visitor should enter by the route whose carcass cleared at dawn");
        Require(world.Deer.Find(2) == untouched && untouched.Pos == position && untouched.MeatLeft == 4 &&
            world.Deer.Herd.Count(deer => deer.Activity == DeerActivity.Downed) == 4,
            "each untouched carcass should stay where it fell and keep its own route occupied");
    }

    private static void CheckADeerMealInDaylightResetsTheOpeningAtDawn(GameData data) {
        var world = EmptyWorld(data);
        world.Player = WolfMealSteps.FarAway;
        while (world.Day < 13) RunUntilDawn(world);
        RunUntilPhase(world, 14f / 24);
        ShutDens(world);
        var deer = PlayerDownedDeer(world);
        WolfAtDeer(world);
        SafeTick(world, 6, until: () => deer.MeatRemoved > 0);
        Require(!world.Dusk && deer.MeatRemoved > 0 && world.WolfPatrols.LastDeerFeedingNight == 13,
            "a wolf eating meat from the player's kill during daylight should count for this valley night");
        Require(world.WolfPatrols.OpeningPhase == 14f / 24, "a meal should leave the current day's opening at 20:00 until dawn reviews it");

        RunUntilDawn(world);
        Require(world.WolfPatrols.OpeningPhase == 17f / 24 && world.Wolves.Count == 0,
            "dawn should clear the fed patrol and return the next opening to 23:00");
        world.Player = Terrain.Point(125, 0);
        RunUntilPhase(world, 17f / 24 - .001f);
        SafeTick(world, .4f);
        Require(world.Wolves.Count == 0, "after the reset the dens should wait until 23:00");
        SafeTick(world, 1);
        Require(world.Wolves.Count == 1, $"the first den should let out its wolf again at 23:00, but there are {world.Wolves.Count} wolves at hour {world.Hour:0.00}");
    }
}
