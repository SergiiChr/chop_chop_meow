using Godot;

namespace ChopChopMeow;

/// <summary>Draws the builder setting a rib in place, fitting planks and walking the finished hull down its slip.</summary>
internal static class PierWorkView {
    internal static void Show(PierProp model, Thing pier, ActorRig rig, float progress, float seaLevel) {
        float seconds = progress * Piers.BoatSeconds(pier.BoatStage);
        var frame = model.Body.GlobalTransform;
        var hull = PierProp.WorkHullPose(pier, progress, seaLevel);
        if (pier.BoatStage == BoatStage.Launch) {
            Push(model, rig, frame, hull, progress);
            return;
        }

        var feet = PierSite.BuildStand(pier);
        var root = new Transform3D(frame.Basis * new Basis(Vector3.Up, Mathf.Pi / 2), WorldView.To3(feet, PierSite.DeckHeight));
        rig.Root.GlobalTransform = root;
        if (pier.BoatStage == BoatStage.Keel) {
            FitRib(model, rig, frame, root, hull.Origin, progress);
        } else {
            FastenPlank(model, rig, frame, root, hull.Origin, progress, seconds);
        }
    }

    // 0: grip a loose rib beside the keel. .38: carry it over the side. .74: seat it against the keel. 1: release.
    private static void FitRib(PierProp model, ActorRig rig, Transform3D frame, Transform3D root, Vector3 center, float progress) {
        float phase = progress * BoatShape.RibCount % 1;
        float fit = Mathf.SmoothStep(.14f, .61f, phase), easeDown = Mathf.SmoothStep(.52f, .78f, phase);
        var part = frame * new Transform3D(new Basis(Vector3.Forward, Mathf.Lerp(-.52f, 0, fit)),
            center + new Vector3(Mathf.Lerp(-.69f, -.43f, fit), Mathf.Lerp(.48f, .26f, easeDown) + .10f * Mathf.Sin(fit * Mathf.Pi), -.09f));
        var pose = ActorAnimation.AtBoatFrame(new Pose(Hips: .64f - .12f * easeDown, Lean: 29 + 13 * easeDown));
        var left = part * new Vector3(-.045f, -.016f, .24f);
        var right = part * new Vector3(-.15f, -.095f, -.18f);
        float release = Mathf.SmoothStep(.83f, 1, phase);
        left = left.Lerp(root * new Vector3(.23f, .47f, .32f), release);
        right = right.Lerp(root * new Vector3(-.23f, .47f, .32f), release);
        BoatModel.ShowHands(rig, pose, root, left, right);
        model.SetHeld(phase < .86f, false, false, part, Transform3D.Identity);
    }

    // The left palm remains on the new plank; the other hand raises the hammer, drives it home, then rebounds.
    private static void FastenPlank(PierProp model, ActorRig rig, Transform3D frame, Transform3D root, Vector3 center, float progress, float seconds) {
        int row = Mathf.Clamp((int)(progress * BoatShape.PlankRows), 0, BoatShape.PlankRows - 1);
        float height = BoatShape.PlankEdge(3, row, -1).Y + .06f;
        var part = frame * new Transform3D(Basis.Identity, center + new Vector3(-.56f, height, 0));
        float phase = seconds % .72f / .72f;
        float lift = Mathf.SmoothStep(0, .42f, phase) * (1 - Mathf.SmoothStep(.42f, .59f, phase));
        float rebound = .2f * Mathf.Sin(Mathf.Pi * Mathf.SmoothStep(.59f, 1, phase));
        float swing = lift + rebound;
        var pose = ActorAnimation.AtBoatFrame(new Pose(Hips: .42f + height * .42f, Lean: 46 - 16 * lift, Twist: -5 * lift));
        var toolBasis = root.Basis * new Basis(Vector3.Right, Mathf.DegToRad(-95 + 52 * swing));
        var head = part * new Vector3(-.04f, .023f + .29f * swing, -.15f);
        var left = part * new Vector3(.007f, .038f, .24f);
        var right = head - toolBasis * ActorRig.HammerFace;
        BoatModel.ShowHands(rig, pose, root, left, right);
        var tool = new Transform3D(toolBasis, root * rig.Fist(false));
        model.SetHeld(false, true, true, part, tool);
    }

    // The transom stays in both palms until the hull tips off the cradle. The feet take short alternating steps.
    private static void Push(PierProp model, ActorRig rig, Transform3D frame, Transform3D hull, float progress) {
        var center = hull.Origin;
        float z = center.Z - 1.87f;
        var root = frame * new Transform3D(Basis.Identity, new(center.X, PierSite.DeckHeight, z));
        rig.Root.GlobalTransform = root;
        float travel = progress * PierSite.LaunchDistance;
        var gait = ActorAnimation.PoseAt(ActorAction.Walk, ActorAnimation.Advance(ActorAction.Walk, 0, travel), true);
        float release = Mathf.SmoothStep(.76f, .97f, progress);
        var pose = gait with { Lean = Mathf.Lerp(28, 8, release), Head = Mathf.Lerp(-3, 5, release), Twist = 0 };
        var transom = frame * hull;
        var left = (transom * new Vector3(.23f, .48f, BoatShape.Stern - .04f)).Lerp(root * new Vector3(.21f, .59f, .39f), release);
        var right = (transom * new Vector3(-.23f, .48f, BoatShape.Stern - .04f)).Lerp(root * new Vector3(-.21f, .59f, .39f), release);
        BoatModel.ShowHands(rig, pose, root, left, right);
        model.SetHeld(false, false, false, Transform3D.Identity, Transform3D.Identity);
    }
}
