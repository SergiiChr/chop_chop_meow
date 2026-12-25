using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

internal static class DeerSteps {
    public static readonly Vector2 NearCamp = Terrain.Spawn - Terrain.Sideways * 10;
    public static Thing PutBushInDeerHabitat(World world) => world.Add(ThingKind.Berries, NearCamp, World.BushBerries);

    // The two usual arrival slopes are far apart. Bring the visitors together to exercise their response to a nearby deer.
    internal static (ValleyDeer Stag, ValleyDeer Doe) DeerOnOpenGround(World world, Vector2 at, float separation) {
        SafeTick(world, 25, until: () => world.Deer.Herd.Count == 2);
        var stag = world.Deer.Herd.Single(d => d.Antlers);
        var doe = world.Deer.Herd.Single(d => !d.Antlers);
        StandDeer(world, stag, at);
        StandDeer(world, doe, at + Vector2.Up * separation);
        return (stag, doe);
    }

    // Keeps a visitor in the clearing while a player takes aim. In play it would keep looking for its next bush.
    internal static void StandDeer(World world, ValleyDeer deer, Vector2 spot) {
        deer.Pos = spot;
        deer.Activity = DeerActivity.Foraging;
        deer.Bush = 0;
        deer.Goal = Vector2.Zero;
        deer.Arrived = world.Time;
        deer.Until = world.Time + 25;
    }

    public static DeerHoofprints UntilHoofprints(World world, Thing bush) {
        SafeTick(world, 100, until: () => world.Deer.Hoofprints.Any(mark => mark.Bush == bush.Id));
        Require(world.Deer.Hoofprints.Any(mark => mark.Bush == bush.Id),
            $"a deer should leave hoofprints beside the bush near camp at {bush.Pos}");
        return world.Deer.Hoofprints.Single(mark => mark.Bush == bush.Id);
    }
}
