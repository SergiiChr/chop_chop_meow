using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class WorkerSafetyChecks {
    internal static void Run(GameData data) {
        Test(CheckStationInjurySurvivesLoadingAndGrantsMedicalLeave, data);
        Test(CheckFatalIncidentsLeaveTheAppropriateAftermath, data);
    }

    private static void CheckStationInjurySurvivesLoadingAndGrantsMedicalLeave(GameData data) {
        var world = FundedWorld(data);
        var station = world.Add(ThingKind.Anvil, ByTheSea);
        var worker = AddWorker(world, station.Pos + Vector2.Right);
        world.SetDuty(worker, station, JobKind.Produce, true);
        int reports = 0;
        world.WorkerSafety.Incident += _ => reports++;
        world.WorkerSafety.Report(station, station.Pos, worker, "A piece came loose.", "loose_piece", "", [new(worker, 30)]);
        Require(worker.Health == 70 && reports == 1, "The incident must report once and subtract 30 points of worker health.");
        string save = world.Serialize();
        world.Fire(worker);
        world.Deserialize(save);
        worker = world.Workers.Single();
        Require(worker.Health == 70 && reports == 1 && World.HasDuty(worker, station.Id, JobKind.Produce),
            "Loading must restore the injury and job without replaying the incident.");
        RunUntilDusk(world);
        Require(worker.OnMedicalLeave && worker.MedicalLeaveReturnDay == 5, "The station injury must give three full days of medical leave.");
    }

    private static void CheckFatalIncidentsLeaveTheAppropriateAftermath(GameData data) {
        var world = EmptyWorld(data);
        var station = world.Add(ThingKind.Anvil, new Vector2(20, 20));
        var operatorWorker = AddWorker(world, station.Pos + Vector2.Right);
        var bystander = AddWorker(world, station.Pos + Vector2.Left);
        bystander.Bag.Add("wood", 1);
        WorkerSafetyIncident? seen = null;
        world.WorkerSafety.Incident += incident => seen = incident;
        world.WorkerSafety.Report(station, station.Pos, operatorWorker, "A piece came loose.", "loose_piece", "",
            [WorkerSafetyInjury.Lost(operatorWorker), new(bystander, 100, WorkerSafetyReaction.Blood)]);
        Require(seen is { Message: "Anvil incident. A piece came loose. Worker 1 died. Worker 2 died." } && world.Workers.Count == 0,
            "The incident must remove both workers and name the cause and each death.");
        var body = world.ThingsOf(ThingKind.HumanCorpse).Single();
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(body.HumanCorpse?.ActorId == bystander.Id && box.HumanCorpseId == body.Id && box.Inventory["wood"] == 1,
            "Only the recoverable body must be left, with the bystander's wood in a recovery box.");
        world.Deserialize(world.Serialize());
        Require(world.Find(body.Id)?.HumanCorpse?.ActorId == bystander.Id && world.Find(box.Id)?.Inventory["wood"] == 1,
            "Loading must keep the bystander's body and the belongings in their recovery box.");
    }
}
