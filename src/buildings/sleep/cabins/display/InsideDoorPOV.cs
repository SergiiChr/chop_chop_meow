using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// What a player inside a cabin sees of its door when a wolf forces it: a cabin of its own in the dark, looked at from the
/// back wall, with copies of the wolves outside the door and of a player the wolf takes out, standing as the world draws them.
/// </summary>
public partial class InsideDoorPOV : TapeWindow {
    /// <summary>How many wolves at the door the picture shows.</summary>
    public const int Wolves = 4;
    /// <summary>Where the camera stands in the cabin, at the back wall beside the bed, and the spot it looks at, on the half of the door that opens.</summary>
    internal static readonly Vector3 Eye = new(.12f, 1.08f, -.92f), Aim = new(-.14f, 1.02f, 1.05f);
    /// <summary>The camera's field of view, in degrees.</summary>
    private const float FieldOfView = 50;
    private readonly HutProp cabin;
    /// <summary>Holds the copies where the world has their originals, moved so that the cabin they are at stands in the middle of the picture's world.</summary>
    private readonly Node3D stage = new();
    private readonly WolfModel[] wolves = new WolfModel[Wolves];
    /// <summary>A player in each shirt one may wear, of which only the one a wolf takes out is shown.</summary>
    private readonly ActorRig[] rigs = new ActorRig[WorldView.Shirts.Length];
    private int shown;

    public InsideDoorPOV() : base("inside", ownWorld: true) {
        var picture = Picture;
        cabin = CabinModel.Build(); picture.AddChild(cabin.Root);
        // Bare ground outside the door, so the night out there is not a void.
        picture.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(60, 60) }, MaterialOverride = Mat("20251d", 1) });
        picture.AddChild(stage);
        for (int i = 0; i < Wolves; i++) { wolves[i] = new WolfModel(); stage.AddChild(wolves[i].Root); }
        for (int i = 0; i < rigs.Length; i++) { rigs[i] = new ActorRig(ActorSkin.Player, WorldView.Shirts[i]); stage.AddChild(rigs[i].Root); }
        picture.AddChild(new Camera3D { Current = true, Fov = FieldOfView, Near = .05f, Far = 80, Position = Eye, Basis = Basis.LookingAt(Aim - Eye, Vector3.Up) });
        // Moonlight from outside and above falls in only through the open door; nothing lights the inside.
        picture.AddChild(new DirectionalLight3D { LightColor = new Color("9fb4d8"), LightEnergy = .55f, ShadowEnabled = true, DirectionalShadowMaxDistance = 12, Basis = Basis.LookingAt(new Vector3(.35f, -.5f, -1).Normalized(), Vector3.Up) });
        var environment = new Godot.Environment {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = new Color("070a12"),
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("5d6f8f"),
            AmbientLightEnergy = .06f,
            GlowEnabled = true,
            GlowIntensity = 1.2f,
            GlowBloom = .15f,
            GlowHdrThreshold = .8f,
        };
        picture.AddChild(new WorldEnvironment { Environment = environment });
    }

    /// <summary>Starts a frame of the picture with no copies in it.</summary>
    public void Clear() {
        Showing = false; shown = 0;
        foreach (var rig in rigs) rig.Root.Visible = false;
    }

    /// <summary>Asks for the picture of the cabin and its door as the world draws them this frame.</summary>
    public void Show(HutProp hut) {
        Showing = true;
        stage.Transform = hut.Root.Transform.AffineInverse();
        cabin.Door.Rotation = hut.Door.Rotation;
    }

    /// <summary>Adds a copy of a wolf as the world draws it, while there is one to spare.</summary>
    public void Add(WolfModel wolf) {
        if (shown < Wolves) CopyPose(wolf.Root, wolves[shown++].Root);
    }

    /// <summary>Adds a copy of a player as the world draws them, in a shirt of <paramref name="colour"/>.</summary>
    public void Add(ActorRig player, string colour) {
        CopyPose(player.Root, rigs[Math.Max(0, Array.IndexOf(WorldView.Shirts, colour))].Root);
    }

    /// <summary>Draws the picture when it was asked for, and stops drawing it when not.</summary>
    public void Finish() {
        for (int i = 0; i < Wolves; i++) wolves[i].Root.Visible = i < shown;
        Render();
    }
}
