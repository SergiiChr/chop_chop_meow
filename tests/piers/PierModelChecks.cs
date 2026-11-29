using ChopChopMeow;
using Godot;
using static Checks;

internal static class PierModelChecks {
    internal static void Run(GameData data) {
        Test(CheckFinishedPierAndBoatStayLight, data);
        Test(CheckBothBuildersKeepTheirHandsOnTheWork);
        Test(CheckTheSevenRibsSeatInOrderWithoutAWalkJump);
    }

    private static void CheckFinishedPierAndBoatStayLight(GameData data) {
        var pier = WorldModels.IconModel("pier", true, data)!;
        var boat = WorldModels.Build(new Thing { Kind = ThingKind.Boat });
        try {
            int pierTriangles = ModelSteps.Triangles(pier, visibleOnly: true);
            Require(pierTriangles is > 0 and <= 2500, $"the finished Pier must stay within its model budget, got {pierTriangles}");
            int boatTriangles = ModelSteps.Triangles(boat.Root, visibleOnly: true);
            Require(boatTriangles is > 0 and <= 3000, $"the wooden boat must stay within its model budget, got {boatTriangles}");
        } finally {
            pier.Free(); boat.Root.Free();
        }
    }
    private static void CheckBothBuildersKeepTheirHandsOnTheWork() {
        foreach (var skin in new[] { ActorSkin.Player, ActorSkin.Worker }) {
            var rig = new ActorRig(skin);
            try {
                foreach (var stage in System.Enum.GetValues<BoatStage>())
                    foreach (float sea in new[] { .018f, .5f })
                        for (int frame = 0, count = Piers.BoatSeconds(stage) * 60; frame < count; frame++) {
                            var pier = new Thing { Kind = ThingKind.Pier, BoatStage = stage };
                            float progress = (float)frame / count;
                            var work = PierWorkView.At(pier, progress, sea);
                            PierWorkView.ShowPose(rig, work);
                            var left = rig.Fist(true);
                            var right = rig.Fist(false);
                            float gap = Mathf.Max((work.Root * left).DistanceTo(work.Left), (work.Root * right).DistanceTo(work.Right));
                            Require(gap < .023f, $"{skin} hands should reach their marks during {stage}, frame {frame}, tide {sea}: gap {gap:F3}");
                            Require(left.X > .01f && right.X < -.01f && rig.Elbow(true).X > .045f && rig.Elbow(false).X < -.045f,
                                $"{skin} arms must keep their own sides during {stage}, frame {frame}: fists {left.X:F3}, {right.X:F3}");
                            var leftForearm = left - rig.Elbow(true);
                            var rightForearm = right - rig.Elbow(false);
                            Require(leftForearm.Z >= -.025f && rightForearm.Z >= -.025f,
                                $"{skin} must not fold a fist back toward the torso during {stage}, frame {frame}, tide {sea}:" +
                                $" forward wrist offsets {leftForearm.Z:F3}, {rightForearm.Z:F3}");
                            if (stage != BoatStage.Planking || work.Strike > .001f) continue;
                            var head = work.Root * right + work.Hammer * ActorRig.HammerFace;
                            var inPlank = work.Piece.AffineInverse() * head;
                            Require(Mathf.Abs(inPlank.Y - .019f) < .016f && Mathf.Abs(inPlank.X) < .1f,
                                $"the hammer must meet the top of the work plank during {stage}, frame {frame}: {inPlank}");
                        }
            } finally { rig.Root.Free(); }
        }
    }
    private static void CheckTheSevenRibsSeatInOrderWithoutAWalkJump() {
        var pier = new Thing { Kind = ThingKind.Pier, BoatStage = BoatStage.Keel };
        var rig = new ActorRig(ActorSkin.Player);
        try {
            int held = -1, fitted = 0;
            float previous = BoatRibs.Stations[0];
            var previousPiece = Transform3D.Identity;
            for (int frame = 0, count = Piers.BoatSeconds(BoatStage.Keel) * 60; frame <= count; frame++) {
                float progress = (float)frame / count;
                var step = BoatRibs.At(progress);
                var work = PierWorkView.At(pier, progress, .5f);
                float at = work.Root.Origin.Z - PierSite.BuildSpot.Y;
                Require(Mathf.Abs(at - previous) < .085f, $"the builder should step between ribs, not jump, frame {frame}");
                previous = at;
                if (work.HeldRib >= 0) {
                    held = work.HeldRib;
                    previousPiece = work.Piece;
                    Require(held == fitted && !step.Fitted && Mathf.IsEqualApprox(at, BoatRibs.Stations[held]),
                        $"both hands should carry only rib {fitted} at its own station");
                } else if (held >= 0) {
                    Require(step.Rib == held && step.Fitted && previousPiece.Origin.Length() < .014f,
                        $"rib {held} must become stationary exactly where it leaves the builder's hands");
                    held = -1;
                    fitted++;
                }
                if (step.InPlace) continue;
                PierWorkView.ShowPose(rig, work);
                var (toeL, _) = rig.BootSole(true);
                var (toeR, _) = rig.BootSole(false);
                Require(Mathf.Min(toeL.Y, toeR.Y) is >= -.012f and <= .012f,
                    $"the builder's side step should keep one foot planted on the deck at frame {frame}: {toeL.Y}, {toeR.Y}");
            }
            Require(fitted == 7 && Mathf.IsZeroApprox(previous), "the builder must fit all seven ribs and step back to the planking stance");
        } finally { rig.Root.Free(); }
    }
}
