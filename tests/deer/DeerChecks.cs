using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static DeerSteps;
using static ExplosiveSteps;
using static SetupSteps;
using static WorldSteps;

public static class DeerChecks {
    public static void Run(GameData data) {
        Test(CheckOnlyTwoDeerVisitWithTheWolvesOutAndMoreStayWhenTheirNumbersFall, data);
        Test(CheckDeerWalkFromTheMountainsToBushesNearCamp, data);
        Test(CheckDeerCanStillReachTheValleyWhenACabinBlocksTheirLanding, data);
        Test(CheckBrowsingTakesOnlyLocalBerriesAndHoofprintsLastThroughMorning, data);
        Test(CheckABrowsingDeerKeepsItsIdentityAfterLoading, data);
        Test(CheckThePlayerCanShootADeerAndSaveItsBody, data);
        Test(CheckALoneDeerRunsFasterThanASprintingPlayer, data);
        Test(CheckAPlayerBelowTheCliffDoesNotStartleADeerAboveThem, data);
        Test(CheckANearbyDeerTurnsFlightIntoAKick, data);
        Test(CheckWildVisitorsCanComeCloseEnoughToStandTogether, data);
        Test(CheckThePlayerCanDodgeAStagsWarnedCharge, data);
        Test(CheckAStagsChargeHitsOnce, data);
        Test(CheckAnAxeCanInterruptAStagsChargeWarning, data);
        Test(CheckAFleeingDeerAllocatesNothing, data);
    }

    private static void CheckOnlyTwoDeerVisitWithTheWolvesOutAndMoreStayWhenTheirNumbersFall(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Terrain.Point(125, 0);
        // By 00:54 all five dens are due to send their first wolf and the extra departures have yet to begin.
        RunUntilPhase(world, 18.9f / 24);
        SafeTick(world, .1f);
        Require(world.Wolves.Count == 5 && world.Deer.Herd.Count is 1 or 2,
            $"with five wolves out, one or two deer should visit. Wolves {world.Wolves.Count}, deer {world.Deer.Herd.Count}.");

        RunUntilDawn(world);
        // Bring down four dens using the same charges that permanently reduce the valley's wolf population in play.
        for (int i = 0; i < 4; i++) {
            var den = WolfPatrols.Dens[i];
            SetOff(world, PutDownCharge(world, den.Door), den.Door + den.Face * 12);
        }
        world.Player = Terrain.Point(125, 0);
        RunUntilPhase(world, world.WolfPatrols.OpeningPhase);
        SafeTick(world, 12);
        Require(world.Wolves.Count == 1, $"one den should send out a wolf, found {world.Wolves.Count}");
        var staying = world.Deer.Herd.Where(d => d.Activity == DeerActivity.Foraging).Select(d => d.Id).ToArray();
        SafeTick(world, 60);
        int remained = staying.Count(id => world.Deer.Find(id) is { Activity: DeerActivity.Foraging });
        Require(remained > 2,
            $"more than two of the same deer should stay after wolves fall, found {remained} of {staying.Length} after an hour and a half");
    }

    private static void CheckDeerWalkFromTheMountainsToBushesNearCamp(GameData data) {
        var world = EmptyWorld(data);
        var bush = PutBushInDeerHabitat(world);
        world.Tick(.25f);
        var visitor = world.Deer.Herd.Single();
        int id = visitor.Id;
        var refuge = visitor.Pos;
        Require(Terrain.FromMountains(refuge) < -5 && !world.CanStand(refuge),
            $"the deer should start partway up the mountain, where the player cannot go, found {refuge}");
        SafeTick(world, 75, until: () => visitor.Activity == DeerActivity.Browsing);
        Require(visitor.Activity == DeerActivity.Browsing && visitor.Bush == bush.Id && world.CanStand(visitor.Pos),
            $"the same deer {id} should reach the bush on the valley floor, found {visitor.Pos} ({visitor.Activity})");
        Require(visitor.Distance > refuge.DistanceTo(visitor.Pos) - .01, "The deer should cover the route on foot.");
    }

    private static void CheckDeerCanStillReachTheValleyWhenACabinBlocksTheirLanding(GameData data) {
        var world = EmptyWorld(data);
        var bush = PutBushInDeerHabitat(world);
        world.Tick(.25f);
        var visitor = world.Deer.Herd.Single();
        world.Add(ThingKind.Hut, Terrain.Point(192, -28.5f));
        SafeTick(world, 75, until: () => visitor.Activity == DeerActivity.Browsing);
        Require(visitor.Activity == DeerActivity.Browsing && visitor.Bush == bush.Id,
            $"the deer should come around a cabin built where its route reaches the valley, found {visitor.Pos} ({visitor.Activity})");
    }

