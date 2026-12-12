using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WolfSteps;
using static WorldSteps;

/// <summary>
/// Checks for follow mode: wolves a torch wave scared off circling the player, and what one does when the player walks at it.
/// </summary>
public static class WolfFollowChecks {
    public static void Run(GameData data) {
        Test(CheckFollowingWolvesGoingOneWaySpreadRoundThePlayerAndKeepCircling, data);
        Test(CheckEachFollowingWolfWalksItsOwnWayRound, data);
        Test(CheckHuntersCircleALitCampfireInsteadOfClosingIn, data);
        Test(CheckAStruckWolfBitesThroughTheFireWhileTheOthersCircle, data);
        Test(CheckABoldWolfCanPinThroughTheFire, data);
        Test(CheckAFifthWolfBreaksTheCampfireCircle, data);
        Test(CheckAHunterGoesAroundFireToReachPreyOutsideIt, data);
        Test(CheckAWolfWalkedAtStandsBracedWhereItIs, data);
        Test(CheckAWolfFollowingAloneRunsOutOfSightAndLeavesThePlayerAlone, data);
        Test(CheckAmongOthersAWolfWalkedAtGrowlsThenThePackInSightTurnsOnThePlayerForGood, data);
        Test(CheckAWolfWhoseFellowFollowersAreOutOfSightRunsAsOneAlone, data);
        Test(CheckWolvesWavedAtUpCloseWalkBackOutToTheirCircles, data);
        Test(CheckAWolfBackingOffAloneRunsFromAPlayerWhoComesAfterIt, data);
        Test(CheckAmongOthersAWolfBackingOffStandsItsGroundWhenThePlayerComesAfterIt, data);
        Test(CheckAWaveAtABracedWolfSendsItBackOutToItsCircle, data);
    }

    /// <summary>Four wolves already chasing back out of the firelight and circle without biting.</summary>
    private static void CheckHuntersCircleALitCampfireInsteadOfClosingIn(GameData data) {
        var world = NightWorld(data);
        var centre = world.Player = Terrain.Spawn;
        var wolves = Enumerable.Range(0, 4).Select(i => PlaceWolf(world, new Wolf {
            Pos = centre + Vector2.Right.Rotated(i * Mathf.Tau / 4) * 3,
            Galloping = true
        })).ToArray();
        world.Add(ThingKind.Campfire, centre).Burn = 90;
        WolfTick(world, .4f, wolves);
        Require(wolves.All(w => w.Pos.DistanceTo(centre) > 3), "the lit fire should make every chaser back off at once");
        WolfTick(world, 30, wolves);
        Require(wolves.All(w => !world.Protected(w.Pos) && w.Pos.DistanceTo(centre) < 8),
            "wolves should stay close enough to circle but outside the firelight");
        var from = wolves.Select(w => (w.Pos - centre).Angle()).ToArray();
        WolfTick(world, 3, wolves);
        float[] turns = wolves.Select((wolf, i) => Math.Abs(Mathf.AngleDifference(from[i], (wolf.Pos - centre).Angle()))).ToArray();
        Require(turns.All(turn => turn > .08f), $"every wolf should move around the campfire, turns were {string.Join(", ", turns)}");
        Require(world.Health == 100, "four wolves should not bite someone in the firelight");
    }

    private static void CheckAStruckWolfBitesThroughTheFireWhileTheOthersCircle(GameData data) {
        var world = AxeNight(data);
        var centre = Terrain.Spawn;
        world.Player = centre + Vector2.Right * (World.FireReach - .1f);
        var fire = world.Add(ThingKind.Campfire, centre);
        fire.Burn = 90;
        var struck = StillWolf(world, Vector2.Right * 1.1f);
        var wary = PlaceWolf(world, new Wolf { Pos = centre + Vector2.Left * 6.3f });
        world.Attack(Vector2.Right);
        SnapTick(world, .5f);
        Require(struck.Health < data.WolfHealth && WolfCounter.Active(struck),
            "a hit from just inside the light should start the wolf's usual counter");
        for (int i = 0; i < 50 && world.Health == 100; i++) {
            WolfTick(world, .1f, struck, wary);
            Require(!world.Protected(wary.Pos) && !WolfSnap.Active(wary), "an unstruck wolf should still circle outside the light");
        }
        Require(fire.Burn > 0 && world.Protected(world.Player) && world.Health < 100,
            "the wolf that was hit should bite without waiting for a full pack or for the fire to go out");
    }

