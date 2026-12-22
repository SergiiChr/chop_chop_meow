using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A simple wooden Fishing rod with a small steel reel. The hand grips its origin and the shaft points along +Z.</summary>
internal static class FishingRodShape {
    internal const float Length = 1.4f;
    internal static readonly Vector3 ReelGrip = new(.009f, -.002f, .046f);
    private static readonly Vector3 Along = new(90, 0, 0);

    internal static Node3D Build() => Build(out _);

    internal static Node3D Build(out Node3D crank) {
        var rod = new Node3D();
        var wood = Wood("c49352");
        var metal = Metal("9aaba7", .45f, .5f);
        var grip = Mat("61432b");
        Cylinder(rod, .034f, .029f, .34f, new(0, 0, -.05f), grip, Along, 8);
        Cylinder(rod, .005f, .025f, Length - .1f, new(0, 0, (Length + .1f) / 2), wood, Along, 8);
        Cylinder(rod, .077f, .077f, .052f, new(0, -.073f, .15f), metal, Vector3.Back * 90, 12);
        Cylinder(rod, .055f, .055f, .063f, new(0, -.073f, .15f), Mat("a8aa6a"), Vector3.Back * 90, 12);
        crank = Pivot(rod, new(.042f, -.073f, .15f));
        Box(crank, new(.018f, .02f, .062f), new(0, -.002f, .02f), grip);
        Cylinder(rod, .017f, .017f, .03f, new(0, 0, .74f), metal, Along, 6);
        Cylinder(rod, .011f, .011f, .024f, new(0, 0, 1.16f), metal, Along, 6);
        return rod;
    }
}
