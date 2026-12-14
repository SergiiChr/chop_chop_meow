using Godot;
using static ChopChopMeow.BeehiveCokeOvenShape;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The oven's brickwork, Coal pan and the light down in the loading hatch.</summary>
internal sealed class BeehiveCokeOvenProp : HearthProp {
    internal static readonly Vector2 FirstTread = new(.20f, 1.25f);
    internal static readonly Vector2 SecondTread = new(.45f, 1.02f);
    internal static readonly Vector2 Apron = new(.81f, .75f);
    private static readonly StandardMaterial3D Tread = Stone("9a6752", .95f);
    private static readonly StandardMaterial3D DarkIron = Metal("312b2b", .8f, .4f);
    internal readonly MeshInstance3D Glow;
    internal readonly Node3D Pan;
    internal readonly MeshInstance3D PanCoal;

    internal BeehiveCokeOvenProp() {
        Add(Body, Masonry, Brick, Vector3.Zero);
        Add(Body, Bed, Soot, new Vector3(0, .427f, 0));
        Glow = Add(Body, Bed, Ember, new Vector3(0, .45f, 0));
        Glow.Hide();
        Vent = new Vector3(0, BeehiveCokeOven.HatchHeight, 0);
        Light = WorldModels.Light(Body, Vent - Vector3.Up * .14f, 2.1f);

        TreadAt(FirstTread, .27f);
        TreadAt(SecondTread, .30f);
        TreadAt(Apron, .42f);
        void TreadAt(Vector2 contact, float depth) =>
            Box(Body, new Vector3(.60f, contact.X, depth), new Vector3(0, contact.X / 2, contact.Y - .02f), Tread);
        // The raking door is fitted to the side so the steps leave it clear.
        Box(Body, new Vector3(.14f, .5f, .66f), new Vector3(.94f, .25f, 0), Tread);
        Box(Body, new Vector3(.085f, .367f, .48f), new Vector3(1.027f, .228f, 0), DarkIron);
        Box(Body, new Vector3(.096f, .039f, .405f), new Vector3(1.065f, .37f, 0), Iron);
        Box(Body, new Vector3(.075f, .044f, .12f), new Vector3(1.087f, .24f, .095f), Iron);
        Pan = CreatePan(Body, out PanCoal);
        Pan.Hide();
    }

    internal static Node3D CreatePan(Node3D parent, out MeshInstance3D coal) {
        var pan = Pivot(parent, Vector3.Zero);
        Box(pan, new Vector3(.32f, .031f, .34f), new Vector3(0, -.024f, 0), Iron);
        Box(pan, new Vector3(.021f, .085f, .34f), new Vector3(-.157f, .029f, 0), Iron);
        Box(pan, new Vector3(.021f, .085f, .34f), new Vector3(.157f, .029f, 0), Iron);
        Box(pan, new Vector3(.32f, .085f, .02f), new Vector3(0, .016f, -.161f), Iron);
        Box(pan, new Vector3(.44f, .039f, .057f), new Vector3(0, 0, -.119f), DarkIron);
        coal = Add(pan, NatureShape.Lumps(0, 0), NatureShape.CoalRock, new Vector3(.01f, .024f, .01f), scale: Vector3.One * .72f);
        return pan;
    }
}
