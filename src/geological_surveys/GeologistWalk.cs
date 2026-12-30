using Godot;

namespace ChopChopMeow;

/// <summary>The geologist's circuit from the tent entrance, in metres relative to the entrance.</summary>
internal readonly record struct GeologistWalk(Vector2 Offset, float Yaw) {
    internal const float Period = 24, Step = .4f;
    internal static float Clock(World world) => world.Time % world.Data.DaySeconds % Period;

    /// <summary>Look around on the open side, return to the entrance, duck inside and turn back out.</summary>
    internal static GeologistWalk At(float time, int side) {
        const float turn = 1.11f;
        if (time < 12.4f) {
            if (side == 0) return new(Vector2.Zero, Mathf.Pi * Mathf.SmoothStep(10.8f, 12.4f, time));
            float away = Travel(4, 6, time) - Travel(9.6f, 11.6f, time);
            float yaw = turn * Mathf.SmoothStep(3.2f, 4, time) + Mathf.Pi * Mathf.SmoothStep(8, 9.6f, time)
                - turn * Mathf.SmoothStep(11.6f, 12.4f, time);
            return new(new Vector2(side * 1.48f, .74f) * away, side * yaw);
        }
        float inside = Travel(13.6f, 16, time) - Travel(18.4f, 20.8f, time);
        return new(Vector2.Up * (1.87f * inside), Mathf.Pi * (1 - Mathf.SmoothStep(16, 17.6f, time)));
    }

    /// <summary>Ease into the first step and out of the last, with an even pace between them.</summary>
    private static float Travel(float start, float end, float time) {
        float span = end - start, t = Mathf.Clamp(time - start, 0, span);
        float ramp = Mathf.Min(t, span - t);
        float distance = ramp < Step ? .5f * ramp * ramp / Step : ramp - .5f * Step;
        float part = distance / (span - Step);
        return t < span / 2 ? part : 1 - part;
    }
}
