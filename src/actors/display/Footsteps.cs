using Godot;

namespace ChopChopMeow;

/// <summary>Which footstep sound the ground gives at a spot.</summary>
internal static class Footsteps {
    /// <summary>Metres of sea over the sand from which a step splashes.</summary>
    private const float WetStep = .03f;

    /// <summary>
    /// The sound of a foot landing at <paramref name="p"/>: gravel on a gravel path, water at the lake's edge, in a
    /// river and in the sea, rock by cliffs, boulders and deposits, and grass elsewhere.
    /// </summary>
    public static string Sound(World world, Vector2 p) {
        if (world.GravelPaths.Covers(p)) return "footsteps_gravel";
        float along = TunnelTerrain.Along(p);
        if (along >= 0 && along <= TunnelTerrain.Length && world.Tunnel.Stands(p)) return "footsteps_rocks";
        if (world.LakeIce.Frozen && Terrain.InLake(p, 1) && !world.LakeIce.IsOpenHole(p)) return "footsteps_rocks";
        if (Terrain.InLake(p, 1) || BadlandsTerrain.InWater(p) || world.WaterDepth(p) > WetStep) return "footsteps_water";
        foreach (var c in Cliff.All) if (c.DistanceTo(p) < Cliff.Depth + 3) return "footsteps_rocks";
        foreach (var t in world.Things) if ((t.Kind == ThingKind.Stone || t.IsDeposit) && t.Remaining > 0 && t.Pos.DistanceTo(p) < 1.3f) return "footsteps_rocks";
        return "footsteps_default";
    }
}