    private static void CheckABoldWolfCanPinThroughTheFire(GameData data) {
        var world = NightWorld(data);
        world.Player = Terrain.Spawn;
        world.Add(ThingKind.Campfire, world.Player).Burn = 90;
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Right * 2, Follow = FollowStage.Bold });
        SetNeeds(world, health: World.TakedownHealth);
        SnapTick(world, .02f);
        Require(wolf.Leap > 0, "the wolf that turned on the player should wind up for a throat leap inside the light");
        SnapTick(world, 1);
        Require(wolf.Pinning && world.Mauled, "the campfire should not prevent a bold wolf from pinning the player");
    }

    /// <summary>A fifth nearby wolf makes the same circle give way to an attack through the firelight.</summary>
    private static void CheckAFifthWolfBreaksTheCampfireCircle(GameData data) {
        var world = NightWorld(data);
        var centre = Terrain.Spawn;
        // Near the edge of the light, two of the circlers are more than 9 m from the player but still near the same fire.
        world.Player = centre + Vector2.Right * 4;
        var fire = world.Add(ThingKind.Campfire, centre);
        fire.Burn = 90;
        var wolves = Enumerable.Range(0, 5).Select(i => PlaceWolf(world, new Wolf {
            Pos = centre + Vector2.Right.Rotated(i * Mathf.Tau / 5) * (i == 4 ? 12 : 6.5f),
            Howl = i == 4 ? 5 : 0
        })).ToArray();
        var told = new System.Collections.Generic.List<string>();
        world.Notify += told.Add;
        WolfTick(world, .4f, wolves);
        Require(!told.Contains("The pack has you surrounded. They attack!"), "a distant fifth wolf should not count yet");
        wolves[4].Pos = centre + new Vector2(-5, -4);
        wolves[4].Howl = 0;
        WolfTick(world, 3, wolves);
        Require(told.Count(message => message == "The pack has you surrounded. They attack!") == 1,
            "a fifth nearby wolf should start the same pack attack as a lit torch");
        Require(fire.Burn > 0 && world.Health < 100, "the pack should come through the still-lit fire and land a bite");
    }

    private static void CheckAHunterGoesAroundFireToReachPreyOutsideIt(GameData data) {
        var world = NightWorld(data);
        var centre = Terrain.Spawn;
        world.Player = centre + Vector2.Left * 8;
        var fire = world.Add(ThingKind.Campfire, centre);
        fire.Burn = 90;
        var wolf = PlaceWolf(world, new Wolf { Pos = centre + Vector2.Right * (World.FireReach + .04f), Galloping = true });
        WolfTick(world, 2, wolf);
        Require(Math.Abs(wolf.Pos.Y - centre.Y) > 1.5f,
            $"the wolf should go around the fire, not bounce along the line through it, but it only reached {wolf.Pos - centre}");
        for (int i = 0; i < 120 && world.Health == 100; i++) {
            WolfTick(world, .1f, wolf);
            Require(!world.Protected(wolf.Pos), "a lone wolf should stay outside the light while going around it");
        }
        Require(fire.Burn > 0 && world.Health < 100, "a wolf should reach prey on the far side of a still-lit fire");
    }

    /// <summary>A wave at wolves nearer than the 2 m where they would run or stand their ground sends them back to their circles first, one or several.</summary>
    private static void CheckWolvesWavedAtUpCloseWalkBackOutToTheirCircles(GameData data) {
        foreach (int count in new[] { 1, 2 }) {
            var (world, wolves) = WavedAtUpClose(data, count, 1.95f);
            WolfTick(world, 8, wolves);
            Require(wolves.All(w => w.Health == data.WolfHealth), "a wave should leave the wolves just beyond the flame unharmed");
            Require(wolves.All(w => w.Follow == FollowStage.Circling), $"{count} wolves waved at just under 2 m off should back off and circle, not be {string.Join(", ", wolves.Select(w => w.Follow))}");
            Require(wolves.All(w => Math.Abs(w.Pos.DistanceTo(world.Player) - World.StalkDistance) <= WolfFollow.Wander + .2f),
                $"wolves waved at up close should walk back out to about {World.StalkDistance} m, not {string.Join(", ", wolves.Select(w => $"{w.Pos.DistanceTo(world.Player):0.0}"))} m");
            Require(world.Health == 100, "wolves backing off should not bite");
        }
    }

    /// <summary>Any step toward a lone wolf that is still backing off is a chase: it runs out of the player's line of sight.</summary>
    private static void CheckAWolfBackingOffAloneRunsFromAPlayerWhoComesAfterIt(GameData data) {
        var (world, wolves) = WavedAtUpClose(data, 1, 2.5f);
        var wolf = wolves[0];
        WolfTick(world, .3f, wolf);
        Require(wolf.Follow == FollowStage.BackingOff, "a wolf waved at 2.5 m off should still be backing off a moment later");
        WalkTo(world, wolf, wolf.Pos.DistanceTo(world.Player) - .1f);
        WolfTick(world, .1f, wolf);
        Require(wolf.Follow == FollowStage.Routed, $"a lone wolf backing off should run when the player steps after it, not be {wolf.Follow}");
    }

    /// <summary>Among others, a wolf still backing off that the player comes after stands its ground at once: braced and growling, and at 2 m the pack turns.</summary>
    private static void CheckAmongOthersAWolfBackingOffStandsItsGroundWhenThePlayerComesAfterIt(GameData data) {
        var (world, wolves) = WavedAtUpClose(data, 2, 2.5f);
        var (wolf, other) = (wolves[0], wolves[1]);
        WolfTick(world, .3f, wolves);
        Require(wolves.All(w => w.Follow == FollowStage.BackingOff), "wolves waved at 2.5 m off should still be backing off a moment later");
        // Each has growled once as it came near; from here only one standing its ground growls.
        var heard = Listen(world);
        WolfTick(world, .3f, wolves);
        Require(!heard.Contains("wolf_growl_approaching"), "wolves should back off in silence while the player stands");
        // The wolves are 15 degrees either side of east: a step a little west of north goes toward the first and away from the other.
        world.Player += Vector2.Right.Rotated(Mathf.DegToRad(-100)) * .1f;
        WolfTick(world, .1f, wolves);
        Require(wolf.Follow == FollowStage.Braced, $"among others, a wolf backing off should stand braced when the player steps after it, not be {wolf.Follow}");
        Require(other.Follow == FollowStage.BackingOff, "a wolf the player did not step toward should go on backing off");
        WalkTo(world, wolf, 2.8f);
        WolfTick(world, .1f, wolves);
        Require(heard.Contains("wolf_growl_approaching"), "a wolf that stood its ground should growl once the player is within 3 m");
        WalkTo(world, wolf, 1.9f);
        WolfTick(world, .1f, wolves);
        Require(wolves.All(w => w.Follow == FollowStage.Bold), "among others, coming within 2 m of a wolf that stood its ground should set the pack on the player");
    }

    /// <summary>A second wave does what a first one would from there: a braced wolf walks back out to its circle.</summary>
    private static void CheckAWaveAtABracedWolfSendsItBackOutToItsCircle(GameData data) {
        var (world, wolf) = Followed(data, 1);
        WalkTo(world, wolf, 2.8f);
        WolfTick(world, 1, wolf);
        var stood = wolf.Pos;
        Require(wolf.Follow == FollowStage.Braced, "a following wolf the player has walked up to should stand braced");
        world.UseTorch(wolf.Pos - world.Player);
        WolfTick(world, 4, wolf);
        Require(wolf.Follow == FollowStage.Circling && wolf.Pos.DistanceTo(world.Player) >= WolfFollow.BraceFrom && wolf.Pos != stood,
            $"a wave at a braced wolf should send it back out to its circle, not leave it {wolf.Follow} {wolf.Pos.DistanceTo(world.Player):0.0} m off");
    }

    /// <summary>Only followers within the player's line of sight count as others: one left out of sight does not make a wolf stand its ground.</summary>
    private static void CheckAWolfWhoseFellowFollowersAreOutOfSightRunsAsOneAlone(GameData data) {
        var (world, wolf) = Followed(data, 1);
        var far = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(0, data.SightRadius + 25), Follow = FollowStage.Circling });
        var heard = Listen(world);
        WalkTo(world, wolf, 2.6f);
        WolfTick(world, 1, wolf, far);
        Require(!heard.Contains("wolf_growl_approaching"), "a wolf whose fellow followers are out of sight should stand silent, as one alone does");
        WalkTo(world, wolf, 1.9f);
        WolfTick(world, .2f, wolf, far);
        Require(wolf.Follow == FollowStage.Routed && far.Following, "a wolf whose fellow followers are out of sight should run when the player comes within 2 m");
    }

    /// <summary>
    /// Wolves going clockwise walk the lane outside the circle and the others the one inside it, nearer the player.
    /// </summary>
    private static void CheckFollowingWolvesGoingOneWaySpreadRoundThePlayerAndKeepCircling(GameData data) {
        foreach (int way in new[] { 1, -1 }) {
            var world = TorchNight(data);
            // All three come from the east, within the swing that scares them, and circle the same way.
            var wolves = new[] { 0f, 12, -12 }.Select(degrees => PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(6, 0).Rotated(Mathf.DegToRad(degrees)), Round = way })).ToArray();
            world.UseTorch(Vector2.Right);
            Require(wolves.All(w => w.Following), "a torch waved at three wolves should put all three in follow mode");
            WolfTick(world, 45, wolves);
            float[] bearings = wolves.Select(w => Mathf.RadToDeg((w.Pos - world.Player).Angle())).OrderBy(b => b).ToArray();
            float[] gaps = { bearings[1] - bearings[0], bearings[2] - bearings[1], 360 - (bearings[2] - bearings[0]) };
            Require(gaps.All(gap => gap is > 80 and < 160), $"three following wolves going the way {way} should spread about a third of a circle apart, not {string.Join(", ", gaps.Select(g => $"{g:0}"))} degrees");
            Require(wolves.All(w => Math.Abs(w.Pos.DistanceTo(world.Player) - World.StalkDistance) <= WolfFollow.Wander + .2f),
                $"following wolves should keep about {World.StalkDistance} m off, not {string.Join(", ", wolves.Select(w => $"{w.Pos.DistanceTo(world.Player):0.0}"))} m");
            var before = wolves.Select(w => w.Pos).ToArray();
            WolfTick(world, 3, wolves);
            Require(wolves.All(w => w.Follow == FollowStage.Circling), $"following wolves going the way {way} should not stand braced round a player who stands still");
            Require(wolves.Zip(before).All(pair => pair.First.Pos.DistanceTo(pair.Second) > 1.5f), $"following wolves going the way {way} should keep circling, not hold their places");
            Require(world.Health == 100, "following wolves should not bite");
        }
    }

    /// <summary>A following wolf is given its way round the player at random, and goes round them that way at a walk, however far off they get.</summary>
    private static void CheckEachFollowingWolfWalksItsOwnWayRound(GameData data) {
        var (world, _) = Followed(data, 4);
        var wolves = world.Wolves.ToArray();
        Require(wolves.All(w => w.Round is 1 or -1), "each following wolf should be given a way round the player");
        Require(wolves.Any(w => w.Round == 1) && wolves.Any(w => w.Round == -1), "following wolves should not all be given the same way round");
        // Wolves going the same way first spread apart, which can take one of them back a little.
        WolfTick(world, 30, wolves);
        var from = wolves.Select(w => (w.Pos - world.Player).Angle()).ToArray();
        WolfTick(world, 3, wolves);
        for (int i = 0; i < wolves.Length; i++)
            Require(Mathf.AngleDifference(from[i], (wolves[i].Pos - world.Player).Angle()) * wolves[i].Round > .2f, $"a following wolf given the way {wolves[i].Round} should go round the player that way");
        // The player is suddenly 12 m off: the wolves come after them at a walk, 1.5 m a second.
        world.Player += new Vector2(0, 12);
        var left = wolves.Select(w => w.Pos).ToArray();
        WolfTick(world, 2, wolves);
        float walk = data.WolfTrot / 2;
        Require(wolves.Zip(left).All(pair => pair.First.Pos.DistanceTo(pair.Second) is > 2 and <= 2 * 1.02f * 1.5f) && walk == 1.5f,
            $"following wolves should come after a player who got away at a walk, not {string.Join(", ", wolves.Zip(left).Select(pair => $"{pair.First.Pos.DistanceTo(pair.Second) / 2:0.0}"))} m a second");
    }

    /// <summary>A following wolf the player walks up to stands braced where it is: it turns to face them about its hips, which stay put.</summary>
    private static void CheckAWolfWalkedAtStandsBracedWhereItIs(GameData data) {
        var (world, wolf) = Followed(data, 1);
        WalkTo(world, wolf, 3);
        var stood = WolfSteps.Hips(wolf);
        WolfTick(world, 2, wolf);
        float moved = WolfSteps.Hips(wolf).DistanceTo(stood);
        Require(wolf.Follow == FollowStage.Braced && moved < .01f, $"a following wolf the player has walked up to should stand braced where it is, not move its hips {moved:0.00} m");
        world.Player += (world.Player - wolf.Pos).Normalized() * 2;
        WolfTick(world, 2, wolf);
        Require(wolf.Follow == FollowStage.Circling && wolf.Pos != stood, "a braced wolf should circle again once the player has backed off");
    }

    private static void CheckAWolfFollowingAloneRunsOutOfSightAndLeavesThePlayerAlone(GameData data) {
        var (world, wolf) = Followed(data, 1);
        var heard = Listen(world);
        WalkTo(world, wolf, 2.5f);
        WolfTick(world, 1, wolf);
        Require(wolf.Following && !heard.Contains("wolf_growl_approaching"), "a wolf following alone should stand silent until the player is 2 m off");
        WalkTo(world, wolf, 1.9f);
        WolfTick(world, .2f, wolf);
        Require(wolf.Follow == FollowStage.Routed && world.Health == 100, "a wolf following alone should run when the player comes within 2 m");
        WolfTick(world, 4, wolf);
        Require(wolf.Target == 0 && wolf.Mode == WolfMode.Patrol && wolf.Pos.DistanceTo(world.Player) > data.SightRadius,
            $"a wolf that ran should patrol again once out of the player's line of sight, not hunt {wolf.Target} from {wolf.Pos.DistanceTo(world.Player):0.0} m");
        WolfTick(world, 3, wolf);
        Require(wolf.Target == 0, "a wolf that ran should leave the player alone while it stays within smell of them");
        wolf.Pos = world.Player + new Vector2(data.SmellRadius + 5, 0);
        WolfTick(world, .2f, wolf);
        wolf.Pos = world.Player + new Vector2(data.SmellRadius - 5, 0);
        WolfTick(world, .2f, wolf);
        Require(wolf.Target == world.Me.Id, "a wolf that ran should smell the player again once it has been out of smell range of them");
    }

    private static void CheckAmongOthersAWolfWalkedAtGrowlsThenThePackInSightTurnsOnThePlayerForGood(GameData data) {
        var (world, wolf) = Followed(data, 2);
        var other = world.Wolves.Single(w => w != wolf);
        // A third follows from well beyond the player's line of sight, where it was left behind, and comes on at a walk.
        var far = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(0, data.SightRadius + 25), Follow = FollowStage.Circling });
        var all = new[] { wolf, other, far };
        var heard = Listen(world);
        // Turning to face the player about its hips brings the wolf's middle up to 0.3 m nearer them.
        WalkTo(world, wolf, 3.45f);
        WolfTick(world, 1, all);
        Require(wolf.Pos.DistanceTo(world.Player) > WolfFollow.GrowlFrom, "a wolf the player stops 3.45 m from should still be over 3 m off once it has turned to them");
        Require(wolf.Follow == FollowStage.Braced && !heard.Contains("wolf_growl_approaching"), "a wolf standing its ground should not growl until the player is 3 m off");
        WalkTo(world, wolf, 2.6f);
        WolfTick(world, WolfFollow.GrowlEvery + .5f, all);
        Require(DoorCheckSteps.Heard(heard, "wolf_growl_approaching") == 2, $"a wolf standing its ground should growl again and again from 3 m, not {DoorCheckSteps.Heard(heard, "wolf_growl_approaching")} times in 4 seconds");
        Require(wolf.Follow == FollowStage.Braced && world.Health == 100, "a growling wolf should still hold back while the player keeps 2 m off");
        WalkTo(world, wolf, 1.9f);
        WolfTick(world, .2f, all);
        Require(wolf.Follow == FollowStage.Bold && other.Follow == FollowStage.Bold, "among others, a wolf the player comes within 2 m of should set every wolf in sight on them");
        Require(far.Following && far.Pos.DistanceTo(world.Player) > data.SightRadius, "a wolf out of the player's line of sight should keep following");
        WolfTick(world, 2, all);
        Require(world.Health < 100, "wolves that turned on the player should attack");
        world.UseTorch(wolf.Pos - world.Player);
        Require(wolf.Follow == FollowStage.Bold, "a wolf that turned on the player should never be scared by a torch again");
    }
}
