using System.Linq;
using ChopChopMeow;
using static Checks;
using static DeerSteps;
using static ExplosiveSteps;
using static WorldSteps;

public static class DeerChecks {
    public static void Run(GameData data) {
        Test(CheckOnlyTwoDeerVisitWithTheWolvesOutAndMoreStayWhenTheirNumbersFall, data);
        Test(CheckDeerWalkFromTheMountainsToBushesNearCamp, data);
        Test(CheckDeerCanStillReachTheValleyWhenACabinBlocksTheirLanding, data);
        Test(CheckBrowsingTakesOnlyLocalBerriesAndHoofprintsLastThroughMorning, data);
        Test(CheckABrowsingDeerKeepsItsIdentityAfterLoading, data);
    }

    private static void CheckOnlyTwoDeerVisitWithTheWolvesOutAndMoreStayWhenTheirNumbersFall(GameData data) {
        var world = EmptyWorld(data);
        world.Player = Terrain.Point(125, 0);
        RunUntilDusk(world);
        SafeTick(world, 12);
        Require(world.Wolves.Count == 5 && world.Deer.Herd.Count is 1 or 2,
            $"with five wolves out, one or two deer should visit. Wolves {world.Wolves.Count}, deer {world.Deer.Herd.Count}.");

        RunUntilDawn(world);
        // Bring down four dens using the same charges that permanently reduce the valley's wolf population in play.
        for (int i = 0; i < 4; i++) {
            var den = WolfPatrols.Dens[i];
            SetOff(world, PutDownCharge(world, den.Door), den.Door + den.Face * 12);
        }
        world.Player = Terrain.Point(125, 0);
        RunUntilDusk(world);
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
}
