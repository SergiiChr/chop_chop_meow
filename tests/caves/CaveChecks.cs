using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static CaveSteps;

/// <summary>Checks of the valley's caves: the way in and out, the ceilings, the torch in a crawl and what lies in them.</summary>
public static class CaveChecks {
    public static void Run(GameData data) {
        Test(CheckThePlayerWalksInThroughX1AndBackOut, data);
        Test(CheckWalkingOnAtASlantKeepsThePlayerUnderground, data);
        Test(CheckTheWayToTheCampfireRoomIsLowThenStandingThenACrawl, data);
        Test(CheckEveryPassageLiesBehindTheCliffs);
        Test(CheckEveryWayToADenEndsInACrawl);
        Test(CheckACrawlGatesWhatLiesPastTheRoomAndTheFirstFork, data, slow: true);
        Test(CheckAPlayerJogsAndSprintsOnlyWhereTheyCanStand, data);
        Test(CheckACrawlingArmNeverFlipsOver);
        Test(CheckWeaponSwingsKeepMovingUnderALowCeiling);
        Test(CheckPassagesCrossingAtDifferentHeightsDoNotJoin, data);
        Test(CheckWallsStopThePlayer, data);
        Test(CheckAPlayerNeverGetsStuckWhereTheyCanWalkTo, slow: true);
        Test(CheckEveryJunctionIsWalkedThroughWithoutStopping, data, slow: true);
        Test(CheckEveryPassageIsWalkedWithTheKeysWithoutStopping, data, slow: true);
        Test(CheckEveryPassageIsWalkedOnSlowFramesWithoutStopping, data, slow: true);
        Test(CheckNoThinWallStandsBetweenTwoPassagesSideBySide);
        Test(CheckALitTorchBurnsOnlyInACrawl, data);
        Test(CheckTheFirstBurnSaysSoAndBringsUpTheLanternGoal, data);
        Test(CheckTheBlockedExitSaysSoOnArrival, data);
        Test(CheckThePileKeepsItsPageUntilTaken, data);
        Test(CheckTheOldCampfireGivesItsPageThenBurnsLikeAnyCampfire, data);
        Test(CheckTheDeadLeftAPickaxeAndATorch, data);
        Test(CheckAPlayerUndergroundComesBackFromASave, data);
        Test(CheckTheHostTakesAGuestsCaveReportsFromAnyDistance, data);
        Test(CheckValleyWolvesNeitherSmellNorWaitOnAPlayerInTheCaves, data);
    }

    private static void CheckValleyWolvesNeitherSmellNorWaitOnAPlayerInTheCaves(GameData data) {
        var world = NightWorld(data);
        PutInCave(world, ValleyCaves.Map.Tunnels[0].At(4));
        var outside = ValleyCaves.Entrance - ValleyCaves.Inward * 4;
        var wolf = PatrolWolf(world, new Wolf { Pos = outside, Heading = (-ValleyCaves.Inward).Angle() });
        SafeTick(world, .1f);
        Require(wolf.Target == 0, "a wolf in the valley should not take a player in the caves behind the cliff as its prey");
        Require(world.Unseen(outside), "a player in the caves should not count as seeing the valley over them, so a den by them still lets its wolves out");
    }

    private static void CheckTheHostTakesAGuestsCaveReportsFromAnyDistance(GameData data) {
        var world = EmptyWorld(data);
        var way = ValleyCaves.Map.Tunnels[0];
        // From the valley, well away from the mouth, as after reports of the walk in were lost on the line.
        world.Player = ValleyCaves.Entrance - ValleyCaves.Inward * 8;
        world.Tick(.05f);
        var deep = way.At(10);
        world.Caves.MoveGuest(ValleyCaves.Ground(deep), deep.Y, 0);
        Require(world.Caves.Underground && world.Player.DistanceTo(ValleyCaves.Ground(deep)) < .01f,
            "the host should put a guest underground where their report says, however far from the last one");
        Require(world.Me.Busy, "a guest walking underground should count as moving, so nothing is hand crafted between steps");
        var further = way.At(16);
        world.Caves.MoveGuest(ValleyCaves.Ground(further), further.Y, 0);
        Require(world.Player.DistanceTo(ValleyCaves.Ground(further)) < .01f, "the host should follow a guest's report six metres on along the passage");
        var outside = ValleyCaves.Entrance - ValleyCaves.Inward * 6;
        world.Caves.MoveGuest(outside, null, 0);
        Require(!world.Caves.Underground && world.Player.DistanceTo(outside) < .01f,
            "the host should bring a guest back to the surface when their report says they are out, however deep it last had them");
    }

