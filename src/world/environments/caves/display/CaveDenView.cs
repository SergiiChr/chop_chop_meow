using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The den wolf after this window's player in a crawl, and the window onto it at the left of the screen, which looks
/// from the player's head at the wolf.
/// </summary>
internal sealed class CaveDenView {
    private const float StaggerSeconds = .4f, TugSeconds = 2.16f;
    private readonly WolfModel wolf = new(), leftWolf = new(), rightWolf = new();
    // The player's own head is left out of a view from inside it.
    private readonly Camera3D camera = new() { Fov = 63, Near = .075f, Far = 16, CullMask = uint.MaxValue & ~FirstPersonCamera.HeadLayer };
    private Vector3 wolfAt;
    private bool wolfShown;
    private float clock;

    /// <summary>The window onto the wolf, drawn in the game's own world as the window onto a cabin's door is in its own.</summary>
    public TapeWindow Window { get; } = new("den", ownWorld: false);

    internal WolfModel? ShownWolf => wolfShown ? wolf : null;

    public CaveDenView() => Window.Picture.AddChild(camera);

    /// <summary>Puts the wolves, hidden, among <paramref name="models"/>, which stay in view underground.</summary>
    public void Attach(Node3D models) {
        foreach (var model in (ReadOnlySpan<WolfModel>)[wolf, leftWolf, rightWolf]) {
            models.AddChild(model.Root);
            model.Root.Hide();
        }
    }

    /// <summary>
    /// Draws the window's picture once from where the game's camera stands, while the game loads.
    /// A view draws every material for the first time, which stalls: better then than when the wolf comes.
    /// </summary>
    public void Warm(Transform3D from) {
        camera.GlobalTransform = from;
        Window.Picture.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    private static float Blow(CaveHunt? hunt) => hunt is { KickProgress: >= 0 and var progress }
        ? Mathf.SmoothStep(.02f, .33f, progress) * (1 - Mathf.SmoothStep(.37f, .95f, progress)) : 0;

    /// <summary>How far a player's kicking leg is out behind them, from 0 to 1.</summary>
    public static float Kick(CaveHunt? hunt) => hunt is { Front: false } ? Blow(hunt) : 0;

    /// <summary>How far a player's fist is out at a wolf in front of them, from 0 to 1.</summary>
    public static float Punch(CaveHunt? hunt) => hunt is { Front: true } ? Blow(hunt) : 0;

    /// <summary>Whether a wolf has a player in its jaws, so they are drawn dragged rather than crawling.</summary>
    public static bool Dragged(CaveHunt? hunt) => hunt?.Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding;

    /// <summary>
    /// Poses a player the wolf drags, lying at a place on the floor: feet toward the wolf when it has them by the leg, and
    /// head toward it when it has them by the arm.
    /// </summary>
    public static void Drag(ActorRig rig, CaveHunt hunt, Vector3 at, bool lit) {
        // The pose is made lying along its own line at this distance from that line's start, then turned so that line runs to the wolf.
        const float along = 3.4f;
        bool feeding = hunt.Stage == CaveDenStage.Feeding;
        if (hunt.Front) CaveDrag.ShowByArm(rig, along, hunt.PullDistance, Punch(hunt), feeding, lit);
        else CaveDrag.Show(rig, along, hunt.PullDistance, Kick(hunt), feeding, lit);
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
            Watch(false);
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
            // Its jaws stay on the boot or the wrist it has hold of.
            var grip = hunt.Front ? rig.Root.ToGlobal(rig.Fist(false)) - toPlayer * .05f
                : rig.Root.ToGlobal(rig.BootSole(true).Heel) + Vector3.Up * .045f - toPlayer * .014f;
            wolf.Tug(Mathf.PosMod(hunt.StageAge, TugSeconds) / TugSeconds, clock, dt, Math.Max(.07f, (grip.Y - wolfAt.Y) / height));
            var shift = grip - wolf.Root.ToGlobal(wolf.NeckLine.Jaws);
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
        Watch(watched);
        if (!watched) return;
        var back = -toPlayer;
        var focus = wolf.Root.ToGlobal(wolf.NeckLine.Jaws) + Vector3.Up * .14f + back * .16f;
        if (hunt.Front && Dragged(hunt)) {
            // Lying on their front with an arm in its jaws, the view is over their shoulder at the wolf pulling on it.
            camera.Position = player + back * .3f + Vector3.Up.Cross(back) * .3f + Vector3.Up * .5f;
            camera.LookAt(focus);
            return;
        }
        if (hunt.Front) {
            // Facing the wolf, the view is from the player's own eyes at its face, never nearer its jaws than a hand's length.
            var eyes = player + Vector3.Up * .52f;
            camera.Position = eyes + back * Math.Clamp((focus - eyes).Dot(back) - .28f, .1f, .62f);
            camera.LookAt(focus + back * .35f + Vector3.Up * .05f);
            return;
        }
        var eye = player + Vector3.Up.Cross(back) * .19f + Vector3.Up * Math.Max(.59f, focus.Y - player.Y + .15f);
        camera.Position = eye + back * Math.Min(.22f, (focus - eye).Dot(back) - .85f);
        camera.LookAt(focus);
    }

    private void Feed(WolfModel animal, Vector3 at, Vector3 jaws, float dt, float offset) {
        animal.Root.Position = at;
        var facing = jaws - at;
        animal.Root.Rotation = Vector3.Up * Mathf.Atan2(facing.X, facing.Z);
        animal.Feed(clock + offset, dt, false, jaws: animal.Root.ToLocal(jaws));
    }

    private void Watch(bool shown) {
        Window.Showing = shown;
        Window.Render();
    }
}
