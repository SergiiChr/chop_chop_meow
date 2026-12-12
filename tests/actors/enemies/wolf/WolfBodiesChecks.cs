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
        Test(CheckTheSpaceFeedingAndPinningWolvesTakeCoversTheirModels);
        Test(CheckEachWolfOfAPackRoundAPinnedPlayerFeedsOrPatrolsOn, data);
        Test(CheckWolvesFeedingRoundAPinnedPlayerKeepClearOfEachOtherAndThePinningWolf, data);
        Test(CheckABlowLeavesThePinningAndAFeedingWolfOnTheBody, data);
    }

    /// <summary>
    /// The space the game gives a feeding wolf and a wolf pinning a player covers each of them as drawn, through every
    /// pull and shake, but for the pinning wolf's forelegs on the player's chest.
    /// </summary>
    private static void CheckTheSpaceFeedingAndPinningWolvesTakeCoversTheirModels() {
        static float Outside((float Ahead, float Aside, float Up, float Radius)[] space, IEnumerable<(Vector3 At, float Radius)> volumes) =>
            volumes.Max(v => space.Min(g => new Vector3(Math.Abs(v.At.X) - Math.Abs(g.Aside), v.At.Y - g.Up, v.At.Z - g.Ahead).Length() + v.Radius - g.Radius));
        float feeding = Outside(WolfFeeding.FeederSpace, WolfModel.FeedingVolumes);
        var toward = Vector2.Down;
        var pinner = WolfHunt.OverThroat(Vector2.Zero, toward, float.PositiveInfinity);
        float pinning = Outside(WolfFeeding.PinnerSpace, PinningVolumes(Placed(pinner, (-toward).Angle()), Knockdown.Throat(Vector3.Zero, toward, float.PositiveInfinity)));
        Require(feeding < .005f && pinning < .005f, $"the space the game gives a wolf should cover its model, not leave it {feeding:0.000} m out feeding and {pinning:0.000} m out pinning");
    }

    /// <summary>
    /// The wolves feeding round a pinned player keep their bodies clear of each other and of the wolf pinning them through
    /// every pull, with their jaws on the body.
    /// </summary>
    private static void CheckWolvesFeedingRoundAPinnedPlayerKeepClearOfEachOtherAndThePinningWolf(GameData data) {
        var (world, pinner, feeders, _) = PackOnAPinnedPlayer(data);
        var body = WolfFeeding.Lying(world.Player, world.Me.DownedToward);
        var throat = Knockdown.Throat(new Vector3(world.Player.X, 0, world.Player.Y), world.Me.DownedToward, float.PositiveInfinity);
        var pinnerAt = Placed(pinner.Pos, pinner.Facing);
        var pinning = PinningVolumes(pinnerAt, throat).Select(v => (pinnerAt * v.At, v.Radius)).ToList();
        var crown = body.Feet + body.Length + body.Length.Normalized() * WolfFeeding.HeadPast;
        static float Into(IEnumerable<(Vector3 At, float Radius)> a, IEnumerable<(Vector3 At, float Radius)> b) =>
            a.Max(x => b.Max(y => x.Radius + y.Radius - x.At.DistanceTo(y.At)));
        for (int i = 0; i < feeders.Count; i++) {
            var at = Placed(feeders[i].Pos, feeders[i].Facing);
            var feeding = WolfModel.FeedingVolumes.Select(v => (at * v.At, v.Radius)).ToList();
            float intoPinner = Into(feeding, pinning);
            Require(intoPinner <= 0, $"a wolf feeding at {feeders[i].Pos - world.Player} should keep clear of the wolf pinning the player, not come {intoPinner:0.00} m into it");
            for (int j = i + 1; j < feeders.Count; j++) {
                var other = Placed(feeders[j].Pos, feeders[j].Facing);
                float intoOther = Into(feeding, WolfModel.FeedingVolumes.Select(v => (other * v.At, v.Radius)));
                Require(intoOther <= 0, $"two wolves feeding at {feeders[i].Pos - world.Player} and {feeders[j].Pos - world.Player} should keep clear of each other, not come {intoOther:0.00} m into each other");
            }
            var jaws = at * WolfModel.FeedingBite;
            var bite = new Vector2(jaws.X, jaws.Z);
            float off = Geometry2D.GetClosestPointToSegment(bite, body.Feet, crown).DistanceTo(bite);
            Require(off <= WolfFeeding.TrunkSide + .01f, $"a feeding wolf's jaws should close on the body, not {off:0.00} m from the middle of it");
        }
    }

    /// <summary>
    /// Four wolves come at a badly hurt player out in the open: one pins them, and each of the other three goes to a
    /// spot of its own at the body and feeds there, or, with no spot left clear of the rest, goes back to patrolling and
    /// leaves the player alone while the body stays full.
    /// </summary>
    private static void CheckEachWolfOfAPackRoundAPinnedPlayerFeedsOrPatrolsOn(GameData data) {
        var (world, _, feeders, left) = PackOnAPinnedPlayer(data);
        Require(feeders.Count > 0 && left.Count > 0, $"of three wolves at a pinned player, some should feed and the rest find no room and patrol on, not {feeders.Count} feed and {left.Count} leave");
        for (int i = 0; i < 40; i++) { SetNeeds(world, health: 40); world.Tick(.05f); }
        Require(left.All(wolf => wolf.Target == 0 && wolf.Mode == WolfMode.Patrol), "a wolf that found no room at a pinned player should not come back while the body is full");
    }

    /// <summary>
    /// A blow on the wolf pinning a player and on one feeding beside them leaves both on the body, as they are drawn
    /// reeling where they stand: neither is thrown off it, and once it has reeled the feeding one faces in and feeds again.
    /// </summary>
    private static void CheckABlowLeavesThePinningAndAFeedingWolfOnTheBody(GameData data) {
        var (world, pinner, feeders, _) = PackOnAPinnedPlayer(data);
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
