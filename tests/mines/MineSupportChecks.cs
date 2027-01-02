using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static MineOreSteps;
using static MineSteelSupportSteps;
using static SetupSteps;
using static WorldSteps;

internal static class MineSupportChecks {
    public static void Run(GameData data) {
        Test(CheckBothSteelSupportHammersStrikeTheirPins);
        Test(CheckWorkersFetchSupportsAndStopAtTheSteelGoal, data);
        Test(CheckThePlayerCanBuildOneTimberSupportAtAnOpenSupportPoint, data);
        Test(CheckTheTimberSupportPlanRespectsTheTimberLimit, data);
        Test(CheckTheTimberSupportFittingCanResumeAfterReload, data);
        Test(CheckARealSteelBeamDeliveredToSupplyLetsMinersWorkSafelyPastTheLimit, data);
        Test(CheckThePlayerFitsASteelSupportFromBuildingPlansWithOneHelper, data);
        Test(CheckBuildingPlansKeepMineSupplyClearBeforeTheTimberLimit, data);
        Test(CheckSteelBeamCanReachSupplyBesideAnExistingBuilding, data);
        Test(CheckACaveInCanDestroyASteelSupportAndTheCrewCanFitAReplacement, data);
        Test(CheckAnAvailableMinerCanFitASupportWhenItsCarrierStrikes, data);
        Test(CheckTimberAndUnsupportedSectionsReportTheirOwnRisk, data);
        Test(CheckWorkersInsideEitherUnsafeSettingEarnDoubleAtDawn, data);
        Test(CheckAnUnpaidUnsafeWageBecomesTheFullStrikeDebt, data);
    }

    private static void CheckBothSteelSupportHammersStrikeTheirPins() {
        var passage = new MinePassage(Cliff.Of(ThingKind.Iron), 20);
        foreach (var skin in new[] { ActorSkin.Player, ActorSkin.Worker }) {
            var rig = new ActorRig(skin);
            var state = new ActorState();
            try {
                for (int side = -1; side <= 1; side += 2) {
                    int blows = 0;
                    bool raised = false;
                    for (int frame = 120; frame < 180; frame++) {
                        var fit = new SteelSupportFitting(passage, 20, frame / 60f);
                        var at = fit.Stand(side);
                        var yaw = ActorAnimation.Yaw(fit.Post(side) - at, 0);
                        rig.Root.Transform = new(new Basis(Vector3.Up, yaw), WorldView.To3(at));
                        SteelSupportFrame.Fit(rig, state, fit, side, 2.1f, 0);
                        if (rig.ToolShown != "steel_hammer") continue;
                        var face = rig.Root.Transform * rig.Holds(ActorRig.HammerFace);
                        var pin = SteelSupportFrame.PinAt(fit, side);
                        Require((face - pin).Dot(WorldView.To3(passage.Inward)) < .015f,
                            $"The {skin} hammer passed through the pin at frame {frame}, side {side}.");
                        if (face.DistanceTo(pin) > .3f) raised = true;
                        if (raised && face.DistanceTo(pin) < .015f) {
                            blows++;
                            raised = false;
                        }
                    }
                    Require(blows == 2, $"The {skin} hammer must make two contacts on side {side}, saw {blows}.");
                }
            } finally { rig.Root.Free(); }
        }
    }

