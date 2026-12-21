using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WolfSteps;
using static WorldSteps;

/// <summary>Checks for a wolf's bite: the windup, leap, bite, and the player's chance to get out of the way.</summary>
public static class WolfSnapChecks {
    public static void Run(GameData data) {
        Test(CheckTwoWolvesLeaveRoomForEachOthersBites, data);
        Test(CheckAStruckWolfMakesRoomToBiteBesideAnObstacle, data);
        Test(CheckAWolfTakesALastStrideBeforeItBites, data);
        Test(CheckAWolfLeadsASprintAcrossItsPath, data);
        Test(CheckAStraightDiagonalSprintPastAWolfGetsCaught, data);
        Test(CheckAWolfRunsThroughABite, data);
        Test(CheckAStraightRunnerIsCaughtOnTheLatestReport, data);
        Test(CheckStartingASprintAfterTheSnarlGetsClear, data);
        Test(CheckTurningAfterTheSnarlGetsClearAndStoppingInItsWayDoesNot, data);
        Test(CheckStoppingAsTheWolfLandsIsBitten, data);
        Test(CheckASecondWolfLeadsARunnerBetweenTheirReports, data);
        Test(CheckSlowingToAJogInTheWolfsWayIsBitten, data);
        Test(CheckAPlayerMovingOffAtBitingDistanceGetsTheWholeWarning, data);
        Test(CheckAChangeOfSprintDirectionDodges, data);
        Test(CheckAWolfMakesRoomForACloseBite, data);
        Test(CheckAWolfLeapsForwardAtAnOncomingRunner, data);
        Test(CheckACreepTowardAWolfIsNoRun, data);
        Test(CheckAJogPastAWolfAtCloseRangeCannotEvadeItsThroatLeap, data);
        Test(CheckASprintingPlayerCanDodgeAndCounter, data);
        Test(CheckAWoundedPlayerCanEvadeAThroatLeap, data);
        Test(CheckALeapStopsAtABuilding, data);
        Test(CheckSteppingIntoTheDoorwayCanEvadeABite, data);
        Test(CheckABlowThatLandsFirstStopsTheBite, data);
        Test(CheckAFirstHitSendsTheWolfAroundBeforeItAttacks, data);
        Test(CheckAWolfUsesTheClearSideAfterTheFirstHit, data);
        Test(CheckAWolfHopsAwayFromAPackmate, data);
        Test(CheckAStruckWolfRunsAnArcAfterMissingItsBite, data);
        Test(CheckAWolfBitesAClimberOnlyWithinItsReach, data);
    }

