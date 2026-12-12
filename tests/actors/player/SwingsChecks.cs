using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static FriendlyFireSteps;
using static PlayerSteps;
using static SetupSteps;
using static WalkingSurfaceSteps;
using static WolfSteps;
using static WorldSteps;
using static WorkerSteps;

/// <summary>When a player's swing lands, what it reaches and how hard it hits.</summary>
public static class SwingsChecks {
    public static void Run(GameData data) {
        Test(CheckAToolAttackSwingsTheSelectedTool, data);
        Test(CheckMortarAndPestleDoesNotAttack, data);
        Test(CheckNewWeaponsReachTheAimedWolfWithTheirWorkingEnd, data);
        Test(CheckOneSwingHitsEveryWolfInItsPath, data);
        Test(CheckBucketOnlyRingsWhenItHits, data);
        Test(CheckRakeAndBucketComeDownFromOverhead);
        Test(CheckHammerAndChiselSwingsKeepTheirWorkingEndsUp);
        Test(CheckSteppingIntoACabinStopsAnUnlandedSwing, data);
        Test(CheckAnOverheadChopRisesThenFallsWithoutASecondLift);
        Test(CheckWolfSweepReactionsWaitForTheBladesSide);
        Test(CheckAnAxeLandsWhenItComesDownNotWhenItIsSwung, data);
        Test(CheckASwingHitsOnlyWhereItIsAimedAndAsFarAsTheBladeReaches, data);
        Test(CheckAxeSwingsTakeTurnsAndTheSweepCatchesOnlyAWolfInTheAir, data);
        Test(CheckAnAxeSweepHitsEachBodyInBladeOrder, data);
        Test(CheckAnAxeSweepMissesAWorkerInsideTheBladePath, data);
        Test(CheckAnAxeSweepDoesNotReachAcrossHeightsOrOutOfCaves, data);
        Test(CheckAWolfStandsTwoBlowsOfASteelAxeAndFallsToTheThirdOrFourth, data);
        Test(CheckAnAxeCanHitANearbyPlayer, data);
        Test(CheckAMissedSwingDoesNotShowAnImpact, data);
        Test(CheckSwingsPassAboveAPlayerBelowAPlatform, data);
        Test(CheckATorchSwingPassesBelowAPlayerOnAPlatform, data);
        Test(CheckAWorkingEndHitsAWorkerOnlyOnce, data);
        Test(CheckAWorkerOnAnErrandCanOnlyBeHitWhileInTheValley, data);
        Test(CheckAWorkersFriendlyFireDamageSurvivesLoading, data);
        Test(CheckAHurtWorkerIsHealedFullyAtDawn, data);
        Test(CheckAWorkerKilledBySwingsLeavesTheirBelongings, data);
        Test(CheckAPlayerKilledByASwingLeavesTheirBelongingsAndRespawns, data);
        Test(CheckASwingLandsOnAPinnedPlayerWhereTheirBodyLies, data);
        Test(CheckATorchBurnsOnlyAWolfItsFlameReaches, data);
        Test(CheckAPunchReachesAWolfAtBitingDistance, data);
        Test(CheckABlowThrowsAWolfBackAndLeavesItReeling, data);
        Test(CheckABurntWolfRunsFromThePlayerForAMoment, data);
        Test(CheckSwingShapesFollowThePlayersModel, data);
        Test(CheckTorchSwingScaresOnlyWolvesItIsAimedAt, data);
    }

    /// <summary>An axe does not hurt its user or anyone to the side, but its blade can hit another player.</summary>
    private static void CheckAnAxeCanHitANearbyPlayer(GameData data) {
        var (world, ahead, _) = Hosted(data);
        var beside = world.Arrive("beside", 8);
        world.Player = new Vector2(20, 20);
        ahead.Pos = world.Player + Vector2.Right * 1.15f;
        beside.Pos = world.Player + Vector2.Down * 1.15f;
        Give(world, "steel_axe");
        var impacts = new List<CombatImpact>();
        world.CombatImpacted = impacts.Add;

        world.Attack(Vector2.Right);
        SnapTick(world, .14f);
        Require(ahead.Health == 100 && impacts.Count == 0, "A wind-up must neither hurt another player nor show an impact.");
        SnapTick(world, .46f);
        Require(ahead.Health is >= 36 and <= 56,
            $"The axe should deal one chop to the player in its path, who has {ahead.Health} health left.");
        Require(world.Health == 100 && beside.Health == 100, "The axe must not hit its owner or the player beside them.");
        Require(impacts is [{ Kind: CombatantKind.Player, Fatal: false } hit] && hit.Id == ahead.Id &&
            hit.At == ahead.Pos && hit.Direction == Vector2.Right && hit.Damage == 100 - ahead.Health,
            "The hit must report the victim, position, direction and health lost exactly once at contact.");
    }

    /// <summary>Missing with a blow still plays the swing, but shows no blood or reaction.</summary>
    private static void CheckAMissedSwingDoesNotShowAnImpact(GameData data) {
        var (world, guest, _) = Hosted(data);
        guest.Pos = world.Player + Vector2.Left * 1.15f;
        Give(world, "steel_axe");
        var impacts = new List<CombatImpact>();
        world.CombatImpacted = impacts.Add;
        var heard = Listen(world);

        world.Attack(Vector2.Right);
        SnapTick(world, .85f);
        Require(guest.Health == 100 && impacts.Count == 0, "A swing away from another player must not report a hit.");
        Require(heard.Contains("tool_air_swing"), "A miss must still play the swing's whoosh.");
    }

