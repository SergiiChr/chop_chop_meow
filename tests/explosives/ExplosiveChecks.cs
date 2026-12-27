using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static ExplosiveSteps;
using static SetupSteps;
using static WorldSteps;

/// <summary>Making an explosive charge, putting it down, lighting it and what its blast does.</summary>
public static class ExplosiveChecks {
    private static readonly Vector2 Site = Terrain.Spawn + new Vector2(12, 0);
    /// <summary>A spot well outside the blast of a charge at <see cref="Site"/>.</summary>
    private static readonly Vector2 Shelter = Site + new Vector2(0, 12);

    public static void Run(GameData data) {
        Test(CheckBlackPowderIsGroundWithAMortarAndTheChargeMadeByHand, data);
        Test(CheckBlackPowderHandBatchesRefundWhatWasPaidAcrossSaves, data);
        Test(CheckAnOldBenchBatchFinishesAndWaitingBatchesNeedSulfur, data);
        Test(CheckAChargeIsPutDownAndPickedUp, data);
        Test(CheckAFuseIsStruckAlightWithoutATorch, data);
        Test(CheckALitChargeCannotBePickedUpAndGoesOffAfterTenSeconds, data);
        Test(CheckABurningFuseComesBackFromASave, data);
        Test(CheckTheBlastTearsAPlayerApartWithEverythingTheyCarry, data);
        Test(CheckAPlayerJustOutsideFiveMetresLives, data);
        Test(CheckTheBlastKillsAWorkerInReach, data);
        Test(CheckTheBlastKillsAWolfInReachAndLeavesNoCarcass, data);
        Test(CheckTheBlastDestroysBuildingsWithWhatTheyHold, data);
        Test(CheckTheBlastFellsTreesBreaksRocksAndClearsPlants, data);
        Test(CheckABlastCannotOpenAWayThroughTheMountain, data);
        Test(CheckOneBlastSetsOffAnotherChargeInReach, data);
        Test(CheckAChargeGoesOffInTheCaves, data);
        Test(CheckTheBlastSinksABoatWithItsRower, data);
        Test(CheckTheRecipeMapHidesTheChargeUntilSaltpeterIsSeen, data);
        Test(CheckABlastAtADensMouthBringsItDownForGood, data);
        Test(CheckABlastKeepsTheUsedDepartureAfterTheDenHasOpened, data);
        Test(CheckAChargeInADensCrawlBuriesItsWolf, data);
        Test(CheckAFallingCrawlPutsOutWhoeverIsInIt, data);
        Test(CheckABrokenRockIsToldToEveryWindow, data);
    }

