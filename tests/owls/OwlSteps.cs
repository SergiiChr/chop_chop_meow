using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static RatSteps;
using static WorldSteps;

internal static class OwlSteps {
    public static (World World, Thing Pile, RatBurrow Home) FedOwlHabitat(GameData data, bool forest) {
        var world = RatClearing(data);
        var home = BurrowNearSpawn(world);
        var pile = world.Add(ThingKind.Pile, Terrain.Spawn);
        pile.Inventory.Add("berries", 24);
        if (forest) PlantOwlHabitat(world, home.Pos);
        return (world, pile, home);
    }

    public static Thing[] PlantOwlHabitat(World world, Vector2 at) {
        var trees = new Thing[8];
        for (int i = 0; i < 8; i++)
            trees[i] = world.Add(ThingKind.Tree, at + Vector2.Right.Rotated(i * Mathf.Tau / 8) * (i % 2 == 0 ? 5 : 10), 42);
        return trees;
    }

    public static Owl WaitForOwlFlight(World world, RatBurrow home) {
        SafeTick(world, 4, until: () => world.Owls.Flights.Any(owl => owl.TargetBurrow == home.Id));
        Require(world.Owls.Flights.Any(owl => owl.TargetBurrow == home.Id), "an owl should launch after an exposed rat in mature woodland");
        return world.Owls.Flights.Single(owl => owl.TargetBurrow == home.Id);
    }
}
