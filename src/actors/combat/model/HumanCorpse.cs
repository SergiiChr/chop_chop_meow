using System.Text.Json.Serialization;

namespace ChopChopMeow;

/// <summary>
/// The appearance and timing of a person's corpse.
/// <paramref name="FallYaw"/> is the way they fell from the ground's X axis toward its Y axis, in radians.
/// <paramref name="DiedAt"/> is world time at death.
/// <paramref name="VisibleAfter"/> delays drawing a corpse while the original actor is still shown lying there.
/// <paramref name="Start"/> records the victim's posture before they fell.
/// <paramref name="ActorId"/> lets the new body start from the live rig's last shown pose.
/// <paramref name="Wound"/> is what the fatal shot or misfire took off or tore open.
/// <paramref name="ImpalingStag"/> is the deer whose antler picks up the victim before throwing them.
/// </summary>
public readonly record struct HumanCorpse(HumanCorpseKind Kind, int Shirt, float FallYaw, float DiedAt,
    float VisibleAfter = 0, HumanCorpseStart Start = HumanCorpseStart.Standing, int ActorId = 0, Wound Wound = Wound.None,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int ImpalingStag = 0) {
    internal bool ImpalePlaying(float now) => ImpalingStag > 0 && now - DiedAt < DeerDefense.ImpaleSeconds;
}

public enum HumanCorpseKind { Player, Worker, Geologist, Courier }
public enum HumanCorpseStart { Standing, Seated, Prone }
