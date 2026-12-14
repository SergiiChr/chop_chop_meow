using System;
using System.Text.Json.Nodes;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Trade, bait, and starter tackle through the player's world actions.</summary>
internal static class FishingRodChecks {
    public static void Run(GameData data) {
        Test(CheckAPendingPurchaseLoadsAndDeliversOneRod, data);
        Test(CheckASaveRefusesABoxedFishingRodPurchase, data);
        Test(CheckOneRopeMakesFiveLengthsOfLine, data);
        Test(CheckBaitAndBiteTiming, data);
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

    private static void CheckBaitAndBiteTiming(GameData data) {
        var world = FishingRodSteps.AtLakeBank(data, out var school);
        Give(world, FishingRod.Worm, 3);
        GiveFirebugs(world, 1);
        Require(!world.FishingRod.CastAt(world.Player + Terrain.Seaward, FishingRod.Worm) && world.Backpack[FishingRod.Worm] == 3,
            "casting onto dry land should keep the bait");
        Require(world.FishingRod.CastAt(world.Player - Terrain.Seaward, FishingRod.Worm), "water outside the school should accept the cast");
        Require(world.FishingRod.Cast is { Stage: FishingStage.OpenWater }, "the open water should never open a bite window");
        SafeTick(world, 10, until: () => world.FishingRod.Cast == null);
        Require(world.FishingRod.Cast == null && world.Backpack[FishingRod.RawFish] == 0 && world.Backpack[FishingRod.Worm] == 2,
            "an open-water cast should use a worm and time out without a catch");
        Require(world.FishingRod.CastAt(school, Firebugs.Item) && world.Backpack[Firebugs.Item] == 0, "a school cast should accept a live firebug");
        Require(!world.FishingRod.Reel() && world.FishingRod.Cast == null, "reeling before a bite should end that cast without a catch");
        FishingRodSteps.CastAndWaitForBite(world, school);
        SafeTick(world, 2);
        Require(!world.FishingRod.Reel() && world.Backpack[FishingRod.RawFish] == 0, "the bite should get away when the time runs out");
    }

    private static void CheckTheSameRodStaysSnappedThroughStorageAndLoading(GameData data) {
        var world = FishingRodSteps.AtLakeBank(data, out var school);
        string rod = world.InHand;
        Give(world, FishingRod.Worm, 24);
        FishingRodSteps.ReelUntilLineSnaps(world, school);
        Require(world.Backpack[FishingRod.RawFish] > 0, "reeling ordinary bites should add Raw fish before the larger fish snaps the line");
        var chest = world.Add(ThingKind.Chest, world.Player + Terrain.Seaward);
        Require(world.Transfer(world.Backpack, chest.Inventory, rod, 1) == 1, "the same snapped rod should go into storage");
        world.Deserialize(world.Serialize());
        Require(world.Transfer(world.Find(chest.Id)!.Inventory, world.Backpack, rod, 1) == 1, "the stored rod should be present after loading");
        world.SelectInHand(rod);
        int bait = world.Backpack[FishingRod.Worm];
        Require(world.FishingRod.LineSnapped(rod) && !world.FishingRod.CastAt(school, FishingRod.Worm)
            && world.Backpack[FishingRod.Worm] == bait, "the snapped rod should refuse to cast and leave bait alone");
        Require(!world.FishingRod.Restring(), "restringing should require Nettle fish line");
        Give(world, FishingRod.NettleFishLine, 5);
        Require(world.FishingRod.Restring() && world.Backpack[FishingRod.NettleFishLine] == 4 && !world.FishingRod.LineSnapped(rod),
            "restringing should use one Nettle fish line and make the same rod usable again");
        Require(world.FishingRod.CastAt(school, FishingRod.Worm), "the restrung rod should cast again");
        world.Deserialize(world.Serialize());
        Require(world.FishingRod.Cast == null && !world.FishingRod.LineSnapped(rod) && world.Backpack[FishingRod.Worm] == bait - 1,
            "loading should clear the cast and preserve the line and the used bait");
    }

    private static void CheckLandAndPierCastsUseTheSameWaterTargets(GameData data) {
        var world = EmptyWorld(data);
        world.SelectInHand(GiveFishingRod(world));
        Give(world, FishingRod.Worm, 12);
        var school = Terrain.Point(Terrain.Waterline(-12) + 5, -12);
        world.Player = Terrain.Point(Terrain.Waterline(-12) - 1, -12);
        Require(world.FishingRod.CastAt(school, FishingRod.Worm) && world.FishingRod.Cast is { Water: FishingWater.Sea, Access: FishingAccess.SeaShore, Stage: FishingStage.Waiting },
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
        Require(world.FishingRod.CastAt(pier.ToWorld(new Vector2(2.5f, 6.55f)), FishingRod.Worm)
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
        Require(world.FishingRod.CastAt(school, FishingRod.Worm), "the rower should be able to cast");
        world.Run(guest, new Command(Verb.CastRod, 0, 0, FishingRod.Worm, 0, school));
        var entries = new WorldUpdates().Capture(world);
        var received = WorldUpdates.Read<PlayerState>(entries[new EntryKey(EntryKey.Player, guest.Id)]);
        Require(world.FishingRod.Cast is { Access: FishingAccess.Rowboat, Stage: FishingStage.Waiting }
            && received.FishingCast is { Access: FishingAccess.Rowboat, Stage: FishingStage.Waiting } cast && cast.At == school,
            "both rowboat seats should reach the school and the guest's cast point should travel in the update");
        Require(world.Backpack[FishingRod.Worm] == 0 && world.As(guest, () => world.Backpack[FishingRod.Worm]) == 0,
            "each cast should use only its own player's bait");
    }

    private static void CheckDiggingSoilAndGatheringLeavesCanEachYieldWorms(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "steel_shovel");
        world.SelectInHand("steel_shovel");
        for (int i = 1; i <= 24 && world.Backpack[FishingRod.Worm] == 0; i++) {
            var spot = ReplantingSteps.PlantingGround + new Vector2(i % 6, i / 6);
            world.Player = spot + new Vector2(.8f, 0);
            Require(world.Holes.Begin(spot, i), $"clear soil at {spot} should accept a shovel dig");
            SafeTick(world, 6, until: () => world.Holes.Ready(i));
            Require(world.Holes.Finish(i), "the finished shovel dig should open a hole");
        }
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