    /// <summary>A nearby player below a high platform is out of reach of both an axe and a bucket swung from the top.</summary>
    private static void CheckSwingsPassAboveAPlayerBelowAPlatform(GameData data) {
        var (world, guest, _) = Hosted(data);
        var surface = InstallSurface(world);
        surface.Height = 1.6f;
        world.Player = surface.Edge + Vector2.Right * .55f;
        guest.Pos = surface.Edge + Vector2.Left * .60f;
        Give(world, "steel_axe");
        Give(world, Bucket.Item);

        world.Attack(Vector2.Left, "steel_axe");
        world.Tick(.65f);
        world.Attack(Vector2.Left, Bucket.Item);
        SnapTick(world, 1.25f);

        Require(guest.Health == 100, "Swings must pass above the player standing below the edge.");
    }

    /// <summary>A torch swung from the ground reaches a nearby player only if the flame can reach their height.</summary>
    private static void CheckATorchSwingPassesBelowAPlayerOnAPlatform(GameData data) {
        var (world, guest, _) = Hosted(data);
        var surface = InstallSurface(world);
        surface.Height = 1.6f;
        world.Player = surface.Edge + Vector2.Left * .45f;
        guest.Pos = surface.Edge + Vector2.Right * .4f;
        Give(world, "torch");
        world.UseTorch(Vector2.Right);
        world.Tick(World.KindleSeconds + .1f);
        Require(world.TorchLit, "The torch must be lit before it can swing.");

        world.UseTorch(Vector2.Right);
        SnapTick(world, .65f);
        Require(guest.Health == 100, "A low torch swing must pass below the raised player.");

        surface.Height = 0;
        world.UseTorch(Vector2.Right);
        SnapTick(world, .3f);
        Require(guest.Health is >= 76 and <= 84, "At the same height, the same torch swing must hit that player.");
    }

    /// <summary>The bucket can hit a worker with its working end, but the follow-through does not hit them again.</summary>
    private static void CheckAWorkingEndHitsAWorkerOnlyOnce(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        Give(world, Bucket.Item);
        var worker = AddWorkerOnStrike(world, world.Player + Vector2.Right * .86f);
        var heard = Listen(world);

        world.Attack(Vector2.Right, Bucket.Item);
        SnapTick(world, 1.25f);

        Require(worker.Health is >= 57 and <= 65,
            $"A worker takes one bucket hit and survives with about 61 health, not {worker.Health}.");
        Require(heard.Count(name => name == "bucket_hit") == 1, "The bucket must clang once when it hits the worker.");
    }

    /// <summary>The runner can be struck as they set out, but not while away in Town.</summary>
    private static void CheckAWorkerOnAnErrandCanOnlyBeHitWhileInTheValley(GameData data) {
        var world = EmptyWorld(data);
        var post = world.Add(ThingKind.Signpost, ByTheSea);
        var runner = AddWorker(world, post.Pos + Vector2.One);
        world.Assign(runner, post);
        Require(world.FetchPrices(post), "The assigned runner must set out for prices.");
        Give(world, "steel_axe");
        world.Player = runner.Pos - Vector2.Right * 1.15f;
        world.Attack(Vector2.Right);
        world.Tick(.45f);
        Require(runner.Health < 100, "The axe must hurt the runner while they are still in the valley.");

        float health = runner.Health;
        // A runner stays aboard through Town and comes back on the same ferry.
        Work(world, 320, () => runner.Errand == PriceErrand.Returning);
        Require(runner.Errand == PriceErrand.Returning, "The runner must reach Town on the ferry.");
        world.Player = runner.Pos - Vector2.Right * 1.15f;
        world.Attack(Vector2.Right);
        world.Tick(.45f);
        Require(runner.Health == health, "The axe must not hurt a runner who is away in Town.");
    }

    /// <summary>A worker hit again after saving returns with the health they had in the save.</summary>
    private static void CheckAHurtWorkerIsHealedFullyAtDawn(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        Give(world, "steel_axe");
        var worker = AddWorkerOnStrike(world, world.Player + Vector2.Right * 1.15f);
        world.Attack(Vector2.Right);
        SnapTick(world, .65f);
        Require(worker.Health is > 0 and < 100, $"A chop must hurt the worker without killing them, not leave {worker.Health}.");
        RunUntilPhase(world, .9f);
        Require(worker.Health < 100, "A hurt worker must stay hurt through the day and the night.");
        RunUntilDawn(world);
        Require(world.Workers.Single().Health == 100, $"A worker must be healed fully at dawn, not left at {worker.Health}.");
    }

    private static void CheckAWorkersFriendlyFireDamageSurvivesLoading(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        Give(world, "steel_axe");
        var worker = AddWorkerOnStrike(world, world.Player + Vector2.Right * 1.15f);
        world.Attack(Vector2.Right);
        SnapTick(world, .65f);
        float savedHealth = worker.Health;
        Require(savedHealth < 100, "A swing must hurt the worker before saving.");
        string save = world.Serialize();
        world.Attack(Vector2.Right);
        SnapTick(world, .65f);
        Require(worker.Health < savedHealth, "Another swing must hurt the worker after saving.");
        world.Deserialize(save);
        Require(world.Workers.Single().Health == savedHealth, "The loaded worker must have the same injuries as when saved.");
    }

