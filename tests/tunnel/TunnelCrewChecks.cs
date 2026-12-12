using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

internal static class TunnelCrewChecks {
    internal static void Run(GameData data) {
        Test(CheckFiveEquippedWorkersShovelWhileThePilesAreEmpty, data);
        Test(CheckTwoWorkersShovelAndHaulAtTheSameTime, data);
        Test(CheckShovellersFinishTheirStrokeBeforeTakingANewLoad, data);
        Test(CheckTheFinalPartialHourLetsTheLastShovellerRecover, data);
        Test(CheckTheLastShovellerRecoversWhileTheLastLoadIsInTransit, data);
        Test(CheckTheLastShovellerCanLeaveTheJobDuringRecovery, data);
        Test(CheckACarrierGoesBackToShovellingBetweenBatches, data);
        Test(CheckFiveWorkersShovelAtSeparateSpotsAndConserveStone, data);
        Test(CheckShovellersAdvanceWithoutRestartingAStroke, data);
        Test(CheckBackedUpPilesDoNotLoseStoneAndResumeWhenStorageOpens, data);
        Test(CheckFiveCarriersCanCollectSeparateLoadsFromOnePile, data);
        Test(CheckOneWorkerCanPickUpTheLastPileWithoutBeingCrowdedOut, data);
        Test(CheckALegacySinglePileLoadsAndCanStillBeHauled, data);
        Test(CheckAClearingCrewWithoutAShovelSaysItNeedsOne, data);
        Test(CheckOnlyOneWorkerGoesForADroppedRubbleLoad, data);
    }

    private static void CheckAClearingCrewWithoutAShovelSaysItNeedsOne(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.CrewWithoutShovels(data, 2);
        Work(world, 5);
        Require(crew.All(w => w.Status.StartsWith("Needs a shovel")) && site.TunnelRubble == 0,
            $"a crew with no shovel must say it needs one rather than wait for rubble: {string.Join(", ", crew.Select(w => w.Status))}");
    }

    private static void CheckOnlyOneWorkerGoesForADroppedRubbleLoad(GameData data) {
        var (world, site, _) = TunnelCrewSteps.DroppedLoad(data);
        var chest = TunnelCrewSteps.StoneChest(world);
        var crew = new[] { SetupSteps.AddWorker(world, TunnelTerrain.At(-6, -1)), SetupSteps.AddWorker(world, TunnelTerrain.At(-6, 1)) };
        foreach (var worker in crew) world.SetDuty(worker, site, JobKind.TunnelWork, true);
        int mostGoing = 0;
        Work(world, 45, () => {
            mostGoing = Math.Max(mostGoing, crew.Count(w => w.Status == "Picking up a dropped tunnel rubble load"));
            return chest.Inventory["stone"] > 0;
        });
        Require(mostGoing == 1 && chest.Inventory["stone"] == 12,
            $"exactly one worker must go for the dropped load and store it, but {mostGoing} went at once");
    }

    private static void CheckFiveEquippedWorkersShovelWhileThePilesAreEmpty(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.DeepCrew(data);
        site.Progress = 9 * data.HourSeconds;
        for (int i = 0; i < crew.Length; i++) crew[i].Pos = world.Tunnel.WorkSpot(TunnelStage.ClearRubble, world.Tunnel.ClearingProgress, i);
        Work(world, 5, () => crew.All(w => w.WorkState == WorkerWorkState.TunnelShoveling));
        Require(site.TunnelRubble == 0 && crew.All(w => w.WorkState == WorkerWorkState.TunnelShoveling),
            $"all five workers with shovels should use the open face before there is a load to carry: {string.Join(", ", crew.Select(w => w.Status))}");
    }

