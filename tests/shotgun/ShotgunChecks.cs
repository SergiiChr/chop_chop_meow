using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static PlayerSteps;
using static SetupSteps;
using static ShotgunSteps;
using static WolfSteps;
using static WorldSteps;

/// <summary>What a makeshift shotgun's shot reaches and does, and how it is reloaded.</summary>
internal static class ShotgunChecks {
    public static void Run(GameData data) {
        Test(CheckOneShotFromUnderFiveMetresKillsAWolf, data);
        Test(CheckAWolfAtTheEdgeOfSightFallsToOneOrTwoShots, data);
        Test(CheckPelletsSpreadAboutAMetreAtTheEdgeOfSight, data);
        Test(CheckPelletsFlyNoFurtherThanThePlayerSees, data);
        Test(CheckATreeStopsThePelletsMeantForTheWolfBehindIt, data);
        Test(CheckAWolfInFrontShieldsTheOneBehindIt, data);
        Test(CheckAShotAtTheGroundStopsThereAndSparesTheWolfBeyond, data);
        Test(CheckALevelShotFliesOverAWolfAndABenchButNotAPerson, data);
        Test(CheckAFurnaceInACaveStopsThePellets, data);
        Test(CheckAnAimThatIsNoNumberIsShotSouth, data);
        Test(CheckAShotKillsAnotherPlayerAndAWorkerInItsWay, data);
        Test(CheckAShotHitsAPinnedPlayerWhereTheirBodyLies, data);
        Test(CheckOnlyAKillFromCloseLeavesAWound, data);
        Test(CheckAWorkerKilledFromCloseIsWoundedToo, data);
        Test(CheckAWoundedCarcassSurvivesASave, data);
        Test(CheckCloseKillsTakeLimbsOffAndTearHoles, data);
        Test(CheckAnEmptyShotgunReloadsItselfAndDropsItsCasings, data);
        Test(CheckAReloadTopsUpOneBarrel, data);
        Test(CheckASprintStopsAReloadAndKeepsTheShellAlreadyIn, data);
        Test(CheckAnotherSlotStopsAReload, data);
        Test(CheckABlowWithTheButtStopsAReload, data);
        Test(CheckAnEmptyShotgunWithNoShellsOnlyClicks, data);
        Test(CheckRWithNoShellsThrowsTheSpentCasingsOut, data);
        Test(CheckASprintingPlayerCannotShoot, data);
        Test(CheckALoadedShotgunSurvivesASave, data);
        Test(CheckTheTenthShotLeavesOnlyThatShotgunDamaged, data);
        Test(CheckShotgunConditionSurvivesASave, data);
        Test(CheckAMisfireDestroysOnlyTheShotgunAndDropsItsParts, data);
        Test(CheckAMisfireThatKillsTheShooterTakesBothHands, data);
        Test(CheckAMisfireHurtsPlayersWithinOneMetre, data);
    }

    /// <summary>A wolf facing the player four metres off, its narrowest side to them, falls to a single shot.</summary>
    private static void CheckOneShotFromUnderFiveMetresKillsAWolf(GameData data) {
        var (world, gun) = Armed(data);
        var wolf = StillWolf(world, Vector2.Right * 4);
        var heard = Listen(world);

        FireAt(world, gun, wolf.Pos);

        Require(wolf.Health <= 0 && !world.Wolves.Contains(wolf), $"one shot from 4 m should kill the wolf, which has {wolf.Health} health left");
        CarcassNear(world, wolf.Pos);
        Require(heard.Contains("shotgun_shot"), "the shot should be heard");
    }

    /// <summary>Twenty metres off, at the edge of sight, a wolf facing the player takes one shot or two.</summary>
    private static void CheckAWolfAtTheEdgeOfSightFallsToOneOrTwoShots(GameData data) {
        for (int round = 0; round < 6; round++) {
            var (world, gun) = Armed(data);
            // Each round aims a little differently, as a hand does.
            var wolf = StillWolf(world, Vector2.Right.Rotated(round * .3f) * 20);

            FireAt(world, gun, wolf.Pos);
            if (wolf.Health > 0) {
                Require(wolf.Health < data.WolfHealth, "a shot aimed at a wolf 20 m off should land some of its pellets");
                FireAt(world, gun, wolf.Pos);
            }

            Require(wolf.Health <= 0, $"two shots should kill a wolf 20 m off, which has {wolf.Health} health left in round {round}");
        }
    }

