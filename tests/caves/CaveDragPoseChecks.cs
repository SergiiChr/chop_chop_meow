using ChopChopMeow;
using Godot;
using static Checks;

public static class CaveDragPoseChecks {
    public static void Run() {
        Test(CheckTheDenPassageHasRoomForAPlayerButNotTwoAbreast);
        Test(CheckTheDraggingTorsoMovesAgainstPlantedHands);
    }

    private static void CheckTheDenPassageHasRoomForAPlayerButNotTwoAbreast() {
        var root = new Node3D();
        try {
            CaveReviewSet.Tunnel(root, entrance: false, chamber: false, den: true);
            var faces = root.GetChild<MeshInstance3D>(0).Mesh.GetFaces();
            foreach (float depth in new[] { 2.1f, 3.24f, 4.8f, 6.62f, 8.3f }) {
                float width = CaveModelSteps.ClearWidth(faces, depth, .085f, CaveDenPath.Center(depth));
                Require(width is >= .72f and <= .88f, $"only one player should fit across the crawl passage, got {width:0.00} m");
            }
            Require(CaveModelSteps.ClearWidth(faces, .48f, .085f, CaveDenPath.Center(.48f)) > 1.4f
                && CaveModelSteps.ClearWidth(faces, 10.35f, .085f, CaveDenPath.Center(10.35f)) > 1.7f,
                "the standing approach and the den chamber should stay wider than the crawl passage");
        } finally { root.Free(); }
    }

    private static void CheckTheDraggingTorsoMovesAgainstPlantedHands() {
        var rig = new ActorRig(ActorSkin.Player);
        try {
            var plant = CaveDragPoseSteps.DragAt(rig, .22f);
            var catchWall = CaveDragPoseSteps.DragAt(rig, .35f);
            var loadWall = CaveDragPoseSteps.DragAt(rig, .48f);
            var slip = CaveDragPoseSteps.DragAt(rig, .69f);
            Require(plant.Right.Y is > 0 and < .045f && plant.Right.DistanceTo(catchWall.Right) < .025f,
                $"the floor hand should plant while the player moves, got {plant.Right} to {catchWall.Right}");
            float fromCenter = catchWall.Left.X - CaveDenPath.Center(catchWall.Left.Z);
            Require(fromCenter is < -.30f and > -.46f && catchWall.Left.DistanceTo(loadWall.Left) < .035f,
                $"the hand should catch and hold the same spot on the wall, got {catchWall.Left} to {loadWall.Left}");
            Require(slip.Left.X > loadWall.Left.X + .08f && slip.Up.AngleTo(plant.Up) > Mathf.DegToRad(9),
                "the wall hand should slip and the torso should drop from its braced angle");
        } finally { rig.Root.Free(); }
    }
}
