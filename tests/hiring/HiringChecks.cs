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
        Test(CheckOnlyFasterWorkersWalkAndProduceFaster, data);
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
        foreach (var tier in Enum.GetValues<WorkerTier>()) world.Hire(sign, data.HireOffers[0], tier);
        Require(world.Workers.Select(w => w.Tier).SequenceEqual([WorkerTier.Base, WorkerTier.Faster, WorkerTier.Skilled])
            && world.Workers.All(w => w.Wage == 18) && world.Coins == 820, "Every tier should be available on the same 60-coin downpayment and 18-coin wage.");

        var save = world.Serialize();
        foreach (var worker in world.Workers.ToArray()) world.Fire(worker);
        world.Deserialize(save);
        Require(world.Workers.Select(w => w.Tier).SequenceEqual([WorkerTier.Base, WorkerTier.Faster, WorkerTier.Skilled])
            && world.Workers.All(w => w.Wage == 18) && world.Coins == 820, "Loading must restore every tier, its separate wage and the paid-down balance.");
    }

    private static void CheckOnlyFasterWorkersWalkAndProduceFaster(GameData data) {
        var standard = HiringSteps.AtAnvil(data, WorkerTier.Base);
        var faster = HiringSteps.AtAnvil(data, WorkerTier.Faster);
        var skilled = HiringSteps.AtAnvil(data, WorkerTier.Skilled);
        foreach (var (world, _, _) in new[] { standard, faster, skilled }) SafeTick(world, 1, step: .05f);
        Require(faster.Worker.Pos.DistanceTo(faster.Anvil.Pos) < standard.Worker.Pos.DistanceTo(standard.Anvil.Pos) - .5f,
            "A Faster smith should cover more ground walking for a second.");
        Require(skilled.Worker.Pos.DistanceTo(standard.Worker.Pos) < .001f, "A Skilled smith should walk at Base pace.");

        foreach (var (world, anvil, worker) in new[] { standard, faster, skilled }) {
            SafeTick(world, 5, step: .05f, until: () => anvil.Processing);
            Require(anvil.Processing, $"A {worker.Tier} worker should be able to start production at the anvil.");
        }
        var samples = new[] { standard, faster, skilled }.Select(fixture => {
            float before = fixture.Anvil.Progress;
            SafeTick(fixture.World, 1, step: .05f);
            return fixture.Anvil.Progress - before;
        }).ToArray();
        Require(samples[0] > 0 && Math.Abs(samples[1] - samples[0] * 1.25f) < .001f && Math.Abs(samples[2] - samples[0]) < .001f,
            $"Only Faster smiths should produce 25% faster: Base {samples[0]:0.00}, Faster {samples[1]:0.00}, Skilled {samples[2]:0.00}.");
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
    /// A hiring offer brings a worker on its wage for its payment up front, paid from the bank first and the backpack for
    /// the rest; a smaller payment up front comes with a higher wage.
    /// </summary>
    private static void CheckHiringOfferPaysUpFrontFromTheBankFirst(GameData data) {
        var world = EmptyWorld(data);
        var sign = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = sign.Pos;
        var cheap = data.HireOffers.OrderBy(o => o.Upfront).First(); var dear = data.HireOffers.OrderBy(o => o.Upfront).Last();
        Require(cheap.Wage > dear.Wage, "a smaller payment up front must come with a higher wage");
        SetCoins(world, (int)dear.Upfront);
        var worker = world.Hire(sign, dear);
        Require(worker != null, "a hiring offer should bring a worker");
        Require(worker!.Wage == dear.Wage, "a hiring offer should fix the worker's wage");
        Require(world.Coins == 0, "a hiring offer should charge its payment up front");
        SetCoins(world, (int)dear.Upfront + 5);
        world.Transfer(world.Backpack, sign.Wages!, Inventory.Coins, (int)dear.Upfront - 2);
        Require(world.Hire(sign, dear) != null && sign.Wages![Inventory.Coins] == 0 && world.Coins == 5,
            "hiring should be paid from the bank first and the backpack for the rest");
    }

    private static void CheckHiringSignsAWorkerOn(GameData data) {
        var world = EmptyWorld(data);
        var heard = Listen(world);
        var sign = world.Add(ThingKind.Signpost, new Vector2(20, 16));
        world.Player = sign.Pos;
        SetCoins(world, 100);
        heard.Clear(); world.Hire(sign, data.HireOffers[0]);
        Require(heard.SequenceEqual(new[] { "hire_sign" }), "hiring a worker should sign them on");
    }
}
