using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static IndustrialCokeFurnaceSteps;
using static SetupSteps;
using static WorldSteps;

internal static class IndustrialCokeFurnaceChecks {
    internal static void Run(GameData data) {
        Test(CheckAPlayerCanCloseTheTapBeforeFlowAndSaveAShortPour, data);
        Test(CheckEveryShortPourKeepsTheUnpouredSteel, data);
        Test(CheckTheWorkerReturnsBothPiecesAroundTheMold, data);
        Test(CheckInterruptingTheSecondTripKeepsTheFirstPieceOnThePan, data);
        Test(CheckEachDeliveryStaysOnThePanWhenTheOperatorLeaves, data);
        Test(CheckReloadingWithSpaceHeldClosesTheTapAtTheSavedLevel, data);
        Test(CheckReleasingAPlayerClosesTheTapAndFinishesTheShortCasting, data);
        Test(CheckTheFireCoolsAndRelightsWithoutLosingSteel, data);
        Test(CheckThePotTakesAnyNumberOfBarsAndKeepsItsHeat, data);
        Test(CheckOneFireCanSupplySeveralPours, data);
        Test(CheckOnlySurplusSteelSpillsAndTheBeamStaysIntact, data);
        Test(CheckHaulerCanCollectCokeWhileTheOvenLoaderWaitsAtTheSteps, data);
        Test(CheckHaulerCannotCollectCokeThroughAnObstruction, data);
        Test(CheckFatalSpillNamesTheBurnAndLeavesARecoveryBox, data);
        Test(CheckFurnacePlacementLeavesRoomForTheMoldAndTwoCarriers, data);
        Test(CheckThePanHoldsOneWholeIngotPerSteelBar, data);
        Test(CheckTheChargeTravelsFromPanToMold, data);
        Test(CheckTheOperatorTipsTheCooledCastingOntoTheTray, data);
        Test(CheckTheBarsStaySolidUntilTheyMelt, data);
        Test(CheckEachLiftDropsWholeBarsThroughTheOpenPot, data);
        Test(CheckWalkingAwayCannotReturnFallingBarsToStock, data);
        Test(CheckTheLastPourDoesNotLightAnotherCoke, data);
        Test(CheckTheOperatorWalksAroundTheTapAndMold, data);
        Test(CheckTheWorkerWalksClearOfTheMoldDuringMelting, data);
        Test(CheckWalkingAwayClosesTheTapWithoutReplayingThePour, data);
        Test(CheckTheMoldFillsTheSameWayBeforeTheTapOverruns, data);
        Test(CheckSpilledSteelFallsIntoTheMoldBeforeOverflowing, data);
        Test(CheckSpilledSteelReachesTheGroundBeforeHeatingOldWaste, data);
        Test(CheckFurnaceFitsTheBuildingTriangleCeiling);
        Test(CheckTheTapHasAnAxleOutToTheCrank);
        Test(CheckTheSteelStaysLevelAndDropsByOneBeam);
        Test(CheckThePlayerRefillsAndPoursAHeavySteelBeamAfterReloading, data);
        Test(CheckAPlayerCanRemeltTheDefectiveCastingWithoutMoreSteelBars, data);
        Test(CheckASpillBurnsTheOperatorAndAnyoneNearbyAndLeavesSteelWaste, data);
        Test(CheckASkilledWorkerPreventsBothBurnsAndSpills, data);
        Test(CheckAHaulerMovesFinishedCokeIntoTheFurnaceAndCarriesOutSteelWaste, data);
        Test(CheckRefillingCanBurnAPlayerAndKeepsTheCharge, data);
        Test(CheckFurnaceRefillTicksAllocateNothing, data);
    }