    private static void CheckThePlayerWalksInThroughX1AndBackOut(GameData data) {
        var world = EmptyWorld(data);
        WalkIntoCave(world);
        Require(world.Caves.Stance == CaveStance.Bent, "the way in from X1 should be low enough to bend under");
        Walk(world, -ValleyCaves.Inward, 4);
        Require(!world.Caves.Underground, "walking back out of X1 should bring the player up to the surface");
        Require(world.CanStand(world.Player), $"the player should come out on open ground, but stands at {world.Player}");
    }

    private static void CheckWalkingOnAtASlantKeepsThePlayerUnderground(GameData data) {
        var world = EmptyWorld(data);
        // Held at a slant to the way in, from a spot in front of the cliff that it leads into the mouth from, all the way in:
        // the player rubs along the wall where the passage bends away.
        var held = ValleyCaves.Inward.Rotated(.45f);
        world.Player = ValleyCaves.Entrance - held * 2.5f;
        bool went = false;
        for (int step = 0; step < 240; step++) {
            world.MovePlayer(held * .04f);
            world.Tick(.025f);
            if (went) Require(world.Caves.Underground, $"a player walking on into the cave should stay underground, but came up at {world.Player}, {(world.Player - ValleyCaves.Entrance).Dot(ValleyCaves.Inward):0.00} m in from the mouth, after {step} steps");
            went |= world.Caves.Underground;
        }
        Require(went, "holding a slant toward X1 from in front of the cliff should walk the player into it");
    }

    private static void CheckACrawlingArmNeverFlipsOver() {
        // Through one cycle of the crawl in sixty steps, as many as it is drawn in at a crawl's pace:
        // no angle of either arm jumps from one step to the next.
        foreach (var (hands, torch, lantern) in new[] { ("nothing in hand", false, false), ("a torch", true, false), ("a lantern", false, true) }) {
            var before = CavePoses.PoseAt(0, 0, 1, 1, torch, lantern, 0, 0);
            for (int step = 1; step <= 60; step++) {
                var pose = CavePoses.PoseAt(0, CavePoses.CrawlStride * step / 60, 1, 1, torch, lantern, 0, 0);
                foreach (var (angle, was, now) in new[] {
                    ("left shoulder", before.RaiseL, pose.RaiseL), ("right shoulder", before.RaiseR, pose.RaiseR),
                    ("left elbow", before.ElbowL, pose.ElbowL), ("right elbow", before.ElbowR, pose.ElbowR),
                    ("left arm's roll", before.ArmRollL, pose.ArmRollL), ("right arm's roll", before.ArmRollR, pose.ArmRollR),
                })
                    Require(Math.Abs(Mathf.Wrap(now - was, -180, 180)) < 12, $"crawling with {hands}, the {angle} should turn smoothly, but jumps from {was:0} to {now:0} degrees at step {step} of 60");
                before = pose;
            }
        }
    }

