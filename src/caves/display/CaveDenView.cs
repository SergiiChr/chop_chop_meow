using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The den wolf after this window's player in a crawl, and the small view of it at the left of the screen, which looks
/// back from the player's head at the wolf behind them.
/// </summary>
internal sealed partial class CaveDenView : CanvasLayer {
    private const float StaggerSeconds = .4f, TugSeconds = 2.16f;
    private static readonly Vector2I InsetSize = new(318, 174);
    private readonly WolfModel wolf = new(), leftWolf = new(), rightWolf = new();
    private SubViewport inset = null!;
    private Camera3D insetCamera = null!;
    private PanelContainer window = null!;
    private Vector3 wolfAt;
    private bool wolfShown;
    private float clock;

    /// <summary>Makes the wolves, hidden, among <paramref name="models"/>, which stay in view underground.</summary>
    public CaveDenView(Node3D models) {
        foreach (var model in (ReadOnlySpan<WolfModel>)[wolf, leftWolf, rightWolf]) {
            models.AddChild(model.Root);
            model.Root.Hide();
        }
    }

    public override void _Ready() {
        Layer = 0;
        window = new PanelContainer { OffsetLeft = 20, OffsetTop = 168, MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
        window.AddThemeStyleboxOverride("panel", Style.Plate);
        AddChild(window);
        inset = new SubViewport {
            World3D = GetViewport().FindWorld3D(),
            Size = InsetSize,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        window.AddChild(inset);
        // The player's own head is left out of a view from inside it.
        insetCamera = new Camera3D { Fov = 63, Near = .075f, Far = 16, CullMask = uint.MaxValue & ~FirstPersonCamera.HeadLayer };
        inset.AddChild(insetCamera);
        window.AddChild(new TextureRect {
            Texture = inset.GetTexture(),
            CustomMinimumSize = InsetSize,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
    }

    /// <summary>
    /// Draws the small view once from where the game's camera stands, while the game loads.
    /// A view draws every material for the first time, which stalls: better then than when the wolf comes.
    /// </summary>
    public void Warm(Transform3D from) {
        insetCamera.GlobalTransform = from;
        inset.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    /// <summary>How far a player's kicking leg is out, from 0 to 1.</summary>
    public static float Kick(CaveHunt? hunt) => hunt is { KickProgress: >= 0 and var progress }
        ? Mathf.SmoothStep(.02f, .33f, progress) * (1 - Mathf.SmoothStep(.37f, .95f, progress)) : 0;

    /// <summary>Whether a wolf has a player by the leg, so they are drawn dragged rather than crawling.</summary>
    public static bool Dragged(CaveHunt? hunt) => hunt?.Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding;

    /// <summary>Poses a player the wolf drags by the leg, lying at a place on the floor with their feet toward the wolf.</summary>
    public static void Drag(ActorRig rig, CaveHunt hunt, Vector3 at, bool lit) {
        // The pose is made lying along its own line at this distance from that line's start, then turned to face away from the wolf.
        const float along = 3.4f;
        CaveDrag.Show(rig, along, hunt.PullDistance, Kick(hunt), hunt.Stage == CaveDenStage.Feeding, lit);
        var pull = new Vector3(hunt.WolfX - at.X, 0, hunt.WolfY - at.Z);
        var basis = new Basis(Vector3.Up, pull.LengthSquared() > 1e-6f ? Mathf.Atan2(pull.X, pull.Z) : 0);
        rig.Root.Transform = new Transform3D(basis, at - basis * (Vector3.Back * along)) * rig.Root.Transform;
    }

    /// <summary>Draws the wolf after this window's player, who is posed in <paramref name="rig"/> at a place on the cave floor.</summary>
    public void Show(CaveHunt? hunt, ActorRig rig, Vector3 player, float dt) {
        clock += dt;
        if (hunt is not { WolfOut: true }) {
            if (!wolfShown) return;
            wolfShown = false;
            wolf.Root.Hide(); leftWolf.Root.Hide(); rightWolf.Root.Hide();
            ShowInset(false);
            return;
        }
        bool feeding = hunt.Stage == CaveDenStage.Feeding;
        wolf.Root.Show();
        leftWolf.Root.Visible = rightWolf.Root.Visible = feeding;
        var place = new Vector3(hunt.WolfX, player.Y, hunt.WolfY);
        var next = !wolfShown || wolfAt.DistanceSquaredTo(place) > 1 ? place : wolfAt.Lerp(place, 1 - MathF.Exp(-26 * dt));
        var moved = next - wolfAt;
        float distance = wolfShown ? moved.Length() : 0;
        wolfAt = next;
        wolfShown = true;
        var toPlayer = (player - wolfAt) with { Y = 0 };
        toPlayer = toPlayer.LengthSquared() > 1e-6f ? toPlayer.Normalized() : Vector3.Back;
        // Going home it faces the way it goes; otherwise it faces the player.
        bool retreating = hunt.Stage == CaveDenStage.Retreat;
        var facing = retreating && distance > .001f ? moved.Normalized() : retreating ? -toPlayer : toPlayer;
        wolf.Root.Position = wolfAt;
        wolf.Root.Rotation = Vector3.Up * Mathf.Atan2(facing.X, facing.Z);
        // A wolf keeps low in a crawl.
        float height = hunt.Stage == CaveDenStage.Standing ? 1 : .86f;
        wolf.Root.Scale = new Vector3(1, height, 1);
        if (hunt.Stagger > 0) wolf.Recoil(1 - hunt.Stagger / StaggerSeconds, dt);
        else if (hunt.Stage is CaveDenStage.Pull or CaveDenStage.DragIn) {
            // Its jaws stay on the boot it has hold of.
            var boot = rig.Root.ToGlobal(rig.BootSole(true).Heel) + Vector3.Up * .045f - toPlayer * .014f;
            wolf.Tug(Mathf.PosMod(hunt.StageAge, TugSeconds) / TugSeconds, clock, dt, Math.Max(.07f, (boot.Y - wolfAt.Y) / height));
            var shift = boot - wolf.Root.ToGlobal(wolf.NeckLine.Jaws);
            wolf.Root.GlobalPosition += shift with { Y = Math.Max(-.018f, shift.Y) };
        } else if (feeding) {
            var pull = -toPlayer;
            var side = Vector3.Up.Cross(pull);
            Feed(wolf, player + pull * .56f, player - pull * .12f + Vector3.Up * .17f, dt, 0);
            Feed(leftWolf, player - side * .52f - pull * .61f, player - pull * 1.04f + Vector3.Up * .2f, dt, -1);
            Feed(rightWolf, player + side * .53f - pull * .25f, player - pull * .79f + Vector3.Up * .2f, dt, 1);
        } else if (hunt.Stage == CaveDenStage.Bite) {
            float strike = Mathf.Clamp(hunt.StageAge / CaveDens.BiteSeconds, 0, 1);
            wolf.Snap(strike, Mathf.SmoothStep(.58f, 1, strike), 0, dt);
        } else if (hunt.Stage == CaveDenStage.Standing && hunt.BiteTime > .57f) {
            float strike = Mathf.Clamp(1 - (hunt.BiteTime - .57f) / .40f, 0, 1);
            wolf.Snap(strike, Mathf.SmoothStep(.52f, 1, strike), 0, dt);
        } else if (distance > .001f) wolf.Move(distance, dt, chasing: !retreating, wary: true);
        else wolf.Stand(clock, dt, wary: true);

        bool watched = hunt.Stage is CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull or CaveDenStage.DragIn;
        ShowInset(watched);
        if (!watched) return;
        var back = -toPlayer;
        var focus = wolf.Root.ToGlobal(wolf.NeckLine.Jaws) + Vector3.Up * .14f + back * .16f;
        var eye = player + Vector3.Up.Cross(back) * .19f + Vector3.Up * Math.Max(.59f, focus.Y - player.Y + .15f);
        insetCamera.Position = eye + back * Math.Min(.22f, (focus - eye).Dot(back) - .85f);
        insetCamera.LookAt(focus);
    }

    private void Feed(WolfModel animal, Vector3 at, Vector3 jaws, float dt, float offset) {
        animal.Root.Position = at;
        var facing = jaws - at;
        animal.Root.Rotation = Vector3.Up * Mathf.Atan2(facing.X, facing.Z);
        animal.Feed(clock + offset, dt, false, jaws: animal.Root.ToLocal(jaws));
    }

    private void ShowInset(bool shown) {
        if (window.Visible == shown) return;
        window.Visible = shown;
        inset.RenderTargetUpdateMode = shown ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
    }
}