    private static void CheckAPlayerCanCloseTheTapBeforeFlowAndSaveAShortPour(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace, bars: 9);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        SafeTick(world, .15f);
        world.CokeFurnace.Operate(furnace, CastingAction.Stop);
        Require(furnace.Casting?.Phase == CastingPhase.Molten, "A tap before steel flows should leave the pot alone.");
        Start(world, furnace, CastingAction.Pour);
        SafeTick(world, 1.5f);
        world.CokeFurnace.Operate(furnace, CastingAction.Stop);
        FinishPour(world, furnace);
        Require(furnace.Casting is { Phase: CastingPhase.Defective, Bars: 3 } && furnace.PotBars == 6 && world.Health == 100, "An early release leaves a short casting.");
        string saved = world.Serialize();
        Start(world, furnace, CastingAction.Remelt);
        ReachPour(world, furnace);
        world.Deserialize(saved);
        furnace = world.Find(furnace.Id)!;
        Start(world, furnace, CastingAction.Remelt);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        SafeTick(world, 2.45f);
        world.CokeFurnace.Operate(furnace, CastingAction.Stop);
        FinishPour(world, furnace);
        Require(furnace.PotBars == 3 && world.ThingsOf(ThingKind.SteelBeam).Count == 1 && world.Health == 100 && furnace.Inventory["steel_waste"] == 0,
            "The green zone should override any worker risk for a player.");
    }

    private static void CheckTheWorkerReturnsBothPiecesAroundTheMold(GameData data) {
        for (int turn = 0; turn < 4; turn++) {
            var world = EmptyWorld(data);
            var furnace = world.Add(ThingKind.IndustrialCokeFurnace, CokeOvenSteps.OvenSite, rotation: turn * Mathf.Pi / 2);
            furnace.PotBars = 2;
            furnace.CokeSeconds = 60;
            furnace.Heat = World.SteelHeat;
            furnace.Casting = new(CastingPhase.Defective, Bars: 4);
            var worker = AssignOperator(world, furnace, WorkerTier.Skilled);
            int passed = 0;
            bool returned = false;
            for (int tick = 0; tick < 30 * 25 && furnace.PotBars < 6; tick++) {
                world.Tick(1f / 30);
                if (furnace.Casting?.Phase != CastingPhase.Remelting) continue;
                var local = (worker.Pos - furnace.Pos).Rotated(-furnace.Rotation);
                Require(!IndustrialCokeFurnace.Blocks(furnace, worker.Pos, working: true),
                    $"The operator crossed the mold at {local} on turn {turn}.");
                if (local.X < -1.79f && local.Y is > .8f and < 1.9f) {
                    if (CastingReturn.Carrying(furnace.Progress)) passed |= furnace.Progress < CastingReturn.SecondPiece ? 1 : 2;
                    else if (furnace.Progress == CastingReturn.SecondPiece) returned = true;
                }
            }
            Require(passed == 3 && returned && furnace.PotBars == 6,
                $"The worker must carry both pieces around the mold on turn {turn}. Reached {worker.Pos - furnace.Pos} at {furnace.Progress}.");
        }
    }

    private static void CheckEachDeliveryStaysOnThePanWhenTheOperatorLeaves(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        furnace.Casting = new(CastingPhase.Defective, Bars: 4);
        furnace.PotBars = 2;
        furnace.CokeSeconds = 60;
        furnace.Heat = World.SteelHeat;
        for (int piece = 1; piece <= 2; piece++) {
            Start(world, furnace, CastingAction.Remelt);
            SafeTick(world, 2, until: () => CastingReturn.Carrying(furnace.Progress));
            Require(CastingReturn.Carrying(furnace.Progress), $"The operator should lift piece {piece}.");
            world.Player = furnace.ToWorld(CastingReturn.PanStand);
            SafeTick(world, 1.08f);
            world.CokeFurnace.Operate(furnace, CastingAction.Stop);
            Require(furnace.Progress == piece * CastingReturn.SecondPiece && furnace.Casting is { Phase: CastingPhase.Defective, SetDown: null },
                $"Piece {piece} must stay on the pan when the operator lets go.");
        }
        Start(world, furnace, CastingAction.Remelt);
        SafeTick(world, 1.35f);
        world.CokeFurnace.Operate(furnace, CastingAction.Stop);
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        SafeTick(world, 4);
        Require(furnace.PotBars == 6 && furnace.Casting?.Phase == CastingPhase.Molten, "Both pieces must finish sliding into the pot after the operator leaves.");
    }

    private static void CheckInterruptingTheSecondTripKeepsTheFirstPieceOnThePan(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        furnace.PotBars = 2;
        furnace.CokeSeconds = 60;
        furnace.Heat = World.SteelHeat;
        furnace.Casting = new(CastingPhase.Defective, Bars: 4);
        furnace.Inventory.Add("steel_bar", 6);
        Start(world, furnace, CastingAction.Remelt);
        SafeTick(world, 6, until: () => {
            if (furnace.Progress == CastingReturn.SecondPiece + CastingReturn.Lift) return true;
            if (CastingReturn.Walking(furnace.Progress)) world.Player = world.CokeFurnace.WorkSpot(furnace, CastingAction.Remelt);
            return false;
        });
        world.Player = furnace.ToWorld(new Vector2(-2.1f, 1.6f));
        world.CokeFurnace.Operate(furnace, CastingAction.Stop);
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        Require(furnace.Casting is { Phase: CastingPhase.Defective, SetDown: { } at } && at.Position == world.Player
            && furnace.Progress == CastingReturn.SecondPiece, "Resume from the piece set down beside the mold.");
        var prop = new IndustrialCokeFurnaceProp();
        try {
            prop.Motion.Show(prop, furnace, 6, 0, false);
            var pan = prop.Pan.Transform.AffineInverse() * prop.Defective.Transform * prop.Halves[0].Position;
            Require(!prop.PanBars.Visible && pan.Y is > 0 and < .02f && Mathf.Abs(pan.Z) < .25f,
                "The first half must rest on the empty pan, with fresh bars still in the bin.");
        } finally { prop.Root.Free(); }
        Start(world, furnace, CastingAction.Remelt);
        ReachPour(world, furnace);
        Require(furnace.PotBars == 6 && furnace.Inventory["steel_bar"] == 6, "The two pieces should return once without taking fresh stock.");
    }

    private static void CheckEveryShortPourKeepsTheUnpouredSteel(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, bars: 12, coke: 2);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        for (int bars = 1; bars <= 5; bars++) {
            Start(world, furnace, CastingAction.Pour);
            float last = 12;
            for (int frame = 0; frame < 420 && furnace.Casting?.Phase is (CastingPhase.Pouring or CastingPhase.Tipping); frame++) {
                world.Tick(1f / 60);
                if (frame == 40 + (bars - 1) * 20) world.CokeFurnace.Operate(furnace, CastingAction.Stop);
                float left = IndustrialCokeFurnace.Remaining(furnace, 6);
                Require(left <= last && last - left < .08f, "The pot level must only fall as the tap closes.");
                last = left;
            }
            Require(furnace.Casting is { Phase: CastingPhase.Defective } run && run.Bars == bars && furnace.PotBars == 12 - bars,
                $"A short pour should leave {bars} bars in the casting and {12 - bars} in the pot.");
            Start(world, furnace, CastingAction.Remelt);
            ReachPour(world, furnace);
            Require(furnace.PotBars == 12 && furnace.Inventory["steel_waste"] == 0, "Remelting a short cast must conserve steel.");
        }
    }

    private static void CheckReloadingWithSpaceHeldClosesTheTapAtTheSavedLevel(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, bars: 13);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        SafeTick(world, 1.5f);
        string saved = world.Serialize();
        SafeTick(world, 4);
        Require(furnace.Inventory["steel_waste"] == 1, "The original held pour should overflow.");
        world.Deserialize(saved);
        furnace = world.Find(furnace.Id)!;
        SafeTick(world, 6);
        Require(furnace.PotBars == 10 && furnace.Casting is { Phase: CastingPhase.Defective, Bars: 3 }
            && furnace.Inventory["steel_waste"] == 0 && furnace.CokeSeconds > 30 && world.Health == 100,
            "Reloading should close an open tap at the saved amount without assuming Space is still held.");
    }

    private static void CheckReleasingAPlayerClosesTheTapAndFinishesTheShortCasting(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, bars: 9);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        SafeTick(world, 1.5f);
        world.Vacate();
        world.Claim("pot-owner");
        world.Arrive("pot-owner", 42);
        SafeTick(world, 6);
        Require(furnace.Casting is { Phase: CastingPhase.Tipping, OperatorId: 0, Bars: 3 } && furnace.Progress == 0,
            "An unattended mold must wait for someone to take the lever.");
        Start(world, furnace, CastingAction.Tip);
        FinishPour(world, furnace);
        Require(furnace.Casting is { Phase: CastingPhase.Defective, Bars: 3 } && furnace.PotBars == 6,
            "Losing the operator should close the tap once and keep the rest of the pot.");
    }

    private static void CheckTheFireCoolsAndRelightsWithoutLosingSteel(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, 69.6f);
        Require(furnace.Heat > 35 && furnace.Heat < 45 && world.CokeFurnace.Blocked(furnace, CastingAction.Pour) != null,
            "Seven seconds after the fire dies the pot should be half cool and unable to pour.");
        SafeTick(world, 8);
        Require(furnace.Heat == 0, "The fire should be cold after 14 seconds without Coke.");
        furnace.Inventory.Add("coke", 1);
        SafeTick(world, 15);
        Require(furnace.Casting?.Phase == CastingPhase.Melting, "After reheating, the saved steel needs two seconds to melt again.");
        SafeTick(world, 2);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        Require(world.ThingsOf(ThingKind.SteelBeam).Count == 1, "Reheating should recover the original steel.");
    }

    private static void CheckThePotTakesAnyNumberOfBarsAndKeepsItsHeat(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, bars: 3);
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, 3);
        Require(furnace.Inventory["steel_bar"] == 0 && furnace.Inventory["coke"] == 0, "Three bars should go in and light one Coke.");
        SafeTick(world, 13.4f);
        Require(world.CokeFurnace.Status(furnace) == "Heating the pot", "Cold steel should wait for 14 seconds of heating.");
        SafeTick(world, .5f);
        Require(world.CokeFurnace.Status(furnace) == "Melting steel", "Melting should start only after the pot reaches temperature.");
        SafeTick(world, 2);
        Require(furnace.Casting?.Phase == CastingPhase.Molten && world.CokeFurnace.Blocked(furnace, CastingAction.Pour) != null,
            "Three bars stay molten but cannot fill a six-bar mold.");
        StockFurnace(world, furnace, bars: 16, coke: 1);
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, 10, 1f / 60);
        Require(furnace.PotBars == 18 && furnace.Inventory["steel_bar"] == 1 && furnace.Inventory["coke"] == 1 && furnace.Casting?.Phase == CastingPhase.Molten,
            $"Three lifts should leave 18 molten, one bar and the spare Coke. Found {furnace.PotBars}, {furnace.Inventory["steel_bar"]}, {furnace.Inventory["coke"]} and {furnace.Casting}.");
        SafeTick(world, 34);
        Require(furnace.Inventory["coke"] == 0 && furnace.Casting?.Phase == CastingPhase.Molten,
            "An occupied pot should take its next Coke after a minute without stopping.");
    }

    private static void CheckOneFireCanSupplySeveralPours(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound, cleanNext: true);
        StockFurnace(world, furnace, bars: 12, coke: 2);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        var first = world.ThingsOf(ThingKind.SteelBeam).Single();
        Require(furnace.Casting?.Phase == CastingPhase.Molten && world.CokeFurnace.Blocked(furnace, CastingAction.Pour) != null,
            "The second pour must wait for the first beam to leave the mold.");
        first.Pos += Vector2.Down * 3;
        string saved = world.Serialize();
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        SafeTick(world, 65);
        Require(world.ThingsOf(ThingKind.SteelBeam).Count == 2 && furnace.Inventory["coke"] == 1,
            "Both beams use one fire and the empty pot must leave the spare Coke.");
        world.Deserialize(saved);
        furnace = world.Find(furnace.Id)!;
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        Require(world.ThingsOf(ThingKind.SteelBeam).Count == 2 && furnace.Casting == null,
            "Reloading the remaining six bars should allow exactly one more beam.");
    }

    private static void CheckOnlySurplusSteelSpillsAndTheBeamStaysIntact(GameData data) {
        foreach (int bars in new[] { 6, 8 }) {
            var world = EmptyWorld(data);
            var furnace = Furnace(world, CastingOutcome.Spill, cleanNext: true);
            StockFurnace(world, furnace, bars);
            Start(world, furnace, CastingAction.Refill);
            ReachPour(world, furnace);
            Start(world, furnace, CastingAction.Pour);
            FinishPour(world, furnace, hold: 3);
            if (bars == 6) {
                Require(furnace.Inventory["steel_waste"] == 0 && world.Health == 100 && world.ThingsOf(ThingKind.SteelBeam).Count == 1,
                    "The last six bars cannot overflow a six-bar mold.");
                continue;
            }
            Require(furnace.Inventory["steel_waste"] == 1 && furnace.PotBars == 1 && world.Health == 72,
                "Overfilling should waste one bar, burn the operator and leave the eighth bar in the pot.");
            Require(world.ThingsOf(ThingKind.SteelBeam).Single().Pos == IndustrialCokeFurnace.OutputAt(furnace)
                && furnace.Rounds == 1 && world.CokeFurnace.NextAction(furnace) != CastingAction.Remelt,
                "The mold should release one finished beam after an overflow.");
        }
    }

    private static void CheckHaulerCanCollectCokeWhileTheOvenLoaderWaitsAtTheSteps(GameData data) {
        foreach (float rotation in new[] { 0f, Mathf.Pi }) {
            var world = EmptyWorld(data);
            CokeOvenSteps.LearnOvenPlan(world);
            var site = CokeOvenSteps.OvenSite;
            var rear = Vector2.Up.Rotated(rotation);
            var oven = PlaceBuilding(world, ThingKind.BeehiveCokeOven, site + rear * 6, rotation);
            var furnace = PlaceBuilding(world, ThingKind.IndustrialCokeFurnace, site, rotation);
            var stock = TakeEverything(world, PlaceBuilding(world, ThingKind.Chest, site + rear * 4 + Vector2.Right * 2.75f));
            stock.Inventory.Add(IndustrialCokeFurnace.SteelBar, 6);
            var stand = BeehiveCokeOven.Stand(oven);
            // At the half turn the usual waiting area is already by the steps.
            // For the unturned oven a nearby Trading post keeps the operator there.
            if (rotation == 0) PlaceBuilding(world, ThingKind.Signpost, stand + new Vector2(-1.8f, .09f));
            world.Player = stand;
            CokeOvenSteps.LoadCoal(world, oven);
            var loader = AddWorker(world, stand, WorkerTier.Skilled);
            world.SetDuty(loader, oven, JobKind.LoadCokeOven, true);
            var hauler = AddWorker(world, stock.Pos);
            world.SetDuty(hauler, furnace, JobKind.Haul, true);

            SafeTick(world, 55, until: () => furnace.Inventory[BeehiveCokeOven.Coke] == BeehiveCokeOven.CokePerBatch);
            Require(oven.Rounds == 1 && furnace.Inventory[IndustrialCokeFurnace.SteelBar] == 6
                && furnace.Inventory[BeehiveCokeOven.Coke] == BeehiveCokeOven.CokePerBatch && oven.Inventory[BeehiveCokeOven.Coke] == 0,
                $"The hauler should deliver all the oven's Coke at rotation {rotation}. {hauler.Status}, {hauler.Pos.DistanceTo(CokeOvenWindow.At(oven)):0.000} m from the bottom window.");
            Require(World.HasDuty(loader, oven.Id, JobKind.LoadCokeOven) && loader.Pos.DistanceTo(stand) < 1,
                $"The operator should stay assigned by the steps at rotation {rotation}. {loader.Pos.DistanceTo(stand):0.000} m from the steps.");
        }
    }

    private static void CheckHaulerCannotCollectCokeThroughAnObstruction(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        var oven = world.Add(ThingKind.BeehiveCokeOven, furnace.Pos + Vector2.Right * 5);
        oven.Inventory.Add(BeehiveCokeOven.Coke, BeehiveCokeOven.CokePerBatch);
        var stand = CokeOvenWindow.At(oven);
        var blockedSide = stand + Vector2.Right * .18f;
        // Put a chest across the short reach to the bottom window, leaving both ends open.
        var chest = world.Add(ThingKind.Chest, stand + new Vector2(.09f, .4475f));
        Require(world.CanStand(stand) && world.CanStand(blockedSide) && !world.CanStand(stand.Lerp(blockedSide, .5f)),
            "The short route to the bottom window should cross the chest's solid footprint.");
        var hauler = AddWorker(world, blockedSide);
        world.SetDuty(hauler, furnace, JobKind.Haul, true);
        world.Tick(1f / 60);
        Require(oven.Inventory[BeehiveCokeOven.Coke] == 3 && hauler.Bag[BeehiveCokeOven.Coke] == 0,
            "The hauler must walk around an obstruction before collecting Coke they can reach across it.");
        RemoveThings(world, t => t == chest);
        SafeTick(world, 20, until: () => furnace.Inventory[BeehiveCokeOven.Coke] == 3);
        Require(furnace.Inventory[BeehiveCokeOven.Coke] == 3, "Once the route is clear, the hauler should deliver the same Coke.");
    }

    private static void CheckFatalSpillNamesTheBurnAndLeavesARecoveryBox(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace, bars: 13);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        var messages = new List<string>();
        world.Notify += messages.Add;
        Give(world, "wood", 1);
        SetNeeds(world, health: 20);
        Start(world, furnace, CastingAction.Pour);
        for (int i = 0; i < 300 && !world.Dead; i++) world.Tick(1f / 60);
        Require(world.Dead && world.ThingsOf(ThingKind.Grave).Single().Inventory["wood"] == 1, "The victim's belongings should drop at impact.");
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        for (int i = 0; i < 60 && furnace.Casting?.Phase == CastingPhase.Pouring; i++) world.Tick(1f / 60);
        Require(world.Dead && furnace.Inventory[IndustrialCokeFurnace.Waste] == 1 && world.ThingsOf(ThingKind.Grave).Count == 1,
            "A fatal spill should leave one recovery box and one Steel waste.");
        Require(messages.Any(message => message.StartsWith("You died from burns. Your belongings are in a recovery box")),
            "The victim's respawn notice should say they died from burns.");
        world.Deserialize(world.Serialize());
        Require(world.Dead && world.ThingsOf(ThingKind.Grave).Count == 1, "Reloading should keep the respawn timer and recovery box.");
    }

    private static void CheckFurnacePlacementLeavesRoomForTheMoldAndTwoCarriers(GameData data) {
        var world = EmptyWorld(data);
        const ThingKind kind = ThingKind.IndustrialCokeFurnace;
        var at = CokeOvenSteps.OvenSite;
        Require(world.Construction.PlacementBlock(kind, at) == "This building needs its schematic.",
            "The Industrial coke furnace may not be placed before reading the Metalworking book.");
        world.Schematics.ReachTimberLimit();
        Give(world, Schematics.MetalworkingBook);
        TemporarilyDiscover(world, Schematics.MetalworkingBook);
        world.Schematics.Read(Schematics.MetalworkingBook);
        world.Player = at + Vector2.Down * 3;
        for (int turn = 0; turn < 4; turn++) {
            Give(world, data.Buildings[kind].Cost);
            var furnace = world.Construction.Build(kind, at, turn * Mathf.Pi / 2);
            Require(furnace != null, "A known furnace plan should fit on the clearing at every quarter turn.");
            var mold = IndustrialCokeFurnace.OutputAt(furnace);
            var load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
            var clearance = new CarryClearance(world, load);
            Require(clearance.Fits(new(mold, furnace.Rotation)) &&
                clearance.Between(new(mold, furnace.Rotation), new(furnace.ToWorld(new Vector2(0, 2.0f)), furnace.Rotation)),
                "The mold must leave room to lift a full beam from both ends and carry it forward.");
            Require(world.CanStandDry(IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill))
                && world.CanStandDry(IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour))
                && !world.CanStand(furnace.ToWorld(IndustrialCokeFurnace.BodyCenter)), "Both work spots should be open and the furnace itself solid.");
            Require(!world.CanStand(furnace.ToWorld(new Vector2(.46f, .58f))) && !world.CanStand(furnace.ToWorld(new Vector2(-.72f, .46f))),
                "A waiting operator must stay outside the tap shaft and loading pan.");
            Require(world.Construction.Dismantle(furnace), "The empty furnace can be taken down.");
        }
    }

    private static void CheckTheOperatorWalksAroundTheTapAndMold(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        foreach (int turn in new[] { 0, 1, 2, 3 }) {
            furnace.Rotation = turn * Mathf.Pi / 2;
            var refill = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
            var pour = IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour);
            foreach (var (from, to) in new[] { (refill, pour), (pour, refill) }) {
                var route = new List<Vector2>();
                var search = new WalkSearch(world);
                var result = search.Begin(from, to, route, true, LedgeRule.Person, wholeWalk: true);
                while (result == WalkSearch.Result.Searching) result = search.Continue(route, 256);
                Require(result == WalkSearch.Result.Found && route[^1] == to, "Both work spots should remain reachable.");
                var previous = from;
                foreach (var next in route) {
                    for (int sample = 0; sample < 30; sample++) {
                        var at = (previous.Lerp(next, sample / 30f) - furnace.Pos).Rotated(-furnace.Rotation);
                        Require(Mathf.Abs(at.X) > .97f || at.Y < -1.24f || at.Y > .85f, $"The walk should clear the pot and tap at {at}.");
                        Require(at.X is < -1.225f or > -.30f || at.Y is < -.52f or > .04f, $"The walk should clear the loading pan at {at}.");
                        Require(Mathf.Abs(at.X) > 1.69f || at.Y < .72f || at.Y > 1.37f, $"The walk should clear the mold at {at}.");
                    }
                    previous = next;
                }
            }
        }
    }

    private static void CheckTheWorkerWalksClearOfTheMoldDuringMelting(GameData data) {
        var world = EmptyWorld(data);
        var furnace = world.Add(ThingKind.IndustrialCokeFurnace, Terrain.Spawn + Vector2.Up * 3);
        StockFurnace(world, furnace);
        world.Player = furnace.Pos + Vector2.Left * 4;
        var worker = AssignOperator(world, furnace, WorkerTier.Skilled);
        bool waited = false;
        for (int frame = 0; frame < 28 * 30 && furnace.Casting?.Phase != CastingPhase.Pouring; frame++) {
            world.Tick(1f / 30);
            var at = worker.Pos - furnace.Pos;
            Require(Mathf.Abs(at.X) > 1.69f || at.Y < .72f || at.Y > 1.37f, $"The waiting worker walked through the mold at {at}.");
            waited |= furnace.Casting?.Phase == CastingPhase.Melting && worker.Pos.DistanceTo(Terrain.Spawn) <= World.WalkReach;
        }
        Require(waited && furnace.Casting?.Phase == CastingPhase.Pouring, "The worker should reach the waiting spot and come back to pour.");
    }

    private static void CheckThePanHoldsOneWholeIngotPerSteelBar(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            int charge = world.CokeFurnace.Pattern(furnace).SteelBars;
            var bars = ModelSteps.AllMeshes(prop.PanBars);
            for (int count = 1; count <= charge; count++) {
                furnace.Inventory.Add(IndustrialCokeFurnace.SteelBar, 1);
                prop.Motion.Show(prop, furnace, 6, 0, false);
                var loaded = bars.Where(bar => bar.Visible).ToArray();
                Require(prop.PanBars.Visible && loaded.Length == count, $"Steel bars on the pan should match the {count} in inventory. Found {loaded.Length}.");
                foreach (var bar in loaded) {
                    var size = (bar.Transform * bar.Mesh.GetAabb()).Size;
                    Require(bar.Mesh == IngotShape.Mesh && Mathf.IsEqualApprox(Mathf.Max(size.X, size.Z), .5f),
                        "The pan should hold the same full-length ingots as a stockpile.");
                }
            }
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheLastPourDoesNotLightAnotherCoke(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, coke: 2);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        SafeTick(world, furnace.CokeSeconds - 3.5f);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        Require(furnace.Inventory["coke"] == 1 && furnace.CokeSeconds == 0,
            "Once the last steel has left the pot the fire should go out, even while the beam is still cooling.");
    }

    private static void CheckWalkingAwayCannotReturnFallingBarsToStock(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, bars: 13);
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, 1.6f);
        Require(furnace.Inventory["steel_bar"] == 7 && furnace.PotBars == 0, "Only the falling lift should leave the slot.");
        world.Player += Vector2.Left;
        world.Tick(1f / 60);
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        SafeTick(world, 4);
        Require(furnace.Inventory["steel_bar"] == 7 && furnace.PotBars == 6 && furnace.Casting?.Phase == CastingPhase.Heating,
            "The falling ingots should land once, leaving the next lift in storage.");
    }

    private static void CheckEachLiftDropsWholeBarsThroughTheOpenPot(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, bars: 18);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            Start(world, furnace, CastingAction.Refill);
            var center = IndustrialCokeFurnaceShape.PotCenter;
            int entered = 0;
            float last = 0;
            for (int frame = 0; frame < 500 && furnace.Casting?.Phase is (CastingPhase.Refilling or CastingPhase.Dropping); frame++) {
                prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
                int landed = prop.PotIngots.Count(bar => bar.Visible);
                Require(prop.Motion.Landed + furnace.UnmeltedBars == landed, "Each clink should coincide with an ingot settling in the pot.");
                Require(landed >= entered && landed <= entered + 1, "Whole bars should land in the pot one by one.");
                if (landed > entered) {
                    var top = prop.PotIngots[entered].Position;
                    Require(top.Y >= last && top.Y < 1.516f && Mathf.Abs(top.X - center.X) < .38f,
                        "Each layer must rest inside the lining on the preceding layer.");
                    last = top.Y;
                    entered++;
                }
                world.Tick(1f / 60);
            }
            Require(entered == 18, "All three pan loads should reach the open pot.");
            SafeTick(world, 16, 1f / 60, until: () => furnace.MeltSeconds >= 1);
            prop.Motion.Show(prop, furnace, 6, 0, false);
            var heights = prop.PotIngots.Skip(12).Where(bar => bar.Visible).Select(bar => bar.Position.Y).ToArray();
            Require(prop.Pool.Visible && heights.Length >= 2 && heights.Max() - heights.Min() > .02f,
                "The hot ingots should soften at different rates while the liquid rises.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheOperatorTipsTheCooledCastingOntoTheTray(GameData data) {
        foreach (float hold in new[] { 1.5f, 2.5f, 3f }) {
            var world = EmptyWorld(data);
            var furnace = Furnace(world, CastingOutcome.Sound);
            StockFurnace(world, furnace, bars: 12);
            Start(world, furnace, CastingAction.Refill);
            ReachPour(world, furnace);
            Start(world, furnace, CastingAction.Pour);
            SafeTick(world, hold);
            world.CokeFurnace.Operate(furnace, CastingAction.Stop);
            SafeTick(world, 4, 1f / 60, until: () => furnace.Casting?.Phase == CastingPhase.Tipping);
            Require(furnace.Casting is { Phase: CastingPhase.Tipping, OperatorId: > 0 },
                "The operator must take the mold lever as part of the same pour.");
            var prop = new IndustrialCokeFurnaceProp();
            bool sound = hold >= 2.5f;
            try {
                var casting = sound ? prop.FilledMold : prop.Defective;
                var last = IndustrialCokeFurnace.MoldCenter.Y;
                bool lifted = false, saved = false;
                for (int i = 0; i < 130 && furnace.Casting?.Phase == CastingPhase.Tipping; i++) {
                    prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
                    Require(!prop.Flow.Steel.Visible && prop.CastingSteel.EmissionEnergyMultiplier == 0 && casting.Visible,
                        "The entire casting must be cold before it moves.");
                    if (hold < 2) Require(prop.Halves[0].Scale.Y < 1, "The short casting should keep its shallow section after cooling.");
                    var pin = prop.MoldLever.Transform * IndustrialCokeFurnaceProp.LinkPin;
                    Require(pin.IsEqualApprox(prop.MoldLink.Position) && prop.MoldLever.Basis.IsEqualApprox(prop.Mold.Basis),
                        "The operator's lever and mold must turn together without detaching from the link.");
                    lifted |= prop.Mold.Rotation.X > .50f;
                    Require(casting.Position.Z >= last - .004f && casting.Position.Z - last < .032f,
                        "The casting must slide continuously onto the tray.");
                    last = casting.Position.Z;
                    Require(world.ThingsOf(ThingKind.SteelBeam).Count == 0, "The casting cannot be picked up while the mold is turning.");
                    if (!saved && lifted) {
                        saved = true;
                        var previous = furnace.Casting;
                        float progress = furnace.Progress;
                        world.Deserialize(world.Serialize());
                        furnace = world.Find(furnace.Id)!;
                        Require(furnace.Casting == previous && furnace.Progress == progress, "Reloading should preserve the lever stroke.");
                    }
                    world.Tick(1f / 60);
                }
                Require(saved && Mathf.IsEqualApprox(last, IndustrialCokeFurnace.OutputCenter.Y)
                    && prop.Mold.Rotation.IsZeroApprox() && prop.FrontWall.Rotation.IsZeroApprox(),
                    "The mold should return to its seat only after the casting slides clear.");
                Require(sound ? world.ThingsOf(ThingKind.SteelBeam).Single().Pos == IndustrialCokeFurnace.OutputAt(furnace)
                    : furnace.Casting is { Phase: CastingPhase.Defective }, "The same lever must release a sound or broken casting.");
            } finally { prop.Root.Free(); }
        }
    }

    private static void CheckTheBarsStaySolidUntilTheyMelt(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, bars: 3);
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, 4);
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        var prop = new IndustrialCokeFurnaceProp();
        try {
            prop.Motion.Show(prop, furnace, 6, 0, false);
            Require(!prop.Pool.Visible && prop.PotIngots.Count(bar => bar.Visible) == 3,
                "Three fresh bars should stay solid in the cold pot after reloading.");
            float top = prop.PotIngots[0].Position.Y;
            SafeTick(world, 13.6f);
            prop.Motion.Show(prop, furnace, 6, 0, false);
            Require(prop.Pool.Visible && prop.PotIngots[0].Visible && prop.PotIngots[0].Position.Y < top,
                "The steel should rise around the sinking bars once the pot is hot.");
            ReachPour(world, furnace);
            SafeTick(world, 60);
            prop.Motion.Show(prop, furnace, 6, 0, false);
            Require(prop.Pool.Visible && !prop.PotIngots.Any(bar => bar.Visible) && furnace.Heat == 0,
                "Cooling the pot should not re-form the original ingots.");
        } finally { prop.Root.Free(); }
    }

    /// <summary>Follow the lift, the feed into the furnace, the falling stream and the handover to the carriers.</summary>
    private static void CheckTheChargeTravelsFromPanToMold(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace, coke: 2);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            prop.Motion.Show(prop, furnace, 6, 0, false);
            var dock = prop.Pan.Transform;
            Require(prop.Pan.Visible && prop.PanBars.Visible && prop.PanCoke.Visible, "The loaded pan should already rest above the pot.");
            Start(world, furnace, CastingAction.Refill);
            var previous = dock.Origin;
            float heat = 0;
            bool lifted = false, feeding = false;
            var bars = ModelSteps.AllMeshes(prop.PanBars);
            var last = bars.Select(bar => dock * bar.Position).ToArray();
            for (int frame = 0; frame < 210; frame++) {
                world.Tick(1f / 60);
                prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
                float next = prop.Heat(furnace, true, 1f / 60);
                Require(next >= heat && next - heat < .06f, "The fire should brighten gradually as melting begins.");
                heat = next;
                Require(prop.Pan.Visible && previous.DistanceTo(prop.Pan.Position) < .025f, "The pan must stay in view as it lifts, tips and returns.");
                previous = prop.Pan.Position;
                lifted |= previous.Y > dock.Origin.Y + .12f;
                int visible = 0;
                for (int i = 0; i < bars.Count; i++) {
                    var bar = bars[i];
                    if (bar.Visible) {
                        visible++;
                        var position = prop.Pan.Transform * bar.Position;
                        Require(position.DistanceTo(last[i]) < .081f, "The ingot must travel continuously from pan to pot.");
                        if (position.Y < 1.52f) Require(Mathf.Abs(position.X - IndustrialCokeFurnaceShape.PotCenter.X) < .38f,
                            "A falling bar must clear the rim.");
                        last[i] = position;
                    } else {
                        var top = prop.PotIngots[i].Position;
                        Require(prop.PotIngots[i].Visible && last[i].DistanceTo(top - Vector3.Up * .07f) < .081f,
                            "An ingot should stay in view right up to contact with the steel below.");
                    }
                }
                feeding |= visible > 0 && visible < bars.Count;
            }
            Require(feeding && heat == 1 && lifted && prop.Pan.Transform.IsEqualApprox(dock) && !prop.PanBars.Visible && !prop.PanCoke.Visible,
                "The empty pan should be back on the same guides before the operator lets go.");
            Require(furnace.Inventory[BeehiveCokeOven.Coke] == 1, "Spare Coke should stay in storage during melting.");
            ReachPour(world, furnace);
            Start(world, furnace, CastingAction.Pour);
            bool falling = false, reached = false;
            for (int frame = 0; frame < 420; frame++) {
                world.Tick(1f / 60);
                if (furnace.Casting == null) break;
                prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
                falling |= prop.Flow.Steel.Visible && !prop.FilledMold.Visible;
                reached |= prop.Flow.Steel.Visible && prop.FilledMold.Visible;
            }
            Require(falling && reached && prop.FilledMold.Visible, "Steel should travel over the lip and down to the mold before the beam fills out.");
            var beam = world.ThingsOf(ThingKind.SteelBeam).Single();
            var cast = ModelSteps.AllMeshes(prop.FilledMold).Select(part => prop.FilledMold.Transform * part.Transform * part.Mesh.GetAabb()).ToArray();
            var carried = new HeavyCarryProp(beam.Kind);
            try {
                var released = ModelSteps.AllMeshes(carried.Body).Select(part => carried.Body.Transform * part.Transform * part.Mesh.GetAabb()).ToArray();
                Require(cast.Length == released.Length && cast.Zip(released).All(pair =>
                    pair.First.Size.IsEqualApprox(pair.Second.Size) && pair.First.Position.IsEqualApprox(pair.Second.Position + IndustrialCokeFurnaceProp.Output)),
                    "The physical beam should replace the cooled casting in exactly the same pose.");
            } finally { carried.Root.Free(); }
        } finally { prop.Root.Free(); }
    }

    private static void CheckWalkingAwayClosesTheTapWithoutReplayingThePour(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            SafeTick(world, 4, 1f / 60, until: () => furnace.Progress >= .81f);
            prop.Motion.Show(prop, furnace, 6, 0, false);
            Require(prop.FilledMold.Visible && !prop.Flow.Steel.Visible, "The last drop should land while the crank is returning.");
            world.Player += Vector2.Right;
            for (int frame = 0; frame < 32; frame++) {
                world.Tick(1f / 60);
                prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
                Require(!prop.Flow.Steel.Visible, "Releasing a closed tap should never replay the pour.");
            }
            SafeTick(world, 2);
            Require(world.ThingsOf(ThingKind.SteelBeam).Count == 0 && furnace.Casting is { Phase: CastingPhase.Tipping, OperatorId: 0 },
                "No operator is present to release the beam.");
            Start(world, furnace, CastingAction.Tip);
            FinishPour(world, furnace);
            Require(prop.Crank.Rotation.IsZeroApprox() && !prop.Flow.Steel.Visible
                && world.ThingsOf(ThingKind.SteelBeam).Count == 1 && furnace.PotBars == 0,
                "Walking away after the last drop must not return the beam to the pot.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheMoldFillsTheSameWayBeforeTheTapOverruns(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        var clean = new IndustrialCokeFurnaceProp();
        var spill = new IndustrialCokeFurnaceProp();
        try {
            furnace.PotBars = 12;
            bool full = false, overflow = false;
            for (int frame = 0; frame < 180; frame++) {
                furnace.Progress = frame / 180f;
                furnace.Casting = new(CastingPhase.Pouring, 1, StopAt: .54f);
                clean.Motion.Show(clean, furnace, 6, 1f / 60, true);
                furnace.Casting = new(CastingPhase.Pouring, 1, StopAt: 1);
                spill.Motion.Show(spill, furnace, 6, 1f / 60, true);
                if (!full) {
                    Require(clean.FilledMold.Visible == spill.FilledMold.Visible && clean.FilledMold.Transform.IsEqualApprox(spill.FilledMold.Transform),
                        $"An overpour must fill the same beam as a sound pour at frame {frame}.");
                    Require(!spill.WasteOnGround.Visible, "There should be no Steel waste before the mold fills.");
                    full = clean.FilledMold.Visible && clean.FilledMold.Scale.IsEqualApprox(Vector3.One);
                }
                if (spill.WasteOnGround.Visible && furnace.Progress < .89f) {
                    Require(full && spill.FilledMold.Visible && spill.FilledMold.Scale.IsEqualApprox(Vector3.One),
                        "The steel in the full beam should remain in the mold while surplus steel runs off.");
                    overflow = true;
                }
            }
            Require(full && overflow, "The beam should fill completely before the excess lands beside the crank.");
        } finally { clean.Root.Free(); spill.Root.Free(); }
    }

    private static void CheckSpilledSteelFallsIntoTheMoldBeforeOverflowing(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace, bars: 12);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            bool inside = false, over = false, landed = false, accelerated = false;
            float previousDrop = 0, lastY = 0;
            for (int frame = 1; frame <= 290; frame++) {
                world.Tick(1f / 60);
                prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
                if (prop.Flow.Steel.Visible) {
                    var jet = prop.Flow.Jet;
                    foreach (var point in jet) Require(Mathf.Abs(point.X) < .05f, "The jet must fall straight ahead of the tap.");
                    float y = jet[^1].Y;
                    if (!inside && y > .1f && lastY > 0) {
                        float drop = lastY - y;
                        if (previousDrop > 0) {
                            Require(Mathf.Abs((drop - previousDrop) * 3600 - 9.8f) < .1f, "Falling steel should accelerate under gravity.");
                            accelerated = true;
                        }
                        previousDrop = drop;
                    }
                    lastY = y;
                    inside |= y <= .1f && jet[^1].Z is > .895f and < 1.205f;
                    foreach (var point in prop.Flow.Overflow) {
                        if (point.Z is < .89f and > .79f) {
                            Require(inside && point.Y >= .30f, "The surge must reach the mold and clear its rear rim.");
                            if (!over) Require(prop.FilledMold.Scale.IsEqualApprox(Vector3.One), "The mold should be completely full at the rim.");
                            over = true;
                        }
                        if (point.Y < .05f && point.Z is > 0 and < .7f) {
                            Require(over && Mathf.Abs(point.X - .90f) <= .08f && Mathf.Abs(point.Z - .56f) <= .05f,
                                "The overflow should land at the burn site beside the crank.");
                            landed = true;
                        }
                    }
                }
                if (furnace.Casting?.Phase == CastingPhase.Pouring)
                    Require(world.Health == (prop.Flow.HitGround ? 72 : 100), $"The burn must coincide with the first drop on the ground at frame {frame}.");
                Require(!prop.WasteOnGround.Visible || landed, "Steel waste should appear only after the overflow hits the ground.");
            }
            Require(accelerated && inside && over && landed && prop.WasteOnGround.Visible && prop.FilledMold.Visible && !prop.Defective.Visible,
                "A spill should leave Steel waste and a full casting.");
            Require(prop.SpillSteel.EmissionEnergyMultiplier > 0, "The pool should still be hot when the burn is reported.");
            for (int frame = 0; frame < 90; frame++) prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
            Require(prop.WasteOnGround.Visible && prop.SpillSteel.EmissionEnergyMultiplier == 0, "The steel should cool where it landed.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckSpilledSteelReachesTheGroundBeforeHeatingOldWaste(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace, bars: 12);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        furnace.Inventory.Add(IndustrialCokeFurnace.Waste, 1);
        Start(world, furnace, CastingAction.Pour);
        var prop = new IndustrialCokeFurnaceProp();
        try {
            SafeTick(world, 2, 1f / 60, until: () => furnace.Progress >= .36f);
            prop.Motion.Show(prop, furnace, 6, 0, false);
            Require(prop.Flow.Steel.Visible && prop.WasteOnGround.Visible && prop.SpillSteel.EmissionEnergyMultiplier == 0,
                "Old Steel waste should stay cold while the new spill is still falling.");
            SafeTick(world, 2.2f, 1f / 60, until: () => furnace.Progress >= .78f);
            prop.Motion.Show(prop, furnace, 6, 0, false);
            Require(prop.Flow.Steel.Visible && prop.SpillSteel.EmissionEnergyMultiplier == 0, "The overflow should clear the rim before heating old Steel waste.");
            SafeTick(world, 1, 1f / 60, until: () => furnace.Progress >= .89f);
            prop.Motion.Show(prop, furnace, 6, 0, false);
            Require(prop.SpillSteel.EmissionEnergyMultiplier > 0, "Fresh steel should glow when it lands.");
            world.Player += Vector2.Right;
            world.Tick(1f / 60);
            prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
            Require(prop.Flow.Steel.Visible, "Steel in flight should finish falling when the operator releases the crank.");
            for (int frame = 0; frame < 120; frame++) {
                world.Tick(1f / 60);
                prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
            }
            Require(!prop.Flow.Steel.Visible && prop.SpillSteel.EmissionEnergyMultiplier == 0 && prop.WasteOnGround.Visible
                && furnace.Inventory["steel_waste"] == 2 && furnace.PotBars == 5,
                "Walking away should finish the spill once, leave both units of Steel waste and keep five bars.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckFurnaceFitsTheBuildingTriangleCeiling() {
        var prop = new IndustrialCokeFurnaceProp();
        try {
            int triangles = ModelSteps.Triangles(prop.Root);
            Require(triangles <= 2500, $"The furnace and its work props should fit in 2500 triangles, got {triangles}.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheTapHasAnAxleOutToTheCrank() {
        var prop = new IndustrialCokeFurnaceProp();
        try {
            var parts = ModelSteps.AllMeshes(prop.Crank).Where(part => part.Visible)
                .Select(part => part.Transform * part.Mesh.GetAabb()).ToArray();
            // The axle runs along the rotation axis, so these contacts stay put through the whole pour.
            for (int cm = 0; cm <= 92; cm++) {
                var point = Vector3.Right * (cm * .01f);
                Require(parts.Any(bounds => bounds.HasPoint(point)), $"The gate should connect to the crank through its axle at {cm} cm.");
            }
        } finally { prop.Root.Free(); }
    }

    private static void CheckTheSteelStaysLevelAndDropsByOneBeam() {
        var prop = new IndustrialCokeFurnaceProp();
        try {
            var furnace = new Thing { Kind = ThingKind.IndustrialCokeFurnace, PotBars = 18, Casting = new(CastingPhase.Pouring, 1, StopAt: .54f) };
            float last = float.MaxValue;
            for (int frame = 0; frame < 288; frame++) {
                furnace.Progress = frame / 288f;
                prop.Motion.Show(prop, furnace, 6, 1f / 60, true);
                Require(prop.Pool.Visible && prop.Pool.Rotation.IsZeroApprox() && prop.Pool.Position.Y <= last,
                    $"The batch must stay level and fall as the tap opens at frame {frame}.");
                if (frame == 0) Require(Mathf.IsEqualApprox(prop.Pool.Position.Y, 1.415f), "The pot should start full.");
                last = prop.Pool.Position.Y;
            }
            Require(last is > 1.24f and < 1.25f && prop.Crank.Rotation.IsZeroApprox(), "The pot should keep two thirds of the steel with its gate shut.");
        } finally { prop.Root.Free(); }
    }

    private static void CheckThePlayerRefillsAndPoursAHeavySteelBeamAfterReloading(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        Require(!world.Had(IndustrialCokeFurnace.Beam), "The settlement should start without a Steel beam.");
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, .4f);
        world.Player += Vector2.Left;
        SafeTick(world, .4f);
        Require(furnace.Casting == null && furnace.Inventory["steel_bar"] == 6 && furnace.Inventory["coke"] == 1,
            "Walking away before finishing the refill should leave the charge in the slots.");
        Start(world, furnace, CastingAction.Refill);
        SafeTick(world, 1);
        Require(furnace.Casting is { Phase: CastingPhase.Refilling } && furnace.Inventory["coke"] == 1,
            "The operator should visibly spend time refilling before the charge goes in.");
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        Require(furnace.Casting is { Phase: CastingPhase.Refilling } && furnace.Progress > 0,
            "Restoring the local player should read the saved refill progress.");
        world.Vacate();
        world.Claim("furnace-owner");
        world.Arrive("furnace-owner", 42);
        Require(furnace.Casting == null && furnace.Inventory["steel_bar"] == 6 && furnace.Inventory["coke"] == 1,
            "Hosting a loaded save should release the old peer's refill and keep the whole charge.");
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Require(furnace.Inventory["coke"] == 0 && furnace.Inventory["steel_bar"] == 0, "Refilling should spend just one charge.");
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        var beams = world.ThingsOf(ThingKind.SteelBeam);
        Require(beams.Count == 1 && beams[0].Pos == IndustrialCokeFurnace.OutputAt(furnace) && HeavyLoad.Of(beams[0].Kind) is { Weight: 2 },
            "The mold should release a physical Steel beam that needs two ordinary carriers.");
        var beam = beams[0];
        Require(world.Had(IndustrialCokeFurnace.Beam), "The settlement should remember that it has cast a Steel beam.");
        StockFurnace(world, furnace);
        Require(world.CokeFurnace.Blocked(furnace, CastingAction.Refill) != null,
            "A new casting must wait while the previous beam still lies in front of the mold.");
        AddWorker(world, beam.Pos + Vector2.Left * 2);
        AddWorker(world, beam.Pos + Vector2.Right * 2);
        var destination = beam.Pos + Vector2.Down * 2;
        Require(world.HeavyCarry.Start(beam, destination, false), "Two workers should be able to lift the resulting beam clear of the mold.");
        SafeTick(world, 10, until: () => beam.HeavyOrderBy == 0);
        Require(beam.Pos.DistanceTo(destination) < .08f && world.CokeFurnace.Blocked(furnace, CastingAction.Refill) == null,
            "Moving that same beam clear should free the mold for the next cast.");
    }

    private static void CheckAPlayerCanRemeltTheDefectiveCastingWithoutMoreSteelBars(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Defective, cleanNext: true);
        StockFurnace(world, furnace, coke: 2);
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace, hold: 1.5f);
        Require(furnace.Casting is { Phase: CastingPhase.Defective } && world.ThingsOf(ThingKind.SteelBeam).Count == 0,
            "A short pour leaves a defective casting on the tray.");
        world.Deserialize(world.Serialize());
        furnace = world.Find(furnace.Id)!;
        Start(world, furnace, CastingAction.Remelt);
        ReachPour(world, furnace);
        Require(furnace.Inventory["coke"] == 1 && furnace.Inventory["steel_bar"] == 0, "A hot remelt should reuse the steel and leave spare Coke.");
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace);
        Require(world.ThingsOf(ThingKind.SteelBeam).Count == 1 && furnace.Inventory["steel_waste"] == 0,
            "Remelting and pouring again should make one Steel beam from the original Steel bars.");
    }

    private static void CheckASpillBurnsTheOperatorAndAnyoneNearbyAndLeavesSteelWaste(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        StockFurnace(world, furnace, bars: 13);
        var worker = AssignOperator(world, furnace, WorkerTier.Base);
        var nearAt = furnace.ToWorld(IndustrialCokeFurnace.SpillCenter) + new Vector2(.35f, .13f);
        var farAt = furnace.Pos + Vector2.Down * 4;
        world.Add(ThingKind.Signpost, nearAt - Vector2.One);
        world.Add(ThingKind.Signpost, farAt - Vector2.One);
        var near = AddWorker(world, nearAt);
        var far = AddWorker(world, farAt);
        world.Player = furnace.ToWorld(IndustrialCokeFurnace.SpillCenter) + Vector2.Down * .7f;
        WorkerSafetyIncident? seen = null;
        world.WorkerSafety.Incident += incident => seen = incident;
        SafeTick(world, 32, until: () => seen != null);
        SafeTick(world, 3, until: () => world.ThingsOf(ThingKind.SteelBeam).Count == 1);
        Require(seen?.Cue == IndustrialCokeFurnace.SpillCue && furnace.Inventory["steel_waste"] == 1
            && world.ThingsOf(ThingKind.SteelBeam).Count == 1 && furnace.PotBars == 6 && furnace.Rounds == 1,
            "The spilled bar should become Steel waste, with six in the finished beam and six still in the pot.");
        Require(worker.Health == 72 && near.Health == 72 && world.Health == 72 && far.Health == 100,
            $"Expected the operator, nearby worker and player at 72 health and the distant worker at 100. Got {worker.Health}, {near.Health}, {world.Health} and {far.Health}.");
        world.Collect(furnace);
        Require(world.Backpack["steel_waste"] == 1, "Cooled Steel waste can be removed from the furnace.");
    }

    private static void CheckAHaulerMovesFinishedCokeIntoTheFurnaceAndCarriesOutSteelWaste(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill);
        var stock = TakeEverything(world, world.Add(ThingKind.Chest, furnace.Pos + Vector2.Left * 3.5f));
        stock.Inventory.Add("steel_bar", 7);
        var oven = world.Add(ThingKind.BeehiveCokeOven, furnace.Pos + Vector2.Right * 5);
        oven.Inventory.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
        var loader = AddWorker(world, BeehiveCokeOven.Stand(oven), WorkerTier.Skilled);
        world.SetDuty(loader, oven, JobKind.LoadCokeOven, true);
        var hauler = AddWorker(world, stock.Pos);
        world.SetDuty(hauler, furnace, JobKind.Haul, true);
        Require(World.HasDuty(hauler, furnace.Id, JobKind.Haul), "A worker should accept the furnace hauling job.");
        SafeTick(world, 55, until: () => furnace.Inventory["steel_bar"] == 7 && furnace.Inventory[BeehiveCokeOven.Coke] > 0);
        Require(furnace.Inventory["steel_bar"] == 7 && furnace.Inventory[BeehiveCokeOven.Coke] == BeehiveCokeOven.CokePerBatch
            && oven.Rounds == 1 && oven.Inventory[BeehiveCokeOven.Coal] == 0,
            "A furnace hauler should bring Steel bars from storage and Coke made in the oven.");
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Start(world, furnace, CastingAction.Pour);
        FinishPour(world, furnace, hold: 3);
        SafeTick(world, 16, until: () => stock.Inventory["steel_waste"] == 1);
        Require(stock.Inventory["steel_waste"] == 1 && furnace.Inventory["steel_waste"] == 0,
            "Once it cools, the hauler should take the Steel waste to storage.");
    }

    private static void CheckASkilledWorkerPreventsBothBurnsAndSpills(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Spill, burn: true);
        StockFurnace(world, furnace, bars: 13);
        var worker = AssignOperator(world, furnace, WorkerTier.Skilled);
        bool incident = false;
        world.WorkerSafety.Incident += _ => incident = true;
        SafeTick(world, 32, until: () => world.ThingsOf(ThingKind.SteelBeam).Count > 0);
        Require(!incident && worker.Health == 100 && furnace.PotBars == 7 && furnace.Inventory["steel_waste"] == 0
            && world.ThingsOf(ThingKind.SteelBeam).Count == 1, "A Skilled operator should turn a burn and spill draw into a sound casting.");
    }

    private static void CheckFurnaceRefillTicksAllocateNothing(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound);
        StockFurnace(world, furnace);
        Start(world, furnace, CastingAction.Refill);
        AllocationChecks.Check("tick: player refilling the Industrial coke furnace", () => { world.Tick(1 / 60f); Fed(world); }, runs: 80);
        Require(furnace.Casting is { Phase: CastingPhase.Dropping } && furnace.Progress > .8f,
            "The player should have spent the measured ticks refilling.");
    }

    private static void CheckRefillingCanBurnAPlayerAndKeepsTheCharge(GameData data) {
        var world = EmptyWorld(data);
        var furnace = Furnace(world, CastingOutcome.Sound, burn: true);
        StockFurnace(world, furnace);
        WorkerSafetyIncident? seen = null;
        world.WorkerSafety.Incident += incident => seen = incident;
        Start(world, furnace, CastingAction.Refill);
        ReachPour(world, furnace);
        Require(seen?.Cue == IndustrialCokeFurnace.RefillBurnCue && world.Health == 82 && furnace.Inventory["steel_waste"] == 0,
            "The player's refill burn should report an injury while the charge still melts.");
    }
}
