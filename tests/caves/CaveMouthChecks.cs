using System;
using ChopChopMeow;
using Godot;
using static Checks;

public static class CaveMouthChecks {
    public static void Run() {
        Test(CheckTheCaveMouthOpensIntoARecess);
        Test(CheckCaveInteriorsHaveParallax);
        Test(CheckCaveWallsHaveUnevenStoneShoulders);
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

    private static void CheckCaveWallsHaveUnevenStoneShoulders() {
        var layout = new CaveLayout([Vector3.Zero, Vector3.Back * 7], [new CavePassage(0, 1, CaveHeight.FullHeight)]);
        var root = new Node3D();
        try {
            var passages = new Node3D[1];
            var cave = CaveCutaway.Build(layout, root, passages, new Node3D[2]);
            passages[0].Show();
            float shallow = float.PositiveInfinity, deep = float.NegativeInfinity;
            for (int i = 0; i < 17; i++) {
                float along = 1.5f + i * .25f;
                var foot = cave.Probe(new Vector3(0, .055f, along), Vector3.Right, 2.5f);
                var shoulder = cave.Probe(new Vector3(0, 1.10f, along), Vector3.Right, 2.5f);
                Require(foot.HasValue && shoulder.HasValue, "the shoulder must keep a connected wall above the foot");
                float depth = shoulder.GetValueOrDefault().X - foot.GetValueOrDefault().X;
                shallow = Math.Min(shallow, depth);
                deep = Math.Max(deep, depth);
            }
            Require(deep - shallow > .14f && deep > .13f,
                $"the shoulder must recede and bulge above its foot, not form a flat panel (depths {shallow:F2} to {deep:F2} m)");
        } finally { root.Free(); }
    }

}