    /// <summary>A worker killed by player swings is gone and leaves their tool and materials in a recovery box.</summary>
    private static void CheckAWorkerKilledBySwingsLeavesTheirBelongings(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        Give(world, "steel_axe");
        var worker = AddWorkerOnStrike(world, world.Player + Vector2.Right * 1.15f);
        worker.Bag.Add("wood", 3);
        worker.Tool = "steel_pick";

        for (int swing = 0; swing < 48 && world.Workers.Count > 0; swing++) {
            world.Attack(Vector2.Right);
            world.Tick(.65f);
        }

        Require(world.Workers.Count == 0, "Repeated swings must kill the worker instead of only hurting them.");
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(box.Pos == worker.Pos && box.Inventory["wood"] == 3 && box.Inventory["steel_pick"] == 1,
            "The worker's recovery box must leave their materials and tool where they died.");
    }

    /// <summary>A lethal hit on another player leaves their backpack where they fell and starts their usual respawn.</summary>
    private static void CheckAPlayerKilledByASwingLeavesTheirBelongingsAndRespawns(GameData data) {
        var (world, guest, _) = Hosted(data);
        world.Player = new Vector2(20, 20);
        guest.Pos = world.Player + Vector2.Right * 1.15f;
        Give(world, "steel_axe");
        Give(guest, "berries", 3);
        SetNeeds(guest, health: 2);

        world.Attack(Vector2.Right);
        world.Tick(.55f);

        Require(guest.RespawnIn > 0 && guest.Backpack.Count == 0, "The hit must start the guest's ordinary respawn.");
        var box = world.ThingsOf(ThingKind.Grave).Single();
        Require(box.Pos == guest.Pos && box.Inventory["berries"] == 3 && box.Inventory["steel_axe"] == 1,
            "The guest's belongings must remain where they fell.");
        world.Tick(data.RespawnSeconds + .1f);
        Require(guest.RespawnIn == 0 && guest.Health == 100 && guest.Pos == Terrain.Spawn,
            "The guest must wake in the clearing after their normal respawn time.");
    }

    /// <summary>
    /// A swing lands on a player a wolf has pinned where their body lies on its back, drawn with the head over half a metre
    /// from where they stood: a punch at the head, which reaches low, with the spot they stood on beyond its reach.
    /// The wolf on them bites them all the while, so the punch is told by the same scene played out without it.
    /// </summary>
    private static void CheckASwingLandsOnAPinnedPlayerWhereTheirBodyLies(GameData data) {
        float Health(bool punch) {
            var (world, guest, _) = Hosted(data);
            // Only at night are wolves out to pin anyone.
            RunUntilNight(world); ShutDens(world);
            world.Player = new Vector2(20, 20);
            guest.Pos = world.Player + Vector2.Right * 3;
            SetNeeds(guest, health: 90);
            // The wolf leapt from the guest's right, so they lie with their head to the left of where they stood.
            var wolf = PlaceWolf(world, new Wolf { Pos = guest.Pos + Vector2.Right * .6f, Target = guest.Id });
            world.As(guest, () => world.WolfHunt.Pin(wolf));
            world.Tick(Knockdown.Seconds);
            var (feet, length) = WolfFeeding.Lying(guest.Pos, guest.DownedToward);
            var head = feet + length;
            Require(head.DistanceTo(guest.Pos) > .6f, $"a pinned player should lie with their head over half a metre from where they stood, not {head.DistanceTo(guest.Pos):0.00} m");
            world.Player = head - Vector2.Right * .5f;
            if (punch) world.Attack(Vector2.Right);
            world.Tick(.55f);
            return guest.Health;
        }
        float punched = Health(true), left = Health(false);
        Require(punched < left, $"a punch at a pinned player's head where it lies should land, leaving them at {punched} health, not {left} as with no punch");
    }

    /// <summary>A command swings the carried tool it names, even with a steel axe in the same backpack.</summary>
    private static void CheckAToolAttackSwingsTheSelectedTool(GameData data) {
        var world = AxeNight(data);
        ActorAction shown = ActorAction.Idle;
        world.PlayerActed += (action, _) => shown = action;
        foreach (string tool in new[] { "steel_pick", "steel_shovel", "steel_hammer", "wood_hammer", "stone_chisel",
            "steel_chisel", "rake", "bug_net", Bucket.Item }) {
            Give(world, tool);
            world.Run(world.Me, new Command(Verb.Attack, 0, 0, tool, 0, Vector2.Right));
            Require(ActorAnimation.Tool(shown) == tool, $"Selecting {tool} with an axe carried must swing {tool}, not {shown}.");
            SnapTick(world, 1.3f);
            Drop(world, tool);
        }
    }

    /// <summary>A named attack with a mortar and pestle does not swing or hurt the wolf.</summary>
    private static void CheckMortarAndPestleDoesNotAttack(GameData data) {
        var world = AxeNight(data);
        Give(world, "mortar");
        Require(!world.IsWeapon("mortar"), "The Item tree must not classify the mortar and pestle as a weapon.");
        var wolf = StillWolf(world, Vector2.Right * 1.16f);
        bool swung = false;
        world.PlayerActed += (_, _) => swung = true;
        world.Run(world.Me, new Command(Verb.Attack, 0, 0, "mortar", 0, Vector2.Right));
        SnapTick(world, .8f);
        Require(!swung && wolf.Health == data.WolfHealth,
            "A mortar and pestle must not swing or deal damage, even with an axe in the backpack.");
    }

