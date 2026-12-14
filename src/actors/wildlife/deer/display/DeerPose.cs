using Godot;

namespace ChopChopMeow;

/// <summary>Weight shifts, head angle and hoof placement for each stage of a valley deer's defense.</summary>
internal readonly record struct DeerPose(float Run = 0, float Pitch = 0, float Neck = 0, float Head = 0, float Rear = 0,
    float Kick = 0, float Fall = 0) {
    internal static DeerPose At(DeerActivity activity, float left) => activity switch {
        DeerActivity.Fleeing => new(Run: 1),
        DeerActivity.Kick or DeerActivity.KickFollowThrough => Kicking(DeerDefense.KickSeconds - left),
        DeerActivity.ChargeWarning => Charge(Mathf.SmoothStep(0, .55f, DeerDefense.ChargeWarning - left)),
        DeerActivity.Charging => Charge(1) with { Run = 1 },
        DeerActivity.Downed => new(Fall: Mathf.SmoothStep(0, DeerDefense.FallSeconds, DeerDefense.FallSeconds - left)),
        _ => default,
    };

    private static DeerPose Charge(float dip) => new(Pitch: .34f * dip, Neck: .52f * dip, Head: .22f * dip);

    private static DeerPose Kicking(float elapsed) {
        float rear = Mathf.SmoothStep(.06f, .39f, elapsed) * (1 - Mathf.SmoothStep(.53f, DeerDefense.KickSeconds, elapsed));
        float extension = Mathf.SmoothStep(.40f, DeerDefense.KickContact, elapsed) * (1 - Mathf.SmoothStep(.54f, .79f, elapsed));
        return new(Rear: rear, Kick: extension, Pitch: .36f * extension, Head: .38f * rear);
    }
}
