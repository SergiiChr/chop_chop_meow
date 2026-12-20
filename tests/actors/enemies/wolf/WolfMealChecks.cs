using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WolfMealSteps;
using static WorldSteps;

/// <summary>Wolves eating the bodies of players and workers killed in combat.</summary>
public static class WolfMealChecks {
    public static void Run(GameData data) {
        Test(CheckAWolfEatsABodyItSmellsForAnHourThenGoesHomeFed, data);
        Test(CheckEachWolfEatsTheBodyNearestIt, data);
        Test(CheckWolvesWithNoSpotLeftAtABodyPatrolOn, data);
        Test(CheckAnEatingWolfTurnsOnlyOnAPlayerItSees, data);
        Test(CheckAFriendKillingAPinnedPlayerDrawsThePackAndKeepsTheFood, data);
        Test(CheckWolvesStayOutWhenTheirPlayerDiesWithoutABody, data);
    }

    private static void CheckAWolfEatsABodyItSmellsForAnHourThenGoesHomeFed(GameData data) {
        // A second body lies within the wolf's smell, farther than the first.
        var (world, bodies) = NightWithBodies(data, Field, Field + new Vector2(8, 0));
        var body = bodies[0];
        var wolf = PatrolWolf(world, new Wolf { Pos = Field + new Vector2(0, 12), Heading = Vector2.Down.Angle() });
        UntilEating(world, wolf);
        Require(wolf.Meal == body.Id && wolf.Pos.DistanceTo(body.Pos) < 1.6f, "a patrolling wolf should go to the body it smells and eat it");
        SafeTick(world, data.HourSeconds - 2);
        Require(wolf.Mode == WolfMode.Eat && wolf.Feeding, "the wolf should still be eating just before an hour has passed");
        SafeTick(world, 3);
        Require(wolf.Mode == WolfMode.Home && !wolf.Feeding && world.Find(body.Id) == body,
            $"after an hour of eating the wolf should be fed and go home, not {wolf.Mode}, and the body should stay where it lies");
        SafeTick(world, 5);
        Require(!world.Wolves.Contains(wolf) || wolf.Mode == WolfMode.Home,
            "a fed wolf should keep going home past the other body it smells");
    }

    private static void CheckEachWolfEatsTheBodyNearestIt(GameData data) {
        var (world, bodies) = NightWithBodies(data, Field, Field + new Vector2(10, 0));
        var west = PatrolWolf(world, new Wolf { Pos = Field + new Vector2(-4, 3) });
        var east = PatrolWolf(world, new Wolf { Pos = Field + new Vector2(14, 3) });
        UntilEating(world, west);
        UntilEating(world, east);
        Require(west.Meal == bodies[0].Id && east.Meal == bodies[1].Id, "each wolf should eat the body nearest to it");
    }

    /// <summary>
    /// Wolves that smell a body feed at it each at a spot of its own, clear of the rest; once no spot is left, the next
    /// one goes back to patrolling, and leaves the body alone while it stays full.
    /// </summary>
    private static void CheckWolvesWithNoSpotLeftAtABodyPatrolOn(GameData data) {
        var (world, bodies) = NightWithBodies(data, Field);
        var pack = Enumerable.Range(0, 10).Select(i => PatrolWolf(world, new Wolf { Pos = Field + Vector2.FromAngle(i * Mathf.Tau / 10) * 6 })).ToList();
        SafeTick(world, 10);
        var feeding = pack.Where(wolf => wolf.Mode == WolfMode.Eat && wolf.Feeding).ToList();
        var patrolling = pack.Where(wolf => wolf.Mode == WolfMode.Patrol).ToList();
        Require(feeding.Count > 0 && patrolling.Count > 0 && feeding.Count + patrolling.Count == pack.Count && feeding.All(wolf => wolf.Meal == bodies[0].Id),
            $"of ten wolves at one body, some should feed and the rest find no spot left and patrol on, not {string.Join(", ", pack.Select(wolf => $"{wolf.Mode}{(wolf.Feeding ? " feeding" : "")}"))}");
        Require(patrolling.All(wolf => !world.WolfFeeding.RoomAt(wolf, bodies[0])), "a wolf should go back to patrolling only when no spot is left at the body");
        SafeTick(world, 5);
        Require(patrolling.All(wolf => wolf.Mode == WolfMode.Patrol), "a wolf that found no spot left at a body should leave it alone while it stays full");
    }

