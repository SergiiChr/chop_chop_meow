using Godot;

namespace ChopChopMeow;

/// <summary>The rib stations in keel order and the side steps between them.</summary>
internal static class BoatRibs {
    internal static readonly float[] Stations = [-1.16f, -.7f, -.25f, .22f, .68f, 1.13f, 1.45f];
    internal const float Handoff = .74f;
    private const float FitTime = .54f, ShuffleSpeed = 2f;
    private static readonly float Total = Stations.Length * FitTime + (2 * Stations[^1] - Stations[0]) / ShuffleSpeed;

    /// <summary>Positions along the keel, without the shed's offset. A planted boot has zero lift.</summary>
    internal readonly record struct Step(int Rib, float Fit, float Left, float Right, float LiftLeft = 0, float LiftRight = 0) {
        internal float Along => (Left + Right) / 2;
        internal bool InPlace => Fit < 1;
        internal bool Fitted => Fit >= Handoff;
    }

    internal static Step At(float progress) {
        float time = Mathf.Clamp(progress, 0, 1) * Total;
        for (int rib = 0; rib < Stations.Length; rib++) {
            float at = Stations[rib];
            if (time < FitTime) return new(rib, time / FitTime, at, at);
            time -= FitTime;
            float next = rib + 1 < Stations.Length ? Stations[rib + 1] : 0;
            float seconds = Mathf.Abs(next - at) / ShuffleSpeed;
            if (time < seconds) return Shuffle(rib, at, next, time / seconds);
            time -= seconds;
        }
        return new(Stations.Length - 1, 1, 0, 0);
    }

    private static Step Shuffle(int rib, float from, float to, float progress) {
        int steps = Mathf.CeilToInt(Mathf.Abs(to - from) / .5f);
        float scaled = progress * steps;
        int whole = (int)scaled;
        float phase = scaled - whole;
        float stride = (to - from) / steps, at = from + whole * stride;
        float lead = Mathf.SmoothStep(0, .55f, phase), trail = Mathf.SmoothStep(.55f, 1, phase);
        float leadLift = .078f * Mathf.Sin(Mathf.Pi * lead), trailLift = .065f * Mathf.Sin(Mathf.Pi * trail);
        return stride < 0
            ? new(rib, 1, at + stride * lead, at + stride * trail, leadLift, trailLift)
            : new(rib, 1, at + stride * trail, at + stride * lead, trailLift, leadLift);
    }
}
