using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static ShotgunSteps;

/// <summary>What a shotgun's wounds show on the body it leaves.</summary>
internal static class WoundModelChecks {
    public static void Run() {
        Test(CheckALimbShotOffIsGoneFromTheBodyAndLiesBesideIt);
        Test(CheckAHoleLeavesEveryLimbOnTheBody);
        Test(CheckTheShooterKilledByAMisfireKeepsBothArmsButNeitherHand);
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

    /// <summary>The corpse's arms stop at the wrists, while a living player still has both hands.</summary>
    private static void CheckTheShooterKilledByAMisfireKeepsBothArmsButNeitherHand() {
        var corpse = (HumanCorpseProp)WorldModels.Build(new Thing {
            Kind = ThingKind.HumanCorpse,
            HumanCorpse = new(HumanCorpseKind.Player, 0, 0, 0, Wound: Wound.BothHands)
        });
        var living = new ActorRig(ActorSkin.Player);
        try {
            corpse.ShowAge(HumanCorpseProp.FallSeconds, 0);
            foreach (var (arm, name) in (ReadOnlySpan<(Wound, string)>)[(Wound.LeftArm, "HumanArmLeft"), (Wound.RightArm, "HumanArmRight")]) {
                var shoulder = corpse.Rig.Limb(arm);
                Require(shoulder.Visible && shoulder.FindChild(name, true, false) is MeshInstance3D cut && cut.Mesh.GetAabb().Position.Y is > -.53f and < -.45f,
                    $"the corpse should keep its {arm} down to the wrist");
                Require(living.Root.FindChild(name, true, false) is MeshInstance3D whole && whole.Mesh.GetAabb().Position.Y < -.56f,
                    $"the living player's {arm} should still have its hand");
            }
            Require(ModelSteps.Triangles(corpse.Root, visibleOnly: true) <= 5000, "the corpse should stay within the person triangle ceiling");
        } finally { corpse.Root.Free(); living.Root.Free(); }
    }
}
