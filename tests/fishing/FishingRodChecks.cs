using System;
using System.Text.Json.Nodes;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Trade, lures, and starter tackle through the player's world actions.</summary>
internal static class FishingRodChecks {
    public static void Run(GameData data) {
        Test(CheckAPendingPurchaseLoadsAndDeliversOneRod, data);
        Test(CheckASaveRefusesABoxedFishingRodPurchase, data);
        Test(CheckOneRopeMakesFiveLengthsOfLine, data);
        Test(CheckTheRodHoldsOneKindOfLure, data);
        Test(CheckLureAndBiteTiming, data);
        Test(CheckThePlayerCatchesFishThroughAnIceHole, data);
        Test(CheckDawnEndsACastThroughAnIceHole, data);
        Test(CheckLakeCastingResumesAtThaw, data);
        Test(CheckASuccessfulReelAwardsOneFishAndClearsTheCatch, data);
        Test(CheckTheSameRodStaysSnappedThroughStorageAndLoading, data);
        Test(CheckLandAndPierCastsUseTheSameWaterTargets, data);
        Test(CheckBothRowboatSeatsCastAndShareTheirBobbers, data);
        Test(CheckDiggingSoilAndGatheringLeavesCanEachYieldWorms, data);
    }

    private static void CheckAPendingPurchaseLoadsAndDeliversOneRod(GameData data) {
        var world = EmptyWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        SetCoins(world, 100);
        Require(world.Buy(post, FishingRod.Item, 1), "the Trading post should take an order for one Fishing rod");
        world.Deserialize(world.Serialize());
        UntilCartsReturn(world);
        var mailbox = world.Find(post.Id)!.Output!;
        var rod = mailbox.First();
        Require(rod != null && FishingRod.Is(rod) && rod != FishingRod.Item && mailbox.Count == 1, "one individual rod should arrive in the mailbox");
        Require(world.Transfer(mailbox, world.Backpack, rod, 1) == 1, "the player should take the purchased rod from the mailbox");
        world.SelectInHand(rod);
        Require(world.InHand == rod && !world.FishingRod.LineSnapped(rod), "the purchased rod should be ready to cast");
    }

    private static void CheckASaveRefusesABoxedFishingRodPurchase(GameData data) {
        var world = EmptyWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        world.Player = post.Pos;
        SetCoins(world, 100);
        Require(world.Buy(post, FishingRod.Item, 1), "there should be a valid purchase to edit");
        var save = JsonNode.Parse(world.Serialize())!;
        save["Orders"]!.AsArray()[0]!["Crates"] = 1;
        bool refused = false;
        try { world.Deserialize(save.ToJsonString()); } catch (InvalidOperationException error) { refused = error.Message.Contains("unknown items"); }
        Require(refused, "loading should refuse a boxed rod purchase before the cart tries to put the rod into a plain stack");
    }

    private static void CheckOneRopeMakesFiveLengthsOfLine(GameData data) {
        var world = EmptyWorld(data);
        var bench = world.Add(ThingKind.Bench, Terrain.Spawn);
        world.Player = bench.Pos + Vector2.One;
        Give(world, "nettle_rope");
        world.QueueBatch(bench, FishingRod.NettleFishLine);
        SafeTick(world, 15, until: () => bench.Inventory[FishingRod.NettleFishLine] > 0);
        world.Collect(bench);
        Require(world.Backpack[FishingRod.NettleFishLine] == 5 && world.Backpack["nettle_rope"] == 0,
            "crafting with one Nettle rope should yield five Nettle fish line");
    }

    private static void CheckTheRodHoldsOneKindOfLure(GameData data) {
        var world = FishingRodSteps.AtLakeBank(data, out var school);
        string rod = world.InHand;
        Give(world, FishingRod.Worm, 70);
        GiveFirebugs(world, 1);
        Give(world, "stone");
        Require(!world.FishingRod.CastAt(school) && world.Backpack[FishingRod.Worm] == 70,
            "a cast from an empty rod should leave loose worms in the backpack");
        Require(world.FishingRod.MoveLure(rod, "stone", 1, true) == 0, "the rod should refuse items that are not lures");
        Require(world.FishingRod.MoveLure(rod, FishingRod.Worm, 34, true) == 34
            && world.FishingRod.MoveLure(rod, FishingRod.Worm, 36, true) == 30 && world.Backpack[FishingRod.Worm] == 6,
            "worms should stack in the rod up to one full stack");
        Require(world.FishingRod.MoveLure(rod, Firebugs.Item, 1, true) == 0 && world.Backpack[Firebugs.Item] == 1,
            "the rod should refuse a different lure while it holds worms");
        Require(world.FishingRod.MoveLure(rod, FishingRod.Worm, 64, false) == 64 && world.Backpack[FishingRod.Worm] == 70
            && world.FishingRod.MoveLure(rod, Firebugs.Item, 1, true) == 1, "unloading its worms should make room for a firebug");
        world.Deserialize(world.Serialize());
        Require(world.FishingRod.LoadedLure(rod) == (Firebugs.Item, 1), "the loaded firebug should survive a save and load");
        RunUntil(world, world.Time + 3 * world.Data.DaySeconds + 1);
        Require(world.Backpack[rod] == 1 && world.FishingRod.LoadedLure(rod).Count == 0,
            "the firebug should expire in the carried rod");
    }