    /// <summary>Each new working end lands in front, but never on a distant wolf or one behind the player.</summary>
    private static void CheckNewWeaponsReachTheAimedWolfWithTheirWorkingEnd(GameData data) {
        foreach (string tool in new[] { "steel_pick", "steel_shovel", "steel_hammer", "wood_hammer", "stone_chisel",
            "steel_chisel", "rake", "bug_net", Bucket.Item }) {
            var world = AxeNight(data);
            Give(world, tool);
            var target = StillWolf(world, Vector2.Right * 1.16f);
            var behind = StillWolf(world, Vector2.Left * 1.16f);
            var far = StillWolf(world, Vector2.Right * 3);
            world.Attack(Vector2.Right, tool);
            SnapTick(world, .22f);
            Require(target.Health == data.WolfHealth, $"{tool} must not hit while being wound up.");
            SnapTick(world, .58f);
            Require(target.Health < data.WolfHealth, $"{tool} must reach the aimed wolf at biting distance.");
            Require(behind.Health == data.WolfHealth && far.Health == data.WolfHealth,
                $"{tool} must miss wolves behind the player and beyond the working end.");
        }
    }

    /// <summary>Even before receiving network IDs, two wolves in the same swing each take one hit.</summary>
    private static void CheckOneSwingHitsEveryWolfInItsPath(GameData data) {
        var world = AxeNight(data);
        Give(world, Bucket.Item);
        var first = StillWolf(world, new Vector2(1.16f, -.08f));
        var second = StillWolf(world, new Vector2(1.16f, .08f));
        int clangs = 0;
        world.Sound += (name, _) => { if (name == "bucket_hit") clangs++; };
        world.Attack(Vector2.Right, Bucket.Item);
        SnapTick(world, 1.3f);
        Require(first.Health < data.WolfHealth && second.Health < data.WolfHealth && clangs == 2,
            $"Each of the two wolves must take one clang. Got {first.Health}, {second.Health} health and {clangs} clangs.");
    }

    /// <summary>The steel bucket makes its own clang exactly once on a hit, never on a swing that misses.</summary>
    private static void CheckBucketOnlyRingsWhenItHits(GameData data) {
        var world = AxeNight(data);
        Give(world, Bucket.Item);
        var wolf = StillWolf(world, Vector2.Right * 1.16f);
        int clangs = 0;
        world.Sound += (name, _) => { if (name == "bucket_hit") clangs++; };
        world.Attack(Vector2.Left, Bucket.Item);
        SnapTick(world, 1.26f);
        Require(clangs == 0 && wolf.Health == data.WolfHealth, "The bucket must not clang on a miss.");
        world.Attack(Vector2.Right, Bucket.Item);
        SnapTick(world, .55f);
        Require(clangs == 0, "The bucket must not clang before it reaches the wolf.");
        SnapTick(world, .23f);
        Require(clangs == 1 && wolf.Health < data.WolfHealth, "A bucket hit must hurt the wolf and play one clang.");
        SnapTick(world, .55f);
        Require(clangs == 1, "Follow-through must not hit the same wolf again.");
    }

    /// <summary>The rake tines and bucket body rise above the head and come down in front.</summary>
    private static void CheckRakeAndBucketComeDownFromOverhead() {
        var rig = new ActorRig(ActorSkin.Player);
        foreach (var (action, end) in new[] {
            (ActorAction.RakeStrike, new Vector3(0, -1.19f, .01f)), (ActorAction.BucketStrike, new Vector3(0, .12f, 0)) }) {
            var weapon = WeaponSwing.Of(action)!;
            var model = rig.Root.GetNode<Node3D>($"WeaponModels/{action}");
            float peak = float.MinValue;
            for (int i = 0; i < 60 * weapon.Duration; i++) {
                float at = i / 60f;
                rig.Show(ActorAnimation.PoseAt(action, at, false), null, false);
                rig.ShowWeapon(weapon, at);
                var working = model.Transform * end;
                if (at < weapon.ActiveFrom) peak = Math.Max(peak, working.Y);
                if (at < weapon.Contact || at >= weapon.Contact + 1 / 60f) continue;
                Require(peak > 1.75f && working.Y < 1 && working.Z > .35f,
                    $"{action} must bring its end down from above the head into the area in front. Peak {peak:0.00} m, contact {working}.");
            }
        }
        rig.Root.Free();
    }

    /// <summary>A chisel or hammer may tip forward into its strike but its working end never hangs below its fist.</summary>
    private static void CheckHammerAndChiselSwingsKeepTheirWorkingEndsUp() {
        var rig = new ActorRig(ActorSkin.Player);
        foreach (var action in new[] { ActorAction.SteelHammerStrike, ActorAction.MalletStrike,
            ActorAction.StoneChiselStrike, ActorAction.SteelChiselStrike }) {
            var weapon = WeaponSwing.Of(action)!;
            var model = rig.Root.GetNode<Node3D>($"WeaponModels/{action}");
            for (int i = 0; i < 60 * weapon.Duration; i++) {
                float at = i / 60f;
                rig.Show(ActorAnimation.PoseAt(action, at, false), null, false);
                rig.ShowWeapon(weapon, at);
                Require(model.Basis.Y.Y <= .01f, $"The working end of {action} must not hang down at {at:0.00} s.");
            }
        }
        rig.Root.Free();
    }

