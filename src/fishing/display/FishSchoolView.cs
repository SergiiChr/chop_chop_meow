using Godot;

namespace ChopChopMeow;

/// <summary>Draws the simulation's schools and the shadows that scatter and regroup when a player wades near.</summary>
internal sealed class FishSchoolView(ShaderMaterial surface, FishingWater water) {
    // Matches the arrays in fish_schools.gdshaderinc.
    private const int MaxSchoolsPerBody = 4;
    private const float ScatteredExtent = 1.55f;
    private static readonly StringName Schools = "fish_schools", Departures = "fish_school_departures", Count = "fish_school_count",
        Bounds = "fish_school_bounds", Time = "fish_school_time", ScatterSeconds = "fish_school_scatter_seconds";
    private readonly Vector4[] patches = new Vector4[MaxSchoolsPerBody];
    private readonly Vector4[] departures = new Vector4[MaxSchoolsPerBody];
    private bool initialized;

    internal void Sync(FishSchools schools, float time) {
        var starting = FishSchools.Starting;
        bool changed = !initialized, scattering = false;
        int count = 0;
        for (int i = 0; i < starting.Length; i++) {
            var school = starting[i];
            if (school.Water != water) continue;
            var relocation = schools.RelocationAt(i);
            var center = relocation?.To ?? school.Center;
            var patch = new Vector4(center.X, center.Y, school.Radius, 0);
            var departure = new Vector4(0, 0, -1, 0);
            if (relocation is { } move && move.ScatteringAt(time)) {
                departure = new Vector4(move.FromX, move.FromY, move.StartedAt, 0);
                scattering = true;
            }
            if (patches[count] != patch || departures[count] != departure) changed = true;
            patches[count] = patch;
            departures[count++] = departure;
        }

        if (scattering) surface.SetShaderParameter(Time, time);
        if (!changed) return;
        var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int i = 0; i < count; i++) {
            var patch = patches[i];
            var center = new Vector2(patch.X, patch.Y);
            var radius = Vector2.One * patch.Z;
            if (departures[i].Z >= 0) {
                radius *= ScatteredExtent;
                var from = new Vector2(departures[i].X, departures[i].Y);
                min = min.Min(from - radius);
                max = max.Max(from + radius);
            }
            min = min.Min(center - radius);
            max = max.Max(center + radius);
        }
        surface.SetShaderParameter(Schools, patches);
        surface.SetShaderParameter(Departures, departures);
        surface.SetShaderParameter(Bounds, new Vector4(min.X, min.Y, max.X, max.Y));
        if (initialized) return;
        surface.SetShaderParameter(Count, count);
        surface.SetShaderParameter(ScatterSeconds, FishSchools.ScatterSeconds);
        initialized = true;
    }
}