    private static void CheckLureAndBiteTiming(GameData data) {
        var world = FishingRodSteps.AtLakeBank(data, out var school);
        string rod = world.InHand;
        FishingRodSteps.LoadWorms(world, 3);
        Require(!world.FishingRod.CastAt(world.Player + Terrain.Seaward) && world.FishingRod.LoadedLure(rod).Count == 3,
            "casting onto dry land should keep the loaded lure");
        Require(world.FishingRod.CastAt(world.Player - Terrain.Seaward), "water outside the school should accept the cast");
        Require(world.FishingRod.Cast is { Stage: FishingStage.OpenWater }, "the open water should never open a bite window");
        SafeTick(world, 10, until: () => world.FishingRod.Cast == null);
        Require(world.FishingRod.Cast == null && world.Backpack[FishingRod.RawFish] == 0 && world.FishingRod.LoadedLure(rod).Count == 2,
            "an open-water cast should use a worm and time out without a catch");
        Require(world.FishingRod.MoveLure(rod, FishingRod.Worm, 2, false) == 2 && GiveFirebugs(world, 1) == 1
            && world.FishingRod.MoveLure(rod, Firebugs.Item, 1, true) == 1, "the player should be able to change lures");
        Require(world.FishingRod.CastAt(school) && world.FishingRod.LoadedLure(rod).Count == 0, "a school cast should use the loaded firebug");
        Require(!world.FishingRod.Reel() && world.FishingRod.Cast == null, "reeling before a bite should end that cast without a catch");
        Require(world.FishingRod.MoveLure(rod, FishingRod.Worm, 2, true) == 2, "the worms should load again");
        FishingRodSteps.CastAndWaitForBite(world, school);
        SafeTick(world, 2);
        Require(!world.FishingRod.Reel() && world.Backpack[FishingRod.RawFish] == 0, "the bite should get away when the time runs out");
    }

    private static void CheckThePlayerCatchesFishThroughAnIceHole(GameData data) {
        var world = FishingRodSteps.OnWinterLake(data, out var hole);
        string rod = world.InHand;
        FishingRodSteps.LoadWorms(world, 3);
        Require(!world.FishingRod.CastAt(hole) && world.FishingRod.LoadedLure(rod).Count == 3,
            "solid ice over the school should reject the cast without spending a worm");
        FishingRodSteps.BreakIceOverSchool(world, hole);
        var rim = hole + Vector2.Right * .46f;
        Require(!world.FishingRod.CastAt(rim) && world.FishingRod.LoadedLure(rod).Count == 3,
            "solid ice beside the opening should reject the cast without spending a worm");
        FishingRodSteps.CastAndWaitForBite(world, hole);
        Require(world.FishingRod.Reel() && world.Backpack[FishingRod.RawFish] == 1 && world.FishingRod.LoadedLure(rod).Count == 2,
            "reeling during a bite through the ice should yield one Raw fish and use one worm");

        string save = world.Serialize();
        RunUntilDawn(world);
        Require(!world.LakeIce.IsOpenHole(hole), "the original hole should close before the save is loaded");
        world.Deserialize(save);
        Require(world.LakeIce.IsOpenHole(hole) && world.FishingRod.Cast == null && world.Me.FishingCatch == null
            && world.Backpack[FishingRod.RawFish] == 1 && world.FishingRod.LoadedLure(rod).Count == 2,
            "loading should restore the hole, catch and remaining worms without replaying the reel");
        Require(world.FishingRod.CastAt(hole), "the restored ice hole should still accept a cast");
    }

    private static void CheckDawnEndsACastThroughAnIceHole(GameData data) {
        var world = FishingRodSteps.OnWinterLake(data, out var hole, secondsToDawn: .25f);
        string rod = world.InHand;
        FishingRodSteps.LoadWorms(world, 2);
        FishingRodSteps.BreakIceOverSchool(world, hole);
        Require(world.FishingRod.CastAt(hole) && world.FishingRod.Cast is { Stage: FishingStage.Waiting },
            "the player should have a live cast in the ice hole just before dawn");
        RunUntilDawn(world);
        Require(world.Season == Season.Winter && !world.LakeIce.IsOpenHole(hole) && world.FishingRod.Cast == null,
            "the hole should freeze over and end the cast at dawn");
        Require(!world.FishingRod.Reel() && !world.FishingRod.CastAt(hole) && world.Backpack[FishingRod.RawFish] == 0
            && world.FishingRod.LoadedLure(rod).Count == 1, "the closed hole should prevent a catch or a new cast without spending the remaining worm");
    }