    private static void CheckWeaponSwingsKeepMovingUnderALowCeiling() {
        var gait = new CaveGait();
        gait.Step(Vector2.Zero, 0, CaveStance.Bent, 0);
        var rig = new ActorRig(ActorSkin.Player);
        foreach (var action in Enum.GetValues<ActorAction>()) {
            if (!ActorAnimation.SwingsOnTheMove(action)) continue;
            bool left = action == ActorAction.TorchSwing;
            var actor = new ActorState();
            var weapon = WeaponSwing.Of(action);
            var model = weapon != null ? rig.Root.GetNode<Node3D>($"WeaponModels/{action}") : null;
            Vector3 previousHand = default, previousEnd = default, start = default;
            float travel = 0;
            int length = (int)MathF.Ceiling(60 * ActorAnimation.Duration(action));
            for (int frame = -1; frame <= length + 14; frame++) {
                bool active = frame >= 0 && frame < length;
                actor.Update(Vector2.Zero, active ? action : ActorAction.Idle, Vector2.Right, 1f / 60);
                var pose = gait.Pose(actor.Pose, actor, weapon?.Item, left, false, 0, 0);
                rig.Show(pose, ActorAnimation.Tool(action), false, lit: left);
                if (gait.RightGrip is Basis aim) rig.AimRightGrip(aim);
                var fist = rig.Fist(left);
                Require(pose.HipHeight < .65f && pose.Lean > 45, $"The player should stay bent throughout {action}");
                if (frame < 0) start = fist;
                else Require(previousHand.DistanceTo(fist) < .3f, $"The striking hand jumped during {action} at frame {frame}");
                previousHand = fist;
                travel = Math.Max(travel, start.DistanceTo(fist));
                if (!active) continue;
                Vector3 end;
                if (weapon != null) {
                    rig.ShowWeapon(weapon, actor.Time, gait.WeaponTilt);
                    end = ModelSteps.InRig(rig, model!) * weapon.Edge;
                } else end = action switch {
                    ActorAction.Attack => fist,
                    ActorAction.TorchSwing => ModelSteps.InRig(rig, rig.Flame).Origin,
                    ActorAction.NetSwing => rig.Holds(ActorRig.NetMouth),
                    _ => rig.AxeHead
                };
                Require(end.Y is > .12f and < 1.30f, $"The end of {action} should clear the floor and roof, but is {end.Y:0.00} metres high at frame {frame}");
                if (frame > 0) Require(end.DistanceTo(previousEnd) < .5f, $"The end of {action} flipped at frame {frame}");
                previousEnd = end;
            }
            Require(travel > .14f, $"The striking hand should move through {action}, but only moved {travel:0.00} metres");
        }
        rig.Root.Free();
    }

    private static void CheckAPlayerNeverGetsStuckWhereTheyCanWalkTo() {
        // From a spot every sixteen metres along every passage, and round every fork and end, on every processor.
        var starts = new List<Vector3>();
        foreach (var tunnel in ValleyCaves.Map.Tunnels)
            for (float metres = 1.2f; metres < tunnel.Length; metres += Math.Max(1, Math.Min(16, tunnel.Length - 1.2f - metres))) starts.Add(tunnel.At(metres));
        var failures = new System.Collections.Concurrent.ConcurrentBag<string>();
        System.Threading.Tasks.Parallel.ForEach(starts, from => {
            var reached = WalkedToFrom(from, .9f, out var stuck);
            foreach (var spot in reached)
                if (spot.Floor - from.Y is <= -.75f or >= .75f) { failures.Add($"near {from} a player should stay on the passage floor, but can walk up to {spot.At} at height {spot.Floor:0.00}"); break; }
            if (stuck.Count > 0) failures.Add($"a player who walks from {from} should be able to walk back from anywhere, but is stuck at {string.Join(", ", stuck.Take(3))}");
        });
        Require(failures.IsEmpty, string.Join("; ", failures.Take(4)));
    }

    private static void CheckEveryPassageIsWalkedWithTheKeysWithoutStopping(GameData data) {
        // Every passage end to end, both ways, along its middle and halfway to each wall, steering with the keys as a
        // player does and straight at the way ahead, a frame at a time.
        var stops = CaveTourSteps.WalkEverywhere(data, [-.5f, 0, .5f]);
        Require(stops.Count == 0, $"a player should walk every passage without stopping, but stops {stops.Count} times: " + string.Join("; ", stops.Take(6).Select(stop =>
            $"passage {stop.Tunnel} {(stop.Backward ? "backward" : "forward")} {(stop.Keys ? "with the keys" : "steering freely")} in lane {stop.Lane} at {stop.At}: {stop.Why}")));
    }

    private static void CheckEveryPassageIsWalkedOnSlowFramesWithoutStopping(GameData data) {
        // A slow frame makes a long step: it slides along the walls as the short steps it stands for would. The lanes near
        // the walls, where steps slide, with the keys.
        var stops = CaveTourSteps.WalkEverywhere(data, [-.5f, .5f], SlowFrame);
        Require(stops.Count == 0, $"a player should walk every passage on slow frames without stopping, but stops {stops.Count} times: " + string.Join("; ", stops.Take(6).Select(stop =>
            $"passage {stop.Tunnel} {(stop.Backward ? "backward" : "forward")} in lane {stop.Lane} at {stop.At}")));
    }

