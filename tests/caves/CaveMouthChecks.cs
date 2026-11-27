using ChopChopMeow;
using Godot;
using static Checks;

public static class CaveMouthChecks {
    public static void Run() {
        Test(CheckTheCaveMouthOpensIntoARecess);
    }

    private static void CheckTheCaveMouthOpensIntoARecess() {
        var faces = CaveMouthShape.Mesh(cutaway: false).GetFaces();
        Require(faces.Length is > 0 and <= 7500, "the cave mouth should fit within the rock prop triangle budget");
        Require(CaveModelSteps.FirstRock(faces, new Vector2(-1.29f, .77f)) < .45f,
            "there should be solid rock beside the entrance");
        Require(CaveModelSteps.FirstRock(faces, new Vector2(0, .62f)) is > 1.5f and < 3.7f,
            "the opening should lead back into the cave before reaching rock");
        Require(CaveModelSteps.FirstRock(faces, new Vector2(.02f, 1.08f)) > .20f,
            "the lip should leave enough headroom for the bent-over player");
    }
}
