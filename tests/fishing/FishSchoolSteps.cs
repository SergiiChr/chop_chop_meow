using System;
using ChopChopMeow;
using Godot;

internal static class FishSchoolSteps {
    internal static Vector2 SouthBank => Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward);
    internal static Vector2 SouthLakeSchool => SouthBank - Terrain.Seaward * 4;

    /// <summary>Finds the school whose settled spot differs from the ones in sight before wading.</summary>
    internal static FishSchool? Regrouped(World world, FishSchool[] before, FishingWater water) {
        foreach (var school in world.FishSchools.All)
            if (school.Water == water && Array.IndexOf(before, school) < 0) return school;
        return null;
    }
}