    /// <summary>Seconds of the slowest frame drawn, as when the computer is busy.</summary>
    private const float SlowFrame = .15f;

    private static void CheckEveryJunctionIsWalkedThroughWithoutStopping(GameData data) {
        var map = ValleyCaves.Map;
        var world = EmptyWorld(data);
        int walked = 0;
        for (int place = 0; place < map.Places.Length; place++) {
            var at = map.Places[place];
            var meeting = map.Tunnels.ToArray().Where(t => (t.From == place || t.To == place) && t.Length > 2).ToArray();
            if (meeting.Length < 2) continue;
            foreach (var into in meeting)
                foreach (var outOf in meeting) {
                    if (into == outOf) continue;
                    float reach = Math.Min(3, Math.Min(into.Length, outOf.Length) - .5f);
                    var start = into.At(into.From == place ? reach : into.Length - reach);
                    var goal = outOf.At(outOf.From == place ? reach : outOf.Length - reach);
                    PutInCave(world, start);
                    // Along the middle of the one passage to the junction, and of the other away from it.
                    var way = new List<Vector2>();
                    for (float m = reach; m > 0; m -= .5f) way.Add(ValleyCaves.Ground(into.At(into.From == place ? m : into.Length - m)));
                    for (float m = 0; m <= reach; m += .5f) way.Add(ValleyCaves.Ground(outOf.At(outOf.From == place ? m : outOf.Length - m)));
                    var steering = Follow(world, way);
                    walked++;
                    Require(steering.Arrived && steering.Stalled < 6,
                        $"a player steering through the junction at {at} from {start} to {goal} should get through without stopping, but {(steering.Arrived ? "arrived" : "never arrived")} and stood still for {steering.Stalled} steps at {steering.StalledAt}");
                }
        }
        // Every fork, every joint where a passage's ceiling changes and every crawl's two ends, each way through.
        Require(walked > 100, $"the check should walk through every junction of the caves, over a hundred ways, but walked {walked}");
    }

    private static void CheckNoThinWallStandsBetweenTwoPassagesSideBySide() {
        var map = ValleyCaves.Map;
        // Across every passage at knee height: where another runs alongside, the rock between them is a wall's least thickness or more.
        foreach (var tunnel in map.Tunnels)
            for (int i = 4; i < tunnel.Bends.Length - 4; i += 4) {
                var bend = tunnel.Bends[i];
                var ahead = (tunnel.Bends[i + 1].Floor - tunnel.Bends[i - 1].Floor).Normalized();
                var across = new Vector3(-ahead.Z, 0, ahead.X);
                foreach (float side in (ReadOnlySpan<float>)[-1, 1]) {
                    float wallFrom = -1;
                    for (float out_ = 0; out_ < 6; out_ += .1f) {
                        var at = bend.Floor + across * (side * out_);
                        bool rock = map.Rock(at + Vector3.Up * .5f, out _) > 0;
                        if (rock && wallFrom < 0) wallFrom = out_;
                        if (rock || wallFrom < 0) continue;
                        // Rock that ends at a passage running another way is the corner of a fork, as wide as the fork is open.
                        bool alongside = map.Spot(ValleyCaves.Ground(at), bend.Floor.Y, out var other) && Math.Abs(other.Ahead.Dot(ValleyCaves.Ground(ahead))) > .8f;
                        Require(!alongside || out_ - wallFrom >= CaveMap.ThinWall - .45f, $"{out_ - wallFrom:0.0} m of rock stand between two passages side by side at {bend.Floor + across * (side * wallFrom)}, less than the {CaveMap.ThinWall} m a wall has at least, between a passage with its floor at {bend.Floor.Y:0.00} and one with its floor at {other.Floor:0.00}");
                        break;
                    }
                }
            }
    }

