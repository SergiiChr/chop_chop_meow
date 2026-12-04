using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

internal static class TunnelCrewChecks {
    internal static void Run(GameData data) {
        Test(CheckTwoWorkersShovelAndHaulAtTheSameTime, data);
        Test(CheckACarrierReturnsToTheirPileBeforeTheNextBatch, data);
        Test(CheckFiveWorkersShovelAtSeparateSpotsAndConserveStone, data);
        Test(CheckShovellersAdvanceWithoutRestartingAStroke, data);
        Test(CheckBackedUpPilesDoNotLoseStoneAndResumeWhenStorageOpens, data);
        Test(CheckOneWorkerCanPickUpTheLastPileWithoutBeingCrowdedOut, data);
        Test(CheckALegacySinglePileLoadsAndCanStillBeHauled, data);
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

    private static void CheckACarrierReturnsToTheirPileBeforeTheNextBatch(GameData data) {
        var (world, site, crew) = TunnelCrewSteps.NearHourlyBatch(data, 2);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        var hauler = crew[1];
        Work(world, 100, () => chest.Inventory["stone"] >= 64);
        Require(chest.Inventory["stone"] == 64, "first deliver the full first batch to test a return before the next one");
        float before = TunnelTerrain.Along(hauler.Pos);
        Work(world, 10, () => TunnelTerrain.Along(hauler.Pos) > before + .75f);
        Require(site.TunnelRubble == 0 && hauler.Bag.Count == 0 && TunnelTerrain.Along(hauler.Pos) > before + .75f,
            "the empty-handed hauler must return toward the pile even before more stone is ready");
        Require(TunnelTerrain.Along(hauler.Pos) < TunnelTerrain.Along(crew[0].Pos),
            "the returning worker must stay behind the shoveller's face station");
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
        Work(world, 60);
        Require(site.Progress < 2 * data.HourSeconds && site.TunnelRubble > 0 && crew.Any(w => w.Bag["stone"] == 12),
            "with no storage, the clearing must hold before making more stone than it can pile");
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, TunnelTerrain.At(-5, 1)));
        Work(world, 60, () => chest.Inventory["stone"] >= 64 && site.Progress >= 2 * data.HourSeconds);
        Require(chest.Inventory["stone"] >= 64 && site.Progress >= 2 * data.HourSeconds,
            "adding accepting storage should restart hauling and shovelling without reassigning the crew");
        TunnelCrewSteps.CheckStoneBalance(world, site, crew, chest);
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
