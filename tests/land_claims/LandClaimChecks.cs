using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

public static class LandClaimChecks {
    public static void Run(GameData data) {
        Test(CheckTheMapRemembersExploredBadlandsAcrossSaves, data);
        Test(CheckTheValleyStartsOwnedAndStateClaimsCoverTheBadlands, data);
        Test(CheckOnlyABuildAttemptStartsPrivateProperty, data);
        Test(CheckBuyingAClaimSpendsBankCoinsFirstAndSurvivesReload, data);
        Test(CheckRejectedClaimPurchasesKeepBothBalances, data);
        Test(CheckHeldCoinsCannotLeaveAClaimPartlyPaid, data);
    }

    private static void CheckTheValleyStartsOwnedAndStateClaimsCoverTheBadlands(GameData data) {
        var world = EmptyWorld(data);
        Require(LandClaims.At(Terrain.Spawn) is { Price: 0 } valley && world.LandClaims.Owns(valley),
            "the clearing must be on the settlement's free starting claim");
        Require(LandClaims.At(BadlandsTerrain.Point(-184, -1)) is { Id: 1, Price: 5000 } west && !world.LandClaims.Owns(west)
            && LandClaims.At(BadlandsTerrain.Point(184, -1)) is { Id: 2, Price: 5000 } east && !world.LandClaims.Owns(east)
            && LandClaims.At(BadlandsTerrain.Point(184, 320)) is { Id: 3, Price: 5000 } north && !world.LandClaims.Owns(north),
            "edge locations on all three Badlands claims should start as State property at 5,000 coins each");
        Require(world.LandClaims.OwnsFootprint(new Rect2(-.5f, 100, 2, 2)) && !world.LandClaims.OwnsFootprint(new Rect2(-1, 100, 2, 2)),
            "a footprint may touch the edge of the starting claim but cannot cross it");
        Require(world.Construction.PlacementBlock(ThingKind.Farm, new Vector2(1, 100)) == LandClaims.OutsideOwnedLand,
            "a farm whose centre is on the starting claim must still be refused when its footprint extends outside");
    }