    private static void CheckLakeCastingResumesAtThaw(GameData data) {
        var world = FishingRodSteps.AtLakeBank(data, out var school);
        string rod = world.InHand;
        FishingRodSteps.LoadWorms(world, 1);
        SkipClock(world, 120 * data.DaySeconds - world.Time - 2);
        Require(world.Season == Season.Winter && world.FishSchools.Target(school, 6) == null && !world.FishingRod.CastAt(school)
            && world.FishingRod.LoadedLure(rod).Count == 1, "the frozen lake should refuse a cast without spending the lure");
        RunUntilDawn(world);
        Require(world.Season == Season.Spring && world.FishSchools.Target(school, 6) is { Access: FishingAccess.LakeOnFoot }
            && world.FishingRod.CastAt(school) && world.FishingRod.LoadedLure(rod).Count == 0,
            "a cast from the bank should use its lure once the lake thaws");
    }

    private static void CheckASuccessfulReelAwardsOneFishAndClearsTheCatch(GameData data) {
        var world = FishingRodSteps.AtLakeBank(data, out var school);
        FishingRodSteps.LoadWorms(world, 1);
        FishingRodSteps.CastAndWaitForBite(world, school);
        float started = world.Time;
        Require(world.FishingRod.Reel() && world.FishingRod.Cast == null && world.Backpack[FishingRod.RawFish] == 1,
            "reeling a normal bite should award its Raw fish immediately");
        Require(world.Me.FishingCatch is { Water: FishingWater.Lake } caught && caught.At == school && caught.StartedAt == started,
            "the catch should begin at the cast point and the time of the accepted reel");
        Require(!world.FishingRod.Reel() && world.Backpack[FishingRod.RawFish] == 1, "reeling again should give no additional fish");
        string duringReel = world.Serialize();
        SafeTick(world, 2);
        Require(world.Me.FishingCatch == null && world.Backpack[FishingRod.RawFish] == 1, "only the animation should expire");
        world.Deserialize(duringReel);
        Require(world.Me.FishingCatch == null && world.Backpack[FishingRod.RawFish] == 1, "loading should keep the catch without replaying its reel");
    }

    private static void CheckTheSameRodStaysSnappedThroughStorageAndLoading(GameData data) {
        var world = FishingRodSteps.AtLakeBank(data, out var school);
        string rod = world.InHand;
        FishingRodSteps.LoadWorms(world, 24);
        FishingRodSteps.ReelUntilLineSnaps(world, school);
        int lures = world.FishingRod.LoadedLure(rod).Count;
        Require(world.Backpack[FishingRod.RawFish] > 0, "reeling ordinary bites should add Raw fish before the larger fish snaps the line");
        var chest = world.Add(ThingKind.Chest, world.Player + Terrain.Seaward);
        Require(world.Transfer(world.Backpack, chest.Inventory, rod, 1) == 1, "the same snapped rod should go into storage");
        world.Deserialize(world.Serialize());
        Require(world.Transfer(world.Find(chest.Id)!.Inventory, world.Backpack, rod, 1) == 1, "the stored rod should be present after loading");
        world.SelectInHand(rod);
        Require(world.FishingRod.LineSnapped(rod) && !world.FishingRod.CastAt(school)
            && world.FishingRod.LoadedLure(rod) == (FishingRod.Worm, lures), "the snapped rod should keep its lures in storage and refuse to cast");
        Require(!world.FishingRod.Restring(), "restringing should require Nettle fish line");
        Give(world, FishingRod.NettleFishLine, 5);
        Require(world.FishingRod.Restring() && world.Backpack[FishingRod.NettleFishLine] == 4 && !world.FishingRod.LineSnapped(rod),
            "restringing should use one Nettle fish line and make the same rod usable again");
        Require(world.FishingRod.CastAt(school), "the restrung rod should cast again");
        world.Deserialize(world.Serialize());
        Require(world.FishingRod.Cast == null && !world.FishingRod.LineSnapped(rod) && world.FishingRod.LoadedLure(rod).Count == lures - 1,
            "loading should clear the cast and preserve the repaired line and remaining lures");
    }