    /// <summary>
    /// Over many shots the pellets cover close to a metre across and a metre up and down at 20 m, and none strays outside it.
    /// </summary>
    private static void CheckPelletsSpreadAboutAMetreAtTheEdgeOfSight(GameData data) {
        var (world, _) = Armed(data, loaded: 0);
        var shots = WatchShots(world);
        for (int i = 0; i < 12; i++) Fire(world, Arm(world), Vector2.Right);

        var across = shots.SelectMany(shot => shot.Pellets).Select(pellet => 20 * MathF.Tan(pellet.Angle)).ToList();
        Require(across.Count == 12 * 9, $"each shell should throw 9 pellets, and 12 shots threw {across.Count}");
        float width = across.Max() - across.Min();
        Require(width is > .7f and <= 1.01f, $"the pellets should spread about a metre across at 20 m, not {width:0.00} m");
        Require(across.Count(x => Math.Abs(x) < .25f) > across.Count / 2, "most pellets should fly in the middle half of the pattern");
        var up = shots.SelectMany(shot => shot.Pellets).Select(pellet => 20 * MathF.Tan(pellet.Pitch)).ToList();
        float height = up.Max() - up.Min();
        Require(height is > .7f and <= 1.01f, $"the pellets of level shots should spread about a metre up and down at 20 m, not {height:0.00} m");
    }

    /// <summary>A pellet that meets nothing stops at the edge of sight, 20 m off.</summary>
    private static void CheckPelletsFlyNoFurtherThanThePlayerSees(GameData data) {
        var (world, gun) = Armed(data);
        // Along the middle of the valley, where it runs open for more than 20 m both ways.
        world.Player = Terrain.Point(80, 0);
        var shots = WatchShots(world);
        var near = StillWolf(world, Terrain.Seaward * 19);
        var far = StillWolf(world, -Terrain.Seaward * 21);

        Fire(world, gun, -Terrain.Seaward);
        Require(far.Health == data.WolfHealth, "a wolf 21 m off is past the edge of sight and out of a shot's reach");
        Require(shots[0].Pellets.All(pellet => pellet is { End: PelletEnd.Spent, Reach: > 19.9f and <= 20 }), "pellets that meet nothing should fly 20 m");
        FireAt(world, gun, near.Pos);
        Require(near.Health < data.WolfHealth, "a wolf 19 m off is within a shot's reach");
    }

    /// <summary>A tree trunk on the line of fire takes the pellets, and the wolf behind it is unhurt.</summary>
    private static void CheckATreeStopsThePelletsMeantForTheWolfBehindIt(GameData data) {
        var (world, gun) = Armed(data);
        var shots = WatchShots(world);
        world.Add(ThingKind.Tree, world.Player + Vector2.Right * 3, World.TreeWood);
        var hidden = StillWolf(world, Vector2.Right * 5);
        var open = StillWolf(world, Vector2.Down * 5);

        FireAt(world, gun, hidden.Pos);
        Require(hidden.Health == data.WolfHealth, "a wolf straight behind a tree should take no pellets");
        Require(shots[0].Pellets.All(pellet => pellet is { End: PelletEnd.Cover, Reach: > 2.4f and < 3 }), "every pellet should stop in the trunk 3 m off");
        FireAt(world, gun, open.Pos);
        Require(open.Health <= 0, "a wolf in the open at the same distance should be killed");
    }

    /// <summary>Pellets stop in the first body they meet.</summary>
    private static void CheckAWolfInFrontShieldsTheOneBehindIt(GameData data) {
        var (world, gun) = Armed(data);
        var front = StillWolf(world, Vector2.Right * 3);
        var behind = StillWolf(world, Vector2.Right * 6);

        FireAt(world, gun, front.Pos);

        Require(front.Health <= 0, "the wolf in front should take the shot");
        Require(behind.Health == data.WolfHealth, "the wolf straight behind it should take none of the pellets");
    }

