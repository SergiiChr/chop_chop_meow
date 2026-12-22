using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

internal static class DeerSteps {
    public static readonly Vector2 NearCamp = Terrain.Spawn - Terrain.Sideways * 10;
    public static Thing PutBushInDeerHabitat(World world) => world.Add(ThingKind.Berries, NearCamp, World.BushBerries);

    public static DeerHoofprints UntilHoofprints(World world, Thing bush) {
        SafeTick(world, 100, until: () => world.Deer.Hoofprints.Any(mark => mark.Bush == bush.Id));
        Require(world.Deer.Hoofprints.Any(mark => mark.Bush == bush.Id),
            $"a deer should leave hoofprints beside the bush near camp at {bush.Pos}");
        return world.Deer.Hoofprints.Single(mark => mark.Bush == bush.Id);
    }
}