    private static void CheckTwoWolvesLeaveRoomForEachOthersBites(GameData data) {
        var world = NightWorld(data);
        var first = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Right.Rotated(-Mathf.Pi / 10) * 1.46f });
        var second = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Right.Rotated(Mathf.Pi / 10) * 1.46f });
        SnapTick(world, .2f);
        Require(WolfSnap.Winding(first) != WolfSnap.Winding(second),
            "wolves approaching from the same side should only start one bite if their landing bodies would overlap");
        SnapTick(world, .6f);
        Require(world.Health == 100 - data.WolfBite, "one wolf should land a bite while the other makes room");
    }

    private static void CheckAStruckWolfMakesRoomToBiteBesideAnObstacle(GameData data) {
        var world = NightWorld(data);
        var from = world.Player + Vector2.Right * .62f;
        var wolf = PlaceWolf(world, new Wolf { Pos = from, Aggressive = true });
        world.Add(ThingKind.Chest, from + Vector2.Right * (World.Footprint(ThingKind.Chest) + .005f));
        Require(world.CanStand(from) && !world.CanStand(from + Vector2.Right * .1f), "the chest should block a straight retreat");
        for (int i = 0; i < 30 && !WolfSnap.Winding(wolf); i++) world.Tick(.02f);
        Require(WolfSnap.Winding(wolf) && MathF.Abs(wolf.Pos.Y - from.Y) > .03f,
            "a struck wolf pressed up against a chest should run aside far enough to start another bite");
    }

    private static void CheckAWolfTakesALastStrideBeforeItBites(GameData data) {
        var world = NightWorld(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(1.05f, 0) });
        var heard = Listen(world);
        SnapTick(world, .45f);
        Require(world.Health == 100 && WolfSnap.Winding(wolf) && heard.Contains("wolf_snarl"),
            "a wolf at biting distance should snarl and take a last stride of 0.5 seconds before it bites");
        SnapTick(world, .35f);
        Require(world.Health == 100 - data.WolfBite && heard.Contains("wolf_bite"), $"a wolf should bite a player who stands still as it lands, about 0.75 seconds in: health {world.Health}");
        var bitFrom = wolf.Pos;
        float bitFacing = wolf.Heading;
        SnapTick(world, WolfSnap.SkidSeconds);
        float skidded = (wolf.Pos - bitFrom).Dot(Vector2.FromAngle(bitFacing));
        Require(skidded > .05f && skidded < WolfSnap.SkidLength + .01f,
            $"a wolf whose bite landed should skid on {WolfSnap.SkidLength} m along its leap before it turns, not {skidded:0.00} m");
        Require(world.Health == 100 - data.WolfBite, "a wolf should wait 0.6 seconds after a snap before it starts the next");
        // The wolf holds still for a moment as its bite lands, as it is drawn.
        SnapTick(world, 1.2f + World.HitStopSeconds + .03f);
        Require(world.Health == 100 - 2 * data.WolfBite, "a wolf should bite again about 1.45 seconds after its last bite");
    }

    private static void CheckAWolfLeadsASprintAcrossItsPath(GameData data) {
        foreach (float health in new[] { 100f, 49f }) {
            var world = NightWorld(data);
            SetNeeds(world, health: health);
            world.Me.Sprinting = true;
            WalkThroughSnap(world, Vector2.Right, .16f);
            var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Up * (health == 100 ? 1.3f : 3.3f) });
            WalkThroughSnap(world, Vector2.Right, 1);
            Require(health == 100 ? world.Health < health : wolf.Pinning,
                $"a wolf should lead a player already sprinting across its path (health {health})");
        }
    }

    private static void CheckAStraightDiagonalSprintPastAWolfGetsCaught(GameData data) {
        var world = NightWorld(data);
        SetNeeds(world, health: 49);
        world.Me.Sprinting = true;
        var run = Vector2.One.Normalized();
        WalkThroughSnap(world, run, .16f);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Down * 3.42f });
        WalkThroughSnap(world, run, 1);
        Require(wolf.Pinning, "the wolf should intercept a wounded runner who holds a diagonal sprint past it");
    }

    private static void CheckAWolfRunsThroughABite(GameData data) {
        var world = NightWorld(data);
        world.Me.Sprinting = true;
        WalkThroughSnap(world, Vector2.Right, .16f);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * 1.4f });
        WalkThroughSnap(world, Vector2.Right, .04f);
        Require(WolfSnap.Winding(wolf), "the wolf should start its bite behind the runner");
        for (int i = 0; i < 60 && world.Health == 100; i++) {
            var before = wolf.Pos;
            WalkThroughSnap(world, Vector2.Right, .02f);
            Require(wolf.Pos.X - before.X > .02f, "the wolf should keep running through its last stride, takeoff and contact");
        }
        Require(world.Health == 100 - data.WolfBite && wolf.Skid > 0, "the running bite should land, and leave the wolf skidding");
    }

    private static void CheckAStraightRunnerIsCaughtOnTheLatestReport(GameData data) {
        foreach (bool sprinting in new[] { false, true }) {
            var world = NightWorld(data);
            world.Me.Sprinting = sprinting;
            WalkThroughSnap(world, Vector2.Right, .16f);
            PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * 1.4f });
            // The player's own window has them a 20 Hz movement report ahead of the host's copy, which the wolf goes by.
            var reported = world.Player + Vector2.Right * world.PlayerSpeed * .05f;
            world.PlaceBiteTarget = _ => world.MoveTo(reported);
            for (int i = 0; i < 60 && world.Health == 100; i++) {
                var step = Vector2.Right * world.PlayerSpeed / 60;
                reported += step;
                world.MovePlayer(step);
                world.Tick(1f / 60);
            }
            Require(world.Health == 100 - data.WolfBite,
                $"a straight runner whose reports are ahead of the host's copy should still be bitten (sprinting {sprinting})");
        }
    }

    private static void CheckStartingASprintAfterTheSnarlGetsClear(GameData data) {
        foreach (float health in new[] { 100f, 49f }) {
            var world = NightWorld(data);
            SetNeeds(world, health: health);
            WalkThroughSnap(world, Vector2.Right, .16f);
            var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Up * (health == 100 ? 1.3f : 3.3f) });
            WalkThroughSnap(world, Vector2.Right, .18f);
            Require(WolfSnap.Winding(wolf), "the wolf should start its last stride beside the jogging player");
            world.Me.Sprinting = true;
            WalkThroughSnap(world, Vector2.Right, .8f);
            Require(wolf.Recover > 0 && world.Health == health && !wolf.Pinning,
                $"a jogger who breaks into a sprint after the snarl should outrun the landing the wolf picked (health {health})");
        }
    }

    /// <summary>
    /// With the wolf behind them, a runner who turns after the snarl gets off its line, and one who stops stands in its
    /// way: its jaws close on them as it passes.
    /// </summary>
    private static void CheckTurningAfterTheSnarlGetsClearAndStoppingInItsWayDoesNot(GameData data) {
        foreach (float health in new[] { 100f, 49f }) {
            foreach (bool sprinting in new[] { false, true }) {
                foreach (var after in new[] { Vector2.Zero, Vector2.Up }) {
                    var world = NightWorld(data);
                    SetNeeds(world, health: health);
                    world.Me.Sprinting = sprinting;
                    WalkThroughSnap(world, Vector2.Right, .16f);
                    var wolf = PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * 1.4f });
                    WalkThroughSnap(world, Vector2.Right, .24f);
                    Require(WolfSnap.Winding(wolf), "the wolf should have picked its landing behind the runner");
                    WalkThroughSnap(world, after, .7f);
                    bool bitten = health == 100 ? world.Health < health : wolf.Pinning;
                    if (after == Vector2.Zero)
                        Require(bitten && wolf.Recover == 0, $"a wolf should bite a runner who stops in its way (health {health}, sprinting {sprinting})");
                    else
                        Require(!bitten && wolf.Recover > 0, $"turning after the snarl should get clear (health {health}, sprinting {sprinting})");
                }
            }
        }
    }

    /// <summary>A runner's window can report a little late or early: stopping in the last tenth of a second is still bitten.</summary>
    private static void CheckStoppingAsTheWolfLandsIsBitten(GameData data) {
        var world = NightWorld(data);
        world.Me.Sprinting = true;
        WalkThroughSnap(world, Vector2.Right, .16f);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * 1.4f });
        for (int i = 0; i < 40 && !(WolfSnap.Active(wolf) && WolfSnap.Remaining(wolf) <= .081f); i++) WalkThroughSnap(world, Vector2.Right, .02f);
        Require(WolfSnap.InAir(wolf), "the wolf should be about to land");
        WalkThroughSnap(world, Vector2.Zero, .2f);
        Require(world.Health == 100 - data.WolfBite, "a sprinter who stops in the last tenth of a second should still be bitten");
    }

    /// <summary>
    /// While a wolf is in its bite, the host's copy of its player moves only as their window's reports come in, 20 a
    /// second. A second wolf that picks its landing between two of them still leads a straight runner and bites.
    /// </summary>
    private static void CheckASecondWolfLeadsARunnerBetweenTheirReports(GameData data) {
        // From further and further behind, so the second wolf comes within reach on one tick after another of the first's bite.
        for (float behind = 1.5f; behind < 2.05f; behind += .1f) {
            for (int phase = 0; phase < 3; phase++) {
                var world = NightWorld(data);
                world.Me.Sprinting = true;
                Vector2 window = world.Player, reported = window;
                world.PlaceBiteTarget = _ => world.MoveTo(reported);
                Wolf? second = null;
                bool began = false;
                // The copy glides after the reports for half a second before the wolves come.
                for (int tick = -30; tick < 150 && !(began && !WolfSnap.Active(second!)); tick++) {
                    if (tick == 0) {
                        PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * 1.4f });
                        second = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(-behind, 1), Galloping = true });
                    }
                    Nourished(world);
                    window += Vector2.Right * world.PlayerSpeed / 60;
                    if ((tick + 30 + phase) % 3 == 0) reported = window;
                    world.MoveTo(Net.Glide(world.Player, reported, 1f / 60));
                    world.Tick(1f / 60);
                    began |= second != null && WolfSnap.Active(second);
                }
                Require(began && second!.Skid > 0,
                    $"a second wolf should bite a straight sprinter whose reports come in between its ticks (from {behind:0.0} m behind, report {phase} ticks off): began {began}, missed {second!.Recover > 0}");
            }
        }
    }

    /// <summary>A sprinter who drops to a jog on the same line is overtaken by the leap aimed ahead of them: its jaws close on them as it passes.</summary>
    private static void CheckSlowingToAJogInTheWolfsWayIsBitten(GameData data) {
        var world = NightWorld(data);
        world.Me.Sprinting = true;
        WalkThroughSnap(world, Vector2.Right, .16f);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * 1.4f });
        WalkThroughSnap(world, Vector2.Right, .24f);
        Require(WolfSnap.Winding(wolf), "the wolf should have picked its landing behind the sprinter");
        world.Me.Sprinting = false;
        WalkThroughSnap(world, Vector2.Right, .7f);
        Require(world.Health == 100 - data.WolfBite, "a leap that passes through a sprinter who slowed to a jog should bite them");
    }

    /// <summary>
    /// A wolf standing at biting distance bites at once only a player who runs into it: one who moves away or across
    /// gets the whole last stride and leap after its snarl.
    /// </summary>
    private static void CheckAPlayerMovingOffAtBitingDistanceGetsTheWholeWarning(GameData data) {
        foreach (var (way, name) in new[] { (Vector2.Left, "away"), (Vector2.Up, "across"), (Vector2.Up.Rotated(Mathf.DegToRad(10)), "across and a little nearer") }) {
            var world = NightWorld(data);
            WalkThroughSnap(world, way, .16f);
            var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Right });
            WalkThroughSnap(world, way, .04f);
            Require(WolfSnap.Winding(wolf), $"a wolf a metre off should snarl at a player moving {name}");
            Require(WolfSnap.Remaining(wolf) > WolfSnap.Windup + WolfSnap.Flight - .1f,
                $"a player moving {name} should get the whole warning, not a bite in {WolfSnap.Remaining(wolf):0.00} s");
        }
    }

    private static void CheckAChangeOfSprintDirectionDodges(GameData data) {
        foreach (float health in new[] { 100f, 49f }) {
            var world = NightWorld(data);
            SetNeeds(world, health: health);
            world.Me.Sprinting = true;
            WalkThroughSnap(world, Vector2.Right, .16f);
            var wolf = PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * 1.4f });
            WalkThroughSnap(world, Vector2.Right, .24f);
            Require(WolfSnap.Winding(wolf), "the wolf should be on its last stride behind the sprinting player");
            WalkThroughSnap(world, Vector2.Up, .7f);
            Require(wolf.Recover > 0 && world.Health == health && !wolf.Pinning,
                $"cutting across the leap at a sprint should evade it (health {health})");
        }
    }

    private static void CheckAWolfMakesRoomForACloseBite(GameData data) {
        var world = NightWorld(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * .83f });
        for (int i = 0; i < 55 && world.Health == 100; i++) {
            var before = wolf.Pos;
            bool biting = WolfSnap.Active(wolf);
            SnapTick(world, .02f);
            if (biting)
                Require(wolf.Pos.X >= before.X - .001f, "once the wolf starts its bite it should leap forward to contact");
        }
        Require(world.Health == 100 - data.WolfBite, "a wolf starting close should make room and bite");
    }

    private static void CheckAWolfLeapsForwardAtAnOncomingRunner(GameData data) {
        foreach (float health in new[] { 100f, 49f })
            foreach (bool sprint in new[] { false, true })
                foreach (float angle in new[] { 0f, Mathf.Pi / 12 }) {
                    var world = NightWorld(data);
                    SetNeeds(world, health: health);
                    world.Me.Sprinting = sprint;
                    WalkThroughSnap(world, Vector2.Right, .12f);
                    var from = Vector2.Right.Rotated(angle) * (health == 100 ? 1.4f : 3.4f);
                    var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + from });
                    bool airborne = false;
                    for (int i = 0; i < 50 && world.Health == health && !wolf.Pinning; i++) {
                        var before = wolf.Pos;
                        WalkThroughSnap(world, Vector2.Right, .02f);
                        airborne |= WolfSnap.InAir(wolf);
                        if (WolfSnap.Active(wolf) || world.Health < health || wolf.Pinning)
                            Require((wolf.Pos - before).Dot(Vector2.FromAngle(wolf.Heading)) >= -.001f,
                                $"the wolf should travel forward in a head-on leap (health {health}, sprint {sprint}, angle {angle})");
                    }
                    Require(airborne, "the wolf should take off before hitting an oncoming runner");
                    Require(health == 100 ? world.Health < health : wolf.Pinning,
                        $"the wolf should catch an oncoming runner (health {health}, sprint {sprint}, angle {angle})");
                }
    }

    /// <summary>
    /// The server's copy of a player who has stopped creeps on toward their last report for a moment: the wolf takes that
    /// as standing still, so it takes its last stride rather than springing at once as it does at a runner coming at it.
    /// </summary>
    private static void CheckACreepTowardAWolfIsNoRun(GameData data) {
        var world = NightWorld(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Right * 3 });
        for (int i = 0; i < 60 && !WolfSnap.Active(wolf); i++) {
            world.MovePlayer(Vector2.Right * .0001f);
            SnapTick(world, .02f);
        }
        Require(WolfSnap.Winding(wolf), "a wolf should take its last stride at a player creeping toward it, as at one standing still");
    }

    private static void CheckAJogPastAWolfAtCloseRangeCannotEvadeItsThroatLeap(GameData data) {
        var world = NightWorld(data);
        SetNeeds(world, health: 49);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player - Vector2.Right * .15f });
        SnapTick(world, .02f);
        WalkThroughSnap(world, Vector2.Left, 1.1f);
        Require(wolf.Pinning, "a wounded player jogging past the wolf at close range should be caught");
    }

    private static void CheckASprintingPlayerCanDodgeAndCounter(GameData data) {
        var world = AxeNight(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(1.3f, 0) });
        var heard = Listen(world);
        SnapTick(world, .06f);
        Require(WolfSnap.Winding(wolf), "a wolf should telegraph its snap as it comes into range");
        var approach = wolf.Pos;
        float aim = wolf.Heading;
        // A short step aside is enough: the wolf keeps to the landing it picked.
        world.Me.Sprinting = true;
        WalkThroughSnap(world, Vector2.Up, .1f);
        world.Me.Sprinting = false;
        SnapTick(world, .14f);
        Require(wolf.Pos == approach && wolf.Heading == aim, "a wolf near its landing should gather where it stands with its aim fixed through the last stride");
        SnapTick(world, .54f);
        Require(world.Health == 100 && !heard.Contains("wolf_bite") && wolf.Recover > 0, "a step aside after the snarl should evade the jaws");
        Require(wolf.Pos.DistanceTo(world.Player) > WolfSnap.Reach, "the step should leave the player beyond the landing");

        var landing = wolf.Pos;
        SnapTick(world, WolfSnap.MissBound + .02f);
        var stopped = wolf.Pos;
        Require(stopped.X < approach.X - WolfSnap.MissBoundLength && wolf.Heading == aim,
            $"after missing, the wolf's run should carry it on past where the player stood, from {landing - approach} to {stopped - approach}");
        SnapTick(world, .1f);
        Require(wolf.Pos == stopped && wolf.Heading == aim && wolf.Recover > 0, "it should then stand staggering where it stopped");
        world.Attack(wolf.Pos - world.Player);
        SnapTick(world, .42f);
        Require(wolf.Health < data.WolfHealth && world.Health == 100, "a player can counter an exposed wolf after evading");
    }

    private static void CheckAWoundedPlayerCanEvadeAThroatLeap(GameData data) {
        var world = NightWorld(data);
        SetNeeds(world, health: 49);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(3, 0) });
        SnapTick(world, .06f);
        Require(wolf.Leap > 0, "a nearby wolf should commit to a throat leap at half health");
        world.Me.Sprinting = true;
        WalkThroughSnap(world, Vector2.Up, .74f);
        Require(!world.Mauled && world.Health == 49, "a throat leap that misses should leave the wounded player standing");
        var after = world.Player;
        WalkThroughSnap(world, Vector2.Right, .1f);
        Require(world.Player.X > after.X + .3f, "an avoided takedown should leave the player in control");
    }

    private static void CheckALeapStopsAtABuilding(GameData data) {
        var world = NightWorld(data);
        SetNeeds(world, health: 49);
        var wall = world.Add(ThingKind.Chest, world.Player + new Vector2(1.3f, 0));
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(3, 0) });
        SnapTick(world, .78f);
        Require(world.Health == 49 && !world.Mauled && wolf.Pos.X > wall.X + .4f && world.CanStand(wolf.Pos),
            "a throat leap should stop on its side of a solid object and miss the player behind it");
    }

    private static void CheckSteppingIntoTheDoorwayCanEvadeABite(GameData data) {
        var world = NightWorld(data);
        var hut = world.Add(ThingKind.Hut, world.Player + new Vector2(0, -4));
        world.Player = Doorways.DoorPoint(hut);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(1.3f, 0) });
        SnapTick(world, .2f);
        Require(world.Doorways.Enter(hut, false), "the player should start entering during the wolf's windup");
        SnapTick(world, .6f);
        Require(world.Door == Doorway.Entering && world.Health == 100 && wolf.Recover > 0,
            "the player should step beyond the jaws before the bite lands on the empty doorstep");
    }

    /// <summary>A blow knocks a wolf back and leaves it reeling, so one timed to land during the wolf's last stride costs it the bite.</summary>
    private static void CheckABlowThatLandsFirstStopsTheBite(GameData data) {
        var world = AxeNight(data);
        // The wolf starts its snap 0.15 seconds in, and the axe swung now comes down 0.4 seconds in, before the wolf leaps.
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(1.05f, 0), Attack = .15f });
        world.Attack(Vector2.Right);
        SnapTick(world, .3f);
        Require(WolfSnap.Winding(wolf), "the wolf should be on its last stride as the axe comes down");
        SnapTick(world, .5f);
        Require(world.Health == 100 && wolf.Health < data.WolfHealth, $"a blow that lands during a wolf's last stride should stop its bite: health {world.Health}");
    }

    private static void CheckAFirstHitSendsTheWolfAroundBeforeItAttacks(GameData data) {
        var world = AxeNight(data);
        var wolf = StillWolf(world, Vector2.Right * 1.25f);
        world.Attack(Vector2.Right);
        SnapTick(world, .44f);
        Require(wolf.Health < data.WolfHealth, "the blow should land before the wolf hops away");
        SnapTick(world, .56f);
        Require(MathF.Abs(wolf.Pos.Y - world.Player.Y) > .8f && wolf.Pos.X > world.Player.X,
            "the struck wolf should hop to the side and slide wide before running round");

        bool gotBehind = false, facedBehind = false, bounded = false, pivoted = false;
        for (int i = 0; i < 150 && !WolfSnap.Active(wolf); i++) {
            var (stage, _) = WolfCounter.Pose(wolf);
            bounded |= stage == WolfCounterStage.Bound && WolfCounter.Height(wolf) > .12f;
            pivoted |= bounded && stage == WolfCounterStage.Pivot && WolfCounter.Height(wolf) == 0;
            bool behind = wolf.Pos.X < world.Player.X - 1;
            gotBehind |= behind;
            facedBehind |= behind && Vector2.FromAngle(wolf.Heading).Dot((world.Player - wolf.Pos).Normalized()) > .99f;
            SnapTick(world, .02f);
            Require(world.Health == 100, "the wolf must not bite during either repositioning hop or its turn");
        }
        Require(bounded && pivoted && gotBehind && facedBehind && WolfSnap.Winding(wolf),
            "the wolf should bound behind the player, land and turn before its last stride into the bite");
    }

    private static void CheckAWolfUsesTheClearSideAfterTheFirstHit(GameData data) {
        var world = NightWorld(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(1.2f, 0), Id = 2 });
        world.Add(ThingKind.Chest, world.Player + new Vector2(1.45f, .58f));
        world.Strike(wolf, 1);
        SnapTick(world, .55f);
        Require(wolf.Pos.Y < world.Player.Y - .8f && world.CanStand(wolf.Pos) && world.Health == 100,
            $"the wolf should take the other side if a chest blocks the first hop, at {wolf.Pos - world.Player}");
    }

    private static void CheckAWolfHopsAwayFromAPackmate(GameData data) {
        var world = NightWorld(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(1.2f, 0), Id = 2 });
        StillWolf(world, new Vector2(1.6f, 1.1f));
        world.Strike(wolf, 1);
        SnapTick(world, .55f);
        Require(wolf.Pos.Y < world.Player.Y - .8f && WolfCounter.Active(wolf) && world.Health == 100,
            "a packmate blocking the preferred side should send the wolf hopping the other way");
    }

    private static void CheckAStruckWolfRunsAnArcAfterMissingItsBite(GameData data) {
        var world = NightWorld(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + Vector2.Right * 1.2f });
        world.Strike(wolf, 1);
        for (int i = 0; i < 175 && !WolfSnap.Winding(wolf); i++) SnapTick(world, .02f);
        Require(WolfSnap.Winding(wolf), "the struck wolf should come in for another bite");
        world.Me.Sprinting = true;
        WalkThroughSnap(world, Vector2.Up, .75f);
        Require(world.Health == 100 && wolf.Recover > 0, "the aggravated wolf should still miss a player who sidesteps the committed bite");
        SnapTick(world, WolfSnap.MissBound + .02f);
        var landing = wolf.Pos;
        var landed = landing - world.Player;
        SnapTick(world, .28f);
        Require(wolf.Pos == landing, "the missed bite should leave the wolf standing for a moment once its run has carried it on");
        SnapTick(world, .8f);
        var rounded = wolf.Pos - world.Player;
        Require(rounded.Length() > landed.Length() + .45f && MathF.Abs(landed.AngleTo(rounded)) > .25f && wolf.Galloping,
            "the wolf should run outward and around the player before closing in again");
        for (int i = 0; i < 100 && !WolfSnap.Winding(wolf); i++) SnapTick(world, .02f);
        Require(WolfSnap.Winding(wolf), "the run around the player should lead to another committed bite");
    }

    private static void CheckAWolfBitesAClimberOnlyWithinItsReach(GameData data) {
        // A leg over a 1 m wall has the climber past the lip with their feet .7 m up; a pull-up onto 1.8 m lifts them past a wolf's reach.
        foreach (var (wall, phase, reaches) in new[] { (1f, .70f, true), (1.8f, .86f, false) }) {
            var world = NightWorld(data);
            var surface = WalkingSurfaceSteps.InstallSurface(world);
            surface.Height = wall;
            world.Player = surface.Edge - Vector2.Right * 1.3f;
            for (int frame = 0; frame < 200 && !(world.Me.SurfaceCrossing.Phase >= phase); frame++)
                world.MovePlayer(Vector2.Right * (world.PlayerSpeed / 60), 1 / 60f);
            Require(world.Me.SurfaceCrossing.Crossing != null, $"the player must be partway over the {wall:F1} m wall");
            float feet = world.Footing.Of(world.Me);
            var wolf = PlaceWolf(world, new Wolf { Pos = surface.Edge - Vector2.Right * 1.4f, Heading = 0, Target = world.Me.Id });
            Require(world.WolfSnap.Commit(wolf, Vector2.Zero, throat: false) == reaches,
                $"with the climber's feet {feet:F2} m up the wall, a wolf below {(reaches ? "must" : "must not")} go for a bite");
        }
    }
}