    private static void CheckBrowsingTakesOnlyLocalBerriesAndHoofprintsLastThroughMorning(GameData data) {
        var world = EmptyWorld(data);
        var near = PutBushInDeerHabitat(world);
        var far = world.Add(ThingKind.Berries, Terrain.Point(203, 0), World.BushBerries);
        var trail = UntilHoofprints(world, near);
        Require(near.Remaining == World.BushBerries - 3 && far.Remaining == World.BushBerries &&
            trail.Pos.DistanceTo(near.Pos) <= 1.25f,
            "The visitor should take three berries locally and leave hoofprints within reach of the browsed bush.");
        // Take away the berries so the next tracks would have to come from another bush.
        near.Remaining = far.Remaining = 0;
        near.Regrow = far.Regrow = world.Time + 3 * data.DaySeconds;
        RunUntil(world, data.DaySeconds + data.HourSeconds * 6 - 1);
        Require(world.Deer.Hoofprints.Contains(trail), "the same hoofprints should be visible late the next morning");
        RunUntil(world, data.DaySeconds + data.HourSeconds * 6 + 1);
        Require(!world.Deer.Hoofprints.Contains(trail), "the previous day's hoofprints should wear away at noon");
    }

    private static void CheckABrowsingDeerKeepsItsIdentityAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        var bush = PutBushInDeerHabitat(world);
        SafeTick(world, 75, until: () => world.Deer.Herd.Any(d => d.Activity == DeerActivity.Browsing));
        var deer = world.Deer.Herd.Single(d => d.Bush == bush.Id);
        string saved = world.Serialize();
        var (id, pos, distance) = (deer.Id, deer.Pos, deer.Distance);
        var marks = UntilHoofprints(world, bush);
        world.Deserialize(saved);
        Require(world.Deer.Find(id) is ValleyDeer restored && restored.Bush == bush.Id &&
            restored.Pos == pos && restored.Distance == distance && restored.Activity == DeerActivity.Browsing &&
            world.Deer.Hoofprints.Count == 0, "loading should restore the same deer partway through browsing");
        UntilHoofprints(world, world.Find(bush.Id)!);
        Require(world.Deer.Hoofprints.Single() == marks, "the restored deer should leave the same hoofprints when it finishes");
        string withTracks = world.Serialize();
        world.Tick(data.DaySeconds * 2);
        world.Deserialize(withTracks);
        Require(world.Deer.Hoofprints.Single() == marks, "hoofprints should survive save and load");
    }

    private static void CheckThePlayerCanShootADeerAndSaveItsBody(GameData data) {
        var world = EmptyWorld(data);
        PutBushInDeerHabitat(world);
        SafeTick(world, 75, until: () => world.Deer.Herd.Any(d => d.Activity == DeerActivity.Browsing));
        var deer = world.Deer.Herd.First(d => d.Activity == DeerActivity.Browsing);
        world.Player = deer.Pos + Terrain.Seaward * 4;
        var gun = ShotgunSteps.Arm(world);
        var (way, pitch) = world.Shotguns.AimAt(deer.Pos, world.WalkingHeight(deer.Pos) + .87f);
        world.Shotguns.Shoot(way, pitch, gun);
        Require(deer.Activity == DeerActivity.Downed, "a close shot through a deer should leave a body");
        string saved = world.Serialize();
        world.NewGame();
        world.Deserialize(saved);
        Require(world.Deer.Find(deer.Id) is { Activity: DeerActivity.Downed } body && body.Pos == deer.Pos,
            "loading should restore the downed deer with the same identity and position");
    }

    private static void CheckALoneDeerRunsFasterThanASprintingPlayer(GameData data) {
        var world = EmptyWorld(data);
        var at = Terrain.Point(105, 0);
        var (stag, _) = DeerOnOpenGround(world, at, 18);
        world.Player = at - Vector2.Right * 3;
        world.Me.Sprinting = true;
        float pace = world.PlayerSpeed;
        for (int step = 0; step < 30; step++) {
            world.MovePlayer(Vector2.Right * (pace / 60), 1f / 60);
            world.Tick(1f / 60);
        }
        Require(stag.Activity == DeerActivity.Fleeing && stag.Pos.DistanceTo(world.Player) > 3.4f,
            "a lone deer should open a gap against a player sprinting straight after it");
    }

    private static void CheckAPlayerBelowTheCliffDoesNotStartleADeerAboveThem(GameData data) {
        var world = EmptyWorld(data);
        float edge = Terrain.HalfWidth(105, 1);
        var above = Terrain.Point(105, edge + 2);
        var (stag, _) = DeerOnOpenGround(world, above, 18);
        world.Player = Terrain.Point(105, edge - .6f);
        Require(world.CanStand(world.Player) && Terrain.CliffHeight(above) > 2,
            "the player should be at the foot of the slope, well below the deer");
        SafeTick(world, .25f);
        Require(stag.Pos == above && stag.Activity == DeerActivity.Foraging,
            "a deer high on the slope should stay where it is when the player walks below it");
    }

    private static void CheckANearbyDeerTurnsFlightIntoAKick(GameData data) {
        var world = EmptyWorld(data);
        var (stag, doe) = DeerOnOpenGround(world, Terrain.Point(105, 0), 5);
        world.Player = doe.Pos - Vector2.Right * .84f;
        Require(world.Deer.Inspect(doe).Contains("High") && world.Deer.Inspect(doe).Contains("nearby"),
            "a close herd mate should raise the displayed Aggression and explain it");
        float healthy = world.Health;
        SafeTick(world, .33f);
        Require(doe.Activity == DeerActivity.Kick && world.Health == healthy, "the doe should rear before the kick lands");
        SafeTick(world, .55f);
        Require(world.Health < healthy && stag.Activity != DeerActivity.Charging, "the hoof strike should hurt the player once it reaches them");
    }

    private static void CheckWildVisitorsCanComeCloseEnoughToStandTogether(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Terrain.Point(125, 0);
        world.Add(ThingKind.Berries, Terrain.Point(183, -28), World.BushBerries);
        world.Add(ThingKind.Berries, Terrain.Point(183, -33), World.BushBerries);
        SafeTick(world, 100, until: () => world.Deer.Herd.Count == 2 && world.Deer.Herd.All(d => world.Deer.Inspect(d).Contains("High")));
        Require(world.Deer.Herd.Count == 2 && world.Deer.Herd.All(d => world.Deer.Inspect(d).Contains("High")),
            "deer walking in from the mountains should be able to meet near two planted bushes");
    }

    private static void CheckThePlayerCanDodgeAStagsWarnedCharge(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 6);
        world.Player = stag.Pos - Vector2.Right * 4;
        float healthy = world.Health;
        SafeTick(world, .6f);
        Require(stag.Activity == DeerActivity.ChargeWarning && world.Health == healthy, "the stag should warn before crossing the gap");
        world.Player += Vector2.Down * 1.8f;
        SafeTick(world, .9f);
        Require(world.Health == healthy && stag.Pos.X < Terrain.Point(105, 0).X - 3,
            "the stag should go through its original line and miss a player who stepped sideways");
    }

    private static void CheckAStagsChargeHitsOnce(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 6);
        world.Player = stag.Pos - Vector2.Right * 4;
        float healthy = world.Health;
        SafeTick(world, 2, step: 1f / 60, until: () => world.Health < healthy);
        float hit = world.Health;
        Require(hit < healthy && stag.Activity == DeerActivity.Recovering,
            $"the antler strike should hurt the player and end the charge, found {hit} health and {stag.Activity}");
        SafeTick(world, .66f);
        Require(world.Health == hit, "the same charge should only hurt the player once");
    }

    private static void CheckAnAxeCanInterruptAStagsChargeWarning(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 6);
        world.Player = stag.Pos - Vector2.Right * 1.62f;
        SafeTick(world, .12f);
        Require(stag.Activity == DeerActivity.ChargeWarning, "a stag with support should lower its antlers before charging");
        float before = stag.Health;
        Give(world, "steel_axe");
        world.Attack(Vector2.Right, "steel_axe");
        SafeTick(world, .52f);
        Require(stag.Health < before && stag.Activity == DeerActivity.Fleeing, "an axe blow should hurt the stag and break off the charge");
    }

    private static void CheckAFleeingDeerAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        var (stag, _) = DeerOnOpenGround(world, Terrain.Point(105, 0), 18);
        world.Player = stag.Pos - Vector2.Right * 3;
        SafeTick(world, .03f);
        Require(stag.Activity == DeerActivity.Fleeing, "the lone stag should have started running before sampling the ticks");
        var start = stag.Pos;
        AllocationChecks.Check("tick: fleeing deer", () => {
            // Keep the chase on the same piece of valley so it cannot cross into the lake or end at the mountain refuge.
            stag.Pos = start;
            world.Tick(1f / 60);
        }, runs: 240);
        Require(stag.Activity == DeerActivity.Fleeing && stag.Pos != start, "the sampled ticks should include a deer running");
    }
}