    private static void CheckSteppingIntoACabinStopsAnUnlandedSwing(GameData data) {
        var world = AxeNight(data);
        var hut = world.Add(ThingKind.Hut, world.Player + Vector2.Up * 4);
        world.Player = Doorways.DoorPoint(hut);
        var wolf = StillWolf(world, Vector2.Right * 1.5f);
        world.Attack(Vector2.Right);
        SnapTick(world, .18f);
        Require(world.Doorways.Enter(hut, false), "the player should start stepping in before the axe comes down");
        SnapTick(world, .29f);
        Require(world.Door == Doorway.Entering && wolf.Health == data.WolfHealth,
            "the cut-off swing should not hurt a wolf when the player is already stepping into the cabin");
    }

    /// <summary>The blow counts when the animation brings the axe down, half way through the swing, so a press alone hurts nothing.</summary>
    private static void CheckAnAxeLandsWhenItComesDownNotWhenItIsSwung(GameData data) {
        var world = AxeNight(data);
        var wolf = StillWolf(world, new Vector2(1.5f, 0));
        world.Attack(Vector2.Right);
        Require(wolf.Health == data.WolfHealth && wolf.Stagger == 0, "a swing should not hurt a wolf the moment it starts");
        world.Tick(.3f);
        Require(wolf.Health == data.WolfHealth, "a steel axe should still be on its way down 0.3 seconds into the swing");
        world.Tick(.15f);
        float taken = data.WolfHealth - wolf.Health;
        Require(taken is >= 44 and <= 64, $"a steel axe should take 44 to 64 health as it comes down 0.4 seconds in, not {taken}");
        Require(wolf.Stagger > 0, "a wolf an axe lands on should be knocked back and reel");
    }

    private static void CheckASwingHitsOnlyWhereItIsAimedAndAsFarAsTheBladeReaches(GameData data) {
        Require(TakenByAnAxe(data, new Vector2(1.5f, 0), Vector2.Left) == 0, "a swing aimed away from a wolf should miss it");
        Require(TakenByAnAxe(data, new Vector2(1.5f, 0), Vector2.Up) == 0, "an overhead swing aimed past a wolf's side should miss it");
        // A wolf facing the player reaches 0.76 m toward them with its nose, and the axe head comes down 1.35 m out.
        Require(TakenByAnAxe(data, new Vector2(2, 0), Vector2.Right) > 0, "an axe should reach the nose of a wolf standing 2 m off");
        Require(TakenByAnAxe(data, new Vector2(2.4f, 0), Vector2.Right) == 0, "an axe should fall short of a wolf standing 2.4 m off");
    }

    /// <summary>
    /// The overhead chop comes down on one line. Every second swing sweeps from behind the player's left shoulder round the
    /// front to their right at chest height: it passes over a wolf on the ground and lands on one in the air.
    /// </summary>
    private static void CheckAxeSwingsTakeTurnsAndTheSweepCatchesOnlyAWolfInTheAir(GameData data) {
        var world = AxeNight(data);
        // Aiming east, the player's left is north, which is up the map.
        var ahead = StillWolf(world, new Vector2(1.5f, 0));
        var left = StillWolf(world, new Vector2(1.5f, 0).Rotated(Mathf.DegToRad(-60)));
        var swung = new List<ActorAction>();
        world.PlayerActed += (action, _) => swung.Add(action);
        world.Attack(Vector2.Right);
        world.Tick(.7f);
        Require(ahead.Health < data.WolfHealth && left.Health == data.WolfHealth, "the overhead chop should land only on the wolf straight ahead");
        float after = ahead.Health;
        world.Attack(Vector2.Right);
        world.Tick(.2f);
        // A wolf leaping from the left: half way through its leap as the sweep crosses the front, 0.4 seconds into the swing.
        var leaper = AirborneWolf(world, -60);
        var behind = AirborneWolf(world, 120);
        SnapTick(world, .25f);
        Require(swung.SequenceEqual(new[] { ActorAction.SteelAxeSwing, ActorAction.SteelAxeSweep }), $"axe swings should take turns, overhead then sideways: {string.Join(", ", swung)}");
        Require(ahead.Health == after && left.Health == data.WolfHealth, "the sideways sweep, at chest height, should pass over wolves on the ground");
        Require(leaper.Health < data.WolfHealth, "the sideways sweep should catch a wolf leaping in from the left");
        Require(behind.Health == data.WolfHealth, "the sideways sweep, which ends to the player's right, should miss a wolf leaping in from behind that");
    }

    /// <summary>The left victim takes one hit before the right victim, even within one long simulation tick.</summary>
    private static void CheckAnAxeSweepHitsEachBodyInBladeOrder(GameData data) {
        foreach (bool batched in new[] { false, true }) {
            var (world, right, _) = Hosted(data);
            world.Player = new Vector2(20, 20);
            var left = AddWorkerOnStrike(world, world.Player + Vector2.Right.Rotated(Mathf.DegToRad(-70)) * 1.12f);
            right.Pos = world.Player + Vector2.Right.Rotated(Mathf.DegToRad(48)) * 1.12f;
            Give(world, "steel_axe");
            var impacts = new List<CombatantKind>();
            world.CombatImpacted += hit => impacts.Add(hit.Kind);

            world.Attack(Vector2.Left);
            world.Tick(.65f);
            world.Attack(Vector2.Right);
            if (batched) world.Tick(.58f);
            else {
                world.Tick(.26f);
                Require(impacts.Count == 0, "The axe must not hit either target during the wind-up.");
                world.Tick(.11f);
                Require(left.Health < 100 && right.Health == 100,
                    "The axe must hit the worker on the left before reaching the player on the right.");
                world.Tick(.21f);
            }
            world.Tick(.2f);
            Require(impacts.SequenceEqual([CombatantKind.Worker, CombatantKind.Player]),
                "A sweep must visit the left victim and then the right, once each and never again on the return.");
            Require(left.Health is >= 36 and <= 56 && right.Health is >= 36 and <= 56,
                "Each swept victim must take one steel axe blow.");
        }
    }

