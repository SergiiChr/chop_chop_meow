using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Weight shifts, head angle and hoof placement for each stage of a valley deer's defense.</summary>
internal readonly record struct DeerPose(float Run = 0, float Pitch = 0, float Neck = 0, float Head = 0, float Rear = 0,
    float Kick = 0, float Fall = 0, float StampLift = 0, float StampReach = 0, Vector3 Rack = default) {
    internal const float ImpaleLift = .40f;

    internal static DeerPose At(DeerActivity activity, float left) => activity switch {
        DeerActivity.Fleeing => new(Run: 1),
        DeerActivity.Kick or DeerActivity.KickFollowThrough => Kicking(DeerDefense.KickSeconds - left),
        DeerActivity.ChargeWarning => Warn(DeerDefense.ChargeWarning - left),
        DeerActivity.Charging => Charge(1) with { Run = 1, StampReach = 1 - Mathf.SmoothStep(0, .18f, DeerDefense.ChargeSeconds - left) },
        DeerActivity.Impaling => Impale(DeerDefense.ImpaleSeconds - left),
        DeerActivity.Downed => new(Fall: Mathf.SmoothStep(0, DeerDefense.FallSeconds, DeerDefense.FallSeconds - left)),
        _ => default,
    };

    private static DeerPose Charge(float dip) => new(Pitch: .34f * dip, Neck: .52f * dip, Head: .22f * dip);

    private static DeerPose Warn(float elapsed) {
        float drop = Mathf.Clamp((elapsed - .33f) / .15f, 0, 1);
        float lift = Mathf.SmoothStep(.12f, .33f, elapsed) * (1 - drop * drop);
        return Charge(Mathf.SmoothStep(0, .49f, elapsed)) with {
            StampLift = lift,
            StampReach = Mathf.SmoothStep(.13f, .43f, elapsed)
        };
    }

    private static DeerPose Impale(float elapsed) {
        float lift = Mathf.SmoothStep(.03f, ImpaleLift, elapsed);
        float rear = .15f * lift * (1 - Mathf.SmoothStep(.34f, .53f, elapsed));
        var charge = Charge(1);
        return new(Pitch: Mathf.Lerp(charge.Pitch, -.24f, lift), Neck: Mathf.Lerp(charge.Neck, -.43f, lift),
            Head: Mathf.Lerp(charge.Head, -.13f, lift), Rear: rear, Rack: ImpaleShake(elapsed));
    }

    /// <summary>The rack sweeps side to side, then snaps forward as the player comes off the tine.</summary>
    internal static Vector3 ImpaleShake(float elapsed) {
        float shake = elapsed - .48f;
        float sweep = MathF.Sin(shake * MathF.Tau * 2.7f) * Mathf.SmoothStep(0, .1f, shake) *
            (1 - Mathf.SmoothStep(.33f, .52f, shake));
        float flick = Mathf.SmoothStep(.97f, 1.25f, elapsed) * (1 - Mathf.SmoothStep(1.25f, 1.62f, elapsed));
        return new Vector3(.16f, .48f, -.24f) * sweep + new Vector3(.60f, -.31f, .27f) * flick;
    }

    private static DeerPose Kicking(float elapsed) {
        float rear = Mathf.SmoothStep(.06f, .39f, elapsed) * (1 - Mathf.SmoothStep(.53f, DeerDefense.KickSeconds, elapsed));
        float extension = Mathf.SmoothStep(.40f, DeerDefense.KickContact, elapsed) * (1 - Mathf.SmoothStep(.54f, .79f, elapsed));
        return new(Rear: rear, Kick: extension, Pitch: .36f * extension, Head: .38f * rear);
    }
}