    private static void CheckACrawlGatesWhatLiesPastTheRoomAndTheFirstFork(GameData data) {
        var map = ValleyCaves.Map;
        var world = EmptyWorld(data);
        int room = Place(ValleyCaves.Campfire);
        WalkIntoCave(world, 1);
        Require(!CrawlsOnTheWayTo(world, map.Tunnels[ValleyCaves.DenCrawls[1]].From), "the way from X1 to the start of den 2's own crawl should need no crawling");
        PutInCave(world, ValleyCaves.Map.Tunnels[0].At(1));
        Require(CrawlsOnTheWayTo(world, room), "the way from X1 to the campfire room should lead through a crawl");
        (string Name, int Place)[] gated = [
            ("the skeleton with the diary", Place(ValleyCaves.Diary)), ("the first dead end", Place(ValleyCaves.DeadEnds[0])),
            ("the second dead end", Place(ValleyCaves.DeadEnds[1])), ("the blocked exit", Place(ValleyCaves.FarSide)),
            ("the start of den 3's crawl", map.Tunnels[ValleyCaves.DenCrawls[2]].From), ("the start of den 4's crawl", map.Tunnels[ValleyCaves.DenCrawls[3]].From),
            ("the start of den 5's crawl", map.Tunnels[ValleyCaves.DenCrawls[4]].From),
        ];
        foreach (var (name, place) in gated) {
            PutInCave(world, ValleyCaves.Campfire);
            Require(CrawlsOnTheWayTo(world, place), $"the way from the campfire room to {name} should lead through a crawl");
        }
    }

