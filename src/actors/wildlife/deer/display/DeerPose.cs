using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Weight shifts, head angle and hoof placement for each stage of a valley deer's defense.</summary>
internal readonly record struct DeerPose(float Run = 0, float Pitch = 0, float Neck = 0, float Head = 0, float Rear = 0,
    float Kick = 0, float Fall = 0, float StampLift = 0, float StampReach = 0, Vector3 Rack = default) {
    internal const float ImpaleLift = .34f;

    internal static DeerPose At(DeerActivity activity, float left) => activity switch {
        DeerActivity.Fleeing => new(Run: 1),
        DeerActivity.Kick or DeerActivity.KickFollowThrough => Kicking(DeerDefense.KickSeconds - left),
        DeerActivity.ChargeWarning => Warn(DeerDefense.ChargeWarning - left),
        DeerActivity.Charging => Charge(1) with { Run = 1, StampReach = 1 - Mathf.SmoothStep(0, .18f, DeerDefense.ChargeSeconds - left) },
        DeerActivity.Impaling => Impale(DeerDefense.ImpaleSeconds - left),
        DeerActivity.Downed => new(Fall: Mathf.SmoothStep(0, DeerDefense.FallSeconds, DeerDefense.FallSeconds - left)),
        DeerActivity.Toppled => new(Fall: KnockedOver.Share(Shove.KnockdownSeconds - left)),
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
        float brace = Mathf.SmoothStep(.32f, .54f, elapsed);
        float rear = .18f * lift * (1 - brace);
        // The stag leans into each sweep before the head turns. Its weight follows the throw over the forelegs.
        float dip = Mathf.SmoothStep(.61f, .75f, elapsed) - Mathf.SmoothStep(.75f, .98f, elapsed);
        float thrust = Mathf.SmoothStep(.97f, 1.11f, elapsed) - Mathf.SmoothStep(1.15f, 1.48f, elapsed);
        var charge = Charge(1);
        return new(Pitch: Mathf.Lerp(charge.Pitch, -.16f, lift) + .11f * brace + .09f * dip + .14f * thrust,
            Neck: Mathf.Lerp(charge.Neck, -.12f, lift) + .16f * brace,
            Head: Mathf.Lerp(charge.Head, -.09f, lift) + .09f * brace, Rear: rear, Rack: ImpaleShake(elapsed));
    }

    /// <summary>The stag swings the load across, heaves it back, then drives the rack forward.</summary>
    internal static Vector3 ImpaleShake(float elapsed) {
        float across = Mathf.SmoothStep(.35f, .56f, elapsed) - Mathf.SmoothStep(.56f, .79f, elapsed);
        float back = Mathf.SmoothStep(.56f, .79f, elapsed) - Mathf.SmoothStep(.79f, 1.02f, elapsed);
        float gather = Mathf.SmoothStep(.80f, 1.01f, elapsed) - Mathf.SmoothStep(1.01f, 1.22f, elapsed);
        float flick = Mathf.SmoothStep(1.01f, 1.22f, elapsed) - Mathf.SmoothStep(1.22f, 1.62f, elapsed);
        return new Vector3(.24f, .46f, -.25f) * across + new Vector3(.13f, -.59f, .29f) * back +
            new Vector3(-.28f, .17f, -.10f) * gather + new Vector3(.65f, -.16f, .09f) * flick;
    }

    private static DeerPose Kicking(float elapsed) {
        float rear = Mathf.SmoothStep(.06f, .39f, elapsed) * (1 - Mathf.SmoothStep(.53f, DeerDefense.KickSeconds, elapsed));
        float extension = Mathf.SmoothStep(.40f, DeerDefense.KickContact, elapsed) * (1 - Mathf.SmoothStep(.54f, .79f, elapsed));
        return new(Rear: rear, Kick: extension, Pitch: .36f * extension, Head: .38f * rear);
    }
}
