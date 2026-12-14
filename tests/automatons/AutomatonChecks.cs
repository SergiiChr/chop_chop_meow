using System.Linq;
using ChopChopMeow;
using Godot;
using static AutomatonSteps;
using static Checks;
using static SetupSteps;
using static WorldSteps;

internal static class AutomatonChecks {
    internal static void Run(GameData data) {
        Test(CheckForbiddenSteamDiscoveriesIsASeparateHiddenBook, data);
        Test(CheckPlayerBuildsAnAutomatonFromCastAndPressedParts, data);
        Test(CheckOnlySkilledWorkersCanAssembleAndTheExitStaysClear, data);
        Test(CheckTheAutomatonFitsTheWorkshop);
        AutomatonServiceChecks.Run(data);
    }

    private static void CheckForbiddenSteamDiscoveriesIsASeparateHiddenBook(GameData data) {
        const string book = Schematics.ForbiddenSteamDiscoveries;
        var world = EmptyWorld(data);
        Require(data.Market.Goods.TryGetValue(book, out var listing) && listing.Price > data.Market.Goods[Schematics.SteamTechnologyBook].Price,
            "Forbidden steam discoveries should be a separate, more expensive Town book.");
        var workshop = WorkshopSteps.BuildWorkshop(world);
        var furnace = world.Add(ThingKind.IndustrialCokeFurnace, new Vector2(17, 24));
        var press = world.Add(ThingKind.SteamPress, new Vector2(19, 30));
        world.Workshops.StartOrder(workshop, Automatons.Project);
        world.CokeFurnace.SelectMold(furnace, Automatons.FrameCasting);
        world.QueueBatch(press, Automatons.Fittings);
        Require(!world.CanBuy(book) && world.Goals.Status(GoalId.ForbiddenSteamDiscoveries) == GoalStatus.Hidden
            && workshop.WorkshopWork == null && !world.RecipesAt(press).Contains(Automatons.Fittings) && press.Batches == 0
            && IndustrialCokeFurnace.PatternId(furnace) == IndustrialCokeFurnace.Beam,
            "An unread book should keep the order, mold and press recipe unavailable.");
        LearnAutomatonPlans(world);
        Require(world.RecipesAt(press).Contains(Automatons.Fittings) && world.Goals.Status(GoalId.ForbiddenSteamDiscoveries) == GoalStatus.Active,
            "Reading the book should show the press recipe and the unfinished goal.");
    }

    private static void CheckPlayerBuildsAnAutomatonFromCastAndPressedParts(GameData data) {
        var world = EmptyWorld(data);
        LearnAutomatonPlans(world);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        var furnace = IndustrialCokeFurnaceSteps.Furnace(world, CastingOutcome.Sound, cleanNext: true, at: new Vector2(17, 24));
        CastFramePart(world, furnace);
        CastFramePart(world, furnace);
        var press = world.Add(ThingKind.SteamPress, new Vector2(19, 32));
        world.Player = SteamPresses.Stand(press);
        Give(world, SteamEngines.Item, 2);
        SteamPressSteps.FitSteamEngine(world, press);
        SteamPressSteps.SupplySteamPress(world, press, coal: 2, water: 2);
        var anvil = world.Add(ThingKind.Anvil, new Vector2(16, 31));
        Require(!world.RecipesAt(anvil).Contains(Automatons.Fittings), "An Anvil cannot shape Automaton fittings.");
        PressFittings(world, press);

        world.Player = Workshops.Stand(workshop, Automatons.Project);
        world.Workshops.StartOrder(workshop, Automatons.Project);
        StockBuiltAutomatonParts(world, workshop);
        FinishWorkshopStage(world, workshop, 0);
        world.Workshops.Operate(workshop, Automatons.Project, 1);
        SafeTick(world, 2);
        Require(workshop.WorkshopWork is { Step: 1, Progress: > 0 and < 1 } && workshop.Inventory[Automatons.Fittings] == 0,
            "Partway through fitting, the work should hold its consumed fittings and leave the engine on the shelf.");
        var save = world.Serialize();
        FinishWorkshopStage(world, workshop, 1);
        world.Deserialize(save);
        workshop = world.Find(workshop.Id)!;
        Require(workshop.WorkshopWork is { Step: 1, Progress: > 0 and < 1 } && workshop.Inventory[SteamEngines.Item] == 1
            && workshop.WorkshopOperator == 0, "Reload should restore the interrupted work and clear the old operator.");
        FinishWorkshopStage(world, workshop, 1);
        FinishWorkshopStage(world, workshop, 2);
        Require(workshop.Inventory[SteamEngines.Item] == 0 && world.ThingsOf(ThingKind.Automaton).Count == 0,
            "Installing the engine should use one item and leave the Automaton in the bay until checkout.");
        FinishWorkshopStage(world, workshop, 3);
        var actor = world.ThingsOf(ThingKind.Automaton).Single();
        Require(actor.Pos.IsEqualApprox(new Vector2(26, 33.2f)) && actor.Automaton is { Engine.Installed: true },
            "Checkout should leave one Automaton with its engine fitted at the Workshop exit.");
        var target = new Vector2(26, 37);
        world.Automatons.OrderMove(actor, target);
        SafeTick(world, .5f);
        string moving = world.Serialize();
        var midway = actor.Pos;
        SafeTick(world, 5, until: () => actor.Automaton?.Move == null);
        world.Deserialize(moving);
        actor = world.Find(actor.Id)!;
        Require(actor.Pos.IsEqualApprox(midway) && actor.Automaton?.Move?.Destination == target, "The saved Automaton should resume its own movement order.");
        SafeTick(world, 5, until: () => actor.Automaton?.Move == null);
        Require(actor.Pos.IsEqualApprox(target) && world.Goals.Status(GoalId.ForbiddenSteamDiscoveries) == GoalStatus.Completed,
            "The same Automaton should reach the ordered point and complete the goal.");
    }