    private static void CheckOnlyABuildAttemptStartsPrivateProperty(GameData data) {
        var world = EmptyWorld(data);
        Give(world, "wood", 16);
        world.Player = Terrain.Spawn;
        Require(world.Construction.Build(ThingKind.Chest, Terrain.Spawn + new Vector2(2, 2)) != null,
            "a chest should still go up in the Valley");
        world.Player = BadlandsTerrain.Point(9, 35);
        world.MovePlayer(Vector2.Right * .25f);
        Require(world.Player.X > BadlandsTerrain.Point(9, 35).X, "State property should still be open for exploring");
        int berries = world.Backpack["berries"];
        var bush = world.Add(ThingKind.Berries, world.Player, 4);
        PlayerSteps.GatherUntil(world, bush, "berries", berries + 1);
        Give(world, "crate");
        var at = BadlandsTerrain.Point(10, 33).Round();
        Require(world.PlaceCrate("crate", at) != null, "setting a portable crate down should still be allowed on State property");
        Require(world.Construction.PlacementBlock(ThingKind.Chest, at) == LandClaims.OutsideOwnedLand
            && !world.LandClaims.MapRevealed && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Hidden,
            "seeing or previewing a build on State property should reveal neither the map nor the goal");

        var chestCount = world.ThingsOf(ThingKind.Chest).Count;
        int wood = world.Backpack["wood"];
        Require(world.Construction.Build(ThingKind.Chest, at) == null && world.ThingsOf(ThingKind.Chest).Count == chestCount && world.Backpack["wood"] == wood,
            "a build that is refused on State property should not create anything or spend materials");
        Require(world.LandClaims.MapRevealed && world.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active,
            "the rejected Badlands build should reveal Land ownership and start Private property");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.LandClaims.MapRevealed && loaded.Goals.Status(GoalId.PrivateProperty) == GoalStatus.Active,
            "Land ownership and Private property should remain revealed when the game reloads");
    }

    private static void CheckBuyingAClaimSpendsBankCoinsFirstAndSurvivesReload(GameData data) {
        var world = EmptyWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        post.Wages!.Add(Inventory.Coins, 4_000);
        Give(world, Inventory.Coins, 1_200);
        Give(world, "wood", 8);
        world.Player = BadlandsTerrain.Point(9, 35);
        var site = BadlandsTerrain.Point(10, 33).Round();
        world.Look();
        Require(world.Construction.Build(ThingKind.Chest, site) == null, "the chest must be refused before buying the claim");

        Require(world.LandClaims.Buy(2, site) && world.WageCoins == 0 && world.Coins == 200,
            "the 5,000-coin claim should use all 4,000 from the bank and 1,000 from the buyer's backpack");
        var other = BadlandsTerrain.Point(-44, 28);
        Require(!world.LandClaims.Owns(LandClaims.At(other)!), "buying the Southeast Badlands should leave the Southwest Badlands as State property");
        string save = world.Serialize();
        SetCoins(world, 0);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(save);
        Require(loaded.LandClaims.Owns(LandClaims.At(site)!) && loaded.WageCoins == 0 && loaded.Coins == 200,
            "reloading must recover the purchased claim and both balances");
        Require(loaded.Construction.Build(ThingKind.Chest, site) != null, "the saved claim must let the chest go up where it was refused");
    }

    private static void CheckRejectedClaimPurchasesKeepBothBalances(GameData data) {
        var world = EmptyWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        post.Wages!.Add(Inventory.Coins, 3_000);
        Give(world, Inventory.Coins, 2_200);
        world.Player = BadlandsTerrain.Point(9, 35);
        var site = BadlandsTerrain.Point(10, 33).Round();
        world.Look();
        Require(!world.LandClaims.Buy(2, site) && world.WageCoins == 3_000 && world.Coins == 2_200,
            "even with enough coins, the claim cannot be bought before Land ownership is revealed");
        world.Construction.Build(ThingKind.Chest, site);
        Drop(world, Inventory.Coins, 300);

        Require(!world.LandClaims.Buy(2, site), "4,900 coins must be insufficient for a claim");
        post.Wages.Add(Inventory.Coins, 3_000);
        Require(!world.LandClaims.Buy(99, site) && !world.LandClaims.Buy(1, site)
            && !world.LandClaims.Buy(2, BadlandsTerrain.Point(18, 150)) && !world.LandClaims.Buy(0, Terrain.Spawn),
            "unknown, mismatched, unexplored and starting claims must all be refused");
        Require(world.WageCoins == 6_000 && world.Coins == 1_900,
            "no refused purchase may spend from either balance");
        Require(world.LandClaims.Buy(2, site) && world.WageCoins == 1_000 && world.Coins == 1_900,
            "a bank with enough coins must pay the whole price");
        Require(!world.LandClaims.Buy(2, site) && world.WageCoins == 1_000 && world.Coins == 1_900,
            "a repeated purchase must leave both balances alone");
    }

    private static void CheckHeldCoinsCannotLeaveAClaimPartlyPaid(GameData data) {
        var world = EmptyWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        post.Wages!.Add(Inventory.Coins, 3_200);
        Give(world, Inventory.Coins, 1_900);
        var neighbor = world.Arrive("neighbor", 2);
        world.As(neighbor, () => {
            world.Player = post.Pos;
            world.Hold(post.Wages, 0, 200);
            Require(world.Held is { Count: 200 }, "the neighbor should be holding 200 coins from the bank");
        });
        world.Player = BadlandsTerrain.Point(9, 35);
        var site = BadlandsTerrain.Point(10, 33).Round();
        world.Look();
        world.Construction.Build(ThingKind.Chest, site);
        Require(!world.LandClaims.Buy(2, site) && world.WageCoins == 3_200 && world.Coins == 1_900,
            "coins a neighbor is holding must not let this buyer lose part of the price");

        world.As(neighbor, world.Release);
        world.Hold(world.Backpack, 0, 200);
        Require(world.Held is { Item: Inventory.Coins, Count: 200 }, "the buyer should be holding 200 coins from their backpack");
        Require(!world.LandClaims.Buy(2, site) && world.WageCoins == 3_200 && world.Coins == 1_900,
            "coins the buyer is holding must not make the bank pay for an incomplete purchase");
    }

    private static void CheckTheMapRemembersExploredBadlandsAcrossSaves(GameData data) {
        var world = EmptyWorld(data);
        var approach = BadlandsTerrain.Point(9, 35);
        var nearBank = BadlandsTerrain.Point(10, 33);
        var beyondSight = BadlandsTerrain.Point(18, 61);
        Require(!world.Explored(nearBank), "the Badlands should start unexplored");

        world.Player = approach;
        world.Look();
        Require(world.Explored(nearBank) && !world.Explored(beyondSight),
            "the Badlands should uncover ground in sight and keep farther ground hidden");

        world.Player = Terrain.Spawn;
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(loaded.Explored(nearBank) && !loaded.Explored(beyondSight),
            "reloading in the Valley should keep only the Badlands ground the player saw earlier");
    }
}
