namespace ChopChopMeow;

/// <summary>
/// What a shot from close by did to the body it killed: took a limb off, or tore a hole in the torso or the head.
/// On a wolf an arm is a foreleg and a leg a hind leg.
/// </summary>
public enum Wound : byte { None, LeftArm, RightArm, LeftLeg, RightLeg, Torso, Head }

public static class Wounds {
    /// <summary>Whether a wound took a limb off, which then lies by the body.</summary>
    public static bool TakesLimb(this Wound wound) => wound is Wound.LeftArm or Wound.RightArm or Wound.LeftLeg or Wound.RightLeg;
}
