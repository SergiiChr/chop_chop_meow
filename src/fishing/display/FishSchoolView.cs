using Godot;

namespace ChopChopMeow;

/// <summary>Gives each water surface the same fish school patches the simulation uses for casts.</summary>
internal static class FishSchoolView {
    // Matches the array in fish_schools.gdshaderinc.
    private const int MaxSchoolsPerBody = 4;

    internal static void Apply(ShaderMaterial surface, FishingWater water) {
        var patches = new Vector4[MaxSchoolsPerBody];
        var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        int count = 0;
        foreach (var school in FishSchools.All) {
            if (school.Water != water) continue;
            patches[count++] = new Vector4(school.Center.X, school.Center.Y, school.Radius, 0);
            var radius = Vector2.One * school.Radius;
            min = min.Min(school.Center - radius);
            max = max.Max(school.Center + radius);
        }
        surface.SetShaderParameter("fish_schools", patches);
        surface.SetShaderParameter("fish_school_count", count);
        surface.SetShaderParameter("fish_school_bounds", new Vector4(min.X, min.Y, max.X, max.Y));
    }
}