    private static void CheckAPlayerJogsAndSprintsOnlyWhereTheyCanStand(GameData data) {
        var world = EmptyWorld(data);
        PutInCave(world, ValleyCaves.Campfire);
        world.Tick(.05f);
        Require(world.Caves.Stance == CaveStance.Standing && world.PlayerSpeed == data.WalkSpeed, $"in the campfire room a player should move as fast as outside, {data.WalkSpeed} m/s, but moves at {world.PlayerSpeed}");
        Require(world.CanSprint, "a player should be able to sprint where they can stand");
        world.Me.Sprinting = true;
        Require(world.PlayerSpeed == data.MoveSpeed(true), $"sprinting in the campfire room should be as fast as outside, {data.MoveSpeed(true)} m/s, but is {world.PlayerSpeed}");
        // The low way in from X1.
        PutInCave(world, ValleyCaves.Map.Tunnels[0].At(8));
        world.Tick(.05f);
        Require(world.Caves.Stance == CaveStance.Bent && !world.CanSprint && world.PlayerSpeed == Caves.BentSpeed, $"bent over, a player should not sprint and should cover {Caves.BentSpeed} m/s, but covers {world.PlayerSpeed}");
        PutInCave(world, ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[1]].At(2));
        world.Tick(.05f);
        Require(world.Caves.Stance == CaveStance.Crawling && !world.CanSprint && world.PlayerSpeed == Caves.CrawlSpeed, $"on hands and knees a player should not sprint and should cover {Caves.CrawlSpeed} m/s, but covers {world.PlayerSpeed}");
    }

    private static void CheckTheWayToTheCampfireRoomIsLowThenStandingThenACrawl(GameData data) {
        var world = EmptyWorld(data);
        var map = ValleyCaves.Map;
        // The way in ends at the first fork, the passage that leads on from there at the second, and the last stretch at the room.
        var first = ValleyCaves.Ground(map.Places[map.Tunnels[0].To]);
        var second = ValleyCaves.Ground(map.Places[map.Tunnels[1].To]);
        var room = ValleyCaves.Ground(map.Places[map.Tunnels[2].To]);
        var stances = new HashSet<CaveStance>[3] { new(), new(), new() };
        WalkIntoCave(world, 1);
        WalkTo(world, Place(ValleyCaves.Campfire), () => {
            // The ceiling rises and falls over a couple of metres at each fork and where the way opens into the room.
            if (world.Player.DistanceTo(first) < 2.5f || world.Player.DistanceTo(second) < 2.5f || world.Player.DistanceTo(room) < 2.5f) return;
            if (world.Caves.Spot is { Tunnel: var t and <= 2 }) stances[t].Add(world.Caves.Stance);
        });
        Require(stances[0].SetEquals([CaveStance.Bent]), $"the way in from X1 to the first fork should be low, but the player was {string.Join(", ", stances[0])}");
        Require(stances[1].SetEquals([CaveStance.Standing]), $"between the two forks the player should stand, but was {string.Join(", ", stances[1])}");
        Require(stances[2].SetEquals([CaveStance.Crawling]), $"from the second fork to the campfire room the player should crawl, but was {string.Join(", ", stances[2])}");
        Require(world.Caves.Stance == CaveStance.Standing, "the campfire room should be high enough to stand in");
    }

    private static void CheckEveryPassageLiesBehindTheCliffs() {
        foreach (var tunnel in ValleyCaves.Map.Tunnels)
            foreach (var bend in tunnel.Bends) {
                var ground = ValleyCaves.Ground(bend.Floor);
                // Only the first metres in from X1 run through the foot of the cliff.
                if (ground.DistanceTo(ValleyCaves.Entrance) < 2.5f) continue;
                Require(Terrain.FromMountains(ground) < -1, $"a passage should stay inside the rock, but at {ground} it is {-Terrain.FromMountains(ground):0.0} m behind the cliff's foot");
            }
        for (int den = 0; den < WolfPatrols.Dens.Length; den++) {
            var mouth = WolfPatrols.Dens[den];
            var end = ValleyCaves.Ground(ValleyCaves.Map.Places[ValleyCaves.DenEnds[den]]);
            Require((end - mouth.Mouth).Dot(mouth.Face) < 0, $"den {den + 1}'s crawl should end behind its mouth, on the rock side");
        }
    }

    private static void CheckEveryWayToADenEndsInACrawl() {
        for (int den = 0; den < WolfPatrols.Dens.Length; den++) {
            var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
            Require(crawl.Length >= 7, $"den {den + 1}'s crawl should be longer than the six metres its wolf is heard from, but is {crawl.Length:0.0} m");
            for (int i = 0; i < crawl.Bends.Length; i++) {
                float left = crawl.Length - i * crawl.Step;
                if (left <= 6)
                    Require(CaveTunnel.StanceUnder(crawl.Bends[i].Ceiling) == CaveStance.Crawling, $"den {den + 1} should be reached only on hands and knees, but {left:0.0} m from it the ceiling is {crawl.Bends[i].Ceiling:0.00} m");
            }
            int ways = 0;
            foreach (var tunnel in ValleyCaves.Map.Tunnels) if (tunnel.From == ValleyCaves.DenEnds[den] || tunnel.To == ValleyCaves.DenEnds[den]) ways++;
            Require(ways == 1, $"den {den + 1} should be reached by its crawl alone, but {ways} passages end at it");
        }
    }

    private static void CheckPassagesCrossingAtDifferentHeightsDoNotJoin(GameData data) {
        // The passage that curls round from the first fork dips under the low way to the campfire room.
        var map = ValleyCaves.Map;
        (CaveBend Over, CaveBend Under)? crossing = null;
        foreach (var upper in map.Tunnels)
            foreach (var lower in map.Tunnels)
                foreach (var over in upper.Bends)
                    foreach (var under in lower.Bends)
                        if (over.Floor.Y - under.Floor.Y > 2 && ValleyCaves.Ground(over.Floor).DistanceTo(ValleyCaves.Ground(under.Floor)) < .3f) crossing = (over, under);
        Require(crossing != null, "one passage should cross under another");
        var (above, below) = crossing.Value;
        var world = EmptyWorld(data);
        PutInCave(world, above.Floor);
        Walk(world, Vector2.Right, 1);
        Walk(world, Vector2.Left, 2);
        Require(world.Caves.Floor > above.Floor.Y - .5f, $"a player crossing over a lower passage should stay on their own floor, but is at height {world.Caves.Floor:0.0}");
        PutInCave(world, below.Floor);
        Walk(world, Vector2.Right, 1);
        Walk(world, Vector2.Left, 2);
        Require(world.Caves.Floor < below.Floor.Y + .5f, $"a player crossing under a higher passage should stay on their own floor, but is at height {world.Caves.Floor:0.0}");
    }

    private static void CheckWallsStopThePlayer(GameData data) {
        var world = EmptyWorld(data);
        WalkIntoCave(world, 3);
        var before = world.Player;
        Walk(world, ValleyCaves.Inward.Orthogonal(), 3);
        Require(world.Caves.Spot != null, "a player walking into a cave wall should stay on the floor");
        Require(Math.Abs((world.Player - before).Dot(ValleyCaves.Inward.Orthogonal())) < 1, "a low passage's wall should stop the player within a metre");
    }

    private static void CheckALitTorchBurnsOnlyInACrawl(GameData data) {
        var world = EmptyWorld(data);
        var map = ValleyCaves.Map;
        // The low way in from X1, well inside.
        PutInCave(world, map.Tunnels[0].At(9));
        LightCaveTorch(world);
        float health = world.Health;
        SafeTick(world, 3, .1f);
        Require(world.Caves.Stance == CaveStance.Bent && world.Health == health, "a lit torch should be safe for a player who is only bent over");
        // A den's crawl, still out of its wolf's hearing.
        PutInCave(world, map.Tunnels[ValleyCaves.DenCrawls[1]].At(1.9f));
        Require(world.Caves.Stance == CaveStance.Crawling, "the player should be on hands and knees in a den's crawl");
        SafeTick(world, 1.05f, .05f);
        Require(Math.Abs(world.Health - (health - 5)) < .01f, $"a lit torch in a crawl should burn 5% of full health in a second, but health went from {health} to {world.Health}");
        SafeTick(world, 2, .05f);
        Require(Math.Abs(world.Health - (health - 15)) < .01f, $"three seconds of a lit torch in a crawl should burn 15% of full health, but health is {world.Health}");
    }

    private static void CheckTheFirstBurnSaysSoAndBringsUpTheLanternGoal(GameData data) {
        var world = EmptyWorld(data);
        Require(world.Goals.Status(GoalId.Lantern) == GoalStatus.Hidden, "the lantern goal should wait until a torch has burned the player");
        var said = Told(world);
        PutInCave(world, ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[1]].At(1.9f));
        LightCaveTorch(world);
        SafeTick(world, 3.1f, .05f);
        Require(said.Count(line => line == "Torch burns you in tight spaces") == 1, "the first burn alone should say that a torch burns in tight spaces");
        Require(world.Goals.Status(GoalId.Lantern) != GoalStatus.Hidden, "a torch burn in a crawl should bring up the lantern goal");
    }

    private static void CheckTheBlockedExitSaysSoOnArrival(GameData data) {
        var world = new World(data);
        const string blocked = "The tunnel leads to the other side of the valley, but the exit is blocked.";
        PutInCave(world, ValleyCaves.FarSide + new Vector3(ValleyCaves.FarSideBack.X, 0, ValleyCaves.FarSideBack.Y) * 6);
        var said = Told(world);
        SafeTick(world, 1, .1f);
        Require(!said.Contains(blocked), "the blocked exit should say nothing until the player reaches it");
        Walk(world, -ValleyCaves.FarSideBack, 5);
        SafeTick(world, 2, .1f);
        Require(said.Count(line => line == blocked) == 1, "reaching the blocked exit should say once that it is blocked");
        Require(world.Caves.Music == CaveMusicCue.FarExit, "the far exit's music should play at the blocked exit");
    }

    private static void CheckThePileKeepsItsPageUntilTaken(GameData data) {
        var world = new World(data) { Diary = { Quiet = true } };
        var pile = world.ThingsOf(ThingKind.CrumpledPage).Single();
        Require(pile.Pos.DistanceTo(ValleyCaves.Entrance) < 5, $"the pile should lie within five metres of the cave, but is {pile.Pos.DistanceTo(ValleyCaves.Entrance):0.0} m from it");
        world.Player = pile.Pos + Terrain.Sideways;
        Require(world.CanStand(world.Player), "the pile should lie on open ground a player can walk up to");
        world.Gather(pile, .1f);
        Require(world.Me.DiaryFinding == DiaryFind.Droppings, "picking at the pile should ask about its crumpled page");
        Require(DiaryFindDef.Of(DiaryFind.Droppings).Line == "You find a pile of shit. There's a crumpled piece of paper next to it. Pick it up?", "the pile should ask in the words it was given");
        world.Diary.Leave();
        Require(world.Me.DiaryFinding == DiaryFind.None && Diary.Left(world.Me, DiaryFind.Droppings), "answering No should leave the page by the pile");
        world.Gather(pile, .1f);
        world.Diary.Take();
        Require(Diary.Has(world.Me, 5) && !Diary.Left(world.Me, DiaryFind.Droppings), "answering Yes should put day 5 in the diary");
        world.Gather(pile, .1f);
        Require(world.Me.DiaryFinding == DiaryFind.None && world.ThingsOf(ThingKind.CrumpledPage).Count == 1, "the pile should stay, with nothing more to give");
    }

    private static void CheckTheOldCampfireGivesItsPageThenBurnsLikeAnyCampfire(GameData data) {
        var world = new World(data) { Diary = { Quiet = true } };
        var page = world.ThingsOf(ThingKind.CaveAshes).Single();
        var fire = world.ThingsOf(ThingKind.Campfire).Single(t => t.CaveFloor != null);
        Require(fire.Pos.DistanceTo(ValleyCaves.Ground(ValleyCaves.Campfire)) < .1f && page.Pos == fire.Pos, "the old campfire should stand in the middle of the campfire room, with the page in its ashes");
        Require(fire.Burn <= 0, "the old campfire should be cold when the player finds it");
        PutInCave(world, ValleyCaves.Campfire + Vector3.Right);
        Give(world, "wood", 1);
        int wood = world.Backpack["wood"];
        Require(world.Caves.PageOn(fire) == page, "a click on the old campfire should be a click on the page that lies on it");
        world.FuelFire(fire);
        Require(fire.Burn <= 0 && world.Backpack["wood"] == wood, "the old campfire should not be fed while its page still lies on it");
        world.Gather(page, .1f);
        Require(world.Me.DiaryFinding == DiaryFind.Ashes && fire.Burn <= 0 && world.Backpack["wood"] == wood, "the old campfire should give up its half burned page before it takes any wood");
        world.Diary.Take();
        Require(Diary.Has(world.Me, 35), "the half burned page should be day 35");
        var known = new System.Collections.Generic.List<Thing>();
        world.CollectKnown(known);
        Require(!known.Contains(page) && known.Contains(fire) && world.Caves.PageOn(fire) == null, "with its page taken, only the campfire should be left to click");
        world.FuelFire(fire);
        Require(fire.Burn > 0 && world.Backpack["wood"] == wood - 1, $"with its page taken, one piece of wood should light the old campfire as it does any campfire, but it is {(fire.Burn > 0 ? "lit" : "cold")} and took {wood - world.Backpack["wood"]}");
    }

    private static void CheckTheDeadLeftAPickaxeAndATorch(GameData data) {
        var world = new World(data) { Diary = { Quiet = true } };
        var pickaxe = world.ThingsOf(ThingKind.LostPickaxe).Single();
        PutInCave(world, new Vector3(pickaxe.Pos.X, pickaxe.CaveFloor!.Value, pickaxe.Pos.Y) + new Vector3(ValleyCaves.DeadEndBacks[0].X, 0, ValleyCaves.DeadEndBacks[0].Y) * .5f);
        world.Gather(pickaxe, .1f);
        Require(world.Backpack["steel_pick"] == 1 && world.ThingsOf(ThingKind.LostPickaxe).Count == 0, "the pickaxe in the dead end should go into the backpack");
        var torch = world.ThingsOf(ThingKind.LostTorch).Single();
        Require(world.Caves.Spot != null && !world.Near(torch), "the torch in the other dead end should be out of reach from the first");
    }

    private static void CheckAPlayerUndergroundComesBackFromASave(GameData data) {
        // A whole new world, so the load takes what its caves hold too.
        var world = new World(data) { Diary = { Quiet = true } };
        WalkIntoCave(world, 5);
        var stood = world.Player;
        string save = world.Serialize();
        Walk(world, -ValleyCaves.Inward, 9);
        Require(!world.Caves.Underground, "the player should have walked back out before the load");
        world.Deserialize(save);
        Require(world.Caves.Underground && world.Player.DistanceTo(stood) < .01f, "a loaded game should put the player back where they stood in the cave");
        Require(world.ThingsOf(ThingKind.CaveDiary).Count == 1 && world.ThingsOf(ThingKind.CaveAshes).Single().CaveFloor != null, "a loaded game should keep what lies in the caves");
    }
}
