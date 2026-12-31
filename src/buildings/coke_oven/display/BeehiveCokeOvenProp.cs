using Godot;
using static ChopChopMeow.BeehiveCokeOvenShape;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The oven's brickwork, Coal pan and the light down in the loading hatch.</summary>
internal sealed class BeehiveCokeOvenProp : HearthProp {
    internal static readonly Vector2 FirstTread = new(.20f, 1.32f);
    internal static readonly Vector2 SecondTread = new(.45f, 1.18f);
    internal static readonly Vector2 Apron = new(.81f, .772f);
    private static readonly StandardMaterial3D Tread = Stone("9a6752", .95f);
    private static readonly StandardMaterial3D DarkIron = Metal("312b2b", .8f, .4f);
    internal readonly MeshInstance3D Glow;
    internal readonly CokeOvenPan Pan;

    internal BeehiveCokeOvenProp() {
        Add(Body, Masonry, Brick, Vector3.Zero);
        Add(Body, Bed, Soot, new Vector3(0, .427f, 0));
        Glow = Add(Body, Bed, Ember, new Vector3(0, .45f, 0));
        Glow.Hide();
        Vent = new Vector3(0, BeehiveCokeOven.HatchHeight, 0);
        Light = WorldModels.Light(Body, Vent - Vector3.Up * .14f, 2.1f);

        TreadAt(FirstTread.X, 1.25f, .27f);
        TreadAt(SecondTread.X, 1.02f, .30f);
        TreadAt(Apron.X, .75f, .42f);
        void TreadAt(float height, float center, float depth) =>
            Box(Body, new Vector3(.60f, height, depth), new Vector3(0, height / 2, center - .02f), Tread);
        // The raking door is fitted to the side so the steps leave it clear.
        Box(Body, new Vector3(.14f, .5f, .66f), new Vector3(.94f, .25f, 0), Tread);
        Box(Body, new Vector3(.085f, .367f, .48f), new Vector3(1.027f, .228f, 0), DarkIron);
        Box(Body, new Vector3(.096f, .039f, .405f), new Vector3(1.065f, .37f, 0), Iron);
        Box(Body, new Vector3(.075f, .044f, .12f), new Vector3(1.087f, .24f, .095f), Iron);
        Pan = new CokeOvenPan(Body);
        Pan.Root.Hide();
    }

    internal static Node3D CreatePan(Node3D parent) {
        var pan = Pivot(parent, Vector3.Zero);
        Box(pan, new Vector3(.32f, .031f, .34f), new Vector3(0, -.024f, 0), Iron);
        Box(pan, new Vector3(.021f, .085f, .34f), new Vector3(-.157f, .029f, 0), Iron);
        Box(pan, new Vector3(.021f, .085f, .34f), new Vector3(.157f, .029f, 0), Iron);
        Box(pan, new Vector3(.32f, .085f, .02f), new Vector3(0, .016f, -.161f), Iron);
        Box(pan, new Vector3(.44f, .039f, .057f), new Vector3(0, 0, -.119f), DarkIron);
        return pan;
    }
}
