using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Stages the same entrance motion on the actual overworld terrain before the view changes to the cave cutaway.</summary>
internal sealed partial class CaveApproachReview(World world, WorldView view) : Node3D {
    private const float Start = -4.90f, Warmup = .24f;
    private static readonly Vector3 CameraOffset = new Vector3(5.1f, 3.1f, -3.7f).Rotated(Vector3.Up, -Mathf.Pi / 4);
    private static readonly float ViewTurn = Launch.Number("--camera-turn", 0);
    private static readonly Vector2 TowardCamera = new Vector2(CameraOffset.X, CameraOffset.Z).Normalized()
        .Rotated(-Mathf.DegToRad(ViewTurn));
    private readonly ActorRig actor = new(ActorSkin.Player);
    private readonly Node3D entrance = new();
    private Label action = null!;
    private float clock;

    public override void _Ready() {
        var at = ValleyCaves.Entrance;
        world.S.Things.RemoveAll(thing => {
            var fromMouth = thing.Pos - at;
            if (fromMouth.LengthSquared() < 49 && thing.Kind is ThingKind.Tree or ThingKind.Bush or ThingKind.Berries or ThingKind.Stone)
                return true;
            return thing.Kind == ThingKind.Tree && fromMouth.Dot(TowardCamera) is > 0 and < 60
                && Mathf.Abs(fromMouth.Cross(TowardCamera)) < 6;
        });
        world.S.Time = world.Data.DaySeconds * .31f;
        view.ReviewPlayerHidden = true;
        // In local coordinates +Z points from the valley through the cave mouth.
        entrance.Position = WorldView.To3(at);
        entrance.Rotation = new Vector3(0, Mathf.Atan2(CaveMouthShape.Inward.X, CaveMouthShape.Inward.Y), 0);
        AddChild(entrance);
        CaveMouthShape.AddTo(entrance, cutaway: false);
        entrance.AddChild(actor.Root);
        Caption();
        Frame();
        world.Look();
    }

    public override void _Process(double delta) {
        clock += Math.Min((float)delta, .1f);
        Frame();
    }

    private void Frame() {
        float z = Math.Min(.56f, Start + Math.Max(0, clock - Warmup) * CaveReviewMotion.EntrySpeed);
        var body = entrance.Transform * new Vector3(0, 0, z);
        world.Player = new Vector2(body.X, body.Z);
        float bend = CaveReviewMotion.EntryBend(z);
        CaveReviewMotion.Show(actor, z, bend, 0, true);
        actor.TorchLight.LightEnergy = .85f;
        view.CameraTurn = Mathf.RadToDeg(Mathf.Atan2(CameraOffset.X, CameraOffset.Z)) - 45 + ViewTurn;
        view.CameraPitch = Launch.Number("--camera-pitch",
            Mathf.RadToDeg(Mathf.Atan2(CameraOffset.Y, new Vector2(CameraOffset.X, CameraOffset.Z).Length())));
        float settle = Mathf.SmoothStep(-3.7f, -1.45f, z);
        view.Zoom = Mathf.Lerp(2.72f, 14.5f / 3.45f, settle);
        view.ReviewCameraLift = .53f;
        float ahead = Mathf.Lerp(z + .63f, CaveReviewMotion.EntryCamera(z), settle);
        var aim = entrance.Transform * new Vector3(0, 0, ahead);
        view.CameraOn = new Vector2(aim.X, aim.Z);
        action.Text = bend > .7f ? "Crossing the cave mouth" : "Overworld approach";
    }

    private void Caption() {
        var canvas = new CanvasLayer();
        AddChild(canvas);
        var text = new VBoxContainer { AnchorTop = 1, AnchorBottom = 1, OffsetLeft = 34, OffsetTop = -97, OffsetBottom = -26 };
        canvas.AddChild(text);
        var header = new Label { Text = "X1  /  CAVE REVIEW" };
        header.AddThemeFontSizeOverride("font_size", 14);
        header.AddThemeColorOverride("font_color", new Color("cdad80"));
        text.AddChild(header);
        action = new Label();
        action.AddThemeFontSizeOverride("font_size", 25);
        action.AddThemeColorOverride("font_color", new Color("f3e8d3"));
        text.AddChild(action);
    }
}
