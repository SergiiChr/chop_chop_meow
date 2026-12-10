using ChopChopMeow;
using Godot;
using static Checks;
using static PlayerSteps;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow.Tests;

/// <summary>Drinking or eating from a steel bucket, and pouring it out on open ground while the right mouse button is held.</summary>
internal static class BucketChecks {
    public static void Run(GameData data) {
        Test(CheckABucketOfWaterIsDrunkALiterAtATime, data);
        Test(CheckABucketOfJamIsEatenALiterAtATime, data);
        Test(CheckAHeldPourEmptiesTheBucketALiterEveryHalfSecond, data);
        Test(CheckLettingGoStopsThePour, data);
        Test(CheckAnEmptyBucketPoursNothing, data);
        Test(CheckASpotBeyondReachPoursNothing, data);
    }

    private static void CheckABucketOfWaterIsDrunkALiterAtATime(GameData data) {
        var world = EmptyWorld(data);
        string bucket = GiveVessel(world, Bucket.Item, Water.Liquid, 10);
        SetNeeds(world, hunger: 100, thirst: 10);
        world.Consume(bucket);
        Require(System.Math.Abs(world.Thirst - (10 + 100f / 3)) < .01f, "a liter from a bucket should water a third of the gauge, as one from a bottle does");
        Require(Vessels.LitersIn(world.Backpack, bucket) == 9, "drinking should leave the bucket holding nine liters");
    }

    private static void CheckABucketOfJamIsEatenALiterAtATime(GameData data) {
        var world = EmptyWorld(data);
        string bucket = GiveVessel(world, Bucket.Item, BerryJam.Liquid, 2);
        SetNeeds(world, hunger: 1);
        world.Consume(bucket);
        Require(world.Hunger == 100 && Vessels.Count(world.Backpack, Bucket.Item, BerryJam.Liquid, 1) == 1, "eating jam from a bucket should use one liter and fill the stomach");
        world.Consume(VesselIn(world.Backpack, Bucket.Item, BerryJam.Liquid, 1));
        Require(world.Backpack[Bucket.Item] == 1 && Vessels.LitersIn(world.Backpack, Bucket.Item) == 0, "the last liter should leave an empty bucket");
    }

    private static void CheckAHeldPourEmptiesTheBucketALiterEveryHalfSecond(GameData data) {
        var world = EmptyWorld(data);
        string bucket = HoldBucket(world, BerryJam.Liquid, 3);
        Require(world.BucketPours.Begin(0, world.Player + Vector2.Right, 1), "a bucket of jam should pour onto open ground in reach");
        world.Tick(.4f);
        Require(Vessels.LitersIn(world.Backpack, bucket) == 3, "nothing should pour before half a second");
        world.Tick(.2f);
        Require(Vessels.LitersIn(world.Backpack, bucket) == 2, "one liter should pour after half a second");
        world.Tick(1);
        Require(world.Backpack[Bucket.Item] == 1 && Vessels.LitersIn(world.Backpack, Bucket.Item) == 0, "a second more should pour the last two liters");
        world.Tick(.1f);
        Require(world.Me.PourAttempt == 0, "an emptied bucket should end the pour");
    }

    private static void CheckLettingGoStopsThePour(GameData data) {
        var world = EmptyWorld(data);
        string bucket = HoldBucket(world, Water.Liquid, 10);
        Require(world.BucketPours.Begin(0, world.Player, 1), "a bucket of water should pour at the player's feet");
        world.Tick(.6f);
        world.BucketPours.Cancel(1);
        world.Tick(2);
        Require(Vessels.LitersIn(world.Backpack, bucket) == 9 && world.Me.PourAttempt == 0, "letting go after one liter should keep the other nine");
    }

    private static void CheckAnEmptyBucketPoursNothing(GameData data) {
        var world = EmptyWorld(data);
        Give(world, Bucket.Item);
        world.SelectInHand(Bucket.Item);
        Require(!world.BucketPours.Begin(0, world.Player, 1), "an empty bucket has nothing to pour");
    }

    private static void CheckASpotBeyondReachPoursNothing(GameData data) {
        var world = EmptyWorld(data);
        string bucket = HoldBucket(world, Water.Liquid, 4);
        Require(!world.BucketPours.Begin(0, world.Player + Vector2.Right * 3, 2), "a spot beyond reach should wait for the player to walk there");
        world.Tick(2);
        Require(Vessels.LitersIn(world.Backpack, bucket) == 4, "no pour should have started");
    }
}
