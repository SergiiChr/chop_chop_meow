using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;

namespace ChopChopMeow;

/// <summary>One timeline for the tap, the falling steel and the first contact with a bystander.</summary>
internal static class SteelFlow {
    internal const float Gravity = 9.8f, SpoutHeight = .85f, Bed = .087f, Top = .30f, Lip = .314f;
    internal const float ChannelTime = .22f, AlongRim = .47f, Overrun = .06f;
    internal const float FirstDrop = OpenTap * PourSeconds + ChannelTime;
    internal static readonly float Impact = FirstDrop + Flight(Bed);
    internal static readonly float Filled = GreenEnd * PourSeconds + ChannelTime + Flight(Top);
    internal static readonly float Fall = Mathf.Sqrt(2 * Lip / Gravity);
    internal static readonly float Ground = Filled + AlongRim + Fall;

    internal static float Flight(float height) => Mathf.Sqrt(2 * (SpoutHeight - height) / Gravity);

    // Whole bars are the inventory unit. The gate takes the rest of the current bar to slide shut.
    internal static float Shut(int full, float stop) => Outcome(stop) switch {
        CastingOutcome.Defective when full > 1 => Mathf.Lerp(OpenTap, GreenStart, Poured(full, stop) / (float)(full - 1)),
        CastingOutcome.Spill => GreenEnd + Overrun,
        _ => GreenEnd
    };

    // An early stop still has steel in the channel. Do not report the final fill until it lands.
    internal static float Settled(int full, float stop) => stop < GreenStart
        ? Shut(full, stop) * PourSeconds + ChannelTime + Flight(Bed) : Filled;

    internal static float Drawn(int full, float stop, float progress) {
        float at = Mathf.Min(progress, Shut(full, stop));
        float bars = (full - 1) * Mathf.Clamp(Mathf.InverseLerp(OpenTap, GreenStart, at), 0, 1);
        if (at > GreenStart) bars += Mathf.Clamp(Mathf.InverseLerp(GreenStart, GreenEnd, at), 0, 1);
        if (at > GreenEnd) bars += Mathf.InverseLerp(GreenEnd, GreenEnd + Overrun, at);
        return Mathf.Min(bars, Poured(full, stop) + (stop > GreenEnd ? 1 : 0));
    }
}