    private static void CheckTheTimberSupportPlanRespectsTheTimberLimit(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        MineCaveInSteps.SetCaveInRolls(world);
        Give(world, "steel_pick");
        Give(world, "wood", 2);
        world.Player = Mines.Door(mine);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        ExcavateAndCollectStone(world, mine, 68);
        var passage = new MinePassage(mine);
        world.Player = passage.At(19.4f, .9f);
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);
        var support = passage.At(19.8f);
        Require(world.Construction.PlacementBlock(ThingKind.TimberSupport, support) == MineSupports.NeedsSteel,
            "the 20 m snap point must explain why safe work requires steel");
        world.Construction.Build(ThingKind.TimberSupport, support);
        Require(mine.MineTimberSupports == 0 && world.Backpack["wood"] == 2, "safe work must refuse timber at 20 m without spending Wood");
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        world.Construction.Build(ThingKind.TimberSupport, support);
        Work(world, 3, () => mine.MineTimberSupports != 0);
        Require(mine.MineTimberSupports == 0b1000 && world.Backpack["wood"] == 1, "the timber-limit override must permit the 20 m timber support");
    }

    private static void CheckThePlayerCanBuildOneTimberSupportAtAnOpenSupportPoint(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        Give(world, "steel_pick");
        for (int i = 0; i < 8; i++) ExcavateLayer(world, mine);
        const ThingKind timber = ThingKind.TimberSupport;
        Require(world.Data.Buildings.ContainsKey(timber), "Building plans must offer a Timber support.");
        var passage = new MinePassage(mine);
        world.Player = passage.At(4.4f, .9f);
        Give(world, "wood", 2);
        var aim = passage.At(4.55f, .6f);
        Require(world.Construction.Snap(timber, aim).DistanceTo(passage.At(4.82f)) < .001f,
            "the plan must snap to the first timber frame from a nearby spot");
        world.Construction.Build(timber, passage.At(3.2f));
        Require(mine.MineTimberSupports == 0 && world.Backpack["wood"] == 2, "a build away from a support point must leave Wood in the backpack");
        world.Construction.Build(timber, aim);
        Require(world.Me.TimberFitting is { MineId: var id, Depth: 5 } && id == mine.Id && mine.MineTimberSupports == 0 && world.Backpack["wood"] == 2,
            "starting the animation must leave the frame unfinished and the Wood in the backpack");
        Work(world, .35f);
        var midFit = world.Serialize();
        world.Player = passage.At(3.2f);
        Work(world, .3f);
        Require(world.Me.TimberFitting == null && mine.MineTimberSupports == 0 && world.Backpack["wood"] == 2,
            "walking away during fitting must leave the support unfinished and the Wood unspent");

        world.Deserialize(midFit);
        mine = world.Find(mine.Id)!;
        Require(world.Me.TimberFitting is { Depth: 5, Seconds: > 0 } && mine.MineTimberSupports == 0,
            "a save made during fitting must preserve the same animation and unfinished support");
        world.Construction.Build(timber, aim);
        Work(world, 3, () => mine.MineTimberSupports != 0);
        world.Construction.Build(timber, aim);
        Require(mine.MineTimberSupports == 1 && world.Backpack["wood"] == 1 && mine.Inventory["wood"] == 0,
            "the player must fit the 5 m support exactly once, spending a single Wood from the backpack");
        ExcavateLayer(world, mine);
        var restored = EmptyWorld(data);
        restored.Deserialize(world.Serialize());
        Require(restored.Find(mine.Id) is { MineTimberSupports: 1 } loaded && new MinePassage(loaded).OpenLength == 5.25f,
            "the manually fitted support and the section it opens must survive a reload");
    }

    private static void CheckTheTimberSupportFittingCanResumeAfterReload(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = AddWorker(world, Mines.Door(mine));
        miner.Tool = "steel_pick";
        world.SetDuty(miner, mine, JobKind.Mine, true);
        Give(world, "wood");
        Require(world.Mines.Supply(mine, "wood", 1) == 1, "the miner needs one piece of Wood in Supply");
        Work(world, 30, () => miner.WorkState == WorkerWorkState.Hammering);
        Require(miner.WorkState == WorkerWorkState.Hammering && new MinePassage(mine).OpenLength == 5
            && mine.MineTimberSupports == 0 && miner.Bag["wood"] == 1,
            "the miner must visibly fit the post before spending the Wood and opening the section");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        var restored = loaded.Find(mine.Id)!;
        var worker = loaded.Workers.Single();
        Work(loaded, 4, () => MineSupports.HasTimber(restored, 5));
        Require(MineSupports.HasTimber(restored, 5) && worker.Bag["wood"] == 0 && restored.Inventory["wood"] == 0
            && new MinePassage(restored).OpenLength == 5,
            "the restored miner must finish fitting the same support exactly once before continuing");
        Work(loaded, 4, () => new MinePassage(restored).OpenLength > 5);
        Require(new MinePassage(restored).OpenLength > 5, "the miner must resume excavation once the support is seated");
    }

    private static void CheckWorkersFetchSupportsAndStopAtTheSteelGoal(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var passage = new MinePassage(mine);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, passage.At(-3.5f, 2.5f)));
        var worker = AddWorker(world, passage.Door);
        worker.Tool = "steel_pick";
        world.SetDuty(worker, mine, JobKind.Mine, true);
        Work(world, 30, () => worker.Status == MineSupports.NeedsTimber);
        Require(new MinePassage(mine).OpenLength == 5 && worker.Status == MineSupports.NeedsTimber,
            "the crew must start safely and stop at 5 m with Supply empty");
        Require(world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Hidden && !world.Construction.PlanKnown(ThingKind.SteelSupport),
            "the first timber stop must leave the steel goal and plan hidden");
        Give(world, "stone", 1);
        Require(world.Transfer(world.Backpack, mine.Inventory, "stone", 1) == 0 && mine.Inventory["stone"] == 0,
            "generic inventory moves must respect the open mine's dedicated Supply slot");
        Give(world, "wood", 1);
        Require(world.Mines.Supply(mine, "wood", 1) == 1, "the player must be able to stock Supply by hand");
        Work(world, 12, () => worker.Bag["wood"] == 1);
        Require(worker.Bag["wood"] == 1 && mine.Inventory["wood"] == 0, "the worker must collect the wood from Supply before fitting");
        chest.Inventory.Add("wood", 2);
        var hauler = AddWorker(world, chest.Pos);
        world.SetDuty(hauler, mine, JobKind.Haul, true);
        Work(world, 200, () => new MinePassage(mine).OpenLength >= 20);
        Require(new MinePassage(mine).OpenLength == 20 && chest.Inventory["wood"] == 0 && mine.MineTimberSupports == 0b111,
            $"the crew must fit at 5, 10 and 15 m using hauled wood, then reach 20 m. {worker.Status} / {hauler.Status}");
        Work(world, 8);
        Require(new MinePassage(mine).OpenLength == 20 && world.Mines.SupportBlock(mine) == MineSupports.NeedsSteel,
            "work safely must stop at the timber limit");
        Require(world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active &&
            world.Goals.Status(GoalId.Metalworking) == GoalStatus.Active && world.Construction.PlanKnown(ThingKind.SteelSupport),
            "the steel support plan, goal and book must appear together");
        Give(world, "wood", 1);
        Require(world.Mines.Supply(mine, "wood", 1) == 1, "Supply can take timber for digging past the timber limit");
        var sections = new List<MineSection>();
        world.Mines.SectionOpened += (_, section, _) => sections.Add(section);
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        Work(world, 40, () => new MinePassage(mine).OpenLength > 20);
        Require(sections.SequenceEqual([new MineSection(20, .05f)]) && mine.MineTimberSupports == 0b1111,
            "digging past 20 m must fit timber at the next support point and give the new section one 5% chance");
        Give(world, "wood", 1);
        Require(world.Mines.Supply(mine, "wood", 1) == 1, "Supply should hold Wood for the remaining support");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Find(mine.Id) is { MineTimberSupports: 0b1111, MineSafety: MineSafety.DigPastTimberLimit } restored &&
            restored.Inventory["wood"] == 1, "loading must keep timber supports, Supply and the setting used to advance past the limit");
    }

    private static void CheckARealSteelBeamDeliveredToSupplyLetsMinersWorkSafelyPastTheLimit(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = MineCaveInSteps.AddMinerWithTimber(world, mine, 3);
        int firstFitted = 0;
        world.Mines.Steel.FirstSupportFitted += (_, _) => firstFitted++;
        Work(world, 340, () => MinePassage.Length(mine) == 20);
        Require(world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Active, $"the mine must reach its steel support stop. {MinePassage.Length(mine)} m · {miner.Status}");
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        ProgressionSteps.BuyOne(world, post, Schematics.MetalworkingBook);
        world.Schematics.Read(Schematics.MetalworkingBook);
        Require(world.Construction.PlanKnown(ThingKind.IndustrialCokeFurnace) && world.Construction.PlanKnown(ThingKind.BeehiveCokeOven),
            "one delivered book must teach both Coke buildings");

        var passage = new MinePassage(mine);
        var furnace = world.Add(ThingKind.IndustrialCokeFurnace, passage.At(-9));
        IndustrialCokeFurnaceSteps.StockFurnace(world, furnace);
        IndustrialCokeFurnaceSteps.AssignOperator(world, furnace, WorkerTier.Skilled);
        Work(world, 120, () => world.ThingsOf(ThingKind.SteelBeam).Count == 1);
        Require(world.ThingsOf(ThingKind.SteelBeam).Count == 1, "the Skilled operator must cast a real beam");
        var beam = world.ThingsOf(ThingKind.SteelBeam)[0];
        DeliverSteelBeam(world, mine, beam);
        Work(world, 90, () => beam.HeavyCarried && passage.Depth(beam.Pos) > -2.5f);
        Require(beam.HeavyCarried && passage.Depth(beam.Pos) is > -2.5f and < 0 && firstFitted == 0,
            "the crew must carry the beam off Supply and toward the portal before it can fit the support");
        world.Deserialize(world.Serialize());
        mine = world.Find(mine.Id)!;
        Work(world, 135, () => MinePassage.Length(mine) > 20);
        Require(MinePassage.Length(mine) > 20 && mine.MineSafety == MineSafety.WorkSafely &&
            world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed && firstFitted == 1
            && world.ThingsOf(ThingKind.SteelBeam).Count == 0,
            $"the crew must fit the delivered beam and safely advance past the timber limit. {miner.Status}");
        string save = world.Serialize();
        world.Deserialize(save);
        mine = world.Find(mine.Id)!;
        Require(mine.MineSteelSupports == 8 && world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed && firstFitted == 1,
            "loading must restore the fitted beam and its milestone without emitting another event");
        Require(world.MapDiscovery.Of(ThingKind.SteelSupport.Id()) == MapState.Made,
            "the Recipe map should remember that the settlement has fitted a Steel support");
    }

    private static void CheckThePlayerFitsASteelSupportFromBuildingPlansWithOneHelper(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var worker = MineCaveInSteps.AddMinerWithTimber(world, mine, 3);
        Work(world, 340, () => MinePassage.Length(mine) == 20);
        Require(MinePassage.Length(mine) == 20, "the mine must reach the first steel support point");
        world.SetDuty(worker, mine, JobKind.Mine, false);
        var passage = new MinePassage(mine);
        var aim = passage.At(19.8f, .4f);
        worker.Pos = passage.Door;
        world.Player = passage.At(18.9f);
        Give(world, "steel_pick");
        Require(world.Construction.PlacementBlock(ThingKind.SteelSupport, aim) == "Bring a Steel beam to Supply first.",
            "the plan must require a physical Steel beam");
        var beam = world.Add(ThingKind.SteelBeam, passage.At(-3.7f), 1, passage.Inward.Angle());
        world.Construction.Build(ThingKind.SteelSupport, aim);
        Require(world.Me.HeavyCarryId == beam.Id && worker.HeavyCarryId == beam.Id && !MineSupports.HasSteel(mine, 20),
            "placing the plan must claim that beam for the player and one worker before fitting");
        int strikes = 0;
        world.Sound += (cue, at) => {
            if (cue == "anvil_work" && passage.Depth(at) > 19) strikes++;
        };
        Work(world, 90, () => strikes > 0);
        Require(beam.HeavyCarried && beam.Progress > 0 && !MineSupports.HasSteel(mine, 20) &&
            passage.Depth(world.Player) > 19 && passage.Depth(worker.Pos) > 19 && passage.Across(world.Player) * passage.Across(worker.Pos) < 0,
            "the player and helper must stand at opposite posts and hammer them before the beam is spent");
        string interrupted = world.Serialize();
        Work(world, 2, () => world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed);
        Require(strikes == 4 && mine.MineSteelSupports == 8 && world.Find(beam.Id) == null && world.Me.HeavyCarryId == 0,
            "the player and helper must seat the beam and finish the goal");
        ExcavateLayer(world, mine);
        Require(MinePassage.Length(mine) == 20.25f, "the player can dig safely past the new steel support");

        world.Deserialize(interrupted);
        mine = world.Find(mine.Id)!;
        beam = world.Find(beam.Id)!;
        Require(beam.Progress == 0 && !beam.HeavyCarried && mine.MineFittingBeam == 0 && !MineSupports.HasSteel(mine, 20),
            "reloading during hammering must leave the original beam loose and both posts unfinished");
        world.Construction.Build(ThingKind.SteelSupport, aim);
        Work(world, 30, () => MineSupports.HasSteel(mine, 20));
        Require(MineSupports.HasSteel(mine, 20) && world.Find(beam.Id) == null,
            "the player and helper must be able to pick up that beam and complete the interrupted support");
    }

    private static void CheckBuildingPlansKeepMineSupplyClearBeforeTheTimberLimit(GameData data) {
        var world = FundedWorld(data);
        var mine = MarkMine(world);
        var passage = new MinePassage(mine);
        var blocked = passage.At(-3.7f).Round();
        var open = passage.At(-3.7f, 2.3f).Round();
        world.Player = passage.At(-6f, 1f);
        Give(world, data.Buildings[ThingKind.Furnace].Cost);
        Require(world.Construction.PlacementBlock(ThingKind.Furnace, blocked) == "Leave the mine’s Supply approach clear."
            && world.Construction.Build(ThingKind.Furnace, blocked) == null,
            "preview and placement must keep the marked mine's future carrying space clear");
        Require(world.Construction.PlacementBlock(ThingKind.Furnace, open) == null
            && world.Construction.Build(ThingKind.Furnace, open) != null,
            "a building alongside the approach must still be legal");
    }

    private static void CheckSteelBeamCanReachSupplyBesideAnExistingBuilding(GameData data) {
        var world = FundedWorld(data);
        var passage = new MinePassage(Cliff.Of(ThingKind.Iron), MinePassage.StarterLength);
        var blocked = passage.At(-3.7f).Round();
        world.Player = passage.At(-5.5f, .7f);
        Give(world, data.Buildings[ThingKind.Furnace].Cost);
        var building = world.Construction.Build(ThingKind.Furnace, blocked);
        Require(building != null, $"The fixture must place a legal Stone furnace. {world.Construction.PlacementBlock(ThingKind.Furnace, blocked)}");
        var mine = OpenIronMine(world);
        var miner = MineCaveInSteps.AddMinerWithTimber(world, mine, 3);
        Work(world, 340, () => MinePassage.Length(mine) == 20);
        Require(MinePassage.Length(mine) == 20 && world.CanStand(passage.Door),
            "the existing building must leave the mine walkable and let the crew reach 20 m");
        int buildingId = building!.Id;
        world.Deserialize(world.Serialize());
        mine = world.Find(mine.Id)!;
        miner = world.Workers.Single();
        Require(world.Find(buildingId) is { Kind: ThingKind.Furnace } restored && restored.Pos == blocked,
            "loading a layout with an occupied Supply spot must retain the Stone furnace");
        world.SetDuty(miner, mine, JobKind.Mine, false);
        miner.Pos = passage.At(-6f, -.4f);
        AddWorker(world, passage.At(-6f, .4f));
        var beam = world.Add(ThingKind.SteelBeam, passage.At(-6.6f, 1f), 1, passage.Inward.Angle());
        DeliverSteelBeam(world, mine, beam);
        Require(world.Find(buildingId)?.Pos == blocked, "delivering the beam must leave the Stone furnace in place");
        var drop = beam.Pos;
        world.Deserialize(world.Serialize());
        mine = world.Find(mine.Id)!;
        beam = world.Find(beam.Id)!;
        Require(beam.Pos == drop && world.Mines.Steel.Supplied(mine) == 1,
            "loading must recognize the beam at the same alternate Supply spot");
        world.Player = passage.At(18.8f);
        world.Construction.Build(ThingKind.SteelSupport, passage.At(19.8f));
        Require(world.Me.HeavyCarryId == beam.Id && world.Workers.Count(w => w.HeavyCarryId == beam.Id) == 1,
            "the player and one helper must pick up the staged beam");
        Work(world, 90, () => world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed);
        Require(world.Goals.Status(GoalId.SteelSupports) == GoalStatus.Completed && world.Find(beam.Id) == null,
            "the staged beam must reach and support the face");
    }

    private static void CheckACaveInCanDestroyASteelSupportAndTheCrewCanFitAReplacement(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var miner = MineCaveInSteps.AddMinerWithTimber(world, mine, 3);
        Work(world, 340, () => MinePassage.Length(mine) == 20);
        var passage = new MinePassage(mine);
        var helper = AddWorker(world, passage.Door);
        var beam = world.Add(ThingKind.SteelBeam, passage.At(-3.7f), 1, passage.Inward.Angle());
        int milestones = 0;
        world.Mines.Steel.FirstSupportFitted += (_, _) => milestones++;
        Work(world, 230, () => MinePassage.Length(mine) == 25);
        Require(MinePassage.Length(mine) == 25 && world.Find(beam.Id) == null && mine.MineSteelSupports == 8,
            $"the first beam must hold the passage up to the next support point. {MinePassage.Length(mine)} m · {miner.Status}");
        world.Player = passage.Door;
        Require(world.Transfer(mine.Output!, world.Backpack, "stone", 1) == 1, "make room for the first piece in the unsupported section");
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        MineCaveInSteps.SetCaveInRolls(world, 0);
        Give(world, "steel_pick");
        miner.Pos = passage.At(24.18f);
        WorkMineFace(world, mine);
        Require(mine.MineRubble > 0 && mine.MineSteelSupports == 0 && mine.MineSafety == MineSafety.WorkSafely
            && MinePassage.Length(mine) == 17.5f && !world.Workers.Contains(miner),
            "the roof must destroy the 20 m steel support, kill the miner and retreat halfway toward the standing 15 m timber");
        AddWorker(world, passage.Door);
        Give(world, "steel_shovel");
        for (int layer = 0; layer < 10; layer++) WorkMineFace(world, mine);
        Require(world.Mines.SupportBlock(mine) == MineSupports.NeedsSteel, "the shovel must stop for a replacement steel support");
        world.Player = passage.Door;
        var replacement = world.Add(ThingKind.SteelBeam, passage.At(-3.7f), 1, passage.Inward.Angle());
        world.SetDuty(helper, mine, JobKind.Mine, true);
        Work(world, 135, () => mine.MineSteelSupports != 0);
        Require(mine.MineSteelSupports == 8 && milestones == 1 && world.Find(replacement.Id) == null,
            "the crew must fit a new beam without repeating the first support event");
        WorkMineFace(world, mine);
        Require(MinePassage.Length(mine) > 20 && mine.MineRubble > 0, "the fitted replacement must let the player clear the next layer safely");
    }

    private static void CheckAnAvailableMinerCanFitASupportWhenItsCarrierStrikes(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        var carrier = AddWorker(world, Mines.Door(mine));
        carrier.Tool = "steel_pick";
        world.SetDuty(carrier, mine, JobKind.Mine, true);
        Give(world, "wood", 2);
        Require(world.Mines.Supply(mine, "wood", 2) == 2, "Supply must have enough Wood for both miners");
        Work(world, 40, () => carrier.Bag["wood"] == 1);
        Require(carrier.Bag["wood"] == 1 && mine.Inventory["wood"] == 1,
            "the first miner must be carrying a support with another still in Supply");
        carrier.WageDebt = carrier.Wage;
        var miner = AddWorker(world, Mines.Door(mine));
        miner.Tool = "steel_pick";
        world.SetDuty(miner, mine, JobKind.Mine, true);
        Work(world, 20, () => new MinePassage(mine).OpenLength > 5);
        Require(new MinePassage(mine).OpenLength > 5 && carrier.Bag["wood"] == 1 && mine.Inventory["wood"] == 0,
            "the available miner must fit the next support from Supply and advance while the original carrier is on strike");
    }

    private static void CheckTimberAndUnsupportedSectionsReportTheirOwnRisk(GameData data) {
        var world = FundedWorld(data);
        var mine = OpenIronMine(world);
        Give(world, "steel_pick");
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        for (int i = 0; i < 8; i++) ExcavateLayer(world, mine);
        Require(world.Mines.SupportBlock(mine) == MineSupports.NeedsTimber, "digging past the timber limit still requires timber");
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        var risks = new List<MineSection>();
        MineCaveInSteps.SetCaveInRolls(world);
        world.Mines.SectionOpened += (_, section, _) => risks.Add(section);
        for (int i = 0; i < 22; i++) ExcavateLayer(world, mine);
        Require(risks.SequenceEqual([new MineSection(5, .30f), new MineSection(10, .30f)]) && mine.MineTimberSupports == 0,
            "the unsupported setting must report 30% once per section and install no timber");
        string saved = world.Serialize();
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);
        Require(world.Mines.SupportBlock(mine) == MineSupports.NeedsTimber, "returning to Work safely must stop at earlier missing supports");
        world.Deserialize(saved);
        mine = world.Find(mine.Id)!;
        Require(mine.MineSafety == MineSafety.DigWithoutSupports, "loading must restore the saved safety setting");
        risks.Clear();
        ExcavateLayer(world, mine);
        Require(risks.Count == 0, "resuming a partly excavated section must not issue a second risk");
    }

    private static void CheckWorkersInsideEitherUnsafeSettingEarnDoubleAtDawn(GameData data) {
        var world = FundedWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        var first = world.Hire(post, WorkerTier.Skilled)!;
        var second = world.Hire(post, WorkerTier.Motivated)!;
        var outside = world.Hire(post, WorkerTier.Base)!;
        // A worker from an earlier hire keeps the rate on their contract.
        second.Wage = 27;
        post.Wages!.Add(Inventory.Coins, 40);
        var mine = OpenIronMine(world);
        var passage = new MinePassage(mine);
        first.Passage = second.Passage = outside.Passage = Passage.None;
        first.Pos = passage.At(1);
        second.Pos = passage.At(-2);
        outside.Pos = passage.At(-3);
        world.Mines.SetSafety(mine, MineSafety.DigPastTimberLimit);
        first.Pos = passage.At(-4);
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        second.Pos = passage.At(1);
        Work(world, .25f);
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);
        Require(first.WageDue == 100 && second.WageDue == 54 && outside.WageDue == 18,
            "both unsafe settings must double the whole wage for any worker inside, with no premium outside");
        int due = world.DailyWages;
        int coins = world.Coins;
        string saved = world.Serialize();
        world.PayWages();
        world.Deserialize(saved);
        Require(world.DailyWages == due, "loading must restore the whole day's premium even after Work safely is restored");
        RunUntilDawn(world);
        Require(world.WageCoins == 0 && world.Coins == coins - (due - 40) && world.Profits[^1] == -due && world.DailyWages == 95,
            "at dawn, charge the premium once from the bank then the backpack, and count it in the day's profit");
    }

    private static void CheckAnUnpaidUnsafeWageBecomesTheFullStrikeDebt(GameData data) {
        var world = EmptyWorld(data);
        var mine = OpenIronMine(world);
        var worker = AddWorker(world, new MinePassage(mine).At(1));
        world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        world.Mines.SetSafety(mine, MineSafety.WorkSafely);
        world.PayWages();
        Require(worker.WageDebt == 2 * worker.Wage && worker.WageDue == worker.Wage,
            "a worker who is unpaid at dawn must strike for twice their full wage after unsafe work");
        world.PayWages();
        Require(worker.WageDebt == 2 * worker.Wage, "the strike must stop further charges");
    }
}
