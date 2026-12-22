using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// How a den's guard is posed in the caves, and the window at the left of the screen onto the one after this window's
/// player in a crawl, which looks from the player's head at it.
/// </summary>
internal sealed class CaveDenView {
    // The player's own head is left out of a view from inside it.
    private readonly Camera3D camera = new() { Fov = 63, Near = .075f, Far = 16, CullMask = uint.MaxValue & ~FirstPersonCamera.HeadLayer };

    /// <summary>The window onto the wolf, drawn in the game's own world as the window onto a cabin's door is in its own.</summary>
    public TapeWindow Window { get; } = new("den", ownWorld: false);

    public CaveDenView() => Window.Picture.AddChild(camera);

    /// <summary>
    /// Draws the window's picture once from where the game's camera stands, while the game loads.
    /// A view draws every material for the first time, which stalls: better then than when the wolf comes.
    /// </summary>
    public void Warm(Transform3D from) {
        camera.GlobalTransform = from;
        Window.Picture.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }

    /// <summary>How far a player's kicking leg is out behind them, from 0 to 1.</summary>
    public static float Kick(CaveHunt? hunt) => hunt?.Kick ?? 0;

    /// <summary>How far a player's fist is out at a wolf in front of them, from 0 to 1.</summary>
    public static float Punch(CaveHunt? hunt) => hunt?.Punch ?? 0;

    /// <summary>Whether a wolf has a player in its jaws, so they are drawn dragged rather than crawling.</summary>
    public static bool Dragged(CaveHunt? hunt) => hunt?.Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding;

    /// <summary>
    /// Poses a player a den's guard drags, lying at a place on the floor: feet toward the wolf when it has them by the
    /// leg, and head toward it when it has them by the arm.
    /// </summary>
    public static void Drag(ActorRig rig, Wolf guard, Vector3 at, bool lit) {
        var hunt = guard.DenHunt!;
        // The pose is made lying along its own line at this distance from that line's start, then turned so that line runs to the wolf.
        const float along = 3.4f;
        bool feeding = hunt.Stage == CaveDenStage.Feeding;
        if (hunt.Front) CaveDrag.ShowByArm(rig, along, hunt.PullDistance, Punch(hunt), feeding, lit);
        else CaveDrag.Show(rig, along, hunt.PullDistance, Kick(hunt), feeding, lit);
        // The player is pulled the way the wolf, which faces them, has its back.
        var pull = -Vector2.FromAngle(guard.Facing);
        var basis = new Basis(Vector3.Up, Mathf.Atan2(pull.X, pull.Y));
        rig.Root.Transform = new Transform3D(basis, at - basis * (Vector3.Back * along)) * rig.Root.Transform;
    }

    /// <summary>
    /// Poses a wolf in the caves at its place in the game on the cave floor, facing the way the game has it: a den's
    /// guard through its fight, and one of its pack feeding.
    /// </summary>
    public static void Pose(WolfModel wolf, Wolf guard, float floor, float moved, float clock, float dt) {
        var hunt = guard.DenHunt;
        // A bite surges its body forward of its feet: the game has the body where it is drawn.
        wolf.Root.Position = WorldView.To3(guard.Pos - Vector2.FromAngle(guard.Facing) * (hunt?.Lunge ?? 0), floor);
        wolf.Yaw = Mathf.Pi / 2 - guard.Facing;
        wolf.Turning.Hold(wolf.Yaw);
        wolf.Root.Rotation = Vector3.Up * wolf.Yaw;
        // A wolf keeps low in a crawl.
        wolf.Root.Scale = new Vector3(1, WolfBodies.Tall(guard), 1);
        if (guard.Stagger > 0) wolf.Recoil(1 - guard.Stagger / CaveDens.StaggerSeconds, dt);
        else if (hunt?.Stage is CaveDenStage.Pull or CaveDenStage.DragIn) {
            // Its jaws reach the boot or the wrist where the game stands it to hold them there.
            float up = DenDrag.Grip(hunt.Front, hunt.PullDistance, hunt.Kick).Y;
            wolf.Tug(DenDrag.TugDone(hunt.StageAge), clock, dt, DenDrag.JawsUp(up));
        } else if (hunt?.Stage == CaveDenStage.Feeding || guard.Feeding) {
            var jaws = WorldView.To3(guard.Pos + Vector2.FromAngle(guard.Facing) * CaveDens.FeedReach, floor + CaveDens.FeedJawsUp);
            wolf.Feed(clock, dt, false, jaws: wolf.Root.ToLocal(jaws));
        } else if (hunt?.Stage == CaveDenStage.Bite) {
            float strike = Mathf.Clamp(hunt.StageAge / CaveDens.BiteSeconds, 0, 1);
            wolf.Snap(strike, Mathf.SmoothStep(CaveDens.BiteDrives, 1, strike), 0, dt);
        } else if (hunt is { Stage: CaveDenStage.Standing, BiteTime: > CaveDens.StandingBiteFrom }) {
            float strike = Mathf.Clamp(1 - (hunt.BiteTime - CaveDens.StandingBiteFrom) / CaveDens.StandingStrike, 0, 1);
            wolf.Snap(strike, Mathf.SmoothStep(CaveDens.StandingDrives, 1, strike), 0, dt);
        } else if (moved > .001f) wolf.Move(moved, dt, chasing: hunt?.Stage != CaveDenStage.Retreat, wary: true);
        else wolf.Stand(clock, dt, wary: true);
    }

    /// <summary>
    /// Points the window at the den guard after this window's player, drawn as <paramref name="wolf"/>, from the
    /// player's head, posed at a place on the cave floor; shows it only while the wolf comes at them or has them.
    /// </summary>
    public void Show(Wolf? guard, WolfModel? wolf, Vector3 player) {
        bool watched = guard?.DenHunt?.Stage is CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull or CaveDenStage.DragIn && wolf != null;
        Window.Showing = watched;
        Window.Render();
        if (!watched) return;
        var hunt = guard!.DenHunt!;
        var toPlayer = (player - wolf!.Root.GlobalPosition) with { Y = 0 };
        toPlayer = toPlayer.LengthSquared() > 1e-6f ? toPlayer.Normalized() : Vector3.Back;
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
}