    /// <summary>Pellets fly through the spot aimed at: aimed at bare ground, they end there, short of a wolf further on.</summary>
    private static void CheckAShotAtTheGroundStopsThereAndSparesTheWolfBeyond(GameData data) {
        var (world, gun) = Armed(data);
        var shots = WatchShots(world);
        var beyond = StillWolf(world, Vector2.Right * 9);

        FireAtTheGround(world, gun, world.Player + Vector2.Right * 4);

        Require(shots[0].Pellets.All(pellet => pellet is { End: PelletEnd.Ground, Reach: > 3 and < 6 }),
            $"every pellet aimed at the ground 4 m off should come down about there, not at {string.Join(", ", shots[0].Pellets.Select(pellet => $"{pellet.End} {pellet.Reach:0.0} m"))}");
        Require(beyond.Health == data.WolfHealth, "a wolf 9 m off should take nothing from a shot into the ground 4 m off");
    }

    /// <summary>
    /// Barrels held level send the pellets over a wolf's back and over a workbench, and into a person standing behind either.
    /// </summary>
    private static void CheckALevelShotFliesOverAWolfAndABenchButNotAPerson(GameData data) {
        var (world, gun) = Armed(data);
        var wolf = StillWolf(world, Vector2.Right * 2);
        world.Add(ThingKind.Bench, world.Player + Vector2.Right * 3.5f);
        var worker = AddWorker(world, world.Player + Vector2.Right * 5);

        Fire(world, gun, Vector2.Right);

        Require(wolf.Health == data.WolfHealth, "a level shot should pass over a wolf standing 2 m off");
        Require(!world.Workers.Contains(worker), "a level shot should fly over the wolf and the workbench into the worker standing 5 m off");
    }

    /// <summary>Underground a furnace on the shooter's own floor stops the pellets, as cover does in the valley.</summary>
    private static void CheckAFurnaceInACaveStopsThePellets(GameData data) {
        var (world, gun) = ArmedInACave(data);
        var shots = WatchShots(world);
        var spot = world.Player + Vector2.Right * 1.3f;

        FireAt(world, gun, spot);
        Require(shots[0].Pellets.All(pellet => pellet.Reach > 1.5f), "with nothing in the way the pellets should pass the spot 1.3 m off");
        world.Caves.Rest(world.Add(ThingKind.Furnace, spot));
        FireAt(world, gun, spot);

        Require(shots[1].Pellets.All(pellet => pellet is { End: PelletEnd.Cover, Reach: < 1 }),
            $"a furnace 1.3 m off should stop every pellet short of its middle, not {string.Join(", ", shots[1].Pellets.Select(pellet => $"{pellet.End} {pellet.Reach:0.0} m"))}");
    }

    /// <summary>A guest's command with an aim that is no number fires as one with no aim does: south, with every pellet somewhere.</summary>
    private static void CheckAnAimThatIsNoNumberIsShotSouth(GameData data) {
        var (world, gun) = Armed(data);
        var shots = WatchShots(world);

        world.Shotguns.Shoot(new Vector2(float.NaN, float.PositiveInfinity), float.NaN, gun);

        Require(shots.Count == 1 && shots[0].Aim == Vector2.Down && shots[0].Pitch == 0, "a shot with no usable aim should go south with the barrels level");
        Require(shots[0].Pellets.All(pellet => float.IsFinite(pellet.Angle) && float.IsFinite(pellet.Pitch) && float.IsFinite(pellet.Reach)), "every pellet of it should fly somewhere");
    }

    /// <summary>Friendly fire: a shot hurts people as a swing does, and from close by it kills them.</summary>
    private static void CheckAShotKillsAnotherPlayerAndAWorkerInItsWay(GameData data) {
        var (world, guest, _) = Hosted(data);
        var worker = AddWorker(world, world.Player + Vector2.Left * 3);
        guest.Pos = world.Player + Vector2.Right * 3;
        string gun = Arm(world);

        FireAt(world, gun, guest.Pos);
        Require(guest.RespawnIn > 0, $"a shot from 3 m should kill the other player, who has {guest.Health} health left");
        FireAt(world, gun, worker.Pos);
        Require(!world.Workers.Contains(worker), "a shot from 3 m should kill the worker");
        Require(world.Health == 100, "the shooter should not be hurt by their own shots");
    }