    private static void CheckOnlySkilledWorkersCanAssembleAndTheExitStaysClear(GameData data) {
        var world = EmptyWorld(data);
        LearnAutomatonPlans(world);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        Give(world, Automatons.FrameCasting, 2);
        Give(world, Automatons.Fittings, 2);
        Give(world, SteamEngines.Item);
        world.Workshops.StartOrder(workshop, Automatons.Project);
        StockBuiltAutomatonParts(world, workshop);
        RunUntilMorning(world);
        var ordinary = AddWorker(world, world.Player, WorkerTier.Base);
        var faster = AddWorker(world, world.Player, WorkerTier.Faster);
        world.SetDuty(ordinary, workshop, JobKind.AssembleAutomaton, true);
        world.SetDuty(faster, workshop, JobKind.AssembleAutomaton, true);
        Require(!World.HasDuty(ordinary, workshop.Id, JobKind.AssembleAutomaton) && !World.HasDuty(faster, workshop.Id, JobKind.AssembleAutomaton),
            "Base and Faster workers should be refused the assembly job.");
        var skilled = AddWorker(world, new Vector2(26, 32), WorkerTier.Skilled);
        world.SetDuty(skilled, workshop, JobKind.AssembleAutomaton, true);
        var obstruction = world.Add(ThingKind.Crate, new Vector2(26, 33));
        SafeTick(world, 65, until: () => workshop.WorkshopWork?.Step == 3);
        SafeTick(world, 4);
        Require(World.HasDuty(skilled, workshop.Id, JobKind.AssembleAutomaton) && workshop.WorkshopWork is { Step: 3, Progress: 0 }
            && world.ThingsOf(ThingKind.Automaton).Count == 0, "The Skilled worker should finish assembly and wait at the blocked exit.");
        obstruction.Pos = new Vector2(20, 34);
        SafeTick(world, 25, until: () => workshop.WorkshopWork == null);
        Require(workshop.WorkshopWork == null, $"The Skilled worker should return and clear the Workshop after moving the crate. {skilled.Status} at {skilled.Pos}.");
        var actor = world.ThingsOf(ThingKind.Automaton).Single();
        world.Add(ThingKind.Crate, actor.Pos + Vector2.Down * 1.5f);
        world.Automatons.OrderMove(actor, actor.Pos + Vector2.Down * 4);
        Require(actor.Automaton is { Engine.Installed: true, Move: null }, "The released Automaton should stop at an obstructed movement order.");
    }

    private static void CheckTheAutomatonFitsTheWorkshop() {
        var actor = new AutomatonProp();
        try {
            var bounds = ModelSteps.AllMeshes(actor.Body).Select(mesh => ModelSteps.ModelTransform(actor.Body, mesh) * mesh.Mesh.GetAabb())
                .Aggregate((left, right) => left.Merge(right));
            Require(bounds.Size.X <= 1.39f && bounds.Size.Z <= 1.69f && bounds.End.Y <= 1.49f,
                $"The Automaton and its fitted engine should fit the documented clearance. Model bounds were {bounds}.");
            Require(Automatons.Width < WorkshopSite.MaxAssemblyWidth && Automatons.Length < WorkshopSite.MaxAssemblyLength
                && Automatons.Height < WorkshopSite.MaxAssemblyHeight, "The Workshop should leave room for the whole Automaton.");
            Require(ModelSteps.Triangles(actor.Root) <= 2500, "The Automaton including its Steam engine should stay within the model ceiling.");
        } finally { actor.Root.Free(); }
    }
}
