using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WolfSteps;
using static WorkerSteps;
using static WorldSteps;

internal static class MedicalLeaveChecks {
    public static void Run(GameData data) {
        Test(CheckAWorkerAtSeventyHealthTakesThreePaidDaysAndResumesWork, data);
        Test(CheckOnlyWholeTenPointHealthLossesCount, data);
        Test(CheckAWorkerKeepsMedicalLeaveWhenTheGameIsLoaded, data);
        Test(CheckFriendlyFireGrantsLeave, data);
        Test(CheckAnInjuryAfterDuskStillGrantsFullDaysInTown, data);
    }

    private static void CheckAWorkerAtSeventyHealthTakesThreePaidDaysAndResumesWork(GameData data) {
        var world = FundedWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        var worker = world.Hire(post, data.HireOffers[0]);
        Require(worker != null, "The post must hire a worker for the paid medical leave check.");
        UntilAshore(world, worker);
        var bench = Bench(world, post.Pos + Vector2.Right * 5, "planks", "stone_chisel");
        world.SetDuty(worker, bench, JobKind.Produce, true);
        world.SetDuty(worker, post, JobKind.Deliveries, true);
        string jobs = JobsText(worker);
        worker.HealthLost = 30;
        int coins = world.Coins;
        RunUntilDusk(world);
        Work(world, 200, () => worker.Passage == Passage.Town);
        Require(worker.Passage == Passage.Town, "The injured worker must take the evening ferry to Town.");
        for (int day = 2; day <= 4; day++) {
            RunUntilDawn(world);
            Require(world.Day == day && worker.Passage == Passage.Town && !world.OnDuty(worker), $"The worker must stay in Town throughout day {day}.");
            Require(world.Coins == coins - (day - 1) * worker.Wage, $"The worker must receive the full wage at dawn on day {day}.");
            Require(!world.FetchPrices(post), "A worker on medical leave must not be sent on a price errand.");
            RunUntilPhase(world, .9f);
            Require(worker.Passage == Passage.Town, $"The worker must still be in Town at the end of day {day}.");
            Require(JobsText(worker) == jobs, "Both jobs must keep their order during medical leave.");
        }
        RunUntilDawn(world);
        Require(world.Day == 5 && worker.Health == 100, "The worker must recover to full health and return on day 5.");
        UntilAshore(world, worker);
        Require(JobsText(worker) == jobs && world.OnDuty(worker), "The returning worker must be back on duty with the same job list.");
        bench.Inventory.Add("wood", 1);
        Work(world, 100, () => bench.Inventory["planks"] > 0);
        Require(bench.Inventory["planks"] == 4, "The returning worker must pick up their former production job and make a batch of planks.");
    }

    private static void CheckOnlyWholeTenPointHealthLossesCount(GameData data) {
        var world = FundedWorld(data);
        var minor = AddWorker(world, ByTheSea);
        var oneDay = AddWorker(world, ByTheSea + Vector2.Right);
        var almostThreeDays = AddWorker(world, ByTheSea + Vector2.Right * 2);
        minor.HealthLost = 9.99f;
        oneDay.HealthLost = 10;
        almostThreeDays.HealthLost = 29.99f;
        RunUntilDusk(world);
        Require(minor.MedicalLeaveReturnDay == 0 && oneDay.MedicalLeaveReturnDay == 3 && almostThreeDays.MedicalLeaveReturnDay == 4,
            "At dusk only complete losses of ten percentage points count toward leave.");
        RunUntilDawn(world);
        Require(minor.Health == 100 && minor.MedicalLeaveReturnDay == 0, "A minor injury must still heal overnight.");
    }

    private static void CheckAWorkerKeepsMedicalLeaveWhenTheGameIsLoaded(GameData data) {
        var world = FundedWorld(data);
        var worker = AddWorker(world, ByTheSea);
        worker.HealthLost = 30;
        RunUntilDusk(world);
        Work(world, 200, () => worker.Passage == Passage.Town);
        RunUntilDawn(world);
        string saved = world.Serialize();
        world.Fire(worker);
        Require(world.Workers.Count == 0, "The worker must be gone before loading the save.");
        world.Deserialize(saved);
        worker = world.Workers.Single();
        Require(worker.Passage == Passage.Town && worker.MedicalLeaveReturnDay == 5 && worker.Health == 70,
            "Loading must restore the worker in Town with their injuries and original return day.");
        RunUntilDawn(world);
        Require(worker.Passage == Passage.Town && worker.MedicalLeaveReturnDay == 5,
            "A dawn after loading must not reset or shorten the worker's leave.");
    }

    private static void CheckFriendlyFireGrantsLeave(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        var worker = AddWorkerOnStrike(world, world.Player + Vector2.Right * 1.15f);
        Give(world, "steel_axe");
        world.Attack(Vector2.Right);
        SnapTick(world, .65f);
        Require(worker.HealthLost >= 10, "The axe must injure the worker enough to qualify for leave.");
        RunUntilDusk(world);
        Require(worker.OnMedicalLeave, "Friendly fire must qualify for the same leave as any injury.");
    }

    private static void CheckAnInjuryAfterDuskStillGrantsFullDaysInTown(GameData data) {
        var world = FundedWorld(data);
        var worker = AddWorker(world, ByTheSea);
        RunUntilDusk(world);
        worker.HealthLost = 10;
        // Move to dawn while they are still on the way to the ferry, instead of letting the evening trip finish first.
        SkipClock(world, world.Data.DaySeconds - world.Time - .05f);
        RunUntilDawn(world);
        Require(worker.Passage != Passage.Town && worker.MedicalLeaveReturnDay == 4 && !world.OnDuty(worker),
            "An injured worker who misses the evening ferry must stay off duty while heading to Town, even by day.");
        Work(world, 200, () => worker.Passage == Passage.Town);
        Require(worker.Passage == Passage.Town, "The ferry must still take the injured worker to Town after dawn.");
        RunUntilDawn(world);
        Require(worker.OnMedicalLeave && worker.Passage == Passage.Town, "The first full day in Town must still be a day off.");
        RunUntilDawn(world);
        Require(worker.Health == 100 && !worker.OnMedicalLeave, "A worker ten points down must recover after the first full day in Town.");
    }
}