    /// <summary>
    /// A shot hits a player a wolf has pinned where their body lies on its back: a shot at their feet, which slid out
    /// toward the wolf, with the spot they stood on off the line of fire. The wolf on them bites them all the while, so the
    /// shot is told by the same scene played out without it.
    /// </summary>
    private static void CheckAShotHitsAPinnedPlayerWhereTheirBodyLies(GameData data) {
        float Health(bool shoot) {
            var (world, guest, _) = Hosted(data);
            // Only at night are wolves out to pin anyone.
            RunUntilNight(world); ShutDens(world);
            string gun = Arm(world);
            guest.Pos = world.Player + Vector2.Right * 3;
            SetNeeds(guest, health: 90);
            // The wolf leapt from the guest's right, so their feet slide out to the right of where they stood.
            var wolf = PlaceWolf(world, new Wolf { Pos = guest.Pos + Vector2.Right * .6f, Target = guest.Id });
            world.As(guest, () => world.WolfHunt.Pin(wolf));
            world.Tick(Knockdown.Seconds);
            var (feet, _) = WolfFeeding.Lying(guest.Pos, guest.DownedToward);
            Require(feet.DistanceTo(guest.Pos) > .6f, $"a pinned player's feet should lie over half a metre from where they stood, not {feet.DistanceTo(guest.Pos):0.00} m");
            // The shooter stands 3 m south of the feet and shoots north at them.
            world.Player = feet + Vector2.Down * 3;
            // Firing plays the shot out for its length: without it the scene plays as long.
            if (shoot) FireAtTheGround(world, gun, feet); else SnapTick(world, Shotguns.ShotSeconds);
            return guest.Health;
        }
        float shot = Health(true), left = Health(false);
        Require(shot < left, $"a shot at a pinned player's feet where they lie should hit them, leaving them at {shot} health, not {left} as with no shot");
    }

    /// <summary>A wolf killed from under 5 m is wounded, and the impact says so; one killed from further off is whole.</summary>
    private static void CheckOnlyAKillFromCloseLeavesAWound(GameData data) {
        var (world, gun) = Armed(data);
        var impacts = new List<CombatImpact>();
        world.CombatImpacted = impacts.Add;
        var close = StillWolf(world, Vector2.Right * 4.5f);
        var far = StillWolf(world, Vector2.Left * 5.5f);

        FireAt(world, gun, close.Pos);
        FireAt(world, gun, far.Pos);

        Require(close.Health <= 0 && far.Health <= 0, "both wolves should be killed for this check");
        var wound = CarcassNear(world, close.Pos).Wound;
        Require(wound != Wound.None, "a wolf killed from 4.5 m should lose a limb or be torn open");
        Require(impacts.Count == 2 && impacts[0] is { Fatal: true } first && first.Wound == wound, "the fatal impact should carry the wound");
        Require(CarcassNear(world, far.Pos).Wound == Wound.None && impacts[1].Wound == Wound.None, "a wolf killed from 5.5 m should stay whole");
    }

    /// <summary>A worker killed from 3 m leaves a body with a limb off or a hole in it.</summary>
    private static void CheckAWorkerKilledFromCloseIsWoundedToo(GameData data) {
        var (world, gun) = Armed(data);
        var worker = AddWorker(world, world.Player + Vector2.Right * 3);

        FireAt(world, gun, worker.Pos);

        Require(!world.Workers.Contains(worker), "a shot from 3 m should kill the worker");
        Require(WoundOfTheBodyNear(world, worker.Pos) != Wound.None, "a worker killed from 3 m should lose a limb or be torn open");
    }

    /// <summary>The wound on a wolf's carcass is still on it in a world loaded from a save.</summary>
    private static void CheckAWoundedCarcassSurvivesASave(GameData data) {
        var (world, gun) = Armed(data);
        var wolf = StillWolf(world, Vector2.Right * 3);
        FireAt(world, gun, wolf.Pos);
        var wound = CarcassNear(world, wolf.Pos).Wound;
        Require(wound != Wound.None, "a wolf killed from 3 m should be wounded for this check");

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());

