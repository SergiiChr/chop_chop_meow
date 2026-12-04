using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The local player's fists and axe, framed below the eye without changing the swing in the world.</summary>
internal sealed class FirstPersonMelee {
    private const float Handoff = .09f, GripSpacing = .112f;
    private const string Axe = "steel_axe";
    private readonly Node3D root = new() { Name = "FirstPersonMelee", Rotation = new Vector3(0, Mathf.Pi, 0), Visible = false };
    private readonly Arm left, right;
    private readonly Node3D axe = ActorRig.Tool(Axe);
    private Frame shown, handoff;
    private ActorAction lastAction;
    private float lastTime;
    private bool wasAxe, playing;
    public Node3D Root => root;

    public FirstPersonMelee(Camera3D camera, string shirt) {
        var outfit = ActorRig.OutfitOf(ActorSkin.Player) with { Top = shirt };
        left = new(root, true, outfit); right = new(root, false, outfit);
        axe.Name = "Axe";
        root.AddChild(axe); camera.AddChild(root);
        NoShadow(root);
    }

    // +Z is forward and +X is the player's left. The points are in metres from the eye.
    private readonly record struct Frame(Vector3 Right, Vector3 Left, Basis Tool) {
        public Frame Lerp(Frame next, float t) => new(Right.Lerp(next.Right, t), Left.Lerp(next.Left, t), Tool.Slerp(next.Tool, t));
    }

    private static Frame Fists(float x, float y, float z, float lx, float ly, float lz) =>
        new(new(x, y, z), new(lx, ly, lz), Basis.Identity);

    private static Frame Holding(float x, float y, float z, float across, float up, float forward, Vector3 edge) {
        var right = new Vector3(x, y, z);
        var shaft = new Vector3(across, up, forward).Normalized();
        var normal = -edge.Slide(shaft).Normalized();
        return new(right, right + shaft * GripSpacing, new Basis((-shaft).Cross(normal), -shaft, normal));
    }

    private static readonly Frame FistRest = Fists(-.26f, -.36f, .34f, .26f, -.37f, .34f);
    private static readonly Frame FistGuard = Fists(-.23f, -.238f, .405f, .235f, -.25f, .41f);
    private static readonly Frame AxeRest = Holding(-.14f, -.335f, .34f, .23f, .22f, .95f, Vector3.Down);
    private static readonly Frame AxeStowed = Holding(-.16f, -.51f, .28f, -.14f, -.59f, .80f, Vector3.Down);
    private static readonly Frame AxeGuard = Holding(-.16f, -.285f, .35f, .31f, .40f, .86f, Vector3.Down);

    // Lift the guard, draw the right fist just back, extend it on contact and pull it back below the eye.
    private static readonly (float At, Frame Grip)[] PunchKeys = [
        (0, FistGuard),
        (.18f, Fists(-.275f, -.205f, .33f, .235f, -.238f, .41f)),
        (.32f, Fists(-.065f, -.14f, .53f, .245f, -.285f, .39f)),
        (.40f, Fists(-.055f, -.155f, .51f, .245f, -.28f, .40f)),
        (.69f, FistGuard),
        (1, FistRest)
    ];

    // Draw the hands in, raise the head above the aim, then rotate it down past the guard with the edge leading.
    private static readonly (float At, Frame Grip)[] ChopKeys = [
        (0, AxeGuard),
        (.19f, Holding(-.16f, -.22f, .27f, .18f, .68f, .71f, Vector3.Down)),
        (.33f, Holding(-.12f, -.172f, .31f, .13f, .82f, .55f, Vector3.Down)),
        (.40f, Holding(-.115f, -.13f, .33f, .09f, .73f, .68f, Vector3.Down)),
        (.50f, Holding(-.11f, -.19f, .40f, .09f, -.20f, .98f, Vector3.Down)),
        (.64f, Holding(-.13f, -.195f, .40f, .15f, -.32f, .94f, Vector3.Down)),
        (1, AxeRest)
    ];

    // Open the sweep out to the left, meet the aim with the edge, and let the blade run right before lowering it.
    // The cutting edge points along the turn, from forward-right at the wind-up to back-right at the finish.
    private static readonly (float At, Frame Grip)[] SweepKeys = [
        (0, AxeGuard),
        (.19f, Holding(-.10f, -.254f, .365f, .62f, .23f, .75f, new(-.75f, 0, .62f))),
        (ActorAnimation.AxeSweepWindup, Holding(-.036f, -.232f, .43f, .926f, .08f, .37f, new(-.37f, 0, .926f))),
        (.43f, Holding(-.05f, -.225f, .45f, .68f, .03f, .732f, new(-.732f, 0, .68f))),
        (.50f, Holding(-.106f, -.226f, .456f, .25f, -.02f, .968f, new(-.968f, 0, .25f))),
        (ActorAnimation.AxeSweepThrough, Holding(-.128f, -.265f, .432f, -.72f, -.05f, .69f, new(-.69f, 0, -.72f))),
        (.76f, Holding(-.165f, -.295f, .353f, -.45f, .10f, .887f, new(-.887f, 0, -.45f))),
        (1, AxeRest)
    ];

    public static bool Supports(ActorState state, ActorRig actor, LocalCombatWindup.Drawing windup) =>
        Keys(state.Action) != null || !Swings.IsSwing(state.Action) && (Anticipates(windup) || HoldsAxe(state, actor));

    private static bool Anticipates(LocalCombatWindup.Drawing windup) =>
        windup.Active && !windup.Accepted && windup.Weapon == null && !windup.Torch;

    private static bool HoldsAxe(ActorState state, ActorRig actor) => actor.ToolShown == Axe &&
        state.Action is ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Brake;

