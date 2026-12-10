using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static ShotgunSteps;

/// <summary>What a close shot's wound shows on the body it leaves.</summary>
internal static class WoundModelChecks {
    public static void Run() {
        Test(CheckALimbShotOffIsGoneFromTheBodyAndLiesBesideIt);
        Test(CheckAHoleLeavesEveryLimbOnTheBody);
    }

    /// <summary>For each of the four limbs: the body's own is hidden, and one limb lies a step or two away on the ground once the fall is over.</summary>
    private static void CheckALimbShotOffIsGoneFromTheBodyAndLiesBesideIt() {
        foreach (var wound in (ReadOnlySpan<Wound>)[Wound.LeftArm, Wound.RightArm, Wound.LeftLeg, Wound.RightLeg]) {
            var body = WoundedBody(wound);
            try {
                body.ShowAge(HumanCorpseProp.FallSeconds, 0);
                Require(!body.Rig.Limb(wound).Visible, $"the body should be drawn without its {wound}");
                Require(body.Severed != null, $"the {wound} should lie apart from the body");
                var at = body.Severed!.At;
                float off = new Vector2(at.X, at.Z).Length();
                Require(at.Y < .1f && off is > .8f and < 2, $"the {wound} should lie on the ground a step or two from where the body stood, not {off:0.00} m off at {at.Y:0.00} m");
            } finally { body.Root.Free(); }
        }
    }

    private static void CheckAHoleLeavesEveryLimbOnTheBody() {
        foreach (var wound in (ReadOnlySpan<Wound>)[Wound.Torso, Wound.Head]) {
            var body = WoundedBody(wound);
            try {
                foreach (var limb in (ReadOnlySpan<Wound>)[Wound.LeftArm, Wound.RightArm, Wound.LeftLeg, Wound.RightLeg])
                    Require(body.Rig.Limb(limb).Visible && body.Severed == null, $"a body with a hole in the {wound} should keep its {limb}");
            } finally { body.Root.Free(); }
        }
    }
}
