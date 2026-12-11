using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using ChopChopMeow;
using Godot;
using static Checks;
using static WolfSteps;
using static SetupSteps;
using static WorldSteps;
using static EconomySteps;
using static PlayerSteps;
using static WorkerSteps;
using static CabinSteps;

/// <summary>Checks of wolves at a player keeping their distance from them and their bodies apart.</summary>
public static class WolfBodiesChecks {
    public static void Run(GameData data) {
        Test(CheckAWolfClosingInStopsAtBitingDistanceRatherThanOnThePlayer, data);
        Test(CheckAWolfClosingInKeepsOffWhereAnotherTugsThePlayer, data);
        Test(CheckTwoWolvesAtOnePlayerKeepTheirBodiesApart, data);
        Test(CheckAWolfsHeightInTheWorldFollowsItsModel, data);
        Test(CheckAFeedingSpotLeavesRoomForTheWholePull);
        Test(CheckWolvesSeatedSideBySideFeedClearOfEachOther);
        Test(CheckEveryWolfOfAPackRoundAPinnedPlayerFeeds, data);
        Test(CheckABlowLeavesThePinningAndAFeedingWolfOnTheBody, data);
    }

    /// <summary>
    /// Two wolves the game seats side by side at a body lying on its back, as close as it lets them, keep the room each
    /// needs to feed clear of the other's, and each stands where its jaws reach the side of the body.
    /// </summary>
    private static void CheckWolvesSeatedSideBySideFeedClearOfEachOther() {
        var body = WolfFeeding.Lying(Vector2.Zero, Vector2.Down);
        int apart = (int)MathF.Ceiling(WolfFeeding.Apart / body.Length.Length() * WolfFeeding.Spots);
        var (first, firstFacing, _) = WolfFeeding.Beside(body, 6f / WolfFeeding.Spots, BodySide.Left);
        var (second, secondFacing, _) = WolfFeeding.Beside(body, (6f + apart) / WolfFeeding.Spots, BodySide.Left);
        Transform3D Place(Vector2 at, float facing) => new(new Basis(Vector3.Up, ActorAnimation.Yaw(Vector2.FromAngle(facing), 0)), WorldView.To3(at));
        Transform3D a = Place(first, firstFacing), b = Place(second, secondFacing);
        float overlap = 0;
        foreach (var (at, radius) in WolfModel.FeedingVolumes)
            foreach (var (other, otherRadius) in WolfModel.FeedingVolumes)
                overlap = Math.Max(overlap, radius + otherRadius - (a * at).DistanceTo(b * other));
        Require(overlap <= 0, $"two wolves seated side by side should feed clear of each other, not {overlap:0.00} m into each other");
        var jaws = a * WolfModel.FeedingBite;
        var side = body.Feet + body.Length * (6f / WolfFeeding.Spots) + BodySide.Out(-body.Length, BodySide.Left) * WolfFeeding.LegSide;
        float off = new Vector2(jaws.X, jaws.Z).DistanceTo(side);
        Require(off < .01f, $"a seated feeding wolf's jaws should reach the side of the body, not close {off:0.00} m from it: its model has them {WolfModel.FeedingBite.Z:0.000} m ahead and {WolfModel.FeedingBite.X:0.000} m to its left");
    }

    /// <summary>
    /// Four wolves come at a badly hurt player out in the open: one pins them, and each of the other three goes to a
    /// spot of its own beside the body and feeds there.
    /// </summary>
    private static void CheckEveryWolfOfAPackRoundAPinnedPlayerFeeds(GameData data) => PackOnAPinnedPlayer(data);

    /// <summary>
    /// A blow on the wolf pinning a player and on one feeding beside them leaves both on the body, as they are drawn
    /// reeling where they stand: neither is thrown off it, and once it has reeled the feeding one faces in and feeds again.
    /// </summary>
    private static void CheckABlowLeavesThePinningAndAFeedingWolfOnTheBody(GameData data) {
        var (world, pinner, feeders) = PackOnAPinnedPlayer(data);
        var feeder = feeders[0];
        var (pinnedAt, fedAt, fedFacing) = (pinner.Pos, feeder.Pos, feeder.Facing);
        world.Strike(pinner, 1); world.Strike(feeder, 1);
        float pinnerMoved = 0, feederMoved = 0;
        for (int i = 0; i < 30; i++) {
            SetNeeds(world, health: 40); world.Tick(.05f);
            pinnerMoved = Math.Max(pinnerMoved, pinner.Pos.DistanceTo(pinnedAt));
            feederMoved = Math.Max(feederMoved, feeder.Pos.DistanceTo(fedAt));
        }
        Require(pinnerMoved < .01f && feederMoved < .01f, $"a struck wolf on a pinned player should stay on the body, not move {pinnerMoved:0.00} m pinning and {feederMoved:0.00} m feeding");
        float turned = Mathf.RadToDeg(Math.Abs(Mathf.AngleDifference(feeder.Facing, fedFacing)));
        Require(feeder.Feeding && turned < 1, $"a struck feeding wolf should face back in and feed once it has reeled, not stay {turned:0} degrees turned{(feeder.Feeding ? "" : " and stop feeding")}");
    }

    private static void CheckAFeedingSpotLeavesRoomForTheWholePull() {
        var wolf = new WolfModel();
        var reserved = WolfModel.FeedingVolumes;
        Span<(Vector3 At, float Radius)> drawn = stackalloc (Vector3, float)[WolfModel.VolumeCount];
        wolf.Feed(0, 1, false);
        float outside = 0;
        for (int frame = 0; frame < 180; frame++) {
            wolf.Feed(frame / 60f, 1f / 60, false);
            wolf.Volumes(drawn);
            for (int i = 0; i < drawn.Length; i++)
                outside = Math.Max(outside, drawn[i].At.DistanceTo(reserved[i].At) + drawn[i].Radius - reserved[i].Radius);
        }
        wolf.Root.Free();
        Require(outside < .004f, $"A feeding wolf must fit in its spot through both pulls; it reached {outside:0.000} m outside.");
    }

