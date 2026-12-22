using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Checks of hiring at the trading post: what an offer costs and pays.</summary>
public static class HiringChecks {
    public static void Run(GameData data) {
        Test(CheckHiringRejectsAnUnknownTier, data);
        Test(CheckHiringKeepsTheChosenTierAndPayThroughAWorldLoad, data);
        Test(CheckOnlyMotivatedWorkersWalkAndProduceFaster, data);
        Test(CheckSpecialistJobsAllowThePlayerAndSkilledWorkers, data);
        Test(CheckHiringOfferPaysUpFrontFromTheBankFirst, data);
        Test(CheckHiringSignsAWorkerOn, data);
    }

    private static void CheckHiringRejectsAnUnknownTier(GameData data) {
        var world = EmptyWorld(data);
        var sign = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = sign.Pos;
        SetCoins(world, 100);
        world.Run(world.Me, new Command(Verb.Hire, sign.Id, 99, "", 0, default));
        Require(world.Workers.Count == 0 && world.Coins == 100, "An unknown hiring tier must hire nobody and charge nothing.");
    }

    private static void CheckHiringKeepsTheChosenTierAndPayThroughAWorldLoad(GameData data) {
        var world = FundedWorld(data);
        var sign = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = sign.Pos;
        foreach (var tier in Enum.GetValues<WorkerTier>()) world.Hire(sign, tier);
        Require(world.Workers.Select(w => w.Tier).SequenceEqual([WorkerTier.Base, WorkerTier.Motivated, WorkerTier.Skilled])
            && world.Workers.Select(w => w.Wage).SequenceEqual([18, 25, 50]) && world.Coins == 570,
            "Each tier should set the worker's wage and charge its own downpayment.");

        var save = world.Serialize();
        foreach (var worker in world.Workers.ToArray()) world.Fire(worker);
        world.Deserialize(save);
        Require(world.Workers.Select(w => w.Tier).SequenceEqual([WorkerTier.Base, WorkerTier.Motivated, WorkerTier.Skilled])
            && world.Workers.Select(w => w.Wage).SequenceEqual([18, 25, 50]) && world.Coins == 570,
            "Loading must restore every tier, its wage and the paid-down balance.");
    }

    private static void CheckOnlyMotivatedWorkersWalkAndProduceFaster(GameData data) {
        var standard = HiringSteps.AtAnvil(data, WorkerTier.Base);
        var motivated = HiringSteps.AtAnvil(data, WorkerTier.Motivated);
        var skilled = HiringSteps.AtAnvil(data, WorkerTier.Skilled);
        foreach (var (world, _, _) in new[] { standard, motivated, skilled }) SafeTick(world, 1, step: .05f);
        Require(motivated.Worker.Pos.DistanceTo(motivated.Anvil.Pos) < standard.Worker.Pos.DistanceTo(standard.Anvil.Pos) - .5f,
            "A Motivated smith should cover more ground walking for a second.");
        Require(skilled.Worker.Pos.DistanceTo(standard.Worker.Pos) < .001f, "A Skilled smith should walk at Base pace.");

        foreach (var (world, anvil, worker) in new[] { standard, motivated, skilled }) {
            SafeTick(world, 5, step: .05f, until: () => anvil.Processing);
            Require(anvil.Processing, $"A {worker.Tier} worker should be able to start production at the anvil.");
        }
        var samples = new[] { standard, motivated, skilled }.Select(fixture => {
            float before = fixture.Anvil.Progress;
            SafeTick(fixture.World, 1, step: .05f);
            return fixture.Anvil.Progress - before;
        }).ToArray();
        Require(samples[0] > 0 && Math.Abs(samples[1] - samples[0] * 1.25f) < .001f && Math.Abs(samples[2] - samples[0]) < .001f,
            $"Only Motivated smiths should produce 25% faster: Base {samples[0]:0.00}, Motivated {samples[1]:0.00}, Skilled {samples[2]:0.00}.");
    }

    private static void CheckSpecialistJobsAllowThePlayerAndSkilledWorkers(GameData data) {
        var world = EmptyWorld(data);
        var anvil = world.Add(ThingKind.Anvil, Terrain.Spawn);
        var ordinary = World.Def(JobKind.Produce);
        var specialist = ordinary with { RequiresSkilled = static place => place.Kind == ThingKind.Anvil };
        foreach (var tier in Enum.GetValues<WorkerTier>()) {
            var worker = new Worker { Tier = tier };
            Require(ordinary.Allows(worker, anvil), $"A {tier} worker must remain eligible for existing anvil work.");
            Require(specialist.Allows(worker, anvil) == (tier == WorkerTier.Skilled), $"Only a Skilled worker must be eligible for specialist work, checked with {tier}.");
        }
        Require(specialist.Allows(null, anvil), "The player must be eligible for specialist work.");
    }

    /// <summary>
    /// A hiring offer charges its payment up front from the bank first and the backpack for the rest.
    /// </summary>
    private static void CheckHiringOfferPaysUpFrontFromTheBankFirst(GameData data) {
        var world = EmptyWorld(data);
        var sign = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = sign.Pos;
        SetCoins(world, 249);
        Require(world.Hire(sign, WorkerTier.Skilled) == null && world.Coins == 249, "hiring a Skilled worker should require its full downpayment");
        SetCoins(world, 250);
        var worker = world.Hire(sign, WorkerTier.Skilled);
        Require(worker != null, "a hiring offer should bring a worker");
        Require(worker!.Wage == 50, "hiring a Skilled worker should fix the daily wage at 50 coins");
        Require(world.Coins == 0, "a hiring offer should charge its payment up front");
        SetCoins(world, 255);
        world.Transfer(world.Backpack, sign.Wages!, Inventory.Coins, 248);
        Require(world.Hire(sign, WorkerTier.Skilled) != null && sign.Wages![Inventory.Coins] == 0 && world.Coins == 5,
            "hiring should be paid from the bank first and the backpack for the rest");
    }

    private static void CheckHiringSignsAWorkerOn(GameData data) {
        var world = EmptyWorld(data);
        var heard = Listen(world);
        var sign = world.Add(ThingKind.Signpost, new Vector2(20, 16));
        world.Player = sign.Pos;
        SetCoins(world, 100);
        heard.Clear(); world.Hire(sign);
        Require(heard.SequenceEqual(new[] { "hire_sign" }), "hiring a worker should sign them on");
    }
}
