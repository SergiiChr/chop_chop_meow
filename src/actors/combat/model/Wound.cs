namespace ChopChopMeow;

/// <summary>
/// What a fatal shot or misfire did to the body: took a limb or both hands off, or tore a hole in the torso or head.
/// A falling tree leaves the whole body crushed.
/// On a wolf an arm is a foreleg and a leg a hind leg.
/// </summary>
public enum Wound : byte { None, LeftArm, RightArm, LeftLeg, RightLeg, Torso, Head, BothHands, Crushed }

public static class Wounds {
    /// <summary>Whether a wound took a limb off, which then lies by the body.</summary>
    public static bool TakesLimb(this Wound wound) => wound is Wound.LeftArm or Wound.RightArm or Wound.LeftLeg or Wound.RightLeg;
}