        Require(CarcassNear(loaded, wolf.Pos).Wound == wound, $"a loaded save should keep the carcass's {wound}");
    }

    /// <summary>Most close kills take one of the four limbs off, and some tear a hole in the torso or the head.</summary>
    private static void CheckCloseKillsTakeLimbsOffAndTearHoles(GameData data) {
        var (world, gun) = Armed(data, spare: 60);
        var wounds = new List<Wound>();
        for (int i = 0; i < 60; i++) {
            // Each shotgun fires only ten times, so a misfire cannot interrupt these close shots.
            if (i > 0 && i % 10 == 0) { Drop(world, gun); gun = Arm(world); SnapTick(world, .02f); }
            if (Loaded(world, gun) == 0) SnapTick(world, Shotguns.ReloadDelay + Shotguns.ReloadSeconds(2) + .1f);
            var wolf = StillWolf(world, Vector2.Right * 3);
            FireAt(world, gun, wolf.Pos);
            var carcass = CarcassNear(world, wolf.Pos);
            wounds.Add(carcass.Wound);
            RemoveThings(world, thing => thing == carcass);
        }

        foreach (var wound in Enum.GetValues<Wound>())
            Require(wounds.Contains(wound) == (wound is not (Wound.None or Wound.BothHands or Wound.Crushed)), $"60 close kills should leave every wound and never none; {wound} came up {wounds.Count(w => w == wound)} times");
        int limbs = wounds.Count(wound => wound.TakesLimb());
        Require(limbs is > 30 and < 54, $"most close kills should take a limb off, and {limbs} of 60 did");
    }

    /// <summary>
    /// After the second shot the shotgun opens by itself, drops both casings by the player's feet and takes two shells from the backpack.
    /// The casings can be picked up.
    /// </summary>
    private static void CheckAnEmptyShotgunReloadsItselfAndDropsItsCasings(GameData data) {
        var (world, gun) = Armed(data, spare: 3);
        Fire(world, gun, Vector2.Right);
        Fire(world, gun, Vector2.Right);
        Require(Loaded(world, gun) == 0 && CasingsOnTheGround(world) == 0, "the spent casings should stay in the barrels until the shotgun opens");

        SnapTick(world, Shotguns.ReloadSeconds(2) + .1f);

        Require(Loaded(world, gun) == 2 && world.Backpack[Shotguns.Shell] == 1, "the reload should move two shells from the backpack into the barrels");
        var heap = world.ThingsOf(ThingKind.SpentCasing).ToList().Single();
        Require(heap.Remaining == 2 && heap.Pos.DistanceTo(world.Player) < 1, "both casings should lie in one heap by the player's feet");
        Require(world.Jobs(heap).Length == 0, "spent casings should offer workers no job");
        PickUp(world, heap);
        Require(world.Backpack[Shotguns.Casing] == 2, "picking the heap up should give both casings back");
    }

    /// <summary>A reload asked for after one shot loads the one empty barrel, in less time than two.</summary>
    private static void CheckAReloadTopsUpOneBarrel(GameData data) {
        var (world, gun) = Armed(data, spare: 2);
        Fire(world, gun, Vector2.Right);

        world.Shotguns.Reload(gun);
        SnapTick(world, Shotguns.ReloadSeconds(1) - .1f);
        Require(Shotguns.Reloading(world.Me), "a one-shell reload should still be closing the barrels");
        SnapTick(world, .2f);

        Require(!Shotguns.Reloading(world.Me) && Loaded(world, gun) == 2 && world.Backpack[Shotguns.Shell] == 1, "the reload should load one shell and end");
        Require(CasingsOnTheGround(world) == 1, "the one spent casing should drop");
    }

    private static void CheckASprintStopsAReloadAndKeepsTheShellAlreadyIn(GameData data) {
        var (world, gun) = Armed(data, loaded: 0, spare: 2);
        world.Shotguns.Reload(gun);
        SnapTick(world, Shotguns.OpenSeconds + Shotguns.ShellSeconds);
        Require(Loaded(world, gun) == 1, "the first shell should be in its barrel");

        world.Me.Sprinting = true;
        SnapTick(world, 1.5f);

        Require(!Shotguns.Reloading(world.Me) && Loaded(world, gun) == 1 && world.Backpack[Shotguns.Shell] == 1, "a sprint should stop the reload with one shell in and one still in the backpack");
    }

    /// <summary>A Space hit during a reload stops it: the shell already in stays, and the other stays in the backpack.</summary>
    private static void CheckABlowWithTheButtStopsAReload(GameData data) {
        var (world, gun) = Armed(data, loaded: 0, spare: 2);
        world.Shotguns.Reload(gun);
        SnapTick(world, Shotguns.OpenSeconds + Shotguns.ShellSeconds);
        Require(Loaded(world, gun) == 1, "the first shell should be in its barrel");

        world.Attack(Vector2.Right, gun);
        SnapTick(world, 1.5f);

        Require(!Shotguns.Reloading(world.Me) && Loaded(world, gun) == 1 && world.Backpack[Shotguns.Shell] == 1, "a blow with the butt should stop the reload with one shell in and one still in the backpack");
    }

    private static void CheckAnotherSlotStopsAReload(GameData data) {
        var (world, gun) = Armed(data, loaded: 0, spare: 2);
        world.Shotguns.Reload(gun);
        SnapTick(world, .2f);

        world.Me.Selected = "";
        SnapTick(world, 2);

        Require(!Shotguns.Reloading(world.Me) && Loaded(world, gun) == 0 && world.Backpack[Shotguns.Shell] == 2, "putting the shotgun away should stop the reload before a shell goes in");
    }

    /// <summary>A right click with empty barrels and no shells in the backpack only clicks: nothing is told and the shotgun stays shut.</summary>
    private static void CheckAnEmptyShotgunWithNoShellsOnlyClicks(GameData data) {
        var (world, gun) = Armed(data, loaded: 0);
        var told = Told(world);
        var heard = Listen(world);
        var shots = WatchShots(world);

        world.Shotguns.Shoot(Vector2.Right, 0, gun);

        Require(shots.Count == 0 && heard.Contains("shotgun_empty"), "an empty shotgun should click and fire nothing");
        Require(told.Count == 0 && !Shotguns.Reloading(world.Me), "with no shells to load the click should be all: nothing told and the shotgun shut");
    }

    /// <summary>
    /// With no shells in the backpack R still opens a fired shotgun, throws both casings out and shuts it empty.
    /// A second R has nothing left to throw out.
    /// </summary>
    private static void CheckRWithNoShellsThrowsTheSpentCasingsOut(GameData data) {
        var (world, gun) = Armed(data);
        Fire(world, gun, Vector2.Right);
        Fire(world, gun, Vector2.Right);
        SnapTick(world, Shotguns.ReloadDelay + .1f);
        Require(!Shotguns.Reloading(world.Me) && CasingsOnTheGround(world) == 0, "with no shells the shotgun should stay shut after its last shot, its casings in the barrels");
        var told = Told(world);

        world.Shotguns.Reload(gun);

        Require(Shotguns.Reloading(world.Me) && told.Contains(Shotguns.NoShells), "R should open the shotgun and tell the player they have no shells");
        SnapTick(world, Shotguns.ReloadSeconds(0) + .1f);
        Require(!Shotguns.Reloading(world.Me) && Loaded(world, gun) == 0 && CasingsOnTheGround(world) == 2, "the opened shotgun should throw both casings out and shut empty");
        world.Shotguns.Reload(gun);
        Require(!Shotguns.Reloading(world.Me), "a shotgun with nothing in its barrels and no shells should stay shut");
    }

    /// <summary>A sprint lowers the shotgun: it does not fire until the sprint ends.</summary>
    private static void CheckASprintingPlayerCannotShoot(GameData data) {
        var (world, gun) = Armed(data);
        var wolf = StillWolf(world, Vector2.Right * 3);

        var (way, pitch) = world.Shotguns.AimAtBody(wolf.Pos);

        world.Me.Sprinting = true;
        world.Shotguns.Shoot(way, pitch, gun);
        Require(wolf.Health == data.WolfHealth && Loaded(world, gun) == 2, "a sprinting player should not fire");
        world.Me.Sprinting = false;
        world.Shotguns.Shoot(way, pitch, gun);
        Require(wolf.Health <= 0, "the shotgun should fire once the sprint ends");
    }

    private static void CheckTheTenthShotLeavesOnlyThatShotgunDamaged(GameData data) {
        var (world, gun) = Armed(data, spare: 10);
        var spare = GiveShotgun(world, 2);
        FireRounds(world, gun, 9);
        Require(!world.Describe(gun, world.Backpack.Inventory).Contains("Damaged"), "the shotgun should not be Damaged after nine shots");

        FireRounds(world, gun, 1);

        Require(world.Describe(gun, world.Backpack.Inventory).Contains("Damaged"), "the tenth shot should leave the shotgun Damaged");
        Require(!world.Describe(spare, world.Backpack.Inventory).Contains("Damaged"), "firing one shotgun should not damage another one");
    }

    private static void CheckShotgunConditionSurvivesASave(GameData data) {
        var (world, gun) = Armed(data, spare: 10);
        FireRounds(world, gun, 9);
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());

        FireRounds(loaded, gun, 1);

        Require(loaded.Describe(gun, loaded.Backpack.Inventory).Contains("Damaged"), "the tenth shot should leave the shotgun Damaged even across a save and load");
    }

    private static void CheckAMisfireDestroysOnlyTheShotgunAndDropsItsParts(GameData data) {
        var (world, gun) = Armed(data, spare: 512);
        var spare = GiveShotgun(world, 2);
        var at = world.Player;
        int casingsBeforeMisfire = 0;

        FireUntilMisfire(world, gun, () => casingsBeforeMisfire = CasingsOnTheGround(world));

        Require(CasingsOnTheGround(world) == casingsBeforeMisfire && !world.ThingsOf(ThingKind.SpentCasing).ToList().Any(heap => heap.Remaining == 0),
            "a misfire should not drop any casings from the gun");
        Require(world.Health == 50, "the blast should take half of a full-health shooter's health");
        Require(world.Backpack[gun] == 0 && world.Backpack[spare] == 1, "the shotgun that misfired should break, not the other one");
        var parts = world.Things.Where(t => ShotgunParts.Is(t.Kind)).ToArray();
        Require(parts.Length == 7 && parts.All(part => part.Pos.DistanceTo(at) <= 1), "all seven recipe ingredients should fall beside the shooter");
        foreach (var (item, count) in (ReadOnlySpan<(string, int)>)[("steel_pipe", 2), ("wood_parts", 2), ("steel_parts", 2), ("nettle_rope", 1)])
            Require(parts.Count(part => World.ResourceItem(part) == item) == count, $"the shotgun should drop {count} {item}");
        foreach (var part in parts) PickUp(world, part);
        Require(world.Backpack["steel_pipe"] == 2 && world.Backpack["nettle_rope"] == 1, "the dropped parts should be usable items the player can pick up");
    }

    private static void CheckAMisfireThatKillsTheShooterTakesBothHands(GameData data) {
        var (world, gun) = Armed(data, spare: 512);
        SetNeeds(world, health: 40);
        Give(world, "wood", 1);

        FireUntilMisfire(world, gun);

        Require(world.Dead, "the blast should kill a shooter with 40 health");
        Require(WoundOfTheBodyNear(world, world.Player) == Wound.BothHands, "the shooter should leave a corpse without its hands");
        var belongings = world.ThingsOf(ThingKind.Grave).ToList().Single().Inventory;
        Require(belongings["wood"] == 1 && belongings[gun] == 0, "other belongings should stay in the recovery box, without the broken shotgun");
        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());
        Require(WoundOfTheBodyNear(loaded, world.Player) == Wound.BothHands, "the wound should stay on the corpse after loading");
    }

    private static void CheckAMisfireHurtsPlayersWithinOneMetre(GameData data) {
        var (world, near, _) = Hosted(data);
        var far = world.Arrive("far-from-misfire", 8);
        near.Pos = world.Player + Vector2.Up * .99f;
        far.Pos = world.Player + Vector2.Down * 1.01f;
        string gun = Arm(world, spare: 512);

        FireUntilMisfire(world, gun);

        Require(near.Health == 50 && far.Health == 100, "a player just inside 1 m should lose half their health, and one just outside should take no damage");
    }

    private static void CheckALoadedShotgunSurvivesASave(GameData data) {
        var (world, gun) = Armed(data);
        Fire(world, gun, Vector2.Right);

        var loaded = EmptyWorld(data);
        loaded.Deserialize(world.Serialize());

        Require(Shotguns.Loaded(loaded.Backpack, gun) == 1 && Shotguns.Spent(loaded.Backpack, gun) == 1, "a loaded save should keep the shell and the spent casing in the shotgun's barrels");
    }
}
