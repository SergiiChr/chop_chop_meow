using Godot;

namespace ChopChopMeow;

/// <summary>Draws the simulation's schools and their routes away from nearby waders.</summary>
internal sealed class FishSchoolView(ShaderMaterial surface, FishingWater water) {
    // Matches the arrays in fish_schools.gdshaderinc.
    private const int MaxSchoolsPerBody = 4;
    private static readonly StringName Schools = "fish_schools", Routes = "fish_school_routes", StartedAt = "fish_school_started_at",
        Count = "fish_school_count", Bounds = "fish_school_bounds", Time = "fish_school_time";
    private readonly Vector4[] patches = new Vector4[MaxSchoolsPerBody];
    private readonly Vector4[] routes = new Vector4[MaxSchoolsPerBody];
    private Vector4 startedAt = Vector4.Zero;
    private bool initialized;

    internal void Sync(FishSchools schools, float time) {
        var starting = FishSchools.Starting;
        bool changed = !initialized, swimming = false;
        int count = 0;
        for (int i = 0; i < starting.Length; i++) {
            var school = starting[i];
            if (school.Water != water) continue;
            var relocation = schools.RelocationAt(i);
            var center = relocation?.To ?? school.Center;
            var patch = new Vector4(center.X, center.Y, school.Radius, 0);
            Vector4 route = default;
            float start = 0;
            if (relocation is { } move && move.SwimmingAt(time)) {
                var bend = move.Bend;
                route = new Vector4(move.FromX, move.FromY, bend.X, bend.Y);
                start = move.StartedAt;
                patch.W = move.SwimSeconds;
                swimming = true;
            }
            if (patches[count] != patch || routes[count] != route || startedAt[count] != start) changed = true;
            patches[count] = patch;
            routes[count] = route;
            startedAt[count++] = start;
        }

        if (swimming) surface.SetShaderParameter(Time, time);
        if (!changed) return;
        var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < count; i++) {
            var patch = patches[i];
            var center = new Vector2(patch.X, patch.Y);
            var radius = Vector2.One * patch.Z;
            if (patch.W > 0) {
                var from = new Vector2(routes[i].X, routes[i].Y);
                var bend = new Vector2(routes[i].Z, routes[i].W);
                min = min.Min(from.Min(bend) - radius);
                max = max.Max(from.Max(bend) + radius);
            }
            min = min.Min(center - radius);
            max = max.Max(center + radius);
        }
        surface.SetShaderParameter(Schools, patches);
        surface.SetShaderParameter(Routes, routes);
        surface.SetShaderParameter(StartedAt, startedAt);
        surface.SetShaderParameter(Bounds, new Vector4(min.X, min.Y, max.X, max.Y));
        if (initialized) return;
        surface.SetShaderParameter(Count, count);
        initialized = true;
    }
}
