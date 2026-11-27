using System;
using ChopChopMeow;
using Godot;
using static Checks;

public static class CaveLocomotionChecks {
    public static void Run() {
        Test(CheckThePlayerStepsRoundWithoutSlidingInPlace);
        Test(CheckTheTorchHandDoesNotBraceAgainstTheWall);
    }

    private static void CheckThePlayerStepsRoundWithoutSlidingInPlace() {
        var rig = new ActorRig(ActorSkin.Player);
        var gait = new CaveLocomotion();
        const float frame = 1f / 60;
        try {
            Vector3 leftHeel = default, rightHeel = default;
            bool leftStepped = false, rightStepped = false;
            float facing = 0;
            for (int i = 0; i <= 130; i++) {
                facing = gait.Update(Vector3.Zero, Math.Min(Mathf.Pi, i * .038f), frame, i == 0, 0, 0);
                gait.Show(rig, torch: false, lantern: false, recoil: 0, kick: 0);
                var left = rig.Root.Transform * rig.BootSole(true).Heel;
                var right = rig.Root.Transform * rig.BootSole(false).Heel;
                if (i > 0)
                    Require(left.DistanceTo(leftHeel) < .006f || right.DistanceTo(rightHeel) < .006f,
                        $"one boot should stay planted while stepping round, frame {i}");
                Require(Math.Min(left.Y, right.Y) is >= -.012f and <= .012f,
                    $"one boot should stay on the floor throughout the turn, frame {i}");
                leftStepped |= left.Y > .035f;
                rightStepped |= right.Y > .035f;
                leftHeel = left;
                rightHeel = right;
            }
            Require(leftStepped && rightStepped && Math.Abs(Mathf.AngleDifference(facing, Mathf.Pi)) < .025f,
                "both boots should step while the player turns all the way round");
        } finally { rig.Root.Free(); }
    }

    private static void CheckTheTorchHandDoesNotBraceAgainstTheWall() {
        var rig = new ActorRig(ActorSkin.Player);
        var gait = new CaveLocomotion();
        const float frame = 1f / 60, rightWall = -.49f, leftWall = .40f;
        try {
            Vector3? planted = null;
            int held = 0;
            for (int i = 0; i <= 100; i++) {
                gait.Update(Vector3.Zero, -Math.Min(.83f, i * .015f), frame, i == 0, 0, 0);
                gait.Show(rig, torch: true, lantern: false, recoil: 0, kick: 0, wall: Probe);
                var right = rig.Root.Transform * rig.HandPad(false);
                var left = rig.Root.Transform * rig.HandPad(true);
                Require(left.X < leftWall - .07f, $"the torch hand should stay clear of the left wall, frame {i}");
                if (Math.Abs(right.X - rightWall) >= .016f) continue;
                planted ??= right;
                if (planted.Value.DistanceTo(right) < .018f) held++;
            }
            var relaxed = rig.Root.Transform * rig.HandPad(false);
            Require(held >= 12 && relaxed.X > rightWall + .08f,
                "the right hand should touch the same spot for several frames and let go after the turn");
        } finally { rig.Root.Free(); }

        static Vector3? Probe(Vector3 from, Vector3 toward, float reach) {
            float along = ((toward.X < 0 ? rightWall : leftWall) - from.X) / toward.X;
            return along > 0 && along < reach ? from + toward * along : null;
        }
    }
}