    /// <summary>The moving axe head can hit the farther worker at the same bearing without hitting the nearer one.</summary>
    private static void CheckAnAxeSweepMissesAWorkerInsideTheBladePath(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        Give(world, "steel_axe");
        var bearing = Vector2.Right.Rotated(Mathf.DegToRad(-70));
        var inside = AddWorkerOnStrike(world, world.Player + bearing * .60f);
        var onPath = AddWorkerOnStrike(world, world.Player + bearing * 1.12f);

        world.Attack(Vector2.Left);
        world.Tick(.65f);
        world.Attack(Vector2.Right);
        world.Tick(.65f);

        Require(inside.Health == 100, "A worker inside the sweep must not be hit when the axe head passes farther out.");
        Require(onPath.Health < 100, "The same sweep must hit the worker standing in the blade's path.");
    }

    /// <summary>Only bodies at swing height and on the same layer are in reach.</summary>
    private static void CheckAnAxeSweepDoesNotReachAcrossHeightsOrOutOfCaves(GameData data) {
        var (world, guest, _) = Hosted(data);
        var surface = InstallSurface(world);
        surface.Height = 1.6f;
        Give(world, "steel_axe");
        foreach (var aim in new[] { Vector2.Right, Vector2.Left }) {
            world.Player = surface.Edge - aim * .6f;
            guest.Pos = surface.Edge + aim * .55f;
            world.Attack(-aim);
            world.Tick(.65f);
            world.Attack(aim);
            world.Tick(.65f);
            Require(guest.Health == 100, "The axe must sweep under the body on the platform and over the body below it.");
        }

        var room = ValleyCaves.Campfire;
        PutInCave(world, room);
        var beside = room + Vector3.Right * 1.15f;
        guest.Pos = ValleyCaves.Ground(beside);
        world.Attack(Vector2.Left);
        world.Tick(.65f);
        world.Attack(Vector2.Right);
        world.Tick(.65f);
        Require(guest.Health == 100, "The cave swing must not hit through the ground to the surface.");

        WarpIntoCave(guest, beside, 0);
        world.Attack(Vector2.Left);
        world.Tick(.65f);
        world.Attack(Vector2.Right);
        world.Tick(.65f);
        Require(guest.Health < 100, "The same swing must reach the standing person next to the attacker on this cave floor.");
    }

    private static void CheckAWolfStandsTwoBlowsOfASteelAxeAndFallsToTheThirdOrFourth(GameData data) {
        var world = AxeNight(data);
        var blows = new HashSet<int>();
        for (int n = 0; n < 12; n++) {
            var wolf = StillWolf(world, new Vector2(1.2f, 0));
            int count = 0;
            for (int swings = 0; world.Wolves.Contains(wolf) && swings < 12; swings++) {
                // A blow knocks the wolf back; each one is met from the same distance.
                wolf.Pos = world.Player + new Vector2(1.2f, 0);
                float health = wolf.Health;
                world.Attack(Vector2.Right); world.Tick(.7f);
                // Every second swing is the sweep, which passes over it.
                if (!world.Wolves.Contains(wolf) || wolf.Health < health) count++;
            }
            blows.Add(count);
        }
        Require(blows.All(count => count is 3 or 4), $"a wolf should stand two blows of a steel axe and fall to the third or the fourth, not to blow {string.Join(" or ", blows)}");
    }

    /// <summary>A torch is swung bent over, low enough for a wolf: its flame reaches 1 m, so it burns a wolf at biting distance and only scares one further off.</summary>
    private static void CheckATorchBurnsOnlyAWolfItsFlameReaches(GameData data) {
        var far = TorchNight(data);
        var off = StillWolf(far, new Vector2(2, 0));
        far.UseTorch(Vector2.Right);
        far.Tick(.4f);
        Require(off.Health == data.WolfHealth && off.Following, "a torch swung at a wolf 2 m off should scare it without burning it");

        var near = TorchNight(data);
        var close = StillWolf(near, new Vector2(1.05f, 0));
        near.UseTorch(Vector2.Right);
        Require(close.Health == data.WolfHealth, "a torch should not burn a wolf the moment it is swung");
        near.Tick(.3f);
        float taken = data.WolfHealth - close.Health;
        Require(taken is >= 16 and <= 24, $"a torch crossing a wolf's muzzle should take 16 to 24 health, not {taken}");
        Require(close.Stagger > 0 && close.Flee > 0, "a burnt wolf should be knocked back and run for a moment");
    }

