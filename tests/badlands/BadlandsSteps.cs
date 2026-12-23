using System;
using ChopChopMeow;
using Godot;

internal static class BadlandsSteps {
    /// <summary>A ripe plot on dry ground where a roaming Badlands boar can reach it, with the player out of charge range.</summary>
    internal static (World World, Thing Farm, Thing Compost) FarmNearBoar(GameData data) {
        var world = WorldSteps.EmptyWorld(data);
        var farm = world.Add(ThingKind.Farm, DryApproach(world, 2, 8));
        farm.FarmStage = FarmStage.Ripe;
        var approach = world.BadlandsAnimalAt(2).Position.DirectionTo(farm.Pos);
        var compost = world.Add(ThingKind.Pile, farm.Pos + approach.Orthogonal() * 4.5f);
        world.SetCompost(compost, true);
        return (world, farm, compost);
    }

    internal static void UntilUprooted(World world, Thing farm) {
        WorldSteps.SafeTick(world, 14, until: () => farm.FarmStage == FarmStage.Uprooted);
        Checks.Require(farm.FarmStage == FarmStage.Uprooted, "a roaming boar should reach the plot and uproot its wheat");
    }

    internal static void UntilSeekingCrop(World world) {
        WorldSteps.SafeTick(world, 7, until: () => world.BadlandsAnimalAt(2).Mode == BoarMode.SeekingCrop);
        Checks.Require(world.BadlandsAnimalAt(2).Mode == BoarMode.SeekingCrop, "the roaming boar should leave its route for a crop");
    }

    internal static int UntilFirstBoarRoots(World world) {
        int first = -1;
        WorldSteps.SafeTick(world, 7, until: () => {
            foreach (int index in BadlandsWildlife.BoarIndices) {
                if (world.BadlandsAnimalAt(index).Mode != BoarMode.Rooting) continue;
                first = index;
                return true;
            }
            return false;
        });
        Checks.Require(first >= 0, "a boar should reach the plot and begin rooting");
        return first;
    }

    /// <summary>A dry place to stand within this distance of the boar with open ground between them.</summary>
    internal static Vector2 DryApproach(World world, int index, float distance) {
        var at = world.BadlandsAnimalAt(index).Position;
        for (int direction = 0; direction < 8; direction++) {
            var way = Vector2.FromAngle(direction * Mathf.Pi / 4);
            var stand = at + way * distance;
            bool clear = true;
            for (float step = .25f; step <= distance; step += .25f) clear &= world.CanStandDry(at + way * step);
            if (!clear || !world.CanStandDry(stand)) continue;
            return stand;
        }
        throw new InvalidOperationException($"The boar at {at} needs a dry approach from {distance} metres away.");
    }
}