    private static (float At, Frame Grip)[]? Keys(ActorAction action) => action switch {
        ActorAction.Attack => PunchKeys,
        ActorAction.AxeSwing or ActorAction.SteelAxeSwing => ChopKeys,
        ActorAction.AxeSweep or ActorAction.SteelAxeSweep => SweepKeys,
        _ => null
    };

    public void Show(ActorState state, ActorRig actor, LocalCombatWindup.Drawing windup, Vector2 forward,
        CombatReactions.Reaction reaction, bool leftFree, bool axeSelected) {
        var keys = Keys(state.Action);
        bool swinging = keys != null, preparing = Anticipates(windup);
        bool withAxe = preparing ? windup.Axe != null : swinging ? state.Action != ActorAction.Attack : HoldsAxe(state, actor);
        var rest = withAxe ? (axeSelected ? AxeRest : AxeStowed) : FistRest;
        var use = rest;
        if (keys != null && (!preparing || withAxe == (state.Action != ActorAction.Attack))) {
            if (!playing || lastAction != state.Action || lastTime > state.Time)
                handoff = root.Visible && wasAxe == withAxe ? shown : rest;
            use = handoff.Lerp(At(keys, state.Time / ActorAnimation.Duration(state.Action), rest), Mathf.SmoothStep(0, Handoff, state.Time));
        }
        if (preparing) use = use.Lerp(withAxe ? AxeGuard : FistGuard, windup.Weight);
        (shown, wasAxe, playing, lastAction, lastTime) = (use, withAxe, swinging, state.Action, state.Time);
        // A target can be off-centre even while the view is steady. Frame toward the same fixed swing aim.
        var aim = preparing ? windup.Aim : swinging ? ActorAnimation.Forward(state.Yaw) : forward;
        var leftward = BodySide.Out(forward, BodySide.Left);
        float side = aim.Dot(leftward) * (preparing && !swinging ? windup.Weight : 1);
        // The existing hit reaction nudges both grips together. The eyes and swing clock do not recoil.
        float sway = reaction.Direction.Dot(leftward) * reaction.Shape.Sway * reaction.Strength;
        float lean = reaction.Direction.Dot(forward) * reaction.Shape.Lean * reaction.Strength;
        var offset = new Vector3(.095f * side + .04f * sway, .035f * reaction.Shape.Arms * reaction.Strength, .045f * lean);
        use = use with { Right = use.Right + offset, Left = use.Left + offset, Tool = new Basis(Vector3.Up, .24f * side + .08f * sway) * use.Tool };
        var grip = use.Right;
        if (withAxe && leftFree) {
            // Let the pair pull in to the left arm's reach together if looking off-centre would tear the grip apart.
            var supported = grip - use.Tool.Y * GripSpacing;
            grip += left.Reachable(supported) - supported;
        }
        root.Show(); right.Point(grip);
        left.Show(leftFree);
        if (leftFree) left.Point(withAxe ? right.Fist - use.Tool.Y * GripSpacing : use.Left);
        axe.Visible = withAxe;
        if (withAxe) axe.Transform = new Transform3D(use.Tool, right.Fist);
        actor.WorldArmsInEye(leftFree, true);
    }

    public void Hide(ActorRig actor) {
        if (root.Visible) { root.Hide(); playing = false; }
        actor.WorldArmsInEye(false, false);
    }

    private static Frame At((float At, Frame Grip)[] keys, float t, Frame rest) {
        t = Math.Clamp(t, 0, 1);
        int i = 1;
        while (i < keys.Length - 1 && t > keys[i].At) i++;
        var a = keys[i - 1]; var b = keys[i];
        float phase = (t - a.At) / (b.At - a.At);
        // Mostly continuous speed through contact. Only the last few frames settle into the resting grip.
        if (i == keys.Length - 1) return a.Grip.Lerp(rest, 1 - (1 - phase) * (1 - phase));
        return a.Grip.Lerp(b.Grip, phase);
    }

    private static void NoShadow(Node node) {
        if (node is GeometryInstance3D part) part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        for (int i = 0; i < node.GetChildCount(); i++) NoShadow(node.GetChild(i));
    }

    private sealed class Arm {
        private readonly bool left;
        private readonly Node3D shoulder, elbow;
        private readonly Skeleton3D skin;

        public Arm(Node3D root, bool left, Outfit outfit) {
            this.left = left;
            shoulder = ModelKit.Pivot(root, new Vector3(left ? .165f : -.165f, -.375f, .11f));
            shoulder.Name = left ? "LeftArm" : "RightArm";
            elbow = ModelKit.Pivot(shoulder, Vector3.Down * ActorRig.UpperArm);
            elbow.Name = "Elbow";
            skin = HumanShape.Arm(shoulder, ActorRig.UpperArm, left, outfit.Top, outfit.Skin, outfit.Sleeves, HumanShape.Standard);
        }

        public void Show(bool visible) => shoulder.Visible = visible;

        public Vector3 Reachable(Vector3 grip) => shoulder.Position + (grip - shoulder.Position).LimitLength(ActorRig.UpperArm + ActorRig.Forearm - .002f);

        public void Point(Vector3 grip) {
            var (raise, outward, bend, roll) = ArmReach.ArmTo(grip, left, new Vector3(left ? .75f : -.75f, -1, -.2f),
                ActorRig.Palm, shoulder.Position);
            shoulder.RotationDegrees = new Vector3(-raise, 0, left ? outward : -outward);
            shoulder.RotateObjectLocal(Vector3.Up, Mathf.DegToRad(roll));
            elbow.RotationDegrees = new Vector3(-bend, 0, 0);
            skin.SetBonePoseRotation(1, elbow.Quaternion);
        }

        public Vector3 Fist => shoulder.Transform * (elbow.Transform * new Vector3(0, -ActorRig.Forearm, ActorRig.Palm));
    }
}