    /// <summary>
    /// A wolf is as tall in the world, where swings are tried against it, as its model is drawn: on the ground, reared up, and
    /// through a leap for a standing player's throat, its body posed and flown onto the throat.
    /// </summary>
    private static void CheckAWolfsHeightInTheWorldFollowsItsModel(GameData data) {
        var model = new WolfModel();
        model.Stand(0, 1, false);
        float standing = ModelSteps.WolfTop(model);
        Require(Math.Abs(standing - WolfBodies.StandingTop) < .03f, $"a standing wolf's model is {standing:0.00} m tall, not {WolfBodies.StandingTop} m");
        float reared = ModelSteps.WolfTop(WolfModel.Rearing(1.1f, 0));
        Require(Math.Abs(reared - WolfBodies.RearedTop) < .05f, $"a reared wolf's model is {reared:0.00} m tall, not {WolfBodies.RearedTop} m");
        // The flight comes down on the hind paws, reared up with the jaws at the throat.
        float throat = Knockdown.Throat(Vector3.Zero, Vector2.Down, 0).Y;
        for (float progress = 0; progress <= 1; progress += .125f) {
            model.Stand(0, 1, true); model.Leap(progress, 1, jawsUp: throat);
            float flown = Movement.Rise(progress * World.LeapSeconds, World.LeapSeconds);
            float leaping = ModelSteps.WolfTop(model) + flown, world = WolfBodies.Top(new Wolf { Leap = World.LeapSeconds * (1 - progress) + 1e-4f });
            Require(Math.Abs(leaping - world) < .09f,
                $"a wolf {progress:0.000} through its leap is {leaping:0.00} m tall in its model and {world:0.00} m in the world");
        }
        Require(Math.Abs(model.Bite.Z - WolfSnap.ThroatJawsAhead) < .02f,
            $"the throat leap's jaws close {model.Bite.Z:0.00} m ahead, with reach measured at {WolfSnap.ThroatJawsAhead:0.00} m");
        model.Snap(1, 1, 0, 1);
        Require(Math.Abs(model.Bite.Z - WolfSnap.JawsAhead) < .02f && Math.Abs(model.Bite.X) < .01f,
            $"the bite should close on its hitbox when the wolf lands, with the jaw at {model.Bite}");
        model.Root.Free();
    }

    private static void CheckAWolfClosingInStopsAtBitingDistanceRatherThanOnThePlayer(GameData data) {
        var world = NightWorld(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(3, 0) });
        float nearest = float.MaxValue;
        for (int i = 0; i < 60; i++) { world.Tick(.05f); nearest = Math.Min(nearest, wolf.Pos.DistanceTo(world.Player)); }
        Require(world.Health < 100, "a wolf closing in should still bite a player standing still");
        // Its skid after a bite takes it a little nearer than where it landed.
        Require(nearest > .65f, $"a wolf should stop at biting distance rather than stand on the player, not come {nearest:0.00} m from them");
    }
    private static void CheckAWolfClosingInKeepsOffWhereAnotherTugsThePlayer(GameData data) {
        var world = NightWorld(data);
        var hut = world.Add(ThingKind.Hut, world.Player + new Vector2(0, -4));
        world.Player = Doorways.DoorPoint(hut);
        WolfSteps.StepIntoBite(world, hut, Vector2.Right * .8f);
        WolfSteps.UntilTugged(world);
        Require(world.Door == Doorway.Tugged, "a wolf should tug the player out of the doorway");
        // With a wolf at each arm, one more waits just past where the tug ends.
        foreach (int side in new[] { -1, 1 }) PlaceWolf(world, new Wolf { Pos = Doorways.DoorPoint(hut) + new Vector2(side, .2f) });
        var other = PlaceWolf(world, new Wolf { Pos = Doorways.DoorPoint(hut) + Doorways.OutOfDoor * 2 });
        float nearest = float.MaxValue;
        for (float time = 0; time < DoorTug.TugSeconds - .1f; time += .05f) {
            world.Tick(.05f);
            nearest = Math.Min(nearest, other.Pos.DistanceTo(Doorways.DoorPoint(hut) + Doorways.OutOfDoor * (DoorTug.TugDistance * DoorTug.TugProgress(world.Me.DoorTime / DoorTug.TugSeconds))));
        }
        Require(nearest > .8f, $"a wolf closing in should keep off where another wolf has tugged the player, not come {nearest:0.00} m from them");
    }
    private static void CheckTwoWolvesAtOnePlayerKeepTheirBodiesApart(GameData data) {
        var world = NightWorld(data);
        // Both close in on the player's right side, nearly along the same line.
        var first = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(3, 0), Attack = 5 });
        var second = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(3.5f, .3f), Attack = 5 });
        for (int i = 0; i < 60; i++) world.Tick(.05f);
        var a = WolfBodies.Body(first, world.Player); var b = WolfBodies.Body(second, world.Player);
        float gap = float.MaxValue;
        // Sample points along each body, nose to tail.
        for (int i = 0; i <= 20; i++) for (int j = 0; j <= 20; j++) gap = Math.Min(gap, a.Tail.Lerp(a.Nose, i / 20f).DistanceTo(b.Tail.Lerp(b.Nose, j / 20f)));
        Require(gap >= 2 * WolfBodies.WolfHalfWidth - .01f, $"two wolves at one player should keep their bodies apart, not come {gap:0.00} m from each other");
    }
}
