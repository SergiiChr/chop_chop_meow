using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Brown leather, a thick block of pages and a brass emblem on the cover.</summary>
internal static class MetalworkingBookShape {
    internal static readonly BoxMesh ClosedBook = new() { Size = new Vector3(.24f, .07f, .33f) };
    internal static readonly StandardMaterial3D Leather = Cloth("8d4b2e", .88f);
    private static readonly StandardMaterial3D Paper = Mat("d9c5a0", .9f);
    private static readonly StandardMaterial3D Brass = Metal("c8a460", .5f, .56f);

    internal static Node3D Icon() {
        var book = new Node3D();
        Box(book, new Vector3(.245f, .014f, .334f), new Vector3(0, .068f, 0), Leather);
        Box(book, new Vector3(.245f, .014f, .334f), new Vector3(0, .009f, 0), Leather);
        Box(book, new Vector3(.226f, .056f, .31f), new Vector3(-.005f, .039f, 0), Paper);
        Box(book, new Vector3(.037f, .074f, .334f), new Vector3(-.107f, .039f, 0), Leather);
        // Three bars stamped into the cover.
        Box(book, new Vector3(.076f, .003f, .039f), new Vector3(.007f, .077f, -.034f), Brass);
        Box(book, new Vector3(.11f, .003f, .036f), new Vector3(.007f, .077f, .009f), Brass);
        Box(book, new Vector3(.075f, .003f, .016f), new Vector3(.007f, .077f, .064f), Brass);
        return book;
    }
}
