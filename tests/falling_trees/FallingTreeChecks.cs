using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static FallingTreeSteps;
using static SetupSteps;
using static WorldSteps;

/// <summary>What a felled tree does to whoever is under it, to the building it meets, and who runs out of its way.</summary>
public static class FallingTreeChecks {
    public static void Run(GameData data) {
        Test(CheckASproutIsDownAtOnce, data);
        Test(CheckOnlyABigAdultTreeCrushes, data);
        Test(CheckEveryTrunkIsCutFromItsOwnTree);
        Test(CheckASpookedAnimalRunsSmoothly, data);
        Test(CheckASpookedRatRunsNoFasterThanARat, data);
        Test(CheckTheTrunkKillsAPlayerAndLeavesThemCrushed, data);
        Test(CheckTheCrownHurtsAPlayerAndKnocksThemDown, data);
        Test(CheckNobodyBesideOrBehindTheTreeIsTouched, data);
        Test(CheckNobodyIsHurtBeforeTheTreeReachesThem, data);
        Test(CheckTheTrunkCrushesAWorkerAndKeepsTheirLoad, data);
        Test(CheckTheCrownKnocksAWorkerDownAndTheyGetUp, data);
        Test(CheckTheCrownKnocksTheGeologistDownAndTheyGoOn, data);
        Test(CheckTheCrownKnocksACourierDownAndTheyGoOn, data);
        Test(CheckTheCrownKnocksAWolfAndADeerDown, data);
        Test(CheckTheCrownKnocksSmallAnimalsDown, data);
        Test(CheckTheCrownKnocksBadlandsAnimalsDown, data);
        Test(CheckTheCrownCanKillTheWeak, data);
        Test(CheckTheTrunkCrushesAnimals, data);
        Test(CheckTheTrunkCrushesSmallAnimalsForADay, data);
        Test(CheckTheTrunkCrushesARatAndAnOwl, data);
        Test(CheckTheTrunkCrushesBadlandsAnimals, data);
        Test(CheckACourierIsCrushedAndTheirCargoIsLeft, data);
        Test(CheckWorkersRunFromTheYell, data);
        Test(CheckEveryoneElseRunsFromTheYell, data);
        Test(CheckBadlandsAnimalsRunFromTheYellAndGoBack, data);
        Test(CheckNobodyRunsFromATreeFelledByABlast, data);
        Test(CheckATreeRollsOffABuildingWithoutHarm, data);
        Test(CheckATreeRollingOffABuildingCrushes, data);
        Test(CheckTheTrunkCannotBeCutUntilItLies, data);
        Test(CheckAFallComesBackFromASave, data);
        Test(CheckATreeHurtsNobodyAgainAfterALoad, data);
        Test(CheckATentShieldsEveryoneUnderItsRoof, data);
        Test(CheckATreeNeverTurnsBackOntoItsFeller, data);
        Test(CheckAWolfAtADoorIsKnockedDownToo, data);
        Test(CheckAShotStopsARunningBoar, data);
        Test(CheckTheGeologistRunsOutThroughTheTentsOpening, data);
        Test(CheckAnEmptyCartLeavesNoBox, data);
        Test(CheckUpdatesLeaveOutTheCratesOnACart, data);
    }

    /// <summary>A sprout has no height yet, so nothing of it is left in the air.</summary>
    private static void CheckASproutIsDownAtOnce(GameData data) {
        var world = Clearing(data, out var tree);
        tree.TreeStage = 1;
        var worker = AddWorker(world, tree.Pos + Vector2.Right * .5f);
        world.TreeFalls.Fell(tree, tree.Pos + Vector2.Left, axe: false);
        SafeTick(world, Step);
        Require(world.TreeFalls.Falling.Count == 0, "a felled sprout should be down at once");
        Require(worker.Health == Worker.FullHealth, "a felled sprout should hurt nobody");
    }

    /// <summary>Only an adult tree of four metres or more is heavy enough to crush. The trunk of any other hurts like a crown.</summary>
    private static void CheckOnlyABigAdultTreeCrushes(GameData data) {
        var world = Clearing(data, out var tall);
        foreach (bool grown in (ReadOnlySpan<bool>)[false, true]) {
            tall.TreeStage = grown ? 0 : TreePlanting.AdultDays;
            Require(new FallingBody(tall, 0, 0) is { Length: >= FallingBody.CrushingHeight } body && body.Crushes == grown, "a tall tree should crush once it is an adult and no sooner");
        }
        tall.TreeStage = 5;
        float reach = new FallingBody(tall, 0, 0).Length;
        var under = AddWorker(world, Under(tall, reach * .6f));
        var heard = Listen(world);
        FellUnheard(world, tall);
        KeepAt(world, under.Pos, under);
        Require(heard.Contains("timber"), "a small tree should be yelled about too");
        Require(world.Workers.Contains(under) && under.Shove is { Knockdown: true }, $"the trunk of a young {reach:0.0} m tree should knock a worker down and not crush them");
        Near(under.Health, Worker.FullHealth * (1 - TreeFalls.CrownDamage), .01f, "the trunk of a small tree should hurt like a crown");
    }

