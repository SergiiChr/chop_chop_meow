using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The loose parts a misfiring shotgun leaves beside the player who fired it.</summary>
internal static class ShotgunParts {
    private static readonly ThingKind[] Kinds = [ThingKind.LooseSteelPipe, ThingKind.LooseWoodParts, ThingKind.LooseSteelParts, ThingKind.LooseNettleRope];

    internal static bool Is(ThingKind kind) => Array.IndexOf(Kinds, kind) >= 0;

    internal static bool ValidRecipe(RecipeDef recipe) =>
        recipe.Inputs.Count == Kinds.Length && Array.TrueForAll(Kinds, kind => recipe.Inputs.ContainsKey(World.ResourceItem(kind)));

    /// <summary>Drops one loose piece for every ingredient in the shotgun's recipe.</summary>
    internal static void Drop(World world) {
        var from = world.Player;
        foreach (var kind in Kinds) {
            int count = world.Data.Recipes[Shotguns.Item].Inputs[World.ResourceItem(kind)];
            for (int i = 0; i < count; i++) {
                var (at, floor) = Landing(world, from, Scatter(world.S.NextId), world.S.Actor.CaveFloor);
                world.Add(kind, at, 1).CaveFloor = floor;
            }
        }
    }

    /// <summary>Where a part flies from the gun on open ground: consecutive parts spread over different sides of the player.</summary>
    internal static Vector2 Scatter(int id) {
        const double goldenAngle = 2.399963229728653;
        return Vector2.FromAngle((float)(id * goldenAngle % Math.Tau)) * (.62f + .34f * Thing.Variation(id, 29));
    }

    /// <summary>Finds open ground on the same level, falling at the player's feet if a wall takes every spot beside them.</summary>
    private static (Vector2 At, float? Floor) Landing(World world, Vector2 from, Vector2 offset, float? floor) {
        const int tries = 8;
        for (int i = 0; i < tries; i++) {
            var at = from + offset.Rotated(Mathf.Tau / tries * i);
            if (floor is float level) {
                if (ValleyCaves.Map.Stand(at, level, out var cave) && Math.Abs(cave.Floor - level) < CaveMap.StepHeight) return (at, cave.Floor);
            } else if (world.CanStand(at)) return (at, null);
        }
        return (from, floor);
    }
}