    private static void CheckAnEatingWolfTurnsOnlyOnAPlayerItSees(GameData data) {
        var (world, bodies) = NightWithBodies(data, Field);
        var wolf = PatrolWolf(world, new Wolf { Pos = Field + new Vector2(0, 8) });
        UntilEating(world, wolf);
        // Within its smell, but beyond the 15 m it sees.
        world.Player = wolf.Pos + new Vector2(0, 22);
        SafeTick(world, 1);
        Require(wolf.Mode == WolfMode.Eat && wolf.Target == 0, "an eating wolf should not smell out a player it cannot see");
        world.Player = wolf.Pos + new Vector2(0, 10);
        SafeTick(world, .1f);
        Require(wolf.Target == world.Me.Id && !wolf.Feeding && world.Find(bodies[0].Id) != null,
            "an eating wolf should leave the body to hunt a player it sees");
    }

    private static void CheckAFriendKillingAPinnedPlayerDrawsThePackAndKeepsTheFood(GameData data) {
        var world = NightWorld(data);
        world.Player = Field;
        var guest = world.Arrive("guest", GuestId);
        SetNeeds(world, health: 49);
        Give(world, "berries", 3);
        var leaper = PlaceWolf(world, new Wolf { Pos = Field + new Vector2(0, 3) });
        world.Tick(.1f);
        WolfSteps.SnapTick(world, .84f);
        Require(world.Mauled && leaper.Pinning, "the leap should pin the player");
        guest.Pos = Field + new Vector2(1.15f, 0);
        Give(guest, "steel_pick");
        // A pickaxe point comes down to the ground, where an axe's chop passes over someone lying there.
        world.Run(guest, new Command(Verb.Attack, 0, 0, "steel_pick", 0, Vector2.Left));
        world.Tick(.6f);
        Require(world.Dead && !world.Mauled, $"the friend's pickaxe should kill the pinned player outright: health {world.Health}, guest swing {guest.Swing}, guest at {guest.Pos - world.Player}, mauled {world.Mauled}");
        Require(world.ThingsOf(ThingKind.Grave).Count == 1 && world.ThingsOf(ThingKind.Grave)[0].Inventory["berries"] == 3,
            "the food should stay in the recovery box, since the wolves did not make the kill");
        world.Tick(.1f);
        Require(world.Wolves.Contains(leaper) && leaper.Target == guest.Id && !leaper.Pinning,
            "the wolf should let go of the body and turn on the friend standing over it");
    }

    private static void CheckWolvesStayOutWhenTheirPlayerDiesWithoutABody(GameData data) {
        var world = NightWorld(data);
        world.Player = Field;
        var hunter = PlaceWolf(world, new Wolf { Pos = Field + new Vector2(0, 10) });
        // A collapse from hunger leaves a recovery box but no body.
        world.Deaths.Die();
        Require(world.ThingsOf(ThingKind.HumanCorpse).Count == 0, "a collapse should leave no body");
        Require(world.Wolves.Contains(hunter) && hunter.Target == 0 && hunter.Mode == WolfMode.Patrol,
            $"the wolf should stop hunting the dead player and stay out on patrol, not {hunter.Mode} after {hunter.Target}");
        SafeTick(world, data.RespawnSeconds + 1);
        Require(world.Wolves.Contains(hunter) && !world.Dead, "the unfed wolf should still be out after the player wakes");
    }
}