    private static void CheckTheCrownKnocksTheGeologistDownAndTheyGoOn(GameData data) {
        var world = EmptyWorld(data);
        GeologicalSurveySteps.OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        ShutDens(world);
        SafeTick(world, 1);
        var geologist = world.GeologicalSurveys.Outside!;
        // The tree stands where its crown comes down on the tent's entrance.
        var tree = PlantTree(world, geologist.Pos + Vector2.Left * 6, tall: true);
        tree.Pos = geologist.Pos - (InCrown(tree) - tree.Pos);
        world.TreeFalls.Fell(tree, tree.Pos + Vector2.Left, axe: false);
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) {
            if (geologist.Shove == null && geologist.Health == Worker.FullHealth) geologist.Pos = InCrown(tree);
            SafeTick(world, Step);
        }
        Require(geologist.Shove is { Knockdown: true }, "the crown should knock the geologist off their feet");
        Near(geologist.Health, Worker.FullHealth * (1 - TreeFalls.CrownDamage), .01f, "the crown should hurt the geologist like a worker");
        world.Deserialize(world.Serialize());
        geologist = world.GeologicalSurveys.Visit.Geologist!;
        SafeTick(world, 2);
        Require(geologist.Shove == null && world.GeologicalSurveys.Visit.Escape != null, "the geologist should get up and walk back to the tent");
        SafeTick(world, 60, until: () => world.GeologicalSurveys.Visit.Escape == null);
        Require(world.GeologicalSurveys.Visit is { Escape: null, Geologist.Health: > 0 }, "the geologist should take up their round again");
    }

    private static void CheckTheCrownKnocksACourierDownAndTheyGoOn(GameData data) {
        var world = Clearing(data, out var tree);
        var order = PlaceOrder(world, new TradeOrder { Goods = new() { ["wood"] = 5 }, Buying = true, Value = 21 });
        FellUnheard(world, tree);
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) {
            if (order.Shove == null && order.Health == Worker.FullHealth) order.Pos = InCrown(tree);
            SafeTick(world, Step);
        }
        Require(order.Shove is { Knockdown: true }, "the crown should knock a courier off their feet");
        Near(order.Health, Worker.FullHealth * (1 - TreeFalls.CrownDamage), .01f, "the crown should hurt a courier like a worker");
        world.Deserialize(world.Serialize());
        order = world.Orders.Single();
        var at = order.Pos;
        SafeTick(world, 1);
        Require(order.Shove.HasValue && order.Pos == at, "the cart should wait while its courier is down");
        SafeTick(world, 4);
        Require(order.Shove == null && order.Pos != at, "the courier should get up and pull the cart on");
    }

    private static void CheckTheCrownKnocksAWolfAndADeerDown(GameData data) {
        var world = Clearing(data, out var tree, night: true);
        var wolf = PlaceWolf(world, new Wolf { Pos = InCrown(tree), Facing = MathF.PI / 2 });
        FellUnheard(world, tree);
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) {
            if (wolf.Health == data.WolfHealth) (wolf.Pos, wolf.Stagger) = (InCrown(tree), .3f);
            SafeTick(world, Step);
        }
        Require(wolf is { Toppled: true, Aggressive: false }, "the crown should knock a wolf down without turning it on anyone");
        Near(wolf.Health, data.WolfHealth * (1 - TreeFalls.CrownDamage), .01f, "the crown should take 15% of a wolf's full health");
        var at = wolf.Pos;
        SafeTick(world, 1);
        Require(wolf.Toppled && wolf.Pos == at, "a wolf should lie where it fell");
        SafeTick(world, 1);
        Require(!wolf.Toppled && world.Wolves.Contains(wolf), "a wolf should get up again");

        world = Clearing(data, out tree);
        var deer = PlaceLoneDeer(world);
        FellUnheard(world, tree);
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) {
            if (deer.Health == ValleyDeer.FullHealth) DeerSteps.StandDeer(world, deer, InCrown(tree));
            SafeTick(world, Step);
        }
        Require(deer.Activity == DeerActivity.Toppled, $"the crown should knock a deer down, not leave it {deer.Activity}");
        Near(deer.Health, ValleyDeer.FullHealth * (1 - TreeFalls.CrownDamage), .01f, "the crown should take 15% of a deer's full health");
        world.Deserialize(world.Serialize());
        deer = world.Deer.Herd.Single();
        SafeTick(world, 2);
        Require(deer.Activity is not (DeerActivity.Toppled or DeerActivity.Downed), "a deer should get up again");
    }

    private static void CheckTheCrownKnocksSmallAnimalsDown(GameData data) {
        var world = Clearing(data, out var tree, night: true);
        var (home, owl) = PlaceRatAndOwl(world, tree.Pos + Vector2.Right * 12);
        var rat = home.Rat!;
        var bug = world.Add(ThingKind.Firebug, InCrown(tree), 1);
        FellUnheard(world, tree);
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) {
            if (world.TreeFalls.Find(StruckAnimalKind.Rat, home.Id) == null) (rat.Pos, rat.Activity) = (InCrown(tree), RatActivity.Searching);
            if (world.TreeFalls.Find(StruckAnimalKind.Owl, owl.Id) == null) (owl.X, owl.Y, owl.Height) = (InCrown(tree).X, InCrown(tree).Y, world.WalkingHeight(InCrown(tree)) + 2);
            SafeTick(world, Step);
        }
        ReadOnlySpan<(StruckAnimalKind, int)> all = [(StruckAnimalKind.Rat, home.Id), (StruckAnimalKind.Owl, owl.Id), (StruckAnimalKind.Firebug, bug.Id)];
        world.Deserialize(world.Serialize());
        foreach (var (kind, id) in all) {
            Require(world.TreeFalls.Downed(kind, id) != null, $"the crown should knock a {kind} down");
            Near(world.TreeFalls.Find(kind, id)!.Health, 1 - TreeFalls.CrownDamage, .001f, $"the crown should take 15% of a {kind}'s full health");
        }
        rat = world.RatBurrows.Burrows.Single(burrow => burrow.Id == home.Id).Rat!;
        var at = rat.Pos;
        owl = world.Owls.Flights.Single(flying => flying.Id == owl.Id);
        float lowest = float.MaxValue;
        SafeTick(world, 2, until: () => {
            if (world.TreeFalls.Downed(StruckAnimalKind.Rat, home.Id) != null) Require(rat.Pos == at, "a rat should lie where it fell");
            lowest = Math.Min(lowest, owl.Height - world.WalkingHeight(owl.Pos));
            return false;
        });
        Require(lowest < .3f, $"an owl should drop to the ground, not stay {lowest:0.0} m up");
        SafeTick(world, 2);
        foreach (var (kind, id) in all) Require(world.TreeFalls.Downed(kind, id) == null, $"a {kind} should get up again");
        Require(rat.Pos != at && owl.Height > world.WalkingHeight(owl.Pos) + 1, "a rat should run on and an owl fly off");
    }

    private static void CheckTheCrownKnocksBadlandsAnimalsDown(GameData data) {
        foreach (int index in (ReadOnlySpan<int>)[0, 2]) {
            var world = EmptyWorld(data);
            ShutDens(world);
            float fall = FallSeconds(world);
            var target = BadlandsWildlife.At(index, world.Time + fall).Position;
            var tree = PlantTree(world, target, tall: true);
            // The crown comes down on it with the trunk well to one side.
            tree.Pos = target - (InCrown(tree) - tree.Pos);
            FellUnheard(world, tree);
            UntilDown(world);
            var animal = world.BadlandsAnimalAt(index);
            Require(animal.Mode == BoarMode.Toppled, $"the crown should knock a Badlands {animal.Kind} down, not leave it {animal.Mode}");
            float health = animal.Kind == WildlifeKind.Boar ? world.BadlandsBoars.Find(index)!.Health / BadlandsBoars.FullHealth : world.TreeFalls.Find(StruckAnimalKind.BadlandsDeer, index)!.Health;
            Near(health, 1 - TreeFalls.CrownDamage, .001f, $"the crown should take 15% of a Badlands {animal.Kind}'s full health");
            world.Deserialize(world.Serialize());
            SafeTick(world, Step);
            Require(world.BadlandsAnimalAt(index).Position == animal.Position, "it should lie where it fell");
            SafeTick(world, 2);
            var after = world.BadlandsAnimalAt(index);
            Require(after.Mode is not (BoarMode.Toppled or BoarMode.Dead) && after.Position.DistanceTo(animal.Position) < 3, "it should get up and go on from where it lay");
        }
    }

    private static void CheckTheCrownCanKillTheWeak(GameData data) {
        var world = Clearing(data, out var tree);
        var worker = AddWorker(world, InCrown(tree));
        world.DamageWorker(worker, Worker.FullHealth * .9f, worker.Pos, blood: false, Wound.None);
        var order = PlaceOrder(world, new TradeOrder { Goods = new() { ["wood"] = 5 }, Buying = true, Value = 21, Health = Worker.FullHealth * .1f });
        var told = Told(world);
        world.TreeFalls.Fell(tree, tree.Pos + Vector2.Left, axe: false);
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) {
            worker.Pos = order.Pos = InCrown(tree);
            SafeTick(world, Step);
        }
        Require(!world.Workers.Contains(worker) && !world.Orders.Contains(order), "the crown should kill a worker and a courier with little health left");
        Require(told.Any(line => line.Contains(worker.Name) && line.Contains("struck down")), $"everyone should be told who the crown killed: {string.Join(" | ", told)}");
        Require(world.ThingsOf(ThingKind.HumanCorpse).All(body => body.HumanCorpse is { Wound: Wound.None }), "the crown should flatten nobody");
        Require(world.ThingsOf(ThingKind.Grave).Any(box => box.Inventory[Inventory.Coins] == 21), "the courier's coins should be left");
    }

    private static void CheckTheTrunkKillsAPlayerAndLeavesThemCrushed(GameData data) {
        var world = Clearing(data, out var tree);
        Warp(world, Under(tree, 3));
        Give(world, "stone", 4);
        FellEast(world, tree);
        UntilDown(world);
        Require(world.Dead, "a player under the trunk should die");
        var body = world.ThingsOf(ThingKind.HumanCorpse).Single();
        Require(body.HumanCorpse is { Wound: Wound.Crushed } && body.Pos.DistanceTo(Under(tree, 3)) < .1f, "the body should lie crushed where the trunk met it");
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(box.Inventory["stone"] == 4 && box.Pos.DistanceTo(body.Pos) is > .8f and < 2, "the belongings should wait in a box beside the trunk");
    }

    private static void CheckTheCrownHurtsAPlayerAndKnocksThemDown(GameData data) {
        var world = Clearing(data, out var tree);
        var crown = InCrown(tree);
        Warp(world, crown);
        float health = world.Health;
        FellEast(world, tree);
        SafeTick(world, 4, until: () => world.Me.Shove.HasValue);
        Require(world.Me.Shove is { Knockdown: true }, "the crown should knock a player off their feet");
        Near(health - world.Health, 100 * TreeFalls.CrownDamage, .5f, "the crown should take about 15% of full health");
        UntilDown(world);
        SafeTick(world, 2);
        Require(!world.Dead && !world.Me.Shove.HasValue && !world.Occupied, "the player should get up again");
        Near(health - world.Health, 100 * TreeFalls.CrownDamage, .5f, "one tree should hurt a player only once");
    }

    private static void CheckNobodyBesideOrBehindTheTreeIsTouched(GameData data) {
        var world = Clearing(data, out var tree);
        var behind = AddWorker(world, tree.Pos + Vector2.Left);
        var beside = AddWorker(world, tree.Pos + new Vector2(3, 5));
        var beyond = AddWorker(world, tree.Pos + Vector2.Right * 14);
        float health = world.Health;
        FellEast(world, tree);
        UntilDown(world);
        Require(world.Health >= health - .5f && behind.Health == Worker.FullHealth && beside.Health == Worker.FullHealth && beyond.Health == Worker.FullHealth,
            "a tree should touch nobody behind it, well beside it or past its top");
    }

    private static void CheckNobodyIsHurtBeforeTheTreeReachesThem(GameData data) {
        var world = Clearing(data, out var tree);
        Warp(world, Under(tree, 3));
        FellEast(world, tree);
        SafeTick(world, .5f, until: () => world.Dead);
        Require(!world.Dead && world.TreeFalls.Falling.Count == 1, "a tree that has only started to lean should kill nobody");
        Warp(world, tree.Pos + new Vector2(3, 5));
        UntilDown(world);
        Require(!world.Dead, "a player who gets out from under the tree should live");
        Warp(world, Under(tree, 3));
        SafeTick(world, 1);
        Require(!world.Dead, "a trunk at rest should harm nobody");
    }

    private static void CheckTheTrunkCrushesAWorkerAndKeepsTheirLoad(GameData data) {
        var world = Clearing(data, out var tree);
        var worker = AddWorker(world, Under(tree, 3));
        worker.Bag.Add("stone", 3);
        var told = Told(world);
        // With no yell the worker stays where they are.
        world.TreeFalls.Fell(tree, tree.Pos + Vector2.Left, axe: false);
        KeepAt(world, Under(tree, 3), worker);
        Require(!world.Workers.Contains(worker) && world.ThingsOf(ThingKind.HumanCorpse).Single().HumanCorpse is { Kind: HumanCorpseKind.Worker, Wound: Wound.Crushed },
            "a worker under the trunk should die and lie crushed");
        Require(world.ThingsOf(ThingKind.Grave).Single().Inventory["stone"] == 3, "a crushed worker's load should be left in a box");
        Require(told.Any(line => line.Contains(worker.Name) && line.Contains("crushed")), $"everyone should be told who was crushed: {string.Join(" | ", told)}");
    }

    private static void CheckTheCrownKnocksAWorkerDownAndTheyGetUp(GameData data) {
        var world = Clearing(data, out var tree);
        var worker = AddWorker(world, InCrown(tree));
        world.TreeFalls.Fell(tree, tree.Pos + Vector2.Left, axe: false);
        KeepAt(world, worker.Pos, worker);
        Require(worker.Shove is { Knockdown: true }, "the crown should knock a worker off their feet");
        Near(worker.Health, Worker.FullHealth * (1 - TreeFalls.CrownDamage), .01f, "the crown should take 15% of a worker's full health");
        world.Deserialize(world.Serialize());
        worker = world.Workers.Single();
        Require(worker.Shove.HasValue, "a save should restore a worker who has been knocked down");
        SafeTick(world, 3);
        Require(worker.Health > 0 && !worker.Shove.HasValue, "the worker should live and get up again");
    }

    private static void CheckTheTrunkCrushesAnimals(GameData data) {
        var world = Clearing(data, out var tree, night: true);
        var wolf = PlaceWolf(world, new Wolf { Pos = Under(tree, 3), Stagger = 30, Facing = MathF.PI / 2 });
        FellUnheard(world, tree);
        UntilDown(world);
        Require(!world.Wolves.Contains(wolf) && world.ThingsOf(ThingKind.WolfCorpse).Single() is { Wound: Wound.Crushed, Remaining: > 0 },
            "a wolf under the trunk should leave a crushed carcass that still has meat");

        world = Clearing(data, out tree);
        var deer = PlaceLoneDeer(world);
        DeerSteps.StandDeer(world, deer, Under(tree, 3));
        FellUnheard(world, tree);
        for (float t = 0; t < 4 && world.TreeFalls.Falling.Count > 0; t += Step) {
            if (deer.Activity != DeerActivity.Downed) DeerSteps.StandDeer(world, deer, Under(tree, 3));
            SafeTick(world, Step);
        }
        Require(deer is { Activity: DeerActivity.Downed, Crushed: true, MeatLeft: > 0 }, "a deer under the trunk should lie crushed with its meat");
        string crushed = world.Serialize();
        CallDeer(world, deer.Route);
        SafeTick(world, 60, until: () => world.Deer.Herd.Any());
        Require(world.Deer.Herd.Single() is { Crushed: false } next && next.Id == deer.Id, "the next deer on a crushed one's route should be whole");
        world.Deserialize(crushed);
        Require(world.Deer.Herd.Single().Crushed, "a save should keep the deer crushed");
    }

    private static void CheckTheTrunkCrushesSmallAnimalsForADay(GameData data) {
        var world = Clearing(data, out var tree, night: true);
        var bug = world.Add(ThingKind.Firebug, Under(tree, 3), 1);
        var at = world.Firebugs.At(bug);
        FellAlong(world, tree, (at - tree.Pos).Normalized());
        world.TreeFalls.Falling.Single().Warned = false;
        UntilDown(world);
        Require(world.Find(bug.Id) == null, "a firebug under the trunk should be crushed");
        Require(world.TreeFalls.Crushed.Single().Kind == StruckAnimalKind.Firebug, "a crushed firebug should leave its remains");
        world.Deserialize(world.Serialize());
        Require(world.TreeFalls.Crushed.Count == 1, "a save should keep the remains");
        SkipClock(world, data.DaySeconds);
        SafeTick(world, Step);
        Require(world.TreeFalls.Crushed.Count == 0, "the remains should be gone after a day");
    }

    private static void CheckTheTrunkCrushesARatAndAnOwl(GameData data) {
        var world = Clearing(data, out var tree, night: true);
        // A hunting owl would take the rat before the tree does.
        var (home, owl) = PlaceRatAndOwl(world, tree.Pos + Vector2.Right * 12);
        var rat = home.Rat!;
        FellUnheard(world, tree);
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0; t += Step) {
            (rat.Pos, rat.Activity) = (Under(tree, 2), RatActivity.Searching);
            (owl.X, owl.Y, owl.Height) = (Under(tree, 4).X, Under(tree, 4).Y, world.WalkingHeight(Under(tree, 4)) + .5f);
            SafeTick(world, Step);
        }
        Require(home.Rat == null && !world.Owls.Flights.Contains(owl), "a rat and an owl under the trunk should be crushed");
        Require(world.TreeFalls.Crushed.Select(animal => animal.Kind).Order().SequenceEqual(new[] { StruckAnimalKind.Rat, StruckAnimalKind.Owl }.Order()), "both should leave their remains");
    }

    private static void CheckTheTrunkCrushesBadlandsAnimals(GameData data) {
        foreach (int index in (ReadOnlySpan<int>)[0, 2]) {
            var world = EmptyWorld(data);
            ShutDens(world);
            var animal = world.BadlandsAnimalAt(index);
            bool boar = animal.Kind == WildlifeKind.Boar;
            // Aim at where it will have walked to by the time the tree is down.
            float fall = FallSeconds(world);
            var target = BadlandsWildlife.At(index, world.Time + fall).Position;
            var tree = PlantTree(world, target + Vector2.Left * 3, tall: true);
            FellUnheard(world, tree);
            UntilDown(world);
            var dead = world.BadlandsAnimalAt(index);
            Require(dead.Mode == BoarMode.Dead, $"a Badlands {animal.Kind} under the trunk should die");
            if (boar) Require(world.BadlandsBoars.Find(index) is { Crushed: true }, "the boar should lie crushed");
            SafeTick(world, 2);
            Require(world.BadlandsAnimalAt(index).Position == dead.Position, "a crushed animal should stay where it fell");
            world.Deserialize(world.Serialize());
            Require(world.BadlandsAnimalAt(index).Mode == BoarMode.Dead, "a save should keep it dead");
        }
    }

    private static void CheckACourierIsCrushedAndTheirCargoIsLeft(GameData data) {
        foreach (var (buying, back) in (ReadOnlySpan<(bool, bool)>)[(false, false), (false, true), (true, false), (true, true)]) {
            var world = Clearing(data, out var tree);
            Inventory? cargo = null;
            if (!buying && !back) {
                cargo = new Inventory { Slots = 2 };
                var crate = world.NewCrate(); crate.Add("wood", 5);
                cargo.Add(world.Pack(crate));
            }
            var order = new TradeOrder { Goods = new() { ["wood"] = 5 }, Buying = buying, Back = back, Value = 21, Cargo = cargo };
            PlaceOrder(world, order);
            FellUnheard(world, tree);
            for (float t = 0; t < 4 && world.TreeFalls.Falling.Count > 0; t += Step) {
                order.Pos = Under(tree, 3);
                SafeTick(world, Step);
            }
            Require(!world.Orders.Contains(order), "a crushed courier's order should end");
            Require(world.ThingsOf(ThingKind.HumanCorpse).Single().HumanCorpse is { Kind: HumanCorpseKind.Courier, Wound: Wound.Crushed }, "the courier should lie crushed");
            var box = world.ThingsOf(ThingKind.Grave).Single().Inventory;
            if (buying && back) Require(box["wood"] == 5 && box[Inventory.Coins] == 0, "what was bought should be left");
            else if (!buying && !back) Require(box.Items.Keys.Any(World.IsPacked) && World.Contents(box, box.Items.Keys)["wood"] == 5, "the sold crates should be left");
            else Require(box[Inventory.Coins] == 21, "the coins should be left");
            world.Deserialize(world.Serialize());
        }
    }

    private static void CheckWorkersRunFromTheYell(GameData data) {
        int lived = 0, stood = 0;
        const int trees = 8;
        for (int i = 0; i < trees; i++) {
            var world = Clearing(data, out var tree);
            var heard = Listen(world);
            // How soon a worker starts to run goes by their id, so each tree gets another worker.
            for (int id = 0; id < i; id++) world.Add(ThingKind.Stick, tree.Pos + new Vector2(-10, id));
            var worker = AddWorker(world, InCrown(tree));
            FellEast(world, tree);
            Require(heard.Contains("timber"), "whoever fells a tree should yell");
            bool ran = false, waited = false;
            float farthest = 0;
            SafeTick(world, 4, until: () => {
                bool fleeing = worker.WorkState == WorkerWorkState.Fleeing;
                float away = Math.Abs(worker.Pos.Y - tree.Pos.Y);
                if (fleeing && worker.Health == Worker.FullHealth) Require(away >= farthest - .01f, "a worker who ran should not turn back before the tree is down");
                (ran, waited, farthest) = (ran | fleeing, waited || fleeing && away == farthest, Math.Max(farthest, away));
                return world.TreeFalls.Falling.Count == 0;
            });
            Require(ran, "a worker in the way should run");
            if (worker.Health == Worker.FullHealth) lived++;
            if (waited) stood++;
        }
        Require(lived >= trees / 2, $"most workers at the edge of the crown should get clear, but only {lived} of {trees} did");
        Require(stood > 0, "a worker who got clear early should stand and wait for the tree to land");
    }

    private static void CheckEveryoneElseRunsFromTheYell(GameData data) {
        var world = Clearing(data, out var tree);
        var order = PlaceOrder(world, new TradeOrder { Goods = new() { ["wood"] = 5 }, Buying = true, Value = 21 });
        order.Pos = InCrown(tree);
        Runs(world, tree, () => order.Pos, "a courier", animal: false);
        SafeTick(world, 3);
        Require(order.Health == Worker.FullHealth && world.Orders.Contains(order), "the courier should go on with their order");

        world = Clearing(data, out tree);
        var deer = PlaceLoneDeer(world);
        DeerSteps.StandDeer(world, deer, InCrown(tree));
        Runs(world, tree, () => deer.Pos, "a deer");

        foreach (bool hunting in (ReadOnlySpan<bool>)[false, true]) {
            world = Clearing(data, out tree, night: true);
            // It reels for a moment, so that a hunt does not take it out from under the tree before the yell does.
            if (!hunting) Warp(world, tree.Pos + Vector2.Left * (data.SmellRadius + 10));
            var wolf = PlaceWolf(world, new Wolf { Pos = InCrown(tree), Facing = MathF.PI / 2, Target = hunting ? world.Me.Id : 0, Stagger = .9f });
            Runs(world, tree, () => wolf.Pos, hunting ? "a hunting wolf" : "a wolf");
            Require(wolf.Target == 0, "a spooked wolf should give up its hunt");
        }

        world = Clearing(data, out tree, night: true);
        var (home, owl) = PlaceRatAndOwl(world, tree.Pos + Vector2.Right * 12);
        var rat = home.Rat!;
        (rat.Pos, rat.Activity) = (InCrown(tree), RatActivity.Searching);
        Runs(world, tree, () => rat.Pos, "a rat");

        world = Clearing(data, out tree, night: true);
        (_, owl) = PlaceRatAndOwl(world, tree.Pos + Vector2.Right * 12);
        (owl.X, owl.Y, owl.Height) = (InCrown(tree).X, InCrown(tree).Y, world.WalkingHeight(InCrown(tree)) + 2);
        // An owl is out of the valley before the tree is down.
        Runs(world, tree, () => owl.Pos, "an owl", animal: false);

        world = Clearing(data, out tree, night: true);
        var bug = world.Add(ThingKind.Firebug, InCrown(tree), 1);
        Runs(world, tree, () => bug.Pos, "a firebug");

        world = EmptyWorld(data);
        GeologicalSurveySteps.OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        ShutDens(world);
        SafeTick(world, 1);
        var geologist = world.GeologicalSurveys.Outside!;
        tree = PlantTree(world, geologist.Pos + Vector2.Left * 6, tall: true);
        tree.Pos = geologist.Pos - (InCrown(tree) - tree.Pos);
        Runs(world, tree, () => geologist.Pos, "the geologist", animal: false);
        SafeTick(world, 60, until: () => world.GeologicalSurveys.Visit.Escape == null);
        Require(world.GeologicalSurveys.Visit is { Escape: null, Geologist.Health: > 0 }, "the geologist should take up their round again");
    }

    private static void CheckEveryTrunkIsCutFromItsOwnTree() {
        for (int look = 0; look < WorldModels.TreeLooks + NatureShape.Variants; look++) {
            bool mangrove = look >= WorldModels.TreeLooks;
            var (species, variant) = mangrove ? (0, look - WorldModels.TreeLooks) : WorldModels.TreeLook(look);
            string who = mangrove ? $"mangrove {variant}" : $"tree {species} {variant}";
            const float length = 3;
            var shape = (mangrove ? MangroveShape.Trunk(variant, 2) : Tree3DShape.Trunk(species, variant, length)).Result;
            float foot = mangrove ? MangroveShape.Foot.Radius : Tree3DShape.Foot(species, variant).Radius;
            Require(shape.Length >= (mangrove ? 1.9f : length - .01f), $"the trunk of {who} should keep its length, not end after {shape.Length:0.00} m");
            Require(Math.Abs(shape.Line[0].Radius - foot) < .001f, $"the trunk of {who} should be as thick at its foot as the tree, not {shape.Line[0].Radius:0.000} m");
            for (int i = 1; i < shape.Line.Length; i++) {
                var (low, high) = (shape.Line[i - 1].Middle, shape.Line[i].Middle);
                float aside = (high with { Y = 0 }).DistanceTo(low with { Y = 0 });
                Require(aside < .22f, $"the trunk of {who} should not jump {aside:0.00} m to a branch at {high.Y:0.00} m");
            }
        }
    }

    private static void CheckASpookedAnimalRunsSmoothly(GameData data) {
        foreach (string who in (ReadOnlySpan<string>)["deer", "wolf", "firebug"]) {
            var world = Clearing(data, out var tree, night: who != "deer");
            Warp(world, tree.Pos + Vector2.Left * (data.SmellRadius + 10));
            Func<Vector2> at;
            if (who == "deer") {
                var deer = PlaceLoneDeer(world);
                DeerSteps.StandDeer(world, deer, InCrown(tree));
                at = () => deer.Pos;
            } else if (who == "wolf") {
                var wolf = PlaceWolf(world, new Wolf { Pos = InCrown(tree), Facing = MathF.PI / 2 });
                at = () => wolf.Pos;
            } else {
                var bug = world.Add(ThingKind.Firebug, InCrown(tree), 1);
                at = () => bug.Pos;
            }
            FellEast(world, tree);
            const float step = .05f;
            var (last, moved) = (at(), Vector2.Zero);
            for (float t = 0; t < 4; t += step) {
                bool running = world.TreeFalls.Escape.Running > 0;
                SafeTick(world, step, step);
                var next = at() - last;
                last = at();
                if (running && world.TreeFalls.Escape.Running > 0) {
                    float change = (next.Length() - moved.Length()) / step, turned = Math.Abs(moved.AngleTo(next));
                    Require(next.Length() / step < 5.7f, $"a spooked {who} should not go {next.Length() / step:0.0} m a second");
                    Require(change < 11, $"a spooked {who} should gather speed, not gain {change:0.0} m a second at once after {t:0.0} s");
                    Require(moved.Length() < .02f || next.Length() < .02f || turned < 9 * step, $"a spooked {who} should turn in a curve, not by {Mathf.RadToDeg(turned):0} degrees at once after {t:0.0} s");
                }
                moved = next;
            }
        }
    }

    /// <summary>A rat moves in steps of .15 seconds, so its speed is taken over several of them.</summary>
    private static void CheckASpookedRatRunsNoFasterThanARat(GameData data) {
        var world = Clearing(data, out var tree, night: true);
        var rat = PlaceRatAndOwl(world, tree.Pos + Vector2.Right * 12).Burrow.Rat!;
        (rat.Pos, rat.Activity) = (InCrown(tree), RatActivity.Searching);
        FellEast(world, tree);
        const float window = 1.5f;
        float fastest = 0;
        for (float t = 0; t < 4; t += window) {
            var last = rat.Pos;
            SafeTick(world, window);
            fastest = Math.Max(fastest, rat.Pos.DistanceTo(last) / window);
        }
        Require(fastest is > 2 and < 4, $"a spooked rat should run at about 3.6 m a second, not {fastest:0.0}");
    }

    private static void CheckBadlandsAnimalsRunFromTheYellAndGoBack(GameData data) {
        foreach (int index in (ReadOnlySpan<int>)[0, 2]) {
            var world = EmptyWorld(data);
            ShutDens(world);
            var target = BadlandsWildlife.At(index, world.Time + 1).Position;
            var tree = PlantTree(world, target, tall: true);
            tree.Pos = target - (InCrown(tree) - tree.Pos);
            Runs(world, tree, () => world.BadlandsAnimalAt(index).Position, $"a Badlands {world.BadlandsAnimalAt(index).Kind}");
            world.Deserialize(world.Serialize());
            var last = world.BadlandsAnimalAt(index).Position;
            SafeTick(world, 30, until: () => {
                var now = world.BadlandsAnimalAt(index).Position;
                Require(now.DistanceTo(last) < .4f, "an animal should walk back to its route without a jump");
                last = now;
                return world.BadlandsAnimalAt(index).Mode == BoarMode.Roaming;
            });
            Require(world.BadlandsAnimalAt(index).Mode == BoarMode.Roaming, "an animal that ran should take up its route again");
        }
    }

    private static void CheckNobodyRunsFromATreeFelledByABlast(GameData data) {
        var world = Clearing(data, out var tree);
        var heard = Listen(world);
        var worker = AddWorker(world, InCrown(tree));
        world.TreeFalls.Fell(tree, tree.Pos + Vector2.Left, axe: false);
        bool ran = false;
        SafeTick(world, 4, until: () => { ran |= worker.WorkState == WorkerWorkState.Fleeing; return world.TreeFalls.Falling.Count == 0; });
        Require(!ran && !heard.Contains("timber"), "nobody should yell about or run from a tree a blast fells");
    }

    private static void CheckATreeRollsOffABuildingWithoutHarm(GameData data) {
        var world = Clearing(data, out var tree);
        var cabin = world.Add(ThingKind.Hut, tree.Pos + Vector2.Right * 4);
        SetSheltered(world, cabin);
        string before = System.Text.Json.JsonSerializer.Serialize(cabin, GameData.Json);
        var trunk = FellEast(world, tree)!;
        var falling = world.TreeFalls.Falling.Single();
        Require(falling.Building == cabin.Id && falling.Swing != 0, "the tree should come down on the cabin and roll off it");
        UntilDown(world);
        Require(System.Text.Json.JsonSerializer.Serialize(world.Find(cabin.Id), GameData.Json) == before, "the cabin should take no damage");
        Require(!world.Dead && world.Health > 95, "someone inside should be safe");
        float across = Math.Abs((cabin.Pos - tree.Pos).Dot(Vector2.FromAngle(trunk.Rotation).Orthogonal()));
        float along = (cabin.Pos - tree.Pos).Dot(Vector2.FromAngle(trunk.Rotation));
        Require(along < 0 || across > World.Footprint(ThingKind.Hut), "the trunk should lie beside the cabin");
        Near(Mathf.AngleDifference(trunk.Rotation, falling.Heading + falling.Swing), 0, .001f, "the tree should come to lie along its trunk");
    }

    private static void CheckATreeRollingOffABuildingCrushes(GameData data) {
        var world = Clearing(data, out var tree);
        world.Add(ThingKind.Hut, tree.Pos + Vector2.Right * 4);
        var trunk = FellEast(world, tree)!;
        var worker = AddWorker(world, tree.Pos + Vector2.FromAngle(trunk.Rotation) * 2.5f);
        world.TreeFalls.Falling.Single().Warned = false;
        UntilDown(world);
        Require(!world.Workers.Contains(worker), "a tree rolling off a building should crush whoever it lands on");
    }

    private static void CheckTheTrunkCannotBeCutUntilItLies(GameData data) {
        var world = Clearing(data, out var tree);
        var trunk = FellEast(world, tree)!;
        Give(world, "steel_axe");
        Require(world.GatherBlock(trunk) != null, "a falling tree should not be cut up");
        UntilDown(world);
        Require(world.GatherBlock(trunk) == null, $"a fallen trunk should be cut up: {world.GatherBlock(trunk)}");
    }

    private static void CheckAFallComesBackFromASave(GameData data) {
        var world = Clearing(data, out var tree);
        Warp(world, Under(tree, 3));
        FellEast(world, tree);
        SafeTick(world, .6f);
        world.Deserialize(world.Serialize());
        Require(world.TreeFalls.Falling.Count == 1 && !world.Dead, "a save should keep the tree on its way down");
        UntilDown(world);
        Require(world.Dead, "the tree should go on falling after a load");
    }

    private static void CheckATreeHurtsNobodyAgainAfterALoad(GameData data) {
        var world = Clearing(data, out var tree);
        // The thin trunk of a young tree hurts someone close to its foot some time before it lies still.
        tree.TreeStage = 5;
        var under = Under(tree, 1);
        var worker = AddWorker(world, under);
        FellUnheard(world, tree);
        for (float t = 0; t < 8 && world.TreeFalls.Falling.Count > 0 && worker.Health == Worker.FullHealth; t += .02f) { worker.Pos = under; SafeTick(world, .02f, .02f); }
        Require(world.TreeFalls.Falling.Count == 1, "the trunk should reach a worker before the tree lies still");
        world.Deserialize(world.Serialize());
        worker = world.Workers.Single();
        KeepAt(world, under, worker);
        Near(worker.Health, Worker.FullHealth * (1 - TreeFalls.CrownDamage), .01f, "one tree should hurt a worker once, with a load in between too");
    }

    private static void CheckATentShieldsEveryoneUnderItsRoof(GameData data) {
        // In the tree's way, and just beside it with its roof under the crown.
        foreach (bool beside in (ReadOnlySpan<bool>)[false, true]) {
            var world = Clearing(data, out var tree);
            var body = new FallingBody(tree, 0, 0);
            var tent = world.Add(ThingKind.Tent, Under(tree, body.Length * .6f) + Vector2.Down * (beside ? Tent.HalfSize + body.TrunkRadius + .25f : 0));
            var worker = AddWorker(world, tent.Pos);
            var corner = tent.Pos + new Vector2(-1, -1) * (Tent.HalfSize - .1f);
            FellUnheard(world, tree);
            Require(world.TreeFalls.Falling.Single().Building == (beside ? 0 : tent.Id), "only a tent in its way should stop a tree");
            KeepAt(world, corner, worker);
            Require(world.Workers.Contains(worker) && worker.Health == Worker.FullHealth, $"a worker at the corner of a tent {(beside ? "beside" : "under")} the tree should be safe");
        }
        // A tree that only meets a corner of the roof.
        var open = Clearing(data, out var leaning);
        var way = new Vector2(1, 1).Normalized();
        var cornered = open.Add(ThingKind.Tent, new FallingBody(leaning, way.Angle(), 0).Foot + way * 4 + way.Orthogonal() * 2.5f);
        FellAlong(open, leaning, way);
        Require(open.TreeFalls.Falling.Single().Building == cornered.Id, "the corner of a tent's roof should stop a tree");
    }

    private static void CheckATreeNeverTurnsBackOntoItsFeller(GameData data) {
        var world = Clearing(data, out var tree);
        var spot = FallenTrunk.SpotFor(world, tree, 0, way => Math.Abs(way) > FallenTrunk.FarthestTurn + .01f);
        Near(spot.Rotation, 0, .001f, "a tree with every other way blocked should still fall away from its feller");
    }

    private static void CheckAWolfAtADoorIsKnockedDownToo(GameData data) {
        var (world, hut, _) = DoorCheckSteps.ShelteredNight(data, locked: true);
        var wolf = DoorCheckSteps.ScratchingWolf(world, hut);
        world.HurtByCrown(wolf, Vector2.Right, TreeFalls.CrownDamage);
        var at = wolf.Pos;
        SafeTick(world, 1);
        Require(wolf.Toppled && wolf.Pos == at, "a wolf at a cabin's door should lie where the crown knocked it down");
        SafeTick(world, 1);
        Require(!wolf.Toppled && world.Wolves.Contains(wolf), "a wolf knocked down at a door should get up again");
    }

    private static void CheckAShotStopsARunningBoar(GameData data) {
        const int index = 2;
        var world = EmptyWorld(data);
        ShutDens(world);
        var tree = PlantTree(world, BadlandsWildlife.At(index, world.Time + 1).Position, tall: true);
        tree.Pos -= InCrown(tree) - tree.Pos;
        FellEast(world, tree);
        SafeTick(world, 3, until: () => world.BadlandsAnimalAt(index).Mode == BoarMode.Fleeing);
        var boar = world.BadlandsBoars.Find(index)!;
        Require(boar.Mode == BoarMode.Fleeing, "the yell should set the boar running");
        world.BadlandsBoars.Hit(boar, 1, boar.Pos + Vector2.Left);
        var at = boar.Pos;
        SafeTick(world, .2f, .05f);
        Require(boar.Mode == BoarMode.Reeling && boar.Pos == at, $"a blow should stop a running boar, not leave it {boar.Mode}");
        SafeTick(world, 3, until: () => boar.Mode != BoarMode.Reeling);
        Require(boar.Mode != BoarMode.Reeling, "the boar should go on once it has steadied itself");
    }

    private static void CheckTheGeologistRunsOutThroughTheTentsOpening(GameData data) {
        var world = EmptyWorld(data);
        GeologicalSurveySteps.OrderGeologicalSurvey(world);
        RunUntilDawn(world);
        ShutDens(world);
        SafeTick(world, 1);
        var surveys = world.GeologicalSurveys;
        var geologist = surveys.Outside!;
        var tent = surveys.Tent!.Value;
        var tree = PlantTree(world, tent, tall: true);
        // The trunk comes down a little above the middle of the tent, so the nearest way out of its reach is not the side wall.
        tree.Pos = tent + Vector2.Up * .2f - (Under(tree, 5) - tree.Pos);
        geologist.Pos = tent;
        FellAlong(world, tree, Vector2.Right);
        SafeTick(world, 3, until: () => !surveys.InTent(geologist.Pos));
        Require(!surveys.InTent(geologist.Pos), "the geologist should leave the tent at the yell");
        Require(geologist.Pos.Y > tent.Y && Math.Abs(geologist.Pos.X - tent.X) < GeologistVisit.TentHalfWidth, $"the geologist should leave through the opening, not at {geologist.Pos - tent}");
    }

    private static void CheckAnEmptyCartLeavesNoBox(GameData data) {
        var world = Clearing(data, out _);
        var order = PlaceOrder(world, new TradeOrder { Goods = new() { ["wood"] = 5 }, Back = true });
        var told = Told(world);
        world.Carts.Crush(order, Vector2.Right);
        Require(!world.ThingsOf(ThingKind.Grave).Any() && told.Contains("A falling tree killed a courier."), "a courier with an empty cart should leave no box and promise none");
    }

    private static void CheckUpdatesLeaveOutTheCratesOnACart(GameData data) {
        var world = Clearing(data, out _);
        var cargo = new Inventory { Slots = 2 };
        cargo.Add(world.Pack(world.NewCrate()));
        var order = PlaceOrder(world, new TradeOrder { Goods = new() { ["wood"] = 5 }, Value = 21, Cargo = cargo });
        world.TreeFalls.Remember(StruckAnimalKind.BadlandsDeer, 0);
        var update = new WorldUpdates().Capture(world);
        Require(WorldUpdates.Read<TradeOrder>(update[new EntryKey(EntryKey.Order, order.Id)]) is { Cargo: null, Value: 21 } && order.Cargo == cargo, "an update should leave the crates on a cart to the server");
        Require(WorldUpdates.Read<StruckAnimal[]>(update[new EntryKey(EntryKey.StruckAnimals, 0)]) is [{ Health: 1 }], "the animals trees have hurt should have an entry of their own");
    }
}