    private static void CheckTwoWorkersShovelAndHaulAtTheSameTime(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, 2);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        Work(world, 60, () => crew.Any(w => w.WorkState == WorkerWorkState.TunnelPicking)
            && crew.Any(w => w.WorkState == WorkerWorkState.TunnelShoveling));
        Require(crew.Count(w => w.WorkState == WorkerWorkState.TunnelPicking) == 1
            && crew.Count(w => w.WorkState == WorkerWorkState.TunnelShoveling) == 1,
            $"one worker must stay at the face while the other picks up from a pile: {string.Join(", ", crew.Select(w => w.Status))}");
        float before = site.Progress;
        Work(world, 15, () => chest.Inventory["stone"] > 0);
        Require(chest.Inventory["stone"] == 12 && site.Progress > before + .5f,
            "one worker must advance the face while the other carries a full load to storage");
        TunnelCrewSteps.CheckStoneBalance(world, site, crew, chest);
    }

    private static void CheckACarrierGoesBackToShovellingBetweenBatches(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, 2);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        var hauler = crew[1];
        Work(world, 100, () => chest.Inventory["stone"] >= 64);
        Require(chest.Inventory["stone"] == 64, "first deliver the full first batch to test a return before the next one");
        Work(world, 15, () => hauler.WorkState == WorkerWorkState.TunnelShoveling);
        Require(site.TunnelRubble == 0 && hauler.WorkState == WorkerWorkState.TunnelShoveling,
            "after delivering the last load, an equipped carrier should return to the face and shovel");
    }

    private static void CheckShovellersFinishTheirStrokeBeforeTakingANewLoad(GameData data) {
        foreach (int count in new[] { 1, 2 }) {
            var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, count);
            site.Progress = data.HourSeconds - 1;
            for (int i = 0; i < count; i++) crew[i].Pos = world.Tunnel.WorkSpot(site.TunnelStage, world.Tunnel.ClearingProgress, i);
            var carrier = crew[^1];
            bool recovered = false;
            for (int frame = 0; frame < 100 && !carrier.TunnelPickup; frame++) {
                float before = carrier.TunnelWorkClock;
                var stand = carrier.Pos;
                world.Tick(.05f, sleeping: true);
                if (site.TunnelRubble == 0 || before <= 0 || before + .05f >= 1.599f) continue;
                Require(!carrier.TunnelPickup && carrier.WorkState == WorkerWorkState.TunnelShoveling
                    && carrier.Pos.DistanceTo(stand) < .01f && carrier.TunnelWorkClock > before,
                    $"the shoveller in a crew of {count} must stay planted through the stroke when a batch appears");
                recovered = true;
            }
            Require(recovered && carrier.TunnelPickup, "an equipped worker should take a load as soon as their shovel recovers");
        }
    }

    private static void CheckTheFinalPartialHourLetsTheLastShovellerRecover(GameData data) {
        var (world, site, worker) = TunnelCrewSteps.FinalStroke(data);
        int last = site.TunnelRubble;
        var chest = TunnelCrewSteps.StoneChest(world);
        world.Tick(.75f, sleeping: true);
        Require(site.TunnelStage == TunnelStage.ClearRubble && worker.WorkState == WorkerWorkState.TunnelShoveling
            && worker.TunnelWorkClock == 1 && site.Progress == world.Tunnel.StageSeconds && site.TunnelRubble == last,
            "the last shoveller must finish their underway stroke before carrying the last part-hour's stone");
        Work(world, 240, () => site.TunnelStage == TunnelStage.SupplyMaterials);
        Require(site.TunnelStage == TunnelStage.SupplyMaterials && site.TunnelRubble == 0 && worker.Bag.Count == 0
            && chest.Inventory["stone"] == last,
            $"the supply stage must open once the last part-hour's {last} stone are stored, not {chest.Inventory["stone"]}: {worker.Status}");
    }

    private static void CheckTheLastShovellerCanLeaveTheJobDuringRecovery(GameData data) {
        foreach (bool reassign in new[] { true, false }) {
            var (world, site, worker) = TunnelCrewSteps.FinalStroke(data);
            if (reassign) world.SetDuty(worker, site, JobKind.TunnelWork, false);
            else worker.WageDebt = 1;
            var chest = TunnelCrewSteps.StoneChest(world);
            var carrier = SetupSteps.AddWorker(world, TunnelTerrain.At(-4));
            world.SetDuty(carrier, site, JobKind.TunnelWork, true);
            Work(world, 240, () => site.TunnelStage == TunnelStage.SupplyMaterials);
            Require(site.TunnelStage == TunnelStage.SupplyMaterials && chest.Inventory["stone"] > 0,
                "an unfinished stroke from a reassigned or striking worker must not hold up the stage once its stone is stored");
        }
    }

    private static void CheckTheLastShovellerRecoversWhileTheLastLoadIsInTransit(GameData data) {
        var (world, site) = TunnelWorkerSteps.Marked(data);
        var carrier = TunnelWorkerSteps.CollectRubble(world, site);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-12)));
        Work(world, 240, () => site.TunnelRubble == 0 && carrier.TunnelStone);
        Require(site.TunnelRubble == 0 && carrier.Bag["stone"] > 0 && chest.Inventory["stone"] + carrier.Bag["stone"] == 64,
            "the first worker must have the final load from an hourly batch on its way to storage");
        world.SetDuty(carrier, site, JobKind.TunnelWork, false);
        site.Progress = world.Tunnel.StageSeconds - .1f;
        var shoveller = SetupSteps.AddWorker(world, world.Tunnel.WorkSpot(site.TunnelStage, world.Tunnel.ClearingProgress, 0));
        shoveller.Tool = "steel_shovel";
        world.SetDuty(shoveller, site, JobKind.TunnelWork, true);
        world.Tick(.25f, sleeping: true);
        int last = site.TunnelRubble;
        world.Tick(.75f, sleeping: true);
        Require(carrier.TunnelStone && site.TunnelStage == TunnelStage.ClearRubble
            && shoveller.WorkState == WorkerWorkState.TunnelShoveling && shoveller.TunnelWorkClock == 1,
            "while the carrier delivers the last load, the last shoveller must recover their stroke at the face");
        var near = TunnelCrewSteps.StoneChest(world);
        Work(world, 240, () => site.TunnelStage == TunnelStage.SupplyMaterials);
        int stored = chest.Inventory["stone"] + near.Inventory["stone"];
        Require(site.TunnelStage == TunnelStage.SupplyMaterials && last > 0 && stored == 64 + last,
            $"the stage should open after the stroke and both deliveries finish, with {64 + last} stone stored, not {stored}");
    }

    private static void CheckFiveWorkersShovelAtSeparateSpotsAndConserveStone(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, 5);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        Work(world, 60, () => crew.Count(w => w.WorkState == WorkerWorkState.TunnelShoveling) == 3
            && crew.Count(w => w.WorkState == WorkerWorkState.TunnelPicking) == 2);
        var shovelers = crew.Where(w => w.WorkState == WorkerWorkState.TunnelShoveling).ToArray();
        var pickers = crew.Where(w => w.WorkState == WorkerWorkState.TunnelPicking).ToArray();
        Require(shovelers.Length == 3 && pickers.Length == 2
            && shovelers.Min(w => TunnelTerrain.Across(w.Pos)) + .85f < shovelers.Max(w => TunnelTerrain.Across(w.Pos)),
            $"three shovellers must spread across the face while two pick up stones: {string.Join(", ", crew.Select(w => w.Status))}");
        Require(pickers[0].TunnelPile != pickers[1].TunnelPile
            && pickers.All(w => w.Pos.DistanceTo(world.Tunnel.RubblePile(site, w.TunnelPile)) < .8f),
            "the workers should pick up side by side at their actual piles");
        Work(world, 60, () => chest.Inventory["stone"] >= 64);
        Require(chest.Inventory["stone"] >= 64 && crew.All(w => w.Bag["stone"] <= 12), "the crew must carry each stone in worker-sized loads");
        TunnelCrewSteps.CheckStoneBalance(world, site, crew, chest);
    }

    private static void CheckShovellersAdvanceWithoutRestartingAStroke(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.DeepCrew(data);
        var shovelers = crew.Take(3).ToArray();
        var previous = new float[3];
        var moving = new int[3];
        int completed = 0;
        for (int frame = 0; frame < 420; frame++) {
            for (int i = 0; i < shovelers.Length; i++) previous[i] = shovelers[i].TunnelWorkClock;
            world.Tick(1f / 60);
            for (int i = 0; i < shovelers.Length; i++) {
                var worker = shovelers[i];
                if (worker.WorkState == WorkerWorkState.TunnelStepping && previous[i] > 0) {
                    Require(worker.TunnelWorkClock == previous[i], "walking to the next stand must pause the current stroke");
                    moving[i]++;
                } else if (moving[i] > 0) {
                    Require(moving[i] >= 3 && worker.WorkState == WorkerWorkState.TunnelShoveling,
                        "a deliberate step should last several ticks, then resume shovelling");
                    Require(worker.TunnelWorkClock >= previous[i] || previous[i] + 1f / 60 >= 1.6f,
                        "returning to the face must resume the same stroke unless that stroke has finished");
                    moving[i] = 0;
                    completed++;
                }
            }
        }
        Require(completed >= 3 && site.Progress > .28f * world.Tunnel.StageSeconds + 10,
            "the crew must advance step by step and still clear rubble at a useful pace");
    }

    private static void CheckBackedUpPilesDoNotLoseStoneAndResumeWhenStorageOpens(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, 2);
        Work(world, 60, () => site.Progress >= 2 * data.HourSeconds && site.TunnelRubble > 64 && crew.Any(w => w.Bag["stone"] == 12));
        Require(site.Progress >= 2 * data.HourSeconds && site.TunnelRubble > 64 && crew.Any(w => w.Bag["stone"] == 12),
            "a worker must be able to shovel the next hourly batch while a carrier waits for accepting storage");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        site = loaded.Find(site.Id)!;
        crew = loaded.Workers.ToArray();
        world = loaded;
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        TunnelCrewSteps.CheckStoneBalance(world, site, crew, chest);
        Work(world, 60, () => chest.Inventory["stone"] >= 64 && site.Progress >= 2 * data.HourSeconds);
        Require(chest.Inventory["stone"] >= 64 && site.Progress >= 2 * data.HourSeconds,
            "adding accepting storage should restart hauling and shovelling without reassigning the crew");
        TunnelCrewSteps.CheckStoneBalance(world, site, crew, chest);
    }

    private static void CheckFiveCarriersCanCollectSeparateLoadsFromOnePile(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.DeepCrew(data);
        site.Progress = world.Tunnel.StageSeconds;
        site.TunnelRubble = 64;
        site.TunnelRubbleAt = 1;
        for (int i = 0; i < crew.Length; i++)
            crew[i].Pos = TunnelTerrain.At(TunnelTerrain.Length - 7 - i * .85f);
        world.Tick(.1f, sleeping: true);
        Require(crew.All(w => w.TunnelPickup && w.TunnelPile == 1),
            "all five workers must be able to approach separate loads at the same pile before the first worker arrives");
        Work(world, 30, () => crew.All(w => w.Bag["stone"] > 0));
        Require(crew.All(w => w.Bag["stone"] == 12) && site.TunnelRubble == 4,
            $"all five carriers must be able to lift a full load without crowding each other out: {string.Join(", ", crew.Select(w => w.Status))}");
    }

    private static void CheckOneWorkerCanPickUpTheLastPileWithoutBeingCrowdedOut(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.DeepCrew(data);
        site.Progress = 11 * data.HourSeconds - .01f;
        site.TunnelRubble = 12;
        site.TunnelRubbleAt = 10 * data.HourSeconds / world.Tunnel.StageSeconds;
        var pickup = world.Tunnel.RubblePile(site, 1) - TunnelTerrain.Inward * .5f;
        for (int i = 0; i < crew.Length; i++) crew[i].Pos = pickup + Vector2.FromAngle(Mathf.Tau * i / crew.Length) * .48f;
        var chest = world.ThingsOf(ThingKind.Chest).Single();
        for (int frame = 0; frame < 600 && (chest.Inventory["stone"] < 12 || site.Progress <= 11 * data.HourSeconds); frame++)
            world.Tick(1f / 30, sleeping: true);
        Require(chest.Inventory["stone"] >= 12,
            $"one worker must be able to finish pickup and deliver the last load when the whole crew reaches one pile: "
            + $"{string.Join(", ", crew.Select(w => w.Status))}");
        Require(site.Progress > 11 * data.HourSeconds, "emptying the backed-up pile must allow the next worker-hour to complete");
    }

    private static void CheckALegacySinglePileLoadsAndCanStillBeHauled(GameData data) {
        var (world, site, _) = TunnelCrewSteps.NearHourlyBatch(data, 1);
        site.Progress = data.HourSeconds;
        site.TunnelRubble = 64;
        site.TunnelRubbleAt = world.Tunnel.ClearingProgress;
        world.Deserialize(world.Serialize());
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        Work(world, 100, () => chest.Inventory["stone"] >= 64);
        Require(chest.Inventory["stone"] == 64 && world.Tunnel.Site?.TunnelRubble == 0,
            "a legacy save's original pile must deliver every stone without requiring a second-pile field");
    }
}
