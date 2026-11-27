using ChopChopMeow;
using Godot;
using static Checks;

public static class CaveMouthChecks {
    public static void Run() {
        Test(CheckTheCaveMouthOpensIntoARecess);
        Test(CheckCaveInteriorsHaveParallax);
        Test(CheckTheCliffItselfFormsTheFaceBesideTheCaveMouth);
    }

    private static void CheckTheCaveMouthOpensIntoARecess() {
        var faces = CaveMouthShape.Mesh(cutaway: false).GetFaces();
        Require(faces.Length is > 0 and <= 7500, "the cave mouth should fit within the rock prop triangle budget");
        Require(CaveModelSteps.FirstRock(faces, new Vector2(0, .62f)) is > 1.5f and < 3.7f,
            "the opening should lead back into the cave before reaching rock");
        Require(CaveModelSteps.FirstRock(faces, new Vector2(.02f, 1.08f)) > .20f,
            "the lip should leave enough headroom for the bent-over player");
    }
    private static void CheckTheCliffItselfFormsTheFaceBesideTheCaveMouth() {
        var faces = CaveMouthShape.Mesh(cutaway: false).GetFaces();
        foreach (float x in new[] { -1.29f, 1.29f }) {
            var at = ValleyCaves.Entrance + CaveMouthShape.Across * x + CaveMouthShape.Inward * .40f;
            Require(CaveMouthShape.CliffHeight(at, 0) > 1.5f, "the cliff should rise above the mouth, on both sides");
            Require(float.IsPositiveInfinity(CaveModelSteps.FirstRock(faces, new Vector2(x, .77f))),
                "the tunnel lining should leave the cliff visible beside the mouth, without an outcrop in front of it");
        }
    }
    private static void CheckCaveInteriorsHaveParallax() {
        var mouth = CaveMouthShape.Mesh(cutaway: false);
        Require(CaveModelSteps.HasCaveRockParallax(mouth),
            "rock behind the opening should use the cave rock height map and texture coordinates");
        Require(CaveModelSteps.HasCaveRockParallax(CaveMouthShape.Mesh(cutaway: true)),
            "the cutaway should preserve the parallax of the entrance lining");
        var root = new Node3D();
        try {
            CaveReviewSet.Tunnel(root, entrance: false, chamber: false, den: true);
            var passage = root.GetChild<MeshInstance3D>(0).Mesh;
            Require(CaveModelSteps.HasCaveRockParallax(passage),
                "the passage walls and floor should use the cave rock height map and texture coordinates");
        } finally { root.Free(); }
    }

}