    private static void CheckLandAndPierCastsUseTheSameWaterTargets(GameData data) {
        var world = EmptyWorld(data);
        world.SelectInHand(GiveFishingRod(world));
        FishingRodSteps.LoadWorms(world, 12);
        var school = Terrain.Point(Terrain.Waterline(-12) + 5, -12);
        world.Player = Terrain.Point(Terrain.Waterline(-12) - 1, -12);
        Require(world.FishingRod.CastAt(school) && world.FishingRod.Cast is { Water: FishingWater.Sea, Access: FishingAccess.SeaShore, Stage: FishingStage.Waiting },
            "a sea shore cast should reach the coastal school");
        FishingRodSteps.WaitForBite(world);
        for (int attempts = 0; world.Backpack[FishingRod.RawFish] == 0 && attempts < 8; attempts++) {
            world.FishingRod.Reel();
            if (world.FishingRod.Cast is not { Stage: FishingStage.Fighting }) break;
            SafeTick(world, 3, until: () => world.FishingRod.Cast == null);
            Give(world, FishingRod.NettleFishLine);
            Require(world.FishingRod.Restring(), "the player should be able to restring on the shore");
            FishingRodSteps.CastAndWaitForBite(world, school);
        }
        Require(world.Backpack[FishingRod.RawFish] == 1, "a sea school should yield the same Raw fish as a lake school");
        var pier = PlaceFinishedPier(world);
        world.Player = pier.ToWorld(new Vector2(0, 6.55f));
        Require(world.FishingRod.CastAt(pier.ToWorld(new Vector2(2.5f, 6.55f)))
            && world.FishingRod.Cast is { Water: FishingWater.Sea, Access: FishingAccess.Pier }, "the player should cast into water beside the Pier deck");
    }

    private static void CheckBothRowboatSeatsCastAndShareTheirBobbers(GameData data) {
        var world = EmptyWorld(data);
        var pier = PlaceFinishedPier(world);
        var boat = world.Boats.PlaceDocked(pier, 2);
        world.Player = pier.ToWorld(new Vector2(1, 10.95f));
        var guest = world.Arrive("guest-fishing", GuestId);
        guest.Pos = world.Player;
        FishingRodSteps.EquipWithWorm(world);
        world.As(guest, () => FishingRodSteps.EquipWithWorm(world));
        Require(world.Boats.Board(boat) && world.As(guest, () => world.Boats.Board(boat)), "both players should board the rowboat");
        world.Tick(Boats.StepSeconds + .01f);
        var school = Terrain.Point(269, 11);
        world.Boats.Row(1, 0); world.Boats.Row(0, 0);
        boat.Pos = school - Terrain.Seaward * 2;
        world.Tick(.01f);
        Require(world.FishingRod.CastAt(school), "the rower should be able to cast");
        float castTime = world.Time;
        world.Run(guest, new Command(Verb.CastRod, 0, 0, "", 0, school));
        var entries = new WorldUpdates().Capture(world);
        var received = WorldUpdates.Read<PlayerState>(entries[new EntryKey(EntryKey.Player, guest.Id)]);
        Require(world.FishingRod.Cast is { Access: FishingAccess.Rowboat, Stage: FishingStage.Waiting }
            && received.FishingCast is { Access: FishingAccess.Rowboat, Stage: FishingStage.Waiting } cast && cast.At == school,
            "both rowboat seats should reach the school and the guest's cast point should travel in the update");
        Require(received.FishingCast is { Lure: FishingRod.Worm } thrown && thrown.StartedAt == castTime,
            "a guest's update should carry the cast time and the lure that left their rod");
        Require(world.FishingRod.LoadedLure(world.InHand).Count == 0
            && world.As(guest, () => world.FishingRod.LoadedLure(world.InHand).Count) == 0,
            "each cast should use only its own rod's lure");
    }

    private static void CheckDiggingSoilAndGatheringLeavesCanEachYieldWorms(GameData data) {
        var world = EmptyWorld(data);
        for (int i = 0; i < 24 && world.Backpack[FishingRod.Worm] == 0; i++)
            Require(world.Construction.Dismantle(ReplantingSteps.DigHole(world)), "the player should fill the hole before digging there again");
        int fromSoil = world.Backpack[FishingRod.Worm];
        Require(fromSoil > 0, "digging soil should occasionally turn up worms");
        for (int i = 0; i < 24 && world.Backpack[FishingRod.Worm] == fromSoil; i++) {
            var spot = world.Add(ThingKind.LeafSpot, world.Player + Vector2.Down, World.LeavesPerSpot);
            world.ResetGather();
            world.Gather(spot, world.GatherTime(ThingKind.LeafSpot, null));
        }
        Require(world.Backpack[FishingRod.Worm] > fromSoil, "gathering from leaf spots should also turn up worms");
    }
}