    private static void CheckBlackPowderIsGroundWithAMortarAndTheChargeMadeByHand(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "coal", 5); Give(world, Saltpeter.Item, 5); Give(world, "tin_can"); Give(world, "nettle_rope");
        Require(!world.CanCraft(Explosives.Powder), "black powder should not be made by hand without a mortar");
        Give(world, "mortar");
        Require(!world.CanCraft(Explosives.Powder), "the in-game Black powder recipe should require Sulfur");
        Give(world, SulfurDeposit.Item, 5);
        PlayerSteps.CraftByHand(world, Explosives.Powder, 5);
        Require(world.Backpack[Explosives.Powder] == 5 && world.Backpack["coal"] == 0 && world.Backpack[Saltpeter.Item] == 0 && world.Backpack[SulfurDeposit.Item] == 0,
            $"five batches should consume all five in-game units of each ingredient, but made {world.Backpack[Explosives.Powder]} Black powder");
        PlayerSteps.CraftByHand(world, Explosives.Item, 1);
        Require(world.Backpack[Explosives.Item] == 1 && world.Backpack[Explosives.Powder] == 0 && world.Backpack["tin_can"] == 0 && world.Backpack["nettle_rope"] == 0,
            "a tin can, a nettle rope and five black powder should make one explosive charge by hand");
        var bench = data.Recipes[Explosives.Item];
        Require(bench.Station == ThingKind.Bench && bench.Tool == "" && data.Recipes[Explosives.Powder] is { Station: ThingKind.Bench, Tool: "mortar" },
            "both should also be made at a crafting bench, the powder with a mortar and the charge with no tool");
    }

    private static void CheckBlackPowderHandBatchesRefundWhatWasPaidAcrossSaves(GameData data) {
        string powder = Explosives.Powder, sulfur = SulfurDeposit.Item;
        var earlier = EmptyWorld(BeforeBlackPowderNeededSulfur());
        Give(earlier, "coal", 4); Give(earlier, Saltpeter.Item, 4); Give(earlier, "mortar");
        Require(earlier.Craft(powder, 4), "the earlier recipe should let the player pay for four batches without Sulfur");
        SafeTick(earlier, 3);
        Require(earlier.Making == powder && earlier.CraftTime > 0 && earlier.Waiting(null, powder) == 3,
            "the earlier save should contain one active batch and three waiting");

        var world = EmptyWorld(data);
        world.Deserialize(earlier.Serialize());
        Require(world.Making == powder && world.CraftTime == earlier.CraftTime, "loading should preserve the batch in progress");
        world.CancelCraft(powder, 2);
        Require(world.Backpack["coal"] == 2 && world.Backpack[Saltpeter.Item] == 2 && world.Backpack[sulfur] == 0
            && world.Waiting(null, powder) == 1, "canceling two old batches should refund only what was paid and keep one waiting");

        Give(world, sulfur, 2);
        Require(world.Craft(powder, 2) && world.Backpack[sulfur] == 0 && world.Waiting(null, powder) == 3,
            "the two new batches should pay for Sulfur and wait behind the earlier batch");
        world.Deserialize(world.Serialize());
        world.CancelCraft(powder);
        Require(world.Backpack[sulfur] == 1 && world.Waiting(null, powder) == 2,
            "after another load, canceling the newest batch should return its Sulfur");
        SafeTick(world, 10, until: () => world.Backpack[powder] == 1 && world.Making == powder && world.Waiting(null, powder) == 1);
        Require(world.Backpack[powder] == 1 && world.Making == powder && world.Waiting(null, powder) == 1,
            "the saved active batch should finish and the earliest waiting batch should start");
        world.CancelCraft(powder);
        Require(world.Backpack["coal"] == 2 && world.Backpack[Saltpeter.Item] == 2 && world.Backpack[sulfur] == 2,
            "starting the earlier batch should preserve the Sulfur paid by the last waiting batch");
        SafeTick(world, 11);
        Require(world.Backpack[powder] == 2 && world.Making == "" && world.Waiting(null, powder) == 0,
            "the two uncanceled batches from the earlier recipe should finish exactly once");
    }

    private static void CheckAnOldBenchBatchFinishesAndWaitingBatchesNeedSulfur(GameData data) {
        string powder = Explosives.Powder, sulfur = SulfurDeposit.Item;
        var earlier = EmptyWorld(BeforeBlackPowderNeededSulfur());
        earlier.Player = Terrain.Spawn;
        var bench = earlier.Add(ThingKind.Bench, earlier.Player + Vector2.Right);
        Give(earlier, "coal", 3); Give(earlier, Saltpeter.Item, 3); Give(earlier, "mortar");
        earlier.QueueBatch(bench, powder, 3);
        SafeTick(earlier, 1);
        Require(bench.Processing && bench.Progress > 0 && earlier.Waiting(bench, powder) == 2,
            "the earlier bench save should contain one active batch and two waiting orders");

        var world = EmptyWorld(data);
        world.Deserialize(earlier.Serialize());
        var restored = world.Find(bench.Id)!;
        Require(restored.Processing && restored.Progress == bench.Progress, "the earlier bench should keep its progress when loaded");
        SafeTick(world, 10);
        Require(!restored.Processing && restored.Inventory[powder] == 1 && world.Waiting(restored, powder) == 2
            && restored.Inventory["coal"] == 2 && restored.Inventory[Saltpeter.Item] == 2,
            "the started batch should finish while the waiting orders keep their staged ingredients");
        Give(world, sulfur, 1);
        Require(world.Transfer(world.Backpack, restored.Inventory, sulfur, 1) == 1, "the bench should accept Sulfur for its waiting orders");
        SafeTick(world, 10);
        Require(restored.Inventory[powder] == 2 && restored.Inventory[sulfur] == 0 && world.Waiting(restored, powder) == 1,
            "one waiting bench order should start and consume the supplied Sulfur");
    }

    private static void CheckAChargeIsPutDownAndPickedUp(GameData data) {
        var world = EmptyWorld(data);
        var charge = PutDownCharge(world, Site);
        Require(world.ThingsOf(ThingKind.ExplosiveCharge).Count == 1 && charge.Pos == Site, "the charge should stand where it was put down");
        Require(world.Explosives.PickUp(charge) && world.Backpack[Explosives.Item] == 1 && world.ThingsOf(ThingKind.ExplosiveCharge).Count == 0,
            "a charge that is not lit should go back into the backpack");
    }

    private static void CheckAFuseIsStruckAlightWithoutATorch(GameData data) {
        var world = EmptyWorld(data);
        var charge = PutDownCharge(world, Site);
        var told = Told(world);
        world.Player = charge.Pos + Vector2.Right * 2.5f;
        Require(!world.Explosives.Light(charge) && told.Contains("Walk closer to light the fuse."),
            "without a burning torch the player has to be right beside the charge to light it");
        world.Player = charge.Pos + Vector2.Right;
        Require(world.Explosives.Light(charge) && world.Explosives.Striking(charge) && !Explosives.IsLit(charge),
            "beside the charge without a torch the player should start striking flint and steel, with the fuse not yet lit");
        Burn(world, World.KindleSeconds - .2f);
        Require(!Explosives.IsLit(charge), "the fuse must not catch before the striking is done");
        Burn(world, .3f);
        Require(Explosives.IsLit(charge) && !world.Explosives.Striking(charge), "the fuse should catch when the striking is done");

        var left = PutDownCharge(world, Site + Vector2.Down * 12);
        world.Player = left.Pos + Vector2.Right;
        Require(world.Explosives.Light(left), "the player should start striking at the second charge");
        world.Player = left.Pos + Vector2.Right * 3;
        Burn(world, World.KindleSeconds + .1f);
        Require(!Explosives.IsLit(left) && !world.Explosives.Striking(left), "a fuse must not catch once the player has walked off from it");
    }

    private static void CheckALitChargeCannotBePickedUpAndGoesOffAfterTenSeconds(GameData data) {
        var world = EmptyWorld(data);
        var charge = PutDownCharge(world, Site);
        LightFuse(world, charge);
        Require(!world.Explosives.PickUp(charge) && world.Backpack[Explosives.Item] == 0, "a charge with a burning fuse must not be picked up");
        world.Player = Shelter;
        Burn(world, 9.5f);
        Require(world.Find(charge.Id) == charge, "the charge must not go off before ten seconds are up");
        Burn(world, 1);
        Require(world.Find(charge.Id) == null, "the charge should go off ten seconds after its fuse was lit");
    }

    private static void CheckABurningFuseComesBackFromASave(GameData data) {
        var world = EmptyWorld(data);
        var charge = PutDownCharge(world, Site);
        LightFuse(world, charge);
        world.Player = Shelter;
        Burn(world, 4);
        string saved = world.Serialize();
        Burn(world, 7);
        Require(world.Find(charge.Id) == null, "the charge should have gone off before the load");
        world.Deserialize(saved);
        Require(world.Find(charge.Id) is Thing loaded && Explosives.IsLit(loaded), "the load should bring the charge back with its fuse burning");
        Burn(world, 5.5f);
        Require(world.Find(charge.Id) != null, "a fuse saved with six seconds left must not run out in five and a half");
        Burn(world, 1);
        Require(world.Find(charge.Id) == null, "the loaded fuse should run out six seconds after the save");
    }

    private static void CheckTheBlastTearsAPlayerApartWithEverythingTheyCarry(GameData data) {
        var world = EmptyWorld(data);
        var charge = PutDownCharge(world, Site);
        Give(world, "wood", 7);
        var told = Told(world);
        SetOff(world, charge, Site + new Vector2(4.9f, 0));
        Require(world.Dead && world.Me.Blown, "a player within five metres of the blast should be torn apart");
        Require(world.Backpack.Count == 0 && world.ThingsOf(ThingKind.Grave).Count == 0, "nothing the player carried should be left, in the backpack or in a recovery box");
        Require(world.ThingsOf(ThingKind.HumanCorpse).Count == 0, "a blast should not leave an intact player corpse");
        Require(told.Any(line => line.StartsWith(Explosives.Blown)), "the player should be told an explosion tore them apart");
        Burn(world, data.RespawnSeconds + 1);
        Require(!world.Dead && !world.Me.Blown && world.Health > 0, "the player should come back as after any death");
    }

    private static void CheckAPlayerJustOutsideFiveMetresLives(GameData data) {
        var world = EmptyWorld(data);
        var charge = PutDownCharge(world, Site);
        Give(world, "wood", 7);
        SetOff(world, charge, Site + new Vector2(5.1f, 0));
        Require(!world.Dead && world.Backpack["wood"] == 7, "a player more than five metres from the blast should be unharmed");
    }

    private static void CheckTheBlastKillsAWorkerInReach(GameData data) {
        var world = EmptyWorld(data);
        var charge = PutDownCharge(world, Site);
        var near = AddWorker(world, Site + new Vector2(-3, 0));
        var far = AddWorker(world, Site + new Vector2(-7, 0));
        near.Bag.Add("wood", 3);
        LightFuse(world, charge);
        world.Player = Shelter;
        Burn(world, Explosives.FuseSeconds - .3f);
        // Idle workers wander while the fuse burns, so each is put back for the moment that counts.
        (near.Pos, far.Pos) = (Site + new Vector2(-3, 0), Site + new Vector2(-7, 0));
        Burn(world, .5f);
        Require(world.Find(charge.Id) == null, "the charge should have gone off");
        Require(!world.Workers.Contains(near) && world.Workers.Contains(far), "the blast should kill the worker within five metres and spare the one beyond");
        Require(world.ThingsOf(ThingKind.Grave).Count == 0, "a blast should leave no box of the worker's belongings");
        Require(world.ThingsOf(ThingKind.HumanCorpse).Count == 0, "a blast should not leave an intact worker corpse");
    }

    private static void CheckTheBlastKillsAWolfInReachAndLeavesNoCarcass(GameData data) {
        var world = NightWorld(data);
        ShutDens(world);
        var charge = PutDownCharge(world, Site);
        var nearWolf = PatrolWolf(world, new Wolf { Pos = Site + new Vector2(0, -4) });
        var farWolf = PatrolWolf(world, new Wolf { Pos = Site + new Vector2(0, -8) });
        LightFuse(world, charge);
        world.Player = Shelter;
        Burn(world, Explosives.FuseSeconds - .3f);
        // Wolves move while the fuse burns, so each is put back for the moment that counts.
        (nearWolf.Pos, farWolf.Pos) = (Site + new Vector2(0, -4), Site + new Vector2(0, -8));
        Burn(world, .5f);
        Require(world.Find(charge.Id) == null, "the charge should have gone off");
        Require(!world.Wolves.Contains(nearWolf) && world.Wolves.Contains(farWolf), "the blast should kill the wolf within five metres and spare the one beyond");
        Require(world.ThingsOf(ThingKind.WolfCorpse).Count == 0, "a blast should leave no wolf carcass");
    }

    private static void CheckTheBlastDestroysBuildingsWithWhatTheyHold(GameData data) {
        var world = EmptyWorld(data);
        var chest = world.Add(ThingKind.Chest, Site + new Vector2(3, 0));
        chest.Inventory.Add("planks", 20);
        var crate = world.Add(ThingKind.Crate, Site + new Vector2(-2, 2));
        var farChest = world.Add(ThingKind.Chest, Site + new Vector2(9, 0));
        var charge = PutDownCharge(world, Site);
        SetOff(world, charge, Shelter);
        Require(world.Find(chest.Id) == null && world.Find(crate.Id) == null, "the blast should destroy the chest and the crate within five metres");
        Require(world.Find(farChest.Id) == farChest, "a chest nine metres away should stand");
        Require(world.Backpack["planks"] == 0 && world.Backpack["chest"] == 0 && world.ThingsOf(ThingKind.Grave).Count == 0,
            "nothing of a destroyed building or what it held should come back");
    }

    private static void CheckTheBlastFellsTreesBreaksRocksAndClearsPlants(GameData data) {
        var world = EmptyWorld(data);
        var tree = PlantTree(world, Site + new Vector2(3, 1), tall: true);
        var rock = world.Add(ThingKind.Stone, Site + new Vector2(-3, 0), 40);
        var bush = world.Add(ThingKind.Berries, Site + new Vector2(0, 3), World.BushBerries);
        var stump = world.Add(ThingKind.Stump, Site + new Vector2(2, -3), 4);
        var farRock = world.Add(ThingKind.Stone, Site + new Vector2(-8, 0), 40);
        var charge = PutDownCharge(world, Site);
        SetOff(world, charge, Shelter);
        Require(world.Find(tree.Id) == null && world.ThingsOf(ThingKind.Stump).Any(left => left.OfTree == tree.Id), "the blast should leave a tree's stump");
        Require(world.ThingsOf(ThingKind.Log).Count == 0 && world.ThingsOf(ThingKind.FallenTrunk).Count == 0,
            "a tree destroyed by a blast should leave no usable trunk or Log");
        Require(world.Find(stump.Id) == stump, "a stump should stay as it was");
        Require(world.Find(bush.Id) == null, "the blast should clear a berry bush");
        Require(rock.Remaining == 0 && farRock.Remaining == 40, "the blast should break the rock in reach and leave the one beyond");
        var loose = world.ThingsOf(ThingKind.LooseStone);
        Require(loose.Count is > 0 and <= 6 && loose.Sum(heap => heap.Remaining) == 20 && loose.All(heap => heap.Pos.DistanceTo(rock.Pos) <= 2.3f),
            $"half of the rock's 40 stone should lie about it in a few loose heaps, but {loose.Sum(heap => heap.Remaining)} lie in {loose.Count}");
    }

    private static void CheckABlastCannotOpenAWayThroughTheMountain(GameData data) {
        var world = EmptyWorld(data);
        var mountain = new Vector2(28, 2);
        Require(!world.CanStand(mountain), "the mountain should block walking before the blast");
        var charge = PutDownCharge(world, new Vector2(27, 13));
        SetOff(world, charge, Terrain.Spawn);
        Require(!world.CanStand(mountain), "a blast should not open a trail through the mountain");
        Require(world.ThingsOf(ThingKind.Stone).Count == 0 && world.ThingsOf(ThingKind.LooseStone).Count == 0,
            "a blast against the mountain should not leave new deposits or stone heaps");
    }

    private static void CheckOneBlastSetsOffAnotherChargeInReach(GameData data) {
        var world = EmptyWorld(data);
        var first = PutDownCharge(world, Site);
        var second = PutDownCharge(world, Site + new Vector2(4, 0));
        var chest = world.Add(ThingKind.Chest, Site + new Vector2(8, 0));
        LightFuse(world, first);
        world.Player = Shelter;
        Burn(world, Explosives.FuseSeconds + 1);
        Require(world.Find(first.Id) == null && world.Find(second.Id) == null, "the first blast should set off the charge four metres away");
        Require(world.Find(chest.Id) == null, "the second blast should destroy the chest only it reaches");
    }

    private static void CheckAChargeGoesOffInTheCaves(GameData data) {
        var world = new World(data);
        var blockage = world.Things.Single(CaveBlockage.Is);
        var back = ValleyCaves.FarSideBack;
        var stand = CaveBlockage.At + new Vector3(back.X, 0, back.Y) * 4;
        PutInCave(world, stand);
        var charge = PutDownCharge(world, ValleyCaves.Ground(CaveBlockage.At) + back * 2.5f);
        Require(charge.CaveFloor != null, "a charge put down underground should rest on the cave floor");
        LightFuse(world, charge);
        PutInCave(world, CaveBlockage.At + new Vector3(back.X, 0, back.Y) * 12);
        Burn(world, Explosives.FuseSeconds + CaveBlockage.CollapseSeconds + .5f);
        Require(blockage.Remaining == 0 && !world.Caves.ExitBlocked, "a blast should bring down the rocks that block the far exit");
        Require(!world.Dead, "a player twelve metres up the passage should live");
        Require(world.ThingsOf(ThingKind.LooseStone).Where(heap => heap.CaveFloor != null).Sum(heap => heap.Remaining) == CaveBlockage.Stone / 2,
            "half of the blocking stone should lie loose on the cave floor");
    }

    private static void CheckTheBlastSinksABoatWithItsRower(GameData data) {
        var world = EmptyWorld(data);
        var (pier, boat, rower, passenger) = BoatSteps.BoardBothAt(world, new Vector2(1, 18), 0);
        // No one can stand on the water to put a charge down by a boat at sea, so a lit one is placed there.
        var charge = world.Add(ThingKind.ExplosiveCharge, boat.Pos + new Vector2(2, 0));
        charge.Fuse = .1f;
        Burn(world, .5f);
        Require(world.Find(boat.Id) == null, "a blast should destroy the boat within five metres");
        Require(rower.RespawnIn > 0 && rower.Blown && passenger.RespawnIn > 0 && passenger.Blown && rower.BoatId == 0 && passenger.BoatId == 0,
            "the blast should kill both players aboard the boat");
        Require(world.Find(pier.Id) == pier, "the Pier eighteen metres away should stand");
    }

    private static void CheckTheRecipeMapHidesTheChargeUntilSaltpeterIsSeen(GameData data) {
        var world = new World(data);
        Achieve(world, "bench");
        world.MapDiscovery.ReadSeen();
        foreach (string item in (string[])[Saltpeter.Item, Explosives.Powder, Explosives.Item])
            Require(world.MapDiscovery.Of(item) == MapState.Undiscovered, $"{item} should stay off the recipe map before anyone has seen saltpeter");
        var deposit = world.ThingsOf(ThingKind.Saltpeter)[0];
        var front = deposit.Pos - Vector2.FromAngle(deposit.Rotation) * Saltpeter.StandOff;
        PutInCave(world, new Vector3(front.X, deposit.CaveFloor!.Value, front.Y));
        world.Tick(.1f);
        WarpOutOfCave(world.Me, Terrain.Spawn);
        world.MapDiscovery.ReadSeen();
        foreach (string item in (string[])[Saltpeter.Item, Explosives.Powder, Explosives.Item])
            Require(world.MapDiscovery.Of(item) == MapState.NotMade, $"{item} should show on the recipe map once a player has seen a saltpeter deposit");
    }

    private static void CheckABlastAtADensMouthBringsItDownForGood(GameData data) {
        var world = new World(data);
        var den = WolfPatrols.Dens[0];
        SetOff(world, PutDownCharge(world, den.Door), den.Door + den.Face * 12);
        Require(world.WolfPatrols.Destroyed(0), "a blast at a den's mouth should bring the den down");
        for (int other = 1; other < WolfPatrols.Dens.Length; other++) Require(!world.WolfPatrols.Destroyed(other), $"den {other + 1} is out of the blast's reach and should stand");
        world.Deserialize(world.Serialize());
        Require(world.WolfPatrols.Destroyed(0), "a den brought down should stay down in a saved game");
        world.Player = Terrain.Spawn;
        // With four dens, their four first wolves are out by 01:40 and the first extra is due after 02:25.
        RunUntilPhase(world, (19 + 40f / 60) / 24);
        SafeTick(world, .1f);
        Require(world.Wolves.Count == WolfPatrols.Dens.Length - 1 && world.Wolves.All(wolf => wolf.Pos.DistanceTo(den.Door) > 8),
            $"every standing den should let its wolf out, but {world.Wolves.Count} wolves are out");
    }

    private static void CheckABlastKeepsTheUsedDepartureAfterTheDenHasOpened(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Terrain.Point(125, 0);
        KeepDeerInMountains(world);
        var den = WolfPatrols.Dens[0];
        RunUntilPhase(world, 17f / 24);
        SafeTick(world, 20, .05f, until: () => world.Wolves.Any(wolf => wolf.Den == 0 && wolf.Pos.DistanceTo(den.Door) > Explosives.BlastRadius + 1));
        Require(world.Wolves.Count == 1 && world.Wolves[0].Pos.DistanceTo(den.Door) > Explosives.BlastRadius,
            "the first wolf should be away from the den before the charge goes off");
        RunUntilPhase(world, (19 + 50f / 60) / 24);
        SafeTick(world, .1f);
        var before = world.Wolves.ToArray();
        Require(before.Length == 5, "by 01:50 each standing den should have sent out its first wolf");

        world.Add(ThingKind.ExplosiveCharge, den.Door).Fuse = .2f;
        SafeTick(world, .5f);
        Require(world.WolfPatrols.Destroyed(0) && world.Wolves.All(before.Contains),
            "a den that has already opened should fall without bringing the next departure forward");
        RunUntilPhase(world, (20 + 30f / 60) / 24);
        SafeTick(world, .1f);
        Require(world.Wolves.Count == 5, "the destroyed den's first departure should still count while the remaining wolves are spaced out");
        RunUntilPhase(world, (20 + 45f / 60) / 24);
        SafeTick(world, .1f);
        Require(world.Wolves.Count(wolf => !before.Contains(wolf)) == 1, "with one fewer pack wolf left in a den, the first extra should have left by 02:45");
        foreach (int minutes in (int[])[270, 315, 359]) {
            RunUntil(world, (17 + minutes / 60f) * data.HourSeconds);
            SafeTick(world, .1f);
        }
        Require(world.Wolves.Count == 9, "the four remaining pack wolves should all leave by the last minute before the retreat");
    }

    private static void CheckAChargeInADensCrawlBuriesItsWolf(GameData data) {
        var world = new World(data);
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[0]];
        // Just out of the wolf's hearing, the player puts the charge down ahead of them under the low roof.
        PutInCave(world, crawl.At(crawl.Length - CaveDens.GrowlDistance - .3f));
        var charge = PutDownCharge(world, ValleyCaves.Ground(crawl.At(crawl.Length - 4.8f)));
        Require(world.Caves.Stance == CaveStance.Crawling && charge.CaveFloor != null, "the charge should go down on the floor of the crawl, where the player is on hands and knees");
        LightFuse(world, charge);
        // They back out of the crawl and a few metres up the passage it opens from.
        var passage = ValleyCaves.Map.Tunnels.ToArray().First(tunnel => tunnel != crawl && (tunnel.From == crawl.From || tunnel.To == crawl.From));
        PutInCave(world, passage.At(passage.From == crawl.From ? 5 : passage.Length - 5));
        Require(world.Player.DistanceTo(charge.Pos) > Explosives.BlastRadius, $"five metres up the passage, {world.Player.DistanceTo(charge.Pos)} m from the charge, should be out of its reach");
        Burn(world, Explosives.FuseSeconds + .3f);
        Require(world.Find(charge.Id) == null && !world.Dead, "the charge should go off and leave the player up the passage alive");
        Require(world.WolfPatrols.Destroyed(0), "a blast within five metres of the den's end of its crawl should bring the den down");
        // Back at the crawl, they try to go in on hands and knees.
        PutInCave(world, crawl.At(.2f));
        for (int step = 0; step < 150; step++) CaveSteps.Walk(world, world.Caves.Spot!.Value.Ahead, .04f);
        float inside = world.Player.DistanceTo(ValleyCaves.Ground(crawl.At(0)));
        Require(inside > .3f && inside < WolfPatrols.CrawlFall, $"the rock fall {WolfPatrols.CrawlFall} m into the crawl should stop the player before it, but they are {inside} m in");
        Require(world.CaveDens.Hunt == null, "no wolf should come out of a den that a blast brought down");
    }

    private static void CheckAFallingCrawlPutsOutWhoeverIsInIt(GameData data) {
        var world = new World(data);
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[0]];
        PutInCave(world, crawl.At(3));
        // A charge goes off at the den's mouth above ground, out of reach of the crawl below.
        world.Add(ThingKind.ExplosiveCharge, WolfPatrols.Dens[0].Door).Fuse = .2f;
        Burn(world, .5f);
        Require(world.WolfPatrols.Destroyed(0) && !world.Dead, "the blast above should bring the den down and leave the player below alive");
        float inside = world.Player.DistanceTo(ValleyCaves.Ground(crawl.At(0)));
        Require(world.Caves.Underground && inside < WolfPatrols.CrawlFall, $"whoever is in a crawl when it falls in should be put out at the rock fall, but the player is {inside} m in");
        Require(world.CaveDens.Hunt == null, "the wolf that had heard them should be buried with its den");
    }

    private static void CheckABrokenRockIsToldToEveryWindow(GameData data) {
        var world = EmptyWorld(data);
        var rock = world.Add(ThingKind.Stone, Site + new Vector2(2, 0), 20);
        var far = world.Add(ThingKind.Stone, Site + new Vector2(9, 0), 20);
        SetOff(world, PutDownCharge(world, Site), Shelter);
        var broken = world.Explosives.Recent[^1].Rocks;
        Require(rock.Remaining == 0 && far.Remaining == 20, "the blast should break the rock in its reach and leave the one out of it");
        Require(broken.Count == 1 && broken[0].Pos == rock.Pos, $"the blast should tell every window of the one rock it broke, so they roll its rubble, but tells of {broken.Count}");
    }
}