    /// <summary>
    /// A further blow holds the wolf still for a moment as it lands, then throws it half a metre back over a quarter of a
    /// second at an even pace, as it is drawn hopping clear, and leaves it reeling for 0.45 seconds in all.
    /// </summary>
    private static void CheckABlowThrowsAWolfBackAndLeavesItReeling(GameData data) {
        var world = AxeNight(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(1.05f, 0), Attack = .2f, Aggressive = true });
        world.Attack(Vector2.Right);
        // The axe comes down while the wolf is planted in its windup.
        float before = 0;
        for (int i = 0; i < 40 && wolf.Health == data.WolfHealth; i++) { before = wolf.Pos.DistanceTo(world.Player); SnapTick(world, .02f); }
        Require(wolf.Health < data.WolfHealth, "the axe should land on the wolf");
        float Thrown() => wolf.Pos.DistanceTo(world.Player) - before;
        // The tick the blow landed in and two more fall within the hold.
        SnapTick(world, .04f);
        Require(Thrown() < .01f, $"a wolf should hold still for a moment as a blow lands, not be thrown {Thrown():0.00} m at once");
        SnapTick(world, .12f);
        Require(Thrown() is > .2f and < .3f, $"half way through its hop a struck wolf should be thrown a quarter of a metre, not {Thrown():0.00} m");
        SnapTick(world, .14f);
        Require(Thrown() is > .45f and < .55f, $"a blow should throw a wolf half a metre back, not {Thrown():0.00} m");
        var landed = wolf.Pos;
        SnapTick(world, .15f);
        Require(wolf.Pos == landed, "a wolf reeling from a blow should stand where it was thrown");
        SnapTick(world, .5f);
        Require(wolf.Pos != landed, "a wolf should move again once it has reeled for 0.45 seconds");
    }

    /// <summary>A wolf a torch burns runs from the player for a moment, even one that turned on them and that no wave scares.</summary>
    private static void CheckABurntWolfRunsFromThePlayerForAMoment(GameData data) {
        var world = TorchNight(data);
        var wolf = PlaceWolf(world, new Wolf { Pos = world.Player + new Vector2(1.05f, 0), Follow = FollowStage.Bold });
        world.UseTorch(Vector2.Right);
        SnapTick(world, .2f);
        float burnt = wolf.Pos.DistanceTo(world.Player);
        Require(wolf.Health < data.WolfHealth && wolf.Follow == FollowStage.Bold, "a torch should burn a wolf that turned on the player without scaring it");
        SnapTick(world, .55f);
        Require(wolf.Pos.DistanceTo(world.Player) > burnt + .3f,
            "a burnt wolf should run as soon as it has reeled from the burn");
        Require(world.Health == 100, "a torch that burns a wolf on its last stride should stop its bite");
    }

    private static void CheckAPunchReachesAWolfAtBitingDistance(GameData data) {
        var world = NightWorld(data);
        var close = StillWolf(world, new Vector2(1.05f, 0));
        var off = StillWolf(world, new Vector2(0, 2));
        world.Attack(Vector2.Right);
        world.Tick(.4f);
        float taken = data.WolfHealth - close.Health;
        Require(taken is >= 8 and <= 12, $"a punch should take 8 to 12 health off a wolf at biting distance, not {taken}");
        world.Tick(.3f);
        world.Attack(Vector2.Down);
        world.Tick(.4f);
        Require(off.Health == data.WolfHealth, "a punch should fall short of a wolf 2 m off");
    }

    /// <summary>The visible axe head should rise once, then fall without stopping to draw back again.</summary>
    private static void CheckAnOverheadChopRisesThenFallsWithoutASecondLift() {
        var rig = new ActorRig(ActorSkin.Player);
        foreach (var chop in new[] { ActorAction.AxeSwing, ActorAction.SteelAxeSwing }) {
            float peak = 0, low = float.PositiveInfinity;
            bool falling = false;
            int endOfStrike = (int)MathF.Ceiling(60 * (ActorAnimation.Contact(chop) + .02f));
            for (int frame = 0; frame <= endOfStrike; frame++) {
                rig.Show(ActorAnimation.PoseAt(chop, frame / 60f, false), "steel_axe", false);
                float height = rig.AxeHead.Y;
                peak = Math.Max(peak, height);
                if (peak - height > .08f) falling = true;
                if (!falling) continue;
                low = Math.Min(low, height);
                Require(height <= low + .035f, $"After starting down, the axe head must not climb back up on frame {frame}.");
            }
            Require(peak > 2.2f && low < 1 && peak - low > 1,
                "The axe head must rise above the player and travel over a metre down through the strike.");
        }
        rig.Root.Free();
    }

    /// <summary>A wolf on the left of a sweep reacts before the centre, and one on the right after it.</summary>
    private static void CheckWolfSweepReactionsWaitForTheBladesSide() {
        const ActorAction sweep = ActorAction.SteelAxeSweep;
        const float duration = .8f, middle = .4f, halfWidth = WolfBodies.WolfHalfWidth;
        var aim = Vector2.Right;
        var left = new Vector2(0, -1.2f);
        var right = new Vector2(.65f, .95f);
        float leftAt = ActorAnimation.UntilContact(sweep, duration, aim, left, halfWidth);
        float rightAt = ActorAnimation.UntilContact(sweep, duration, aim, right, halfWidth);
        Require(leftAt is > .28f and < .37f && rightAt is > .42f and < .49f,
            $"The left wolf should react before the midpoint and the right one after it. Got {leftAt:F3}, {rightAt:F3}.");
        Require(ActorAnimation.UntilContact(sweep, duration - middle, aim, left, halfWidth) == 0,
            "The wolf on the left must not keep waiting after the axe has passed it.");
        float chopAt = ActorAnimation.UntilContact(ActorAction.SteelAxeSwing, duration, aim, right, halfWidth);
        Require(Mathf.IsEqualApprox(chopAt, middle),
            "The overhead chop must still use its usual contact time.");
    }

    /// <summary>
    /// Each swing's shape on the ground is where the player's model carries the axe head, the flame or the fist through its
    /// stroke, from the top of the wind-up to its end: every point of that path lies in the shape, and the shape reaches no
    /// further than the path does, nor lower. The overhead chop counts from where the axe head has come down to head height.
    /// </summary>
    private static void CheckSwingShapesFollowThePlayersModel(GameData data) {
        var rig = new ActorRig(ActorSkin.Player);
        foreach (var (action, windup, end, shape) in new[] {
            (ActorAction.SteelAxeSwing, .46f, .52f, Swings.Chop),
            (ActorAction.SteelAxeSweep, ActorAnimation.AxeSweepWindup, ActorAnimation.AxeSweepThrough, Swings.Sweep),
            (ActorAction.TorchSwing, .2f, .45f, Swings.Torch), (ActorAction.Attack, .18f, .32f, Swings.Punch), (ActorAction.NetSwing, ActorAnimation.NetReaches, ActorAnimation.NetPasses, Swings.Net) }) {
            float lands = ActorAnimation.Contact(action) / ActorAnimation.Duration(action), far = 0, left = -180, right = -180, low = float.MaxValue;
            Require(lands >= windup && lands <= end, $"{action} should land during its stroke, {windup} to {end} through, not {lands:0.00} through");
            for (float p = windup; p <= end + .001f; p += .01f) {
                rig.Show(ActorAnimation.PoseAt(action, p * ActorAnimation.Duration(action), false), ActorAnimation.Tool(action), false, lit: action == ActorAction.TorchSwing);
                var at = action switch { ActorAction.TorchSwing => ModelSteps.InRig(rig, rig.Flame).Origin, ActorAction.Attack => rig.Fist(false), ActorAction.NetSwing => rig.Holds(ActorRig.NetMouth), _ => rig.AxeHead };
                // The rig faces +Z with its left hand on +X.
                float distance = new Vector2(at.X, at.Z).Length(), angle = Mathf.RadToDeg(MathF.Atan2(at.X, at.Z));
                Require(distance <= shape.Far + .01f && angle <= shape.Left + 1 && angle >= -shape.Right - 1,
                    $"{action} carries its end to {distance:0.00} m at {angle:0} degrees left, {p:0.00} through, outside its shape {shape}");
                Require(at.Y <= shape.High,
                    $"{action} carries its end to {at.Y:0.00} m above the ground, higher than its {shape.High:0.00} m reach.");
                far = Math.Max(far, distance); left = Math.Max(left, angle); right = Math.Max(right, -angle); low = Math.Min(low, at.Y);
            }
            // An axe head is 0.17 m tall, so its edge comes that much lower than its middle at most, and a flame's foot is below its middle; a fist counts at any height.
            Require(shape.Low == 0 || shape.Low <= low && low - shape.Low < .17f, $"{action} should come no lower than its model does, {low:0.00} m at the middle of its head, not {shape.Low} m");
            Require(shape.Far - far < .25f, $"{action} should reach no more than a head's width past the {far:0.00} m its model does, not to {shape.Far} m");
            Require(shape.Left - left < 8 && shape.Right - right < 8, $"{action} should sweep from {left:0} degrees left to {right:0} right as its model does, not {shape.Left} to {shape.Right}");
        }
        // A net's hoop is 0.17 m to its rim, and it catches at any height: it has to be at a firebug's as it lands.
        rig.Show(ActorAnimation.PoseAt(ActorAction.NetSwing, ActorAnimation.Contact(ActorAction.NetSwing), false), ActorAnimation.Tool(ActorAction.NetSwing), false);
        float hoop = rig.Holds(ActorRig.NetMouth).Y;
        Require(MathF.Abs(hoop - FirebugShape.Height) < .17f, $"a net's hoop should be at the height a firebug flies at, {FirebugShape.Height} m, as it lands, not at {hoop:0.00} m");
        rig.Root.Free();
    }

    private static void CheckTorchSwingScaresOnlyWolvesItIsAimedAt(GameData data) {
        var creeping = TorchNight(data);
        var lone = new Wolf { Pos = creeping.Player + new Vector2(8, 0), Health = 4 };
        PlaceWolf(creeping, lone);
        WolfTick(creeping, 3, lone);
        Require(lone.Pos.DistanceTo(creeping.Player) < 6.5f && lone.Pos.DistanceTo(creeping.Player) > 3.5f, "a lone wolf should creep in slowly even with a torch");

        var scared = TorchNight(data);
        var wolf = new Wolf { Pos = scared.Player + new Vector2(6, 0), Health = 4 };
        var behind = new Wolf { Pos = scared.Player + new Vector2(-6, 0), Health = 4 };
        PlaceWolf(scared, wolf); PlaceWolf(scared, behind);
        scared.UseTorch(Vector2.Right);
        Require(wolf.Following && !behind.Following, "a swing should scare only the wolves it is aimed at");
        RemoveWolves(scared, w => w == behind);
        WolfTick(scared, 8, wolf);
        Require(scared.Health == 100 && Math.Abs(wolf.Pos.DistanceTo(scared.Player) - World.StalkDistance) <= WolfFollow.Wander + .1f, "a scared wolf should follow at the edge of the light without biting");
    }
}
