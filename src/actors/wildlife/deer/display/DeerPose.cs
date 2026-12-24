using Godot;

namespace ChopChopMeow;

/// <summary>Weight shifts, head angle and hoof placement for each stage of a valley deer's defense.</summary>
internal readonly record struct DeerPose(float Run = 0, float Pitch = 0, float Neck = 0, float Head = 0, float Rear = 0,
    float Kick = 0, float Fall = 0, float StampLift = 0, float StampReach = 0) {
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
        float lift = Mathf.SmoothStep(.05f, DeerDefense.ImpaleRelease, elapsed);
        var charge = Charge(1);
        return new(Pitch: Mathf.Lerp(charge.Pitch, -.24f, lift), Neck: Mathf.Lerp(charge.Neck, -.43f, lift),
            Head: Mathf.Lerp(charge.Head, -.13f, lift), Rear: .15f * lift);
    }

    private static DeerPose Kicking(float elapsed) {
        float rear = Mathf.SmoothStep(.06f, .39f, elapsed) * (1 - Mathf.SmoothStep(.53f, DeerDefense.KickSeconds, elapsed));
        float extension = Mathf.SmoothStep(.40f, DeerDefense.KickContact, elapsed) * (1 - Mathf.SmoothStep(.54f, .79f, elapsed));
        return new(Rear: rear, Kick: extension, Pitch: .36f * extension, Head: .38f * rear);
    }
}
