using System;
using Godot;

namespace ChopChopMeow;

public enum ActorAction {
    Idle,
    Walk,
    Jog,
    Run,
    Chop,
    Mine,
    SteelChop,
    SteelMine,
    CutGroundedWood,
    Gather,
    Carry,
    Pump,
    Hammer,
    Attack,
    Kindle,
    TorchSwing,
    Sit,
    Perch,
    Mauled,
    Devoured,
    Protest,
    PickUp,
    Pack,
    Craft,
    Grind,
    Dig,
    AxeSwing,
    SteelAxeSwing,
    Knock,
    Brake,
    /// <summary>Tugged back by the waist by a wolf, bent over and stepping back with each tug.</summary>
    Tugged,
    /// <summary>Knocked or yanked off the feet backward by a wolf, falling onto the back.</summary>
    FallBack,
    /// <summary>An axe swept sideways in the air, from behind the left shoulder round the front to the right at chest height; it takes turns with the overhead swing.</summary>
    AxeSweep,
    SteelAxeSweep,
    ClimbLadder,
    PourWater,
    FillVessel,
    PumpWater,
    Rake,
    /// <summary>A bug net brought down on a slant across the front, hoop first.</summary>
    NetSwing,
    /// <summary>Fibres twisted into rope between both hands over a bench; it takes turns with mallet blows.</summary>
    TwistRope,
    CutStoneBricks,
    Glassblow,
    PickStrike,
    ShovelStrike,
    SteelHammerStrike,
    MalletStrike,
    StoneChiselStrike,
    SteelChiselStrike,
    RakeStrike,
    NetStrike,
    BucketStrike,
    /// <summary>Squatting by a charge, striking steel across flint at its fuse.</summary>
    KindleFuse,
    /// <summary>A hop off the tip of a ferry's ramp into the water, or back up onto it.</summary>
    Hop,
    /// <summary>A runner braking to a stand: a short braking step with the weight thrown back.</summary>
    Halt,
    /// <summary>A shotgun's butt driven forward and down from both hands.</summary>
    ShotgunStrike,
    /// <summary>Standing or stepping any way with a shotgun held at the shoulder, or lowered across the body in a sprint.</summary>
    Aim,
    /// <summary>Leaning on a weapon station's press lever to hold it down, and letting it up between shells.</summary>
    PressLever,
    SawLog,
    SawAtStation,
    RepairPipe,
    BackfillPipe
}

/// <summary>
/// Joint angles in degrees for the humanoid rig.
/// Raise lifts an arm forward from hanging (90 is horizontal, 180 overhead), Out swings it sideways (negative crosses the body),
/// and Swing moves a thigh forward while Knee folds the shin back.
/// Turn splays a thigh outward and Roll turns it about its own length, so a bent knee folds the shin sideways across the body.
/// Hips sets the hip height above the ground, as for sitting or running; zero keeps the lower foot on the ground instead.
/// Sway tips the torso sideways over the hips; positive tips it toward the right side.
/// Foot tips the toes down from square to the shin, and negative pulls them up.
/// SplayL and SplayR tip each thigh sideways away from the body, and negative draws that foot in under it.
/// Grip turns an axe, pick, hammer or sign in the right fist about its own length: at 90 a blade that cuts downward at the end of a level arm cuts toward the right.
/// </summary>
public readonly record struct Pose(
    float Lean = 0, float Twist = 0, float Head = 0,
    float RaiseL = 6, float OutL = 7, float ElbowL = 12,
    float RaiseR = 6, float OutR = 7, float ElbowR = 12,
    float SwingL = 0, float KneeL = 0, float SwingR = 0, float KneeR = 0,
    float TurnL = 0, float RollL = 0, float TurnR = 0, float RollR = 0, float Hips = 0, float Sway = 0, float FootL = 0, float FootR = 0, float SplayL = 0, float SplayR = 0, float Grip = 0) {
    /// <summary>How far the hips move forward over the feet, in metres.</summary>
    public float HipShift { get; init; }
    /// <summary>How far each upper arm turns about its length to put the elbow behind a held shaft.</summary>
    public float ArmRollL { get; init; }
    public float ArmRollR { get; init; }

    /// <summary>Blends two poses; set hips blend by how far they sit above or below a standing foot, so a foot on or above the ground in both poses stays there.</summary>
    public static Pose Lerp(Pose a, Pose b, float t) {
        if (t <= 0) return a;
        var blend = new Pose(
            Mathf.Lerp(a.Lean, b.Lean, t), Mathf.Lerp(a.Twist, b.Twist, t), Mathf.Lerp(a.Head, b.Head, t),
            Mathf.Lerp(a.RaiseL, b.RaiseL, t), Mathf.Lerp(a.OutL, b.OutL, t), Mathf.Lerp(a.ElbowL, b.ElbowL, t),
            Mathf.Lerp(a.RaiseR, b.RaiseR, t), Mathf.Lerp(a.OutR, b.OutR, t), Mathf.Lerp(a.ElbowR, b.ElbowR, t),
            Mathf.Lerp(a.SwingL, b.SwingL, t), Mathf.Lerp(a.KneeL, b.KneeL, t), Mathf.Lerp(a.SwingR, b.SwingR, t), Mathf.Lerp(a.KneeR, b.KneeR, t),
            Mathf.Lerp(a.TurnL, b.TurnL, t), Mathf.Lerp(a.RollL, b.RollL, t), Mathf.Lerp(a.TurnR, b.TurnR, t), Mathf.Lerp(a.RollR, b.RollR, t), 0, Mathf.Lerp(a.Sway, b.Sway, t),
            Mathf.Lerp(a.FootL, b.FootL, t), Mathf.Lerp(a.FootR, b.FootR, t), Mathf.Lerp(a.SplayL, b.SplayL, t), Mathf.Lerp(a.SplayR, b.SplayR, t), Mathf.Lerp(a.Grip, b.Grip, t)) {
            HipShift = Mathf.Lerp(a.HipShift, b.HipShift, t),
            ArmRollL = Mathf.Lerp(a.ArmRollL, b.ArmRollL, t),
            ArmRollR = Mathf.Lerp(a.ArmRollR, b.ArmRollR, t)
        };
        return a.Hips == 0 && b.Hips == 0 ? blend : blend with { Hips = blend.Standing + Mathf.Lerp(a.Hips > 0 ? a.Hips - a.Standing : 0, b.Hips > 0 ? b.Hips - b.Standing : 0, t) };
    }

    /// <summary>The hip height above the ground: Hips when set, otherwise standing on the lower foot.</summary>
    public float HipHeight => HipHeightFor(ActorAnimation.Shin);

    /// <summary>The hip height above the ground on legs with this <paramref name="shin"/>: Hips when set, otherwise standing on the lower foot.</summary>
    public float HipHeightFor(float shin) => Hips > 0 ? Hips : StandingFor(shin);

    /// <summary>The left leg's angles, or the right's.</summary>
    internal ActorAnimation.LegAngles Leg(bool left) => left ? new(SwingL, KneeL, FootL) : new(SwingR, KneeR, FootR);

    /// <summary>The pose with the left leg, or the right, at <paramref name="leg"/>'s angles.</summary>
    internal Pose WithLeg(bool left, ActorAnimation.LegAngles leg) =>
        left ? this with { SwingL = leg.Swing, KneeL = leg.Knee, FootL = leg.Foot } : this with { SwingR = leg.Swing, KneeR = leg.Knee, FootR = leg.Foot };

    /// <summary>The pose with both legs at the given angles.</summary>
    internal Pose WithLegs(ActorAnimation.LegAngles left, ActorAnimation.LegAngles right) => WithLeg(true, left).WithLeg(false, right);

    /// <summary>The hip height that puts the lower foot on the ground.</summary>
    private float Standing => StandingFor(ActorAnimation.Shin);

    private float StandingFor(float shin) => Math.Max(ActorAnimation.Reach(SwingL, KneeL, shin), ActorAnimation.Reach(SwingR, KneeR, shin)) + ActorAnimation.Sole;
}

/// <summary>Pure actor animation selection, timing and keyframed poses.</summary>
public static class ActorAnimation {
    /// <summary>Seconds per loop; player action pulses last exactly one loop.</summary>
    public static float Duration(ActorAction action) => action switch {
        ActorAction.Idle => 3,
        ActorAction.Walk or ActorAction.Carry => WalkCycle,
        ActorAction.Jog => Jogging.Cycle,
        ActorAction.Run => Sprinting.Cycle,
        ActorAction.SteelChop or ActorAction.SteelMine or ActorAction.CutGroundedWood or ActorAction.SteelAxeSwing or ActorAction.SteelAxeSweep or ActorAction.NetSwing => .8f,
        ActorAction.Gather => 1.2f,
        ActorAction.Hammer or ActorAction.RepairPipe => .6f,
        ActorAction.Attack => .875f,
        ActorAction.Knock => Doorways.KnockSeconds / Doorways.Knocks,
        ActorAction.Brake => Momentum.BackSeconds + Momentum.TurnSeconds,
        ActorAction.Halt => HaltSeconds,
        ActorAction.Tugged => 2 * DoorTug.TugSeconds / DoorTug.Tugs,
        ActorAction.FallBack => FallBackSeconds,
        ActorAction.Kindle or ActorAction.KindleFuse => World.KindleSeconds,
        ActorAction.TorchSwing => .6f,
        ActorAction.Sit or ActorAction.Perch => 4,
        ActorAction.Mauled => .5f,
        ActorAction.Devoured => 1.4f,
        ActorAction.Protest => 1.6f,
        ActorAction.Pump or ActorAction.PumpWater => WaterPumps.StrokeSeconds,
        ActorAction.PickUp => .9f,
        ActorAction.Pack => 2.4f,
        ActorAction.Craft => 2.4f,
        ActorAction.Grind => 1.8f,
        ActorAction.TwistRope => 1.3f,
        ActorAction.CutStoneBricks => .8f,
        ActorAction.Dig or ActorAction.BackfillPipe => 1.1f,
        ActorAction.Rake => RakeStroke.Seconds,
        ActorAction.SawLog => SawStroke.Seconds,
        ActorAction.SawAtStation => SawingStation.StrokeSeconds,
        ActorAction.Glassblow => 1.45f,
        ActorAction.Hop => Ferries.HopSeconds,
        ActorAction.Aim => 3,
        ActorAction.PressLever => Shotguns.PressSeconds,
        _ => WeaponSwing.Of(action)?.Duration ?? 1
    };

    /// <summary>How far an action's clock moves on: a walk's, jog's or run's by the ground covered, so its planted feet keep their place, and the rest by the time passed.</summary>
    public static float Advance(ActorAction action, float seconds, float metres) =>
        Stride(action) > 0 ? metres / Stride(action) * Duration(action) : seconds;

    /// <summary>
    /// Seconds into a swing at which it lands: the punch at full stretch, the torch crossing in front, the axe at the bottom of
    /// its overhead stroke or as its sweep crosses the front, the net as its hoop crosses straight ahead; zero for anything else.
    /// </summary>
    public static float Contact(ActorAction action) => action switch {
        ActorAction.Attack => .32f * Duration(action),
        ActorAction.TorchSwing => .3f * Duration(action),
        ActorAction.AxeSwing or ActorAction.SteelAxeSwing or ActorAction.AxeSweep or ActorAction.SteelAxeSweep => .5f * Duration(action),
        ActorAction.NetSwing => NetCatch * Duration(action),
        _ => WeaponSwing.Of(action)?.Contact ?? 0
    };

    /// <summary>Seconds left until a swing with <paramref name="remaining"/> seconds still to play lands; zero once it has.</summary>
    public static float UntilContact(ActorAction action, float remaining) =>
        Math.Max(0, (WeaponSwing.Of(action)?.ActiveFrom ?? Contact(action)) - (Duration(action) - remaining));

    /// <summary>
    /// Seconds until the swing reaches the near side of a target at <paramref name="offset"/> from the swinger.
    /// The sideways sweep reaches different bearings at different times. Other swings keep their usual contact time.
    /// </summary>
    internal static float UntilContact(ActorAction action, float remaining,
        Vector2 aim, Vector2 offset, float targetRadius) {
        if (action is not (ActorAction.AxeSweep or ActorAction.SteelAxeSweep)) return UntilContact(action, remaining);
        float duration = Duration(action), elapsed = duration - remaining;
        float early = duration * AxeSweepWindup, late = duration * AxeSweepThrough;
        if (elapsed >= late) return 0;
        float distance = offset.Length();
        if (distance <= targetRadius) return Math.Max(0, early - elapsed);
        float bearing = Mathf.RadToDeg(MathF.Atan2(offset.Dot(BodySide.Out(aim, BodySide.Left)), offset.Dot(aim))
            + MathF.Asin(targetRadius / distance));
        // The rendered blade moves left to right through the stroke, so narrow down when it passes this bearing.
        while (late - early > .001f) {
            float middle = (early + late) * .5f;
            if (Swings.SweepBearing(action, middle) > bearing) early = middle; else late = middle;
        }
        return Math.Max(0, late - elapsed);
    }

    /// <summary>Position within the current loop, from 0 inclusive to 1 exclusive.</summary>
    public static float Phase(ActorAction action, float elapsed) {
        if (!float.IsFinite(elapsed)) return 0;
        float phase = elapsed / Duration(action) % 1;
        return phase < 0 ? phase + 1 : phase;
    }

    /// <summary>The ground direction a body facing <paramref name="yaw"/> faces.</summary>
    public static Vector2 Forward(float yaw) => new(MathF.Sin(yaw), MathF.Cos(yaw));
    /// <summary>Turns world-plane movement into a rig yaw in radians; the rig faces +Z, which is world +Y.</summary>
    public static float Yaw(Vector2 movement, float previous) =>
        movement.LengthSquared() < 0.0001f ? previous : MathF.Atan2(movement.X, movement.Y);

    /// <summary>The tool an action shows in hand, or null for empty hands; the mortar is its pestle in the right hand and its bowl in the left.</summary>
    public static string? Tool(ActorAction action) => action switch {
        ActorAction.Chop or ActorAction.SteelChop or ActorAction.CutGroundedWood or ActorAction.AxeSwing or ActorAction.SteelAxeSwing or ActorAction.AxeSweep or ActorAction.SteelAxeSweep => "steel_axe",
        ActorAction.Mine or ActorAction.SteelMine => "steel_pick",
        ActorAction.Hammer or ActorAction.RepairPipe => "hammer",
        ActorAction.CutStoneBricks => "steel_chisel",
        ActorAction.Protest => "protest_sign",
        ActorAction.Grind => "mortar",
        ActorAction.Dig or ActorAction.BackfillPipe => "steel_shovel",
        ActorAction.Rake => "rake",
        ActorAction.SawLog => HandheldSaw.Item,
        ActorAction.NetSwing => "bug_net",
        _ => WeaponSwing.Of(action)?.Item
    };

    // Standing to work with the left boot ahead and the right behind (StanceFeet), and squatting low on the balls of both feet (SquatFeet).
    // A pose done in place gives only its hip height: OnFeet bends the legs to keep both boots where they stand.
    private static readonly Pose Stance = new(Hips: .805f);
    private static readonly Pose Crouch = new(Lean: 38, Head: 18, Hips: .49f);

    // Each action's key poses are made once: every worker and player is posed every frame, and a list made per call is garbage.
    // The free chop rises to the top of its stroke, with no dip behind the shoulders before the descent.
    private const float AxeSwingLift = .30f, AxeSwingCrest = .395f, AxeSwingApproach = .46f;
    private static readonly Pose AxeSwingReady = Stance with { Lean = 6, RaiseL = 50, OutL = -24, ElbowL = 35, RaiseR = 55, OutR = -16, ElbowR = 25 };
    private static readonly (float At, Pose Pose)[] AxeSwingKeys = {
        (0, AxeSwingReady),
        (.3f, AxeSwingReady with { Lean = -8, Twist = 24, RaiseL = 150, OutL = -26, ElbowL = 60, RaiseR = 168, OutR = -10, ElbowR = 45 }),
        (AxeSwingStrike, AxeSwingReady with { Lean = 18, Twist = -12, RaiseL = 80, OutL = -26, ElbowL = 14, RaiseR = 86, OutR = -12, ElbowR = 4 }),
        (.66f, AxeSwingReady with { Lean = 20, Twist = -14, RaiseL = 76, OutL = -26, ElbowL = 14, RaiseR = 80, OutR = -12, ElbowR = 6 }),
    };
    private static readonly Pose AxeSwingRaised = Keys(AxeSwingCrest, AxeSwingKeys, AxeSwingStop);

    /// <summary>Lifts to the crest and accelerates into the part of the stroke that can hit.</summary>
    private static Pose AxeSwingPose(float phase) {
        if (phase < AxeSwingLift) return Pose.Lerp(AxeSwingReady, AxeSwingRaised, Mathf.SmoothStep(0, AxeSwingLift, phase));
        if (phase < AxeSwingApproach) {
            // Enter the strike curve at its own speed, with no pause or change to the pose at contact.
            float t = (phase - AxeSwingLift) / (AxeSwingApproach - AxeSwingLift);
            float speed = (AxeSwingApproach - AxeSwingLift) / (AxeSwingApproach - AxeSwingCrest);
            phase = Mathf.Lerp(AxeSwingCrest, AxeSwingApproach, t * t * (3 - speed + (speed - 2) * t));
        }
        return Keys(phase, AxeSwingKeys, AxeSwingStop);
    }

    // Felling: the axe is wound round to the left at shoulder height, then swung across, almost level, into the trunk's flank.
    // The shoulders turn through the stroke and the grip turns the blade to cut sideways.
    private static readonly Pose ChopReady = TwoHanded(Stance with { Lean = 6, Twist = 14, RaiseR = 42, OutR = -30, ElbowR = 40, Grip = 35 });
    private static readonly (float At, Pose Pose)[] ChopKeys = {
        (0, ChopReady),
        (.34f, TwoHanded(Stance with { Twist = 48, Sway = -4, RaiseR = 66, OutR = -62, ElbowR = 30, Grip = 75 })),
        (ChopStrike, TwoHanded(Stance with { Lean = 19, Twist = -14, Sway = 2, RaiseR = 77, OutR = -39, ElbowR = 28, Grip = 90, Hips = .796f })),
        (.66f, TwoHanded(Stance with { Lean = 20, Twist = -16, Sway = 2, RaiseR = 74, OutR = -40, ElbowR = 30, Grip = 90, Hips = .796f })),
    };
    // An axe swept sideways in the air: wound far round behind the left shoulder with the arms out level, then swung wide
    // across the front at chest height and on round to the right in one stroke, the shoulders turning all the way with it.
    internal const float AxeSweepWindup = .34f, AxeSweepThrough = .6f;
    private static readonly Pose SweepReady = TwoHanded(Stance with { Lean = 4, Twist = 20, RaiseR = 60, OutR = -35, ElbowR = 35, Grip = 60 });
    private static readonly (float At, Pose Pose)[] SweepKeys = {
        (0, SweepReady),
        (AxeSweepWindup, TwoHanded(Stance with { Lean = -2, Twist = 75, Sway = -5, RaiseR = 70, OutR = -72, ElbowR = 18, Grip = 85 })),
        (AxeSweepThrough, TwoHanded(Stance with { Lean = 4, Twist = -60, Sway = 4, RaiseR = 78, OutR = -15, ElbowR = 10, Grip = 90, Hips = .799f })),
        (.74f, TwoHanded(Stance with { Lean = 4, Twist = -55, Sway = 3, RaiseR = 76, OutR = -18, ElbowR = 16, Grip = 90, Hips = .801f })),
    };
    // A bug net swung in the air in the right hand: taken up and back to the right of a trunk turned that way, the left
    // arm out ahead for balance, then brought down across the front on a slant to the ground at the left, the weight
    // going onto the front foot and the left arm drawn back, and carried back to the front.
    // The wrist turns the hoop's mouth to lead the stroke, and turns it over at the end to close the bag.
    private static readonly Pose NetReady = Stance with { Lean = 4, Twist = -8, RaiseR = 47, OutR = -12, ElbowR = 63, RaiseL = 18, OutL = 8, ElbowL = 35 };
    private static readonly (float At, Pose Pose)[] NetKeys = {
        (0, NetReady),
        (.1f, Stance with { Twist = -30, RaiseR = 48, OutR = 76, ElbowR = 82, RaiseL = 45, OutL = 28, ElbowL = 28, Grip = -45 }),
        (.22f, Stance with { Lean = -5, Twist = -55, RaiseR = 76, OutR = 85, ElbowR = 67, RaiseL = 65, OutL = 45, ElbowL = 15, Grip = -90 }),
        (.32f, Stance with { Twist = -42, RaiseR = 50, OutR = 85, ElbowR = 69, RaiseL = 60, OutL = 40, ElbowL = 20, Grip = -105 }),
        (NetReaches, Stance with { Lean = 5, Twist = -22, RaiseR = 53, OutR = 37, ElbowR = 69, RaiseL = 46, OutL = 30, ElbowL = 38, Grip = -85, Hips = .803f }),
        (NetCatch, Stance with { Lean = 10, RaiseR = 64, OutR = -10, ElbowR = 45, RaiseL = 28, OutL = 22, ElbowL = 58, Grip = -65, Hips = .8f }),
        (NetPasses, Stance with { Lean = 16, Twist = 26, RaiseR = 36, OutR = -46, ElbowR = 51, RaiseL = 8, OutL = 24, ElbowL = 55, Grip = -35, Hips = .79f }),
        (.7f, Stance with { Lean = 22, Twist = 44, RaiseR = 51, OutR = -45, ElbowR = 14, RaiseL = -14, OutL = 30, ElbowL = 42, Grip = -15, Hips = .78f }),
        (.78f, Stance with { Lean = 24, Twist = 52, RaiseR = 54, OutR = -47, ElbowR = 4, RaiseL = -20, OutL = 34, ElbowL = 36, Grip = -20, Hips = .775f }),
        (.9f, Stance with { Lean = 10, Twist = 15, RaiseR = 43, OutR = -37, ElbowR = 47, RaiseL = 8, OutL = 16, ElbowL = 40, Grip = 70, Hips = .795f }),
        (1, NetReady),
    };
    private static readonly Pose MineGuard = Stance with { Lean = 8, RaiseL = 45, OutL = -24, ElbowL = 40, RaiseR = 50, OutR = -14, ElbowR = 30 };
    /// <summary>
    /// The shares of a loop at which a felling axe bites the trunk, a pickaxe the rock and a hammer its work, and at which an axe swung overhead in the air is brought up short.
    /// The stroke arrives there at its full speed and stops.
    /// </summary>
    private const float ChopStrike = .52f, MineStrike = .55f, HammerStrike = .5f, AxeSwingStrike = .52f;
    /// <summary>
    /// The shares of a bug net's swing at which the hoop comes down to the height a firebug flies at, crosses straight
    /// ahead at that height, and goes below it.
    /// </summary>
    public const float NetReaches = .4f, NetCatch = .5f, NetPasses = .6f;
    /// <summary>Which of its keys an axe swung overhead in the air is brought up short at.</summary>
    private const int AxeSwingStop = 2;

    /// <summary>Seconds a player knocked or yanked off their feet backward takes to land on their back and lie there under the wolf.</summary>
    public const float FallBackSeconds = Knockdown.Seconds;

    // Knocked or yanked back off the feet: the trunk is jerked upright and back, the head snaps forward, the arms fling up
    // for the door and the front foot slips out ahead; the knees fold as the body drops onto its seat and back, the arms thrown
    // wide at the landing, and then it lies fighting the wolf as Mauled has it. The rig tips back as FallBackView.FallBack has it.
    private static readonly (float At, Pose Pose)[] FallBackKeys = {
        (0, new Pose(Lean: 12, Head: -10, RaiseL: 80, OutL: 14, ElbowL: 30, RaiseR: 85, OutR: 12, ElbowR: 26, SwingL: 6, KneeL: 16, SwingR: 6, KneeR: 16, SplayL: 3, SplayR: 3)),
        (.18f, new Pose(Lean: -8, Head: 26, RaiseL: 140, OutL: 20, ElbowL: 30, RaiseR: 128, OutR: 24, ElbowR: 40, SwingL: 38, KneeL: 8, FootL: -20, SwingR: 4, KneeR: 34, SplayL: 5, SplayR: 5)),
        (.45f, new Pose(Lean: -14, Head: 32, RaiseL: 125, OutL: 34, ElbowL: 40, RaiseR: 105, OutR: 38, ElbowR: 48, SwingL: 70, KneeL: 42, FootL: -10, SwingR: 58, KneeR: 70, SplayL: 6, SplayR: 6)),
        (.7f, new Pose(Lean: 0, Head: 18, RaiseL: 150, OutL: 46, ElbowL: 34, RaiseR: 145, OutR: 50, ElbowR: 30, SwingL: 26, KneeL: 40, SwingR: 20, KneeR: 48, SplayL: 6, SplayR: 6)),
        (.999f, new Pose(Head: -26, RaiseL: 128, OutL: -8, ElbowL: 55, RaiseR: 128, OutR: -8, ElbowR: 55, SwingL: 10, KneeL: 22, SwingR: 10, KneeR: 22)),
    };
    private static readonly (float At, Pose Pose)[] MineKeys = {
        (0, MineGuard),
        (.28f, MineGuard with { Lean = -6, RaiseL = 160, OutL = -24, ElbowL = 50, RaiseR = 175, OutR = -10, ElbowR = 35 }),
        (MineStrike, MineGuard with { Lean = 32, Head = 10, RaiseL = 34, OutL = -26, ElbowL = 10, RaiseR = 36, OutR = -12, ElbowR = 0, Hips = .79f }),
        (.68f, MineGuard with { Lean = 30, Head = 10, RaiseL = 32, OutL = -26, ElbowL = 12, RaiseR = 34, OutR = -12, ElbowR = 2, Hips = .793f }),
    };
    // With the face just ahead, the miner pulls the pick back up before the next step.
    private static readonly (float At, Pose Pose)[] TunnelPickKeys = {
        (0, TwoHanded(MineGuard with { Lean = 0, RaiseR = 85, OutR = -12, ElbowR = 125 })),
        (.28f, TwoHanded(MineGuard with { Lean = -4, RaiseR = 125, ElbowR = 125, OutR = -17, Hips = .72f })),
        MineKeys[2], MineKeys[3],
    };
    // Reach with one hand, close it on the find and pull it in while the other hand reaches.
    private static readonly (float At, Pose Pose)[] GatherKeys = {
        (0, Crouch with { RaiseR = 66, ElbowR = 6, OutR = -6, RaiseL = 24, ElbowL = 70 }),
        (.22f, Crouch with { Lean = 44, RaiseR = 50, ElbowR = 34, OutR = -10, RaiseL = 30, ElbowL = 60 }),
        (.5f, Crouch with { RaiseL = 66, ElbowL = 6, OutL = -6, RaiseR = 24, ElbowR = 70 }),
        (.72f, Crouch with { Lean = 44, RaiseL = 50, ElbowL = 34, OutL = -10, RaiseR = 30, ElbowR = 60 }),
    };
    // The gathering crouch once: drop down, reach, close the hand on the piece and stand with it held up to stow.
    private static readonly (float At, Pose Pose)[] PickUpKeys = {
        (0, new Pose()),
        (.32f, Crouch with { Lean = 44, RaiseR = 64, ElbowR = 8, OutR = -6, RaiseL = 26, ElbowL = 60 }),
        (.48f, Crouch with { Lean = 42, RaiseR = 52, ElbowR = 40, OutR = -10, RaiseL = 26, ElbowL = 60 }),
        (.78f, new Pose(Lean: 4, Head: 8, RaiseR: 36, OutR: -14, ElbowR: 105)),
    };
    // A quick shove down on the lever, a short hold, then a slower lift as the bellows refill.
    private static readonly Pose PumpLever = Stance with { Lean = 16, RaiseL = 78, OutL = -12, ElbowL = 42, RaiseR = 78, OutR = -12, ElbowR = 42 };
    private static readonly Pose PumpPressed = PumpLever with { Lean = 32, RaiseL = 44, ElbowL = 6, RaiseR = 44, ElbowR = 6, Hips = .787f };
    private static readonly (float At, Pose Pose)[] PumpKeys = { (0, PumpLever), (.35f, PumpPressed), (.5f, PumpPressed with { Lean = 30, Hips = .792f }) };
    /// <summary>The glass bellows operator shifts weight over planted feet to keep the raised handle within reach.</summary>
    internal static Pose GlassBellows(Pose pose, float pressed, float weight) =>
        Pose.Lerp(pose, OnFeet(pose with {
            Lean = Mathf.Lerp(31, 23, pressed),
            Hips = Mathf.Lerp(.805f, .755f, pressed),
            HipShift = Mathf.Lerp(.065f, .035f, pressed),
            Head = Mathf.Lerp(10, 18, pressed)
        }, StanceFeet), weight);

    /// <summary>
    /// How far down a weapon station's press lever is held for a share of a shell's pressing: brought down as it
    /// starts, held, and let up as the shell is done.
    /// </summary>
    internal static float LeverPressed(float share) => Mathf.SmoothStep(0, .16f, share) * (1 - Mathf.SmoothStep(.84f, 1, share));

    /// <summary>Whoever holds the press lever leans their weight onto it over planted feet, further the lower it is.</summary>
    internal static Pose LeverPress(Pose pose, float pressed, float weight) =>
        Pose.Lerp(pose, OnFeet(pose with {
            Lean = Mathf.Lerp(13, 31, pressed),
            Hips = Mathf.Lerp(.8f, .745f, pressed),
            HipShift = Mathf.Lerp(.07f, .15f, pressed),
            Head = Mathf.Lerp(8, 22, pressed)
        }, StanceFeet), weight);

    /// <summary>How high the hips stand in the aiming stance, knees bent.</summary>
    internal const float AimHips = .785f;
    private static readonly Pose AimStance = new(Lean: 7, Twist: -28, Head: 4, RaiseL: 72, OutL: -34, ElbowL: 38, RaiseR: 48, OutR: 8, ElbowR: 104, Hips: AimHips);

    // The operator braces before the lever moves, drives it down with their weight, then straightens as it comes back.
    internal const float WaterPumpBottom = .38f;
    internal static float WaterPumpPress(float time) {
        float phase = Phase(ActorAction.PumpWater, time);
        return Mathf.SmoothStep(.105f, WaterPumpBottom, phase) * (1 - Mathf.SmoothStep(.48f, .96f, phase));
    }

    private static Pose PumpWater(float phase) {
        float drop = Mathf.SmoothStep(.067f, WaterPumpBottom, phase) * (1 - Mathf.SmoothStep(.44f, .94f, phase));
        float brace = Mathf.SmoothStep(0, .11f, phase) * (1 - Mathf.SmoothStep(.13f, .28f, phase));
        float look = Mathf.SmoothStep(.05f, .23f, phase) * (1 - Mathf.SmoothStep(.55f, .91f, phase));
        return new Pose(Lean: 9 + 43 * drop + 3 * brace, Twist: -3 * drop, Head: 4 + 11 * look - 4 * drop,
            RaiseL: 80 - 46 * drop, OutL: -9 + 13 * drop, ElbowL: 55 - 32 * drop,
            RaiseR: 80 - 46 * drop, OutR: -9 + 13 * drop, ElbowR: 55 - 32 * drop,
            Hips: .788f - .146f * drop - .016f * brace, Sway: 4 * drop) { HipShift = .155f * drop - .012f * brace };
    }

    private static readonly Pose HammerHold = Stance with { Lean = 15, RaiseL = 48, OutL = -16, ElbowL = 52, RaiseR = 70, OutR = -8, ElbowR = 50 };
    private static readonly (float At, Pose Pose)[] HammerKeys = {
        (0, HammerHold),
        (.22f, HammerHold with { Lean = 8, RaiseR = 120, ElbowR = 105 }),
        (HammerStrike, HammerHold with { Lean = 18, RaiseR = 58, ElbowR = 22 }),
        (.7f, HammerHold with { Lean = 18, RaiseR = 60, ElbowR = 24 }),
    };
    private static readonly Pose PipeHammerHold = Crouch with { Hips = .36f, Lean = 34, Head = 29, RaiseL = 36, OutL = 12, ElbowL = 28, RaiseR = 53, OutR = -6, ElbowR = 46 };
    private static readonly (float At, Pose Pose)[] PipeHammerKeys = {
        (0, PipeHammerHold),
        (.23f, PipeHammerHold with { Lean = 27, RaiseR = 88, ElbowR = 77 }),
        (HammerStrike, PipeHammerHold with { Lean = 47, RaiseR = 38, ElbowR = 12 }),
        (.71f, PipeHammerHold with { Lean = 43, RaiseR = 39, ElbowR = 18 }),
    };
    private static readonly Pose BrickHold = Stance with { Lean = 19, Head = 20, RaiseL = 50, OutL = -12, ElbowL = 48, RaiseR = 68, OutR = -10, ElbowR = 55 };
    private static readonly (float At, Pose Pose)[] BrickKeys = {
        (0, BrickHold),
        (.27f, BrickHold with { Lean = 17, RaiseR = 80, ElbowR = 74 }),
        (.52f, BrickHold with { Lean = 24, RaiseR = 58, ElbowR = 42 }),
        (.69f, BrickHold with { Lean = 22, RaiseR = 62, ElbowR = 49 }),
    };
    // Both hands rummage in the heap of goods, lift a piece across, and settle it into the crate on the other side.
    private static readonly Pose PackTable = Stance with { Lean = 8, Head = 20, RaiseL = 50, OutL = -14, ElbowL = 46, RaiseR = 50, OutR = -14, ElbowR = 46 };
    private static readonly Pose PackHeap = PackTable with { Twist = -20, Sway = -3, RaiseL = 46, OutL = -22, ElbowL = 40, RaiseR = 56, OutR = -2, ElbowR = 50 };
    private static readonly Pose PackCrate = PackTable with { Twist = 20, Sway = 3, RaiseL = 56, OutL = -2, ElbowL = 50, RaiseR = 46, OutR = -22, ElbowR = 40 };
    private static readonly (float At, Pose Pose)[] PackKeys = {
        (0, PackHeap),
        (.12f, PackHeap with { RaiseL = 40, ElbowL = 52, RaiseR = 62, ElbowR = 38 }),
        (.24f, PackHeap with { RaiseL = 50, ElbowL = 34, RaiseR = 52, ElbowR = 58 }),
        (.36f, PackHeap),
        (.5f, PackTable with { Lean = 4, RaiseL = 70, ElbowL = 84, RaiseR = 70, ElbowR = 84 }),
        (.62f, PackCrate with { Lean = 14, RaiseL = 50, ElbowL = 30, RaiseR = 46, ElbowR = 28 }),
        (.74f, PackCrate with { Lean = 14, RaiseL = 56, ElbowL = 44, RaiseR = 42, ElbowR = 36 }),
        (.86f, PackCrate),
        (.94f, PackTable with { Lean = 6, RaiseL = 62, ElbowL = 70, RaiseR = 62, ElbowR = 70 }),
    };
    private static readonly Pose Fists = Stance with { Twist = 10, RaiseL = 48, OutL = -14, ElbowL = 112, RaiseR = 44, OutR = -14, ElbowR = 115 };
    // The fist is drawn back as the shoulders wind up, then thrown out straight.
    private static readonly (float At, Pose Pose)[] AttackKeys = {
        (0, Fists),
        (.18f, Fists with { Twist = 18, RaiseR = 40, OutR = -8, ElbowR = 128 }),
        (.32f, Fists with { Lean = 10, Twist = -26, RaiseR = 90, OutR = -8, ElbowR = 0 }),
        (.5f, Fists with { Lean = 8, Twist = -20, RaiseR = 86, OutR = -8, ElbowR = 6 }),
    };
    // A wide forehand sweep of the torch arm across the body, bent over at the waist with the knees giving, so the flame
    // passes low enough to reach a wolf.
    private static readonly Pose TorchUp = Stance with { RaiseL = 30, OutL = 4, ElbowL = 60, RaiseR = 20, OutR = 10, ElbowR = 30 };
    private static readonly Pose TorchLow = TorchUp with { Hips = .75f, Head = -20 };
    private static readonly (float At, Pose Pose)[] TorchSwingKeys = {
        (0, TorchUp),
        (.2f, TorchLow with { Twist = 22, Lean = 34, RaiseL = 46, OutL = 50, ElbowL = 24 }),
        (.45f, TorchLow with { Twist = -24, Lean = 50, RaiseL = 58, OutL = -34, ElbowL = 8 }),
        (.65f, TorchLow with { Twist = -16, Lean = 40, RaiseL = 52, OutL = -26, ElbowL = 18 }),
    };
    // Cross-legged on the ground with hands on the knees, or on a rock with knees up and forearms on them.
    // Now and then a bite goes up to the mouth.
    private static readonly Pose SitRest = new(Lean: 6, Head: 2, RaiseL: 30, OutL: 22, ElbowL: 34, RaiseR: 30, OutR: 22, ElbowR: 34,
        SwingL: 86, KneeL: 150, TurnL: 40, RollL: 90, SwingR: 82, KneeR: 150, TurnR: 40, RollR: 90, Hips: .15f);
    private static readonly Pose PerchRest = new(Lean: -6, Head: 4, RaiseL: 52, OutL: -10, ElbowL: 48, RaiseR: 52, OutR: -10, ElbowR: 48, Hips: .315f);
    private static readonly (float At, Pose Pose)[] SitKeys = Eating(SitRest), PerchKeys = Eating(PerchRest);
    private static (float At, Pose Pose)[] Eating(Pose seated) {
        var bite = seated with { Head = seated.Head + 6, Lean = seated.Lean + 6, RaiseR = 40, OutR = -24, ElbowR = 140 };
        return new[] { (0, seated), (.55f, seated), (.68f, bite), (.8f, bite), (.92f, seated) };
    }

    // The trunk leans this many degrees over the mortar's bowl, which the left fist holds this far from the hips in the trunk's own frame.
    private const float GrindLean = 8;
    private static readonly Vector3 BowlHand = new(0, .2f, .4f);
    /// <summary>
    /// How far above the left fist the mortar's bowl stands, how far up from its foot the right fist grips the pestle, and the degrees the pestle leans toward that hand.
    /// </summary>
    public const float BowlOverFist = .04f, PestleGrip = .16f, PestleLean = 25;
    // The pestle hand circles this far out, which swings the pestle's foot about half as far again round the bowl's floor, and lifts this high to pound.
    private const float GrindCircle = .02f, PoundLift = .06f;
    /// <summary>Grinding with the pestle's foot resting in the middle of the bowl's floor; the rig turns the bowl level and the pestle onto its lean in this pose.</summary>
    public static readonly Pose GrindRest = Grinding(Vector2.Zero, 0);

    /// <summary>
    /// Standing with the mortar in hand: the left fist holds the bowl out in front and the right holds the pestle in it.
    /// The pestle hand is <paramref name="aside"/>, in metres to the left and ahead, and <paramref name="lift"/> above where it rests the pestle's foot in the middle of the bowl's floor.
    /// </summary>
    private static Pose Grinding(Vector2 aside, float lift) {
        float tilt = Mathf.DegToRad(PestleLean);
        // Measured upright, then turned into the leaning trunk's frame.
        var toFist = new Vector3(aside.X - PestleGrip * MathF.Sin(tilt), BowlOverFist + CookShape.BowlFloor + lift + PestleGrip * MathF.Cos(tilt), aside.Y);
        var bowl = ArmReach.ArmTo(BowlHand, left: true, ActorRig.Palm);
        var pestle = ArmReach.ArmTo(BowlHand + toFist.Rotated(Vector3.Right, -Mathf.DegToRad(GrindLean)), left: false, ActorRig.Palm);
        return Stance with { Lean = GrindLean, RaiseL = bowl.Raise, OutL = bowl.Out, ElbowL = bowl.Elbow, RaiseR = pestle.Raise, OutR = pestle.Out, ElbowR = pestle.Elbow };
    }

    /// <summary>How far past the right fist, along the handle it holds, the left fist grips in a two-handed swing, in metres.</summary>
    private const float SecondGrip = .06f;
    /// <summary>
    /// A pose with the left fist on the handle of what the right fist holds, just past the right fist.
    /// A handle out of the left arm's reach gets the arm stretched toward it.
    /// </summary>
    internal static Pose TwoHanded(Pose pose) {
        var (raise, outward, elbow) = ArmReach.ArmTo(ArmReach.PastFist(pose, false, SecondGrip), left: true);
        return pose with { RaiseL = raise, OutL = outward, ElbowL = elbow };
    }

    // ---------- Digging ----------

    /// <summary>From the top of a shovel's handle, which the right fist holds: how far down the shaft the left fist grips it, and how far it is to the blade's tip, in metres.</summary>
    public const float ShovelGrip = .25f, ShovelLength = .95f;
    /// <summary>The shares of a dig's loop at which the blade goes into the ground and at which the soil leaves it.</summary>
    public const float DigStrike = .22f, DigToss = .76f;
    // The front boot's heel and the back boot's toe stay this far ahead of the hips for the whole dig, so neither foot slides.
    private const float DigFrontHeel = .12f, DigBackToe = -.15f;

    /// <summary>
    /// A moment of a dig: the trunk's lean and turn in degrees and the height of the hips, where the blade's tip is from the spot under the hips, in metres to the left, up and ahead,
    /// and how far the shaft leans from straight down toward ahead, <paramref name="Pitch"/>, turned to the left by <paramref name="Yaw"/>, in degrees.
    /// <paramref name="Aim"/> is how much of a turn and reach toward the blade's spot the moment takes, from 0 to 1.
    /// </summary>
    internal readonly record struct DigKey(
        float At, float Lean, float Twist, float Hips, Vector3 Tip, float Pitch, float Yaw, float Aim);

    // The blade is driven into the ground ahead, the weight goes onto it, the handle is pushed down to lever the load out, and the load is heaved up and thrown aside to the left.
    // The handle stays ahead of the right side of the chest and below the shoulders, with the shaft crossing toward the left hand out in front:
    // held at the middle of the chest the right arm folds into the torso, and held higher the handle is in front of the face.
    // The blade goes in short of where a digger stands from a stump or a bush, so it enters the ground at its foot.
    // Each key takes all of a turn and reach toward the blade's spot while the blade goes in and levers, less as it
    // heaves, and none as it throws.
    private static readonly DigKey[] DigKeys = {
        new(0, 10, 0, .74f, new(.15f, .3f, .73f), 30, 41, 1),
        new(DigStrike, 54, 0, .7f, new(.1f, -.08f, .78f), 26, 43, 1),
        new(.32f, 58, 0, .65f, new(.1f, -.13f, .8f), 28, 43, 1),
        new(.55f, 45, 0, .684f, new(.12f, .09f, .94f), 40, 33, 1),
        new(.64f, 34, 9, .627f, new(.4f, .26f, 1.01f), 52, 44, .6f),
        new(.72f, 33, 24, .671f, new(.52f, .33f, .98f), 52, 45, .3f),
        new(.82f, 26, 22, .769f, new(.79f, .65f, .79f), 72, 70, 0),
        new(.92f, 7, 10, .71f, new(.34f, .46f, .87f), 48, 42, .5f),
    };
    // Of a reach further out to the blade's spot, the share the hands take; the shaft leans the rest of the way.
    private const float DigHandsAhead = .3f;
    // The least and most a dug shaft leans from straight down, and the most the trunk leans to keep the hands on it, in degrees.
    private const float DigPitchLeast = 5, DigPitchMost = 70, DigLeanMost = 75;
    // How far a hand reaches from its shoulder holding the shaft, short of the arm's full length.
    private const float DigArm = .53f;

    /// <summary>
    /// A dig key turned and reached out so the blade goes in its <see cref="DigKey.Aim"/> of the way from where it is
    /// keyed to go in to <paramref name="spot"/>, metres to the left and ahead of the hips.
    /// The trunk, the hands and the shaft turn toward the spot; the hands go part of the way further out and the shaft runs from
    /// them to the blade, leaning further out or standing straighter as that takes, within how far a dug shaft leans.
    /// </summary>
    private static DigKey Aimed(DigKey key, Vector2 spot) {
        var keyed = new Vector2(DigKeys[1].Tip.X, DigKeys[1].Tip.Z);
        float share = key.Aim;
        if (share == 0 || spot == keyed) return key;
        // Bearings are measured as a body turns, toward the left from straight ahead.
        float turn = Mathf.AngleDifference(Yaw(keyed, 0), Yaw(spot, 0)) * share;
        float further = (spot.Length() - keyed.Length()) * share;
        float pitch = Mathf.DegToRad(key.Pitch), yaw = Mathf.DegToRad(key.Yaw) + turn;
        var tip = new Vector2(key.Tip.X, key.Tip.Z).Rotated(-turn);
        var outward = tip.Normalized();
        // Where the hands hold the top of the shaft, seen from above, and the blade's tip, both taken further out.
        var hands = tip - Forward(yaw) * (MathF.Sin(pitch) * ShovelLength) + outward * (further * DigHandsAhead);
        tip += outward * further;
        var reach = tip - hands;
        float least = MathF.Sin(Mathf.DegToRad(DigPitchLeast)) * ShovelLength, most = MathF.Sin(Mathf.DegToRad(DigPitchMost)) * ShovelLength;
        if (reach.Length() < least) reach = (reach == Vector2.Zero ? outward : reach.Normalized()) * least;
        if (reach.Length() > most) reach = reach.Normalized() * most;
        return key with {
            Twist = key.Twist + Mathf.RadToDeg(turn),
            Tip = new Vector3(tip.X, key.Tip.Y, tip.Y),
            Pitch = Mathf.RadToDeg(MathF.Asin(reach.Length() / ShovelLength)),
            Yaw = Mathf.RadToDeg(MathF.Atan2(reach.X, reach.Y))
        };
    }

    /// <summary>
    /// Digging with a shovel in both hands, the right on top of the handle and the left down the shaft.
    /// Both arms are solved from where the handle has to be for the blade's tip to be where the dig takes it, and the rig lays the shaft through both fists.
    /// The front foot stays flat and the back one on its toe, the heel lifting as the hips come down.
    /// </summary>
    /// <param name="keys">The dig's keys, as keyed or turned and reached out to where the blade goes in.</param>
    private static Pose Dig(float p, ReadOnlySpan<DigKey> keys, bool turnsToThrow = false) {
        int from = keys.Length - 1;
        while (from > 0 && p < keys[from].At) from--;
        int to = (from + 1) % keys.Length;
        var (a, b) = (keys[from], keys[to]);
        float t = Mathf.SmoothStep(0, 1, (p - a.At) / ((from + 1 < keys.Length ? b.At : 1) - a.At));
        float lean = Mathf.Lerp(a.Lean, b.Lean, t), twist = Mathf.Lerp(a.Twist, b.Twist, t), height = Mathf.Lerp(a.Hips, b.Hips, t);
        float pitch = Mathf.DegToRad(Mathf.Lerp(a.Pitch, b.Pitch, t)), yaw = Mathf.DegToRad(Mathf.Lerp(a.Yaw, b.Yaw, t));
        var along = new Vector3(MathF.Sin(pitch) * MathF.Sin(yaw), -MathF.Cos(pitch), MathF.Sin(pitch) * MathF.Cos(yaw));
        var top = a.Tip.Lerp(b.Tip, t) - along * ShovelLength;
        var front = OnHeel(DigFrontHeel, height, 0);
        var back = OnToe(DigBackToe, height, Mathf.DegToRad(8 + (.78f - height) * 200));
        var hips = new Vector3(0, height, 0);
        // Both hands' holds, measured from the ground under the hips and turned with the trunk, then leaned with it.
        var topTurned = (top - hips).Rotated(Vector3.Up, -Mathf.DegToRad(twist));
        var gripTurned = (top + along * ShovelGrip - hips).Rotated(Vector3.Up, -Mathf.DegToRad(twist));
        static Vector3 Leaned(Vector3 turned, float bent) => turned.Rotated(Vector3.Right, -Mathf.DegToRad(bent));
        // A blade sent further out than the hands reach from this lean bends the trunk further, just far enough for both to hold the shaft.
        float Short(float bent) => Math.Max(Leaned(topTurned, bent).DistanceTo(HumanShape.Standard.Shoulder(false)),
            Leaned(gripTurned, bent).DistanceTo(HumanShape.Standard.Shoulder(true))) - DigArm;
        if (!turnsToThrow && Short(lean) > 0) {
            float within = DigLeanMost, beyond = lean;
            if (Short(within) < 0)
                for (int i = 0; i < 16; i++) {
                    float mid = (within + beyond) / 2;
                    if (Short(mid) > 0) beyond = mid; else within = mid;
                }
            lean = within;
        }
        if (turnsToThrow) {
            var upper = ArmReach.ArmTo(Leaned(topTurned, lean), false, new Vector3(-1, -.8f, .2f), ActorRig.Palm);
            var lower = ArmReach.ArmTo(Leaned(gripTurned, lean), true, new Vector3(1, -.8f, .2f), ActorRig.Palm);
            return new Pose(Lean: lean, Twist: twist, Head: 14 + lean * .3f, Hips: height,
                RaiseL: lower.Raise, OutL: lower.Out, ElbowL: lower.Elbow,
                RaiseR: upper.Raise, OutR: upper.Out, ElbowR: upper.Elbow) {
                ArmRollL = lower.Roll,
                ArmRollR = upper.Roll
            }.WithLegs(front, back);
        }
        var right = ArmReach.ArmTo(Leaned(topTurned, lean), left: false, ActorRig.Palm);
        var left = ArmReach.ArmTo(Leaned(gripTurned, lean), left: true, ActorRig.Palm);
        return new Pose(Lean: lean, Twist: twist, Head: 14 + lean * .3f, Hips: height,
            RaiseL: left.Raise, OutL: left.Out, ElbowL: left.Elbow,
            RaiseR: right.Raise, OutR: right.Out, ElbowR: right.Elbow).WithLegs(front, back);
    }

    /// <summary>A rubble scoop with a turn over the hip to empty the shovel behind the worker.</summary>
    internal static Pose TunnelScoop(float phase, Vector3 contact, float side) {
        contact = contact with { X = Math.Clamp(contact.X, -.16f, .16f), Z = Math.Clamp(contact.Z, .69f, 1.06f) };
        ReadOnlySpan<DigKey> scoop = [
            new(0, 12, 0, .74f, new(.14f, .43f, .74f), 36, 38, 0),
            new(TunnelCrewView.Scoop, 54, 0, .68f, contact, 36, 38, 0),
            new(.37f, 48, 0, .65f, contact + new Vector3(0, .12f, -.08f), 51, 41, 0),
            new(.50f, 23, side * 25, .71f, new(side * .42f, .59f, .72f), 62, side * 55, 0),
            new(TunnelCrewView.Release, 14, side * 72, .75f, new(side * .85f, .90f, -.24f), 87, side * 105, 0),
            new(.79f, 13, side * 67, .75f, new(side * .76f, .80f, -.28f), 82, side * 105, 0),
            new(.87f, 15, side * 40, .74f, new(side * .56f, .64f, .28f), 67, side * 80, 0),
            new(.995f, 13, side * 4, .74f, new(.16f, .44f, .72f), 39, 42, 0)
        ];
        return Dig(phase, scoop, turnsToThrow: true);
    }

    /// <summary>Reaches down to the stone with both hands before straightening with its weight.</summary>
    internal static Pose LiftRock(float phase, Vector3 contact, float grasp) {
        float bend = Mathf.SmoothStep(0, grasp, phase);
        float rise = Mathf.SmoothStep(grasp, .98f, phase);
        float fold = bend * (1 - rise), lean = Mathf.Lerp(9, 57, fold), hips = Mathf.Lerp(.74f, .46f, fold);
        var closed = new Vector3(0, .88f, .42f);
        var low = contact with { Z = Math.Clamp(contact.Z, .27f, .65f) };
        var hold = closed.Lerp(low, fold) - Vector3.Up * hips;
        var left = ArmReach.ArmTo((hold + Vector3.Right * .11f).Rotated(Vector3.Right, -Mathf.DegToRad(lean)),
            true, new Vector3(1, -.5f, -.3f), ActorRig.Palm);
        var right = ArmReach.ArmTo((hold - Vector3.Right * .11f).Rotated(Vector3.Right, -Mathf.DegToRad(lean)),
            false, new Vector3(-1, -.5f, -.3f), ActorRig.Palm);
        return OnFeet(new Pose(Lean: lean, Head: 16 * fold, Hips: hips, RaiseL: left.Raise, OutL: left.Out,
            ElbowL: left.Elbow, RaiseR: right.Raise, OutR: right.Out, ElbowR: right.Elbow) {
            ArmRollL = left.Roll,
            ArmRollR = right.Roll
        }, .10f, -.10f);
    }

    internal static Pose FitTimber(float press) => OnFeet(
        new Pose(Lean: 4 + 9 * press, Head: 4 - 10 * press, Hips: .75f - .06f * press), .11f, -.10f);

    /// <summary>Swings that play out in full on the move: the arms and body keep swinging while the legs keep walking.</summary>
    public static bool SwingsOnTheMove(ActorAction action) => Contact(action) > 0;

    /// <summary>
    /// An action's pose <paramref name="elapsed"/> seconds in.
    /// A blow that lands on something, chopping, picking, hammering or digging, lands its tool's working end on
    /// <paramref name="aim"/>'s mark, a point in the rig's own frame, when one is given and within reach.
    /// </summary>
    public static Pose PoseAt(ActorAction action, float elapsed, bool moving, BlowAim? aim = null, float eating = 1) {
        if (moving && SwingsOnTheMove(action)) {
            // The swing keeps its own clock, which keeps the jog's pace at the player's speed.
            return Striding(action, Posed(action, elapsed, false, null, eating), elapsed);
        }
        var pose = Posed(action, elapsed, moving, aim, eating);
        return FeetOf(action) is Footing feet ? OnFeet(pose, feet) : pose;
    }

    /// <summary>A swing's pose on the legs of a jog <paramref name="stride"/> seconds into its cycle.</summary>
    public static Pose Striding(ActorAction action, Pose swing, float stride) {
        var legs = PoseAt(ActorAction.Jog, stride, true);
        var upper = swing.WithLegs(legs.Leg(true), legs.Leg(false));
        // The new weapon paths are anchored to the same grip height even while the legs jog.
        return WeaponSwing.Of(action) != null ? upper with { SplayL = legs.SplayL, SplayR = legs.SplayR }
            : upper with { Sway = legs.Sway, Hips = legs.Hips, SplayL = legs.SplayL, SplayR = legs.SplayR };
    }

    /// <summary>An action's pose before its boots are stood on the ground; an action with a <see cref="Footing"/> gives only its hip height for the legs.</summary>
    private static Pose Posed(ActorAction action, float elapsed, bool moving, BlowAim? aim, float eating) {
        if (WeaponSwing.Of(action) is WeaponSwing weapon) return weapon.PoseAt(elapsed);
        float p = Phase(action, elapsed);
        float wave = MathF.Sin(p * Mathf.Tau);
        if (BlowOf(action)?.Swung is ToolSwing swung) {
            var keys = aim?.PickingWall == true && action is ActorAction.Mine or ActorAction.SteelMine ? TunnelPickKeys : swung.Keys;
            var pose = Keys(p, keys, swung.StrikeKey, aim?.Mark is Vector3 at ? aim.Offset(action, swung, at) : default);
            if (action == ActorAction.CutStoneBricks && aim?.Mark is Vector3 stone) {
                var brace = ArmReach.ToTrunk(pose, stone + new Vector3(.115f, .04f, -.035f));
                var (raise, outward, elbow) = ArmReach.ArmTo(brace, left: true);
                pose = pose with { RaiseL = raise, OutL = outward, ElbowL = elbow };
            }
            return pose;
        }
        switch (action) {
            case ActorAction.Glassblow:
                // Each breath brings the mouth forward, then the shoulders settle back above the planted boots.
                return Stance with { Lean = 3 + 1.8f * wave, Head = 1.5f + .9f * MathF.Cos(p * Mathf.Tau) };
            case ActorAction.Walk:
                return Walk(p);
            case ActorAction.Hop:
                return Keys(p, HopKeys);
            case ActorAction.Jog:
                return Run(Jogging, p);
            case ActorAction.Run:
                return Run(Sprinting, p);
            case ActorAction.Craft: {
                    // Squatting on the heels, leaning over the work in both hands, which keep turning and fitting it.
                    float a = MathF.Sin(p * Mathf.Tau * 3), b = MathF.Sin(p * Mathf.Tau * 2 + 1.3f), c = MathF.Sin(p * Mathf.Tau * 5 + .4f);
                    return new Pose(Lean: 30 + b * 2, Head: 24 + a * 3, Twist: a * 4,
                        RaiseL: 48 + a * 9, OutL: -22 + c * 6, ElbowL: 78 + b * 16, RaiseR: 50 - b * 8, OutR: -22 - c * 5, ElbowR: 76 + a * 14,
                        Hips: .28f, TurnL: 14, TurnR: 14);
                }
            case ActorAction.TwistRope: {
                    // Standing over the bench, the hands roll the fibres against each other, one forward as the other comes back, and draw apart as the twist tightens.
                    float roll = MathF.Sin(p * Mathf.Tau * 4), draw = MathF.Sin(p * Mathf.Tau);
                    return Stance with {
                        Lean = 16 + draw * 2,
                        Head = 18,
                        Twist = roll * 3,
                        RaiseL = 46 + roll * 8,
                        OutL = -12 + draw * 9,
                        ElbowL = 74 - roll * 10,
                        RaiseR = 46 - roll * 8,
                        OutR = -12 + draw * 9,
                        ElbowR = 74 + roll * 10
                    };
                }
            case ActorAction.Carry:
                var carry = new Pose(Lean: -4, RaiseL: 8, OutL: 0, ElbowL: 82, RaiseR: 8, OutR: 0, ElbowR: 82);
                return moving ? Walk(p) with { Lean = carry.Lean, Head = -carry.Lean / 2, RaiseL = carry.RaiseL, OutL = carry.OutL, ElbowL = carry.ElbowL, RaiseR = carry.RaiseR, OutR = carry.OutR, ElbowR = carry.ElbowR } : carry;
            case ActorAction.AxeSweep or ActorAction.SteelAxeSweep:
                return Keys(p, SweepKeys);
            case ActorAction.NetSwing:
                return Flow(p, NetKeys);
            case ActorAction.AxeSwing or ActorAction.SteelAxeSwing:
                return AxeSwingPose(p);
            case ActorAction.Rake:
                return RakeStroke.PoseAt(p, aim?.Mark);
            case ActorAction.SawLog:
                return SawStroke.Pose(p);
            case ActorAction.SawAtStation:
                float push = .5f - .5f * Mathf.Cos(p * Mathf.Tau);
                float pull = Mathf.Sin(p * Mathf.Tau);
                return new Pose(Lean: 9 + 18 * push, Head: 14 - 9 * push, Twist: 4 * pull, Hips: .735f - .04f * push,
                    RaiseL: 24, RaiseR: 24, ElbowL: 58, ElbowR: 58) {
                    HipShift = -.035f + .115f * push
                };
            case ActorAction.Gather:
                return Keys(p, GatherKeys);
            case ActorAction.PickUp:
                return Keys(p, PickUpKeys);
            case ActorAction.Pump:
                return Keys(p, PumpKeys);
            case ActorAction.PumpWater:
                return PumpWater(p);
            case ActorAction.Pack:
                return Keys(p, PackKeys);
            case ActorAction.Grind: {
                    // The pestle goes twice round the bowl's floor, the shoulders turning with it, then lifts and comes down in the middle.
                    const float rounds = .7f, top = .9f;
                    float angle = Mathf.Tau * 2 * p / rounds, across = MathF.Sin(angle);
                    float open = Mathf.SmoothStep(0, .1f, Math.Min(p, rounds - p));
                    float lift = Mathf.SmoothStep(rounds, top, p) - Mathf.SmoothStep(top, 1, p);
                    return Grinding(new Vector2(MathF.Cos(angle), across) * (GrindCircle * open), lift * PoundLift) with { Twist = across * open * 5, Head = 22 - lift * 5 };
                }
            case ActorAction.Dig:
                return Dig(p, aim?.Mark is Vector3 spot ? aim.AimedDigKeys(new Vector2(spot.X, spot.Z)) : DigKeys);
            case ActorAction.BackfillPipe:
                // Pick the spoil up from the side and lower the blade into the opening.
                return Dig(1 - p, aim?.Mark is Vector3 hole ? aim.AimedDigKeys(new Vector2(hole.X, hole.Z)) : DigKeys);
            case ActorAction.Attack:
                return Keys(p, AttackKeys);
            case ActorAction.Kindle:
                // The left hand holds the torch head forward while the right strikes steel down across flint four times.
                var kneel = Stance with { Lean = 14, Head = 14, RaiseL = 40, OutL = -10, ElbowL = 70, RaiseR = 52, OutR = -20, ElbowR = 80 };
                float strike = MathF.Sin(p * Mathf.Tau * 4);
                return kneel with { RaiseR = 52 + strike * 18, ElbowR = 80 - strike * 34, Twist = strike * 4, RaiseL = 40 + MathF.Sin(p * Mathf.Tau) * 4 };
            case ActorAction.KindleFuse: {
                    // Squatting on the heels over the charge: the left hand holds the flint low by the fuse while the right strikes
                    // steel down across it four times, as when lighting a torch.
                    float blow = MathF.Sin(p * Mathf.Tau * 4);
                    return new Pose(Lean: 34, Head: 26, Twist: blow * 3,
                        RaiseL: 42 + MathF.Sin(p * Mathf.Tau) * 3, OutL: -14, ElbowL: 58, RaiseR: 50 + blow * 16, OutR: -18, ElbowR: 66 - blow * 30,
                        Hips: .28f, TurnL: 14, TurnR: 14);
                }
            case ActorAction.TorchSwing:
                return Keys(p, TorchSwingKeys);
            case ActorAction.Aim:
                // Knees bent under a shotgun at the shoulder, breathing. The view puts the hands on the gun and the boots where they step.
                return AimStance with { Lean = AimStance.Lean + wave * .6f, Head = AimStance.Head + wave };
            case ActorAction.Brake:
                // A runner stopping hard plants the front heel well ahead with the leg nearly straight, sinks onto the bent back
                // leg and leans back against the run, arms thrown forward for balance, the weight rocking a little as it holds.
                return new Pose(Lean: -14 + wave * 2, Head: 10 + MathF.Cos(p * Mathf.Tau) * 2, RaiseL: 55, OutL: 18, ElbowL: 45, RaiseR: 40, OutR: 22, ElbowR: 55,
                    Hips: BrakeHips, SplayL: 4, SplayR: 4).WithLegs(BrakeFront, BrakeBack);
            case ActorAction.Halt: {
                    // As out of a sprint, the left boot braking.
                    float into = p * HaltSeconds, braked = Math.Min(1, into / Momentum.StopSeconds);
                    return Halting(into, HaltReach * (2 * braked - braked * braked), new HaltStep(HaltReach, true));
                }
            case ActorAction.Tugged: {
                    // Tugged back by the waist: bent over at the hips with the arms reaching for the doorway and the head up to keep it in sight.
                    // Each tug, half the loop, jerks the hips back and the trunk lower; the front boot steps back in the air while the other stays
                    // where it stands, the hips passing back over it until it is in front.
                    float half = p * 2 % 1, back = Mathf.SmoothStep(0, 1, Math.Min(1, half / DoorTug.Heave)), heave = DoorTug.HeavePulse(half);
                    float struggle = MathF.Sin(half * Mathf.Tau), step = heave * heave;
                    // The waist gives first. The chest follows the pull, then the knees catch the weight on landing.
                    float catchStep = Mathf.SmoothStep(.24f, .43f, half) * (1 - Mathf.SmoothStep(.46f, .91f, half));
                    float hips = TugHips - .085f * catchStep;
                    var planted = Stood(TugBehind + TugStep * back, hips);
                    // The stepping boot stands on ground that rises under it and sinks again, its toes hanging as it swings back; it lifts and sets down gently.
                    var stepping = Stood(TugBehind + TugStep * (1 - back), hips - TugLift * step) + new LegAngles(0, 0, TugToes * step);
                    var (left, right) = p < .5f ? (stepping, planted) : (planted, stepping);
                    // Between tugs the player strains toward the door, the arms clawing at it.
                    float side = p < .5f ? 1 : -1;
                    return new Pose(Lean: 34 + 20 * heave - 9 * catchStep, Twist: 9 * side * heave, Sway: 5 * side * catchStep,
                        Head: -23 - 8 * heave, RaiseL: 105 - 10 * heave + 8 * struggle, OutL: 14, ElbowL: 22,
                        RaiseR: 115 - 10 * heave - 8 * struggle, OutR: 12, ElbowR: 16,
                        Hips: hips, SplayL: 3, SplayR: 3).WithLegs(left, right);
                }
            case ActorAction.Knock: {
                    // The right fist beats on a door at head height, landing as each loop starts: drawn back with the elbow bent, then thrown at the boards.
                    float drawn = p < .7f ? Mathf.SmoothStep(0, 1, p / .7f) : 1 - Mathf.SmoothStep(0, 1, (p - .7f) / .3f);
                    return Stance with { Lean = 7 - drawn * 3, Head = 4, RaiseR = 104 - drawn * 12, OutR = -6, ElbowR = 30 + drawn * 75 };
                }
            case ActorAction.Sit or ActorAction.Perch:
                var rest = action == ActorAction.Sit ? SitRest : PerchRest;
                var seated = eating <= 0 ? rest : Keys(p, action == ActorAction.Sit ? SitKeys : PerchKeys);
                if (eating is > 0 and < 1) seated = Pose.Lerp(rest, seated, Mathf.SmoothStep(0, 1, eating));
                return seated with { Lean = seated.Lean + wave * 1.2f, Head = seated.Head + wave * 1.5f };
            case ActorAction.FallBack:
                // A fall happens once: past its end, as while blending out of it, it holds its last pose.
                return Keys(Math.Min(elapsed / FallBackSeconds, .999f), FallBackKeys);
            // Both downed poses are drawn with the rig tipped onto its back, so Raise points the arms at the sky.
            case ActorAction.Mauled:
                // Pushing at the jaws over the throat with the head forced back while the legs kick low, under the wolf standing over them.
                return new Pose(Head: -32 + MathF.Cos(p * Mathf.Tau) * 6, Twist: wave * 8,
                    RaiseL: 128 + wave * 18, OutL: -8, ElbowL: 55 - wave * 20, RaiseR: 128 - wave * 18, OutR: -8, ElbowR: 55 + wave * 20,
                    SwingL: 10 + wave * 10, KneeL: 22 + wave * 14, SwingR: 10 - wave * 10, KneeR: 22 - wave * 14);
            case ActorAction.Devoured:
                // A limp body that only twitches as the pack tears at it.
                float tug = .7f * MathF.Sin(p * Mathf.Tau + .5f) + .3f * MathF.Sin(p * Mathf.Tau * 2 + 1.1f);
                return new Pose(Head: -38 + tug * 4, Twist: tug * 5, RaiseL: 18 + tug * 6, OutL: 62, ElbowL: 20, RaiseR: 14 - tug * 5, OutR: 58, ElbowR: 26,
                    SwingL: 10 + tug * 3, KneeL: 18, SwingR: 4, KneeR: 10 - tug * 3);
            case ActorAction.Protest:
                // The right forearm stays level, so the pole stays upright while the sign is shaken up and down.
                // The left hand crosses over to grip the pole below the right.
                float shake = (wave + 1) / 2;
                return new Pose(Lean: -3, Head: 4 - shake * 3, RaiseR: 30 + shake * 22, OutR: -4, ElbowR: 60 - shake * 22,
                    RaiseL: 34 + shake * 10, OutL: -34, ElbowL: 46 - shake * 6);
            default:
                float breath = wave;
                return new Pose(Lean: 1 + breath * .8f, Head: breath * 1.5f, OutL: 7 + breath, OutR: 7 + breath);
        }
    }

    // ---------- Walking, jogging and running ----------

    /// <summary>Metres a cycle of two steps carries the body in a way of moving, or zero for an action done in place.</summary>
    public static float Stride(ActorAction action) => action switch {
        ActorAction.Walk or ActorAction.Carry => WalkStride,
        ActorAction.Jog => Jogging.Stride,
        ActorAction.Run => Sprinting.Stride,
        _ => 0
    };

    /// <summary>Thigh and shin lengths and the height of the foot under the ankle, in metres.</summary>
    public const float Thigh = .38f, Shin = .37f, Sole = .07f;
    // The legs hang from this far below the hips, so the ankle is the rest of Sole above the bottom of the boot.
    // The boot's sole reaches this far ahead of the ankle to the toe and behind it to the heel, as HumanShape builds it.
    internal const float LegDrop = .02f, Toe = .155f, Heel = .065f, AboveSole = Sole - LegDrop;
    /// <summary>How far below the hip a leg's ankle is, for a thigh swung forward and a knee folded back by these angles.</summary>
    public static float Reach(float swing, float knee, float shin = Shin) => Ankle(swing, knee, shin).Y;

    /// <summary>Where a leg's ankle is, ahead of the hip and below it, for a thigh swung forward and a knee folded back by these angles.</summary>
    internal static Vector2 Ankle(float swing, float knee, float shin = Shin) {
        float upper = Mathf.DegToRad(swing), lower = Mathf.DegToRad(swing - knee);
        return new Vector2(Thigh * MathF.Sin(upper) + shin * MathF.Sin(lower), Thigh * MathF.Cos(upper) + shin * MathF.Cos(lower));
    }

    /// <summary>
    /// Where the toe and heel ends of a leg's boot sole are, as distances ahead of the hips and below them, for a thigh swung forward, a knee folded back and toes tipped down by these angles.
    /// </summary>
    public static (Vector2 Toe, Vector2 Heel) SoleOf(float swing, float knee, float foot) {
        float down = Mathf.DegToRad(foot - swing + knee);
        var ankle = Ankle(swing, knee) + new Vector2(0, LegDrop);
        var forward = new Vector2(MathF.Cos(down), MathF.Sin(down));
        var under = new Vector2(-MathF.Sin(down), MathF.Cos(down)) * AboveSole;
        return (ankle + forward * Toe + under, ankle - forward * Heel + under);
    }

    /// <summary>A leg's thigh swing, knee bend and foot tip in degrees, as in <see cref="Pose"/>.</summary>
    internal readonly record struct LegAngles(float Swing, float Knee, float Foot) {
        /// <summary>How far, in degrees, the boot's toes tip down from level ground.</summary>
        public float Tilt => Foot - Swing + Knee;
        public static LegAngles operator +(LegAngles a, LegAngles b) => new(a.Swing + b.Swing, a.Knee + b.Knee, a.Foot + b.Foot);
        public static LegAngles operator -(LegAngles a, LegAngles b) => new(a.Swing - b.Swing, a.Knee - b.Knee, a.Foot - b.Foot);
        public static LegAngles operator *(LegAngles a, float by) => new(a.Swing * by, a.Knee * by, a.Foot * by);
    }

    /// <summary>
    /// A swinging leg's whole path from push-off to the next landing, through keys given as shares of the cycle since its foot landed, with how fast the angles change at each key.
    /// It leaves and arrives with the planted leg's angles and rates, so the leg never jerks at push-off or landing.
    /// </summary>
    private static (float At, LegAngles Leg, LegAngles Rate)[] SwingCurve(float stance, Func<float, LegAngles> planted, (float At, LegAngles Leg)[] keys) {
        const float step = .002f;
        var curve = new (float At, LegAngles Leg, LegAngles Rate)[keys.Length + 2];
        curve[0] = (stance, planted(stance), (planted(stance) - planted(stance - step)) * (1 / step));
        curve[^1] = (1, planted(0), (planted(step) - planted(0)) * (1 / step));
        for (int i = 0; i < keys.Length; i++) curve[i + 1] = (keys[i].At, keys[i].Leg, default);
        for (int i = 1; i < curve.Length - 1; i++) curve[i].Rate = (curve[i + 1].Leg - curve[i - 1].Leg) * (1 / (curve[i + 1].At - curve[i - 1].At));
        return curve;
    }

    /// <summary>
    /// The share of a cycle since a foot landed, from 0 up to but never 1.
    /// A moment a hair before the landing rounds to a whole cycle after it, which is the landing itself.
    /// </summary>
    private static float SinceLanding(float cycles) {
        float q = Mathf.PosMod(cycles, 1);
        return q < 1 ? q : 0;
    }

    /// <summary>A swinging leg a share <paramref name="q"/> of the cycle after its foot landed, on a smooth curve through its keys.</summary>
    private static LegAngles Swinging((float At, LegAngles Leg, LegAngles Rate)[] curve, float q) {
        int k = 0;
        while (q >= curve[k + 1].At) k++;
        var (from, to) = (curve[k], curve[k + 1]);
        float h = to.At - from.At, t = (q - from.At) / h, t2 = t * t, t3 = t2 * t;
        return from.Leg * (2 * t3 - 3 * t2 + 1) + from.Rate * ((t3 - 2 * t2 + t) * h) + to.Leg * (3 * t2 - 2 * t3) + to.Rate * ((t3 - t2) * h);
    }

    /// <summary>The thigh swing and knee bend, in degrees, that put the ankle <paramref name="ahead"/> of the hip and <paramref name="below"/> it, knee forward.</summary>
    internal static (float Swing, float Knee) LegTo(float ahead, float below) {
        float reach = Math.Min(MathF.Sqrt(ahead * ahead + below * below), Thigh + Shin - 1e-4f);
        float knee = MathF.Acos(Math.Clamp((Thigh * Thigh + Shin * Shin - reach * reach) / (2 * Thigh * Shin), -1, 1));
        float thigh = MathF.Acos(Math.Clamp((Thigh * Thigh + reach * reach - Shin * Shin) / (2 * Thigh * reach), -1, 1));
        return (Mathf.RadToDeg(MathF.Atan2(ahead, below) + thigh), 180 - Mathf.RadToDeg(knee));
    }

    /// <summary>The leg angles that put the boot's toe on the ground <paramref name="toe"/> ahead of the hips, with the foot tipped <paramref name="tilt"/> radians up about it.</summary>
    internal static LegAngles OnToe(float toe, float hips, float tilt) {
        var (swing, knee) = LegTo(toe - Toe * MathF.Cos(tilt) + AboveSole * MathF.Sin(tilt), hips - LegDrop - AboveSole * MathF.Cos(tilt) - Toe * MathF.Sin(tilt));
        return new LegAngles(swing, knee, Mathf.RadToDeg(tilt) + swing - knee);
    }

    /// <summary>The leg angles that put the boot's heel on the ground <paramref name="heel"/> ahead of the hips, with the toes tipped <paramref name="tilt"/> radians down about it.</summary>
    private static LegAngles OnHeel(float heel, float hips, float tilt) {
        var (swing, knee) = LegTo(heel + Heel * MathF.Cos(tilt) + AboveSole * MathF.Sin(tilt), hips - LegDrop - AboveSole * MathF.Cos(tilt) + Heel * MathF.Sin(tilt));
        return new LegAngles(swing, knee, Mathf.RadToDeg(tilt) + swing - knee);
    }

    /// <summary>
    /// How high above the ground the hips can stand for a leg bent <paramref name="knee"/> degrees to touch it with the toe,
    /// <paramref name="toe"/> ahead of them, the foot tipped <paramref name="tilt"/> radians down about the toe.
    /// </summary>
    internal static float ToeReach(float toe, float tilt, float knee) {
        float reach = Thigh * Thigh + Shin * Shin + 2 * Thigh * Shin * MathF.Cos(Mathf.DegToRad(knee));
        float ahead = toe - Toe * MathF.Cos(tilt) + AboveSole * MathF.Sin(tilt);
        return LegDrop + AboveSole * MathF.Cos(tilt) + Toe * MathF.Sin(tilt) + MathF.Sqrt(Math.Max(0, reach - ahead * ahead));
    }

    /// <summary>How far a leg hangs to the side of the hips' middle, toward the body's left for the left leg.</summary>
    public const float LegSide = .09f;

    // ---------- Standing in place ----------

    /// <summary>Where the boots stand in an action done in place: how far ahead of the hips the left boot's ankle is, and the right's, with the boots flat.</summary>
    private readonly record struct Footing(float Left, float Right);

    // Standing to work with the left boot ahead, squatting to gather, squatting on the heels to make something, sitting on a rock, and bending down from standing.
    private static readonly Footing StanceFeet = new(.105f, -.1925f), SquatFeet = new(.095f, -.036f), CraftFeet = new(.085f, .08f), PerchFeet = new(.43f, .44f), TogetherFeet = new(0, 0);

    /// <summary>Where an action done in place stands its boots, or null for one that moves its legs itself.</summary>
    private static Footing? FeetOf(ActorAction action) => action switch {
        ActorAction.Chop or ActorAction.SteelChop or ActorAction.AxeSwing or ActorAction.SteelAxeSwing or ActorAction.AxeSweep or ActorAction.SteelAxeSweep
            or ActorAction.Mine or ActorAction.SteelMine or ActorAction.CutGroundedWood or ActorAction.Pump or ActorAction.PumpWater or ActorAction.Hammer or ActorAction.CutStoneBricks or ActorAction.Pack or ActorAction.Grind
            or ActorAction.Attack or ActorAction.Kindle or ActorAction.TorchSwing or ActorAction.Knock or ActorAction.Rake or ActorAction.NetSwing or ActorAction.TwistRope
            or ActorAction.Glassblow or ActorAction.PressLever or ActorAction.SawLog or ActorAction.SawAtStation => StanceFeet,
        ActorAction.Gather => SquatFeet,
        ActorAction.Craft or ActorAction.KindleFuse or ActorAction.RepairPipe => CraftFeet,
        ActorAction.Perch => PerchFeet,
        ActorAction.PickUp => TogetherFeet,
        _ => WeaponSwing.Of(action) != null ? StanceFeet : null
    };

    // A standing leg keeps its knee bent at least this much, and its shin leans at most this far over the foot, as far as an ankle bends under the body's weight.
    internal const float StoodKnee = 5;
    private const float AnkleBend = 30;

    /// <summary>
    /// The leg angles that stand a boot on the ground, its ankle <paramref name="ankle"/> ahead of the hips when the boot is flat.
    /// The heel lifts about the toe by as much as the shin leans further over a flat foot than an ankle bends, as squatting low,
    /// and as far as it takes to bend the knee a little where the leg would be stretched straight or not reach, as with a boot far behind.
    /// </summary>
    private static LegAngles Stood(float ankle, float hips) {
        float toe = ankle + Toe;
        var flat = OnToe(toe, hips, 0);
        float tilt = Mathf.DegToRad(Math.Max(0, -AnkleBend - flat.Foot));
        if (flat.Knee < StoodKnee) tilt = Math.Max(tilt, HeelLift(toe, hips, StoodKnee));
        return tilt > 0 ? OnToe(toe, hips, tilt) : flat;
    }

    /// <summary>
    /// How far, in radians, a boot's heel lifts about its toe, <paramref name="toe"/> ahead of the hips, to leave the hip the reach of a leg bent <paramref name="knee"/> degrees at the knee.
    /// The ankle circles the toe as the heel lifts; a lift below zero means the leg is bent further than that with the boot flat.
    /// </summary>
    internal static float HeelLift(float toe, float hips, float knee) {
        float pivot = MathF.Sqrt(Toe * Toe + AboveSole * AboveSole);
        var centre = new Vector2(toe, hips - LegDrop);
        float reach = Thigh * Thigh + Shin * Shin + 2 * Thigh * Shin * MathF.Cos(Mathf.DegToRad(knee));
        float along = (centre.LengthSquared() + pivot * pivot - reach) / (2 * pivot * centre.Length());
        return MathF.Atan2(centre.Y, centre.X) - MathF.Acos(Math.Clamp(along, -1, 1)) - MathF.Atan2(AboveSole, Toe);
    }

    /// <summary>A pose with both legs bent to stand its boots on the ground where <paramref name="feet"/> has them, under hips at the pose's height.</summary>
    private static Pose OnFeet(Pose pose, Footing feet) {
        float hips = pose.HipHeight;
        return pose.WithLegs(Stood(feet.Left - pose.HipShift, hips), Stood(feet.Right - pose.HipShift, hips)) with { Hips = hips };
    }

    /// <summary>Plants a seated rider's boots ahead of the boat bench on its floor boards.</summary>
    internal static Pose OnBoatSeat(Pose pose) => OnFeet(pose, new Footing(.43f, .45f));

    /// <summary>Plants the two boots on separate levels, such as the ground and the side of a boat.</summary>
    internal static Pose OnUnevenGround(Pose pose, Vector2 leading, Vector2 trailing) =>
        pose.WithLegs(Stood(leading.X, pose.HipHeight - leading.Y), Stood(trailing.X, pose.HipHeight - trailing.Y));

    /// <summary>Plants a boat builder's boots beneath the work, one boot a little in front of the other.</summary>
    internal static Pose AtBoatFrame(Pose pose) => OnFeet(pose, new Footing(.09f, -.11f));

    /// <summary>Places the boots at fixed points in a film pose while its hips shift over them.</summary>
    internal static Pose OnFeet(Pose pose, float left, float right) => OnFeet(pose, new Footing(left, right));

    /// <summary>
    /// Seconds a halt takes from its braking boot coming down to standing: longer than the body takes to stop
    /// (<see cref="Momentum.StopSeconds"/>), as the trailing boot steps up beside the other and the weight settles.
    /// </summary>
    public const float HaltSeconds = .42f;
    /// <summary>The furthest ahead of the hips a braking boot comes down, in metres: as far as the leg reaches from the height a runner brakes at.</summary>
    public const float HaltReach = .38f;
    // Seconds until the braking boot's toes are down, and until the trailing boot lands; how far behind the hips and how
    // high that boot is as the halt begins, off the ground as a runner's is; and how far the braking boot's toes are tipped
    // up as its heel lands.
    private const float HaltFlat = .06f, HaltStepLands = .26f, HaltTrailing = -.3f, HaltLift = .16f, HaltToesUp = 15;

    /// <summary>How a runner's halt began: how far ahead of the hips the braking boot came down, in metres, and whether it is the left.</summary>
    public readonly record struct HaltStep(float Reach, bool Left);

    // A halt with the left boot braking and the right arm forward against it, the hips at each key's height: the braking
    // step, the sink onto its knee as the body stops, the rock forward as the trailing boot comes up beside it, the arms
    // dropping a little past where they hang, and the stand.
    private static readonly (float At, Pose Pose)[] HaltKeys = [
        (0, new Pose(Lean: 3, Head: -1, Twist: 5, RaiseL: -22, OutL: 11, ElbowL: 50, RaiseR: 24, OutR: 8, ElbowR: 72, Hips: .72f)),
        (.3f, new Pose(Lean: -4, Head: 4, Twist: 3, RaiseL: -12, OutL: 14, ElbowL: 38, RaiseR: 16, OutR: 12, ElbowR: 52, Hips: .715f)),
        (.62f, new Pose(Lean: 4, Head: -2, RaiseL: 2, OutL: 10, ElbowL: 22, RaiseR: 10, OutR: 9, ElbowR: 26, Hips: .78f)),
        (.85f, new Pose(Lean: 2, RaiseL: 5, OutL: 7, ElbowL: 10, RaiseR: 4, OutR: 7, ElbowR: 9, Hips: .81f)),
        (1, new Pose(Lean: 1, Hips: .818f))
    ];

    /// <summary>
    /// A runner coming to a stand, <paramref name="elapsed"/> seconds after the braking boot came down and
    /// <paramref name="travelled"/> metres on from there. The braking boot lands on its heel and stays where it landed as
    /// the hips come over it, and the trailing boot, off the ground behind, comes through the air and lands beside it, so
    /// neither slides on the ground.
    /// </summary>
    public static Pose Halting(float elapsed, float travelled, HaltStep step) {
        float time = Math.Clamp(elapsed, 0, HaltSeconds);
        var pose = Flow(time / HaltSeconds, HaltKeys);
        float hips = pose.Hips, ankle = step.Reach - travelled;
        float toesUp = Mathf.DegToRad(HaltToesUp) * (1 - Mathf.SmoothStep(0, HaltFlat, time));
        var braking = toesUp > 0 ? OnHeel(ankle - Heel, hips, -toesUp) : Stood(ankle, hips);
        float stepped = Math.Min(1, time / HaltStepLands);
        float along = Mathf.Lerp(HaltTrailing, ankle, Mathf.SmoothStep(0, 1, stepped));
        pose = pose.WithLegs(braking, Stood(along, hips - HaltLift * (1 - Mathf.SmoothStep(.35f, 1, stepped))));
        return step.Left ? pose : Flipped(pose);
    }

    /// <summary>A pose with its left and right sides changed over.</summary>
    private static Pose Flipped(Pose pose) => pose with {
        Twist = -pose.Twist,
        Sway = -pose.Sway,
        RaiseL = pose.RaiseR,
        RaiseR = pose.RaiseL,
        OutL = pose.OutR,
        OutR = pose.OutL,
        ElbowL = pose.ElbowR,
        ElbowR = pose.ElbowL,
        SwingL = pose.SwingR,
        SwingR = pose.SwingL,
        KneeL = pose.KneeR,
        KneeR = pose.KneeL,
        FootL = pose.FootR,
        FootR = pose.FootL,
        TurnL = pose.TurnR,
        TurnR = pose.TurnL,
        RollL = pose.RollR,
        RollR = pose.RollL,
        SplayL = pose.SplayR,
        SplayR = pose.SplayL,
        ArmRollL = pose.ArmRollR,
        ArmRollR = pose.ArmRollL
    };

    /// <summary>The pose that shows a step of a player's run, or null while the gait itself shows it.</summary>
    public static ActorAction? StepAction(MoveStep step) => step switch {
        MoveStep.Brake => ActorAction.Brake,
        MoveStep.Halt => ActorAction.Halt,
        _ => null
    };

    /// <summary>
    /// What a standing or running actor shows in a step of their run: the step's own pose, and their gait from the first
    /// moment of setting off, before they have moved far enough to count as running.
    /// </summary>
    public static ActorAction InStep(ActorAction action, MoveStep step, bool sprinting) =>
        action is not (ActorAction.Idle or ActorAction.Walk or ActorAction.Jog or ActorAction.Run) ? action
        : StepAction(step) ?? (step == MoveStep.Start && action == ActorAction.Idle ? sprinting ? ActorAction.Run : ActorAction.Jog : action);

    /// <summary>Whether an action is a step of a run, which comes and goes faster than a change of gait.</summary>
    public static bool IsStep(ActorAction action) =>
        action is ActorAction.Brake or ActorAction.Halt;

    // A runner braking: the hips this high, the left heel dug in this far ahead of them with the toes up this many degrees,
    // and the right boot on its toe this far behind with the heel lifted this many degrees.
    private const float BrakeHips = .652f;
    private static readonly LegAngles BrakeFront = OnHeel(.44f, BrakeHips, -Mathf.DegToRad(25)), BrakeBack = OnToe(-.4f, BrakeHips, Mathf.DegToRad(55));

    // Tugged back by the waist: the hips this high, a boot this far behind them as a tug starts and the other a tug's distance ahead of it;
    // the stepping boot lifts this high, its toes hanging this many degrees.
    private const float TugHips = .765f, TugBehind = -.2f, TugStep = DoorTug.TugDistance / DoorTug.Tugs, TugLift = .09f, TugToes = 12;

    // ---------- Walking ----------

    // A brisk walk at a worker's pace: a cycle of two steps takes this long and covers this much ground.
    private const float WalkCycle = .66f, WalkStride = 1.485f;
    // Each foot is down for this share of the cycle, so both are down for a moment after each landing.
    // The heel lands this far ahead of the hips with the toes up this many degrees, and the foot rolls flat by this share of its time down.
    private const float WalkStance = .56f, WalkLanding = .251f, HeelStrikeTilt = 19, FootFlat = .16f;
    // The knee straightens to this bend in mid-stance, then from this share of the stance bends to this much at push-off; the heel lifts as the body passes over it.
    private const float StanceKnee = 5.5f, KneeGives = .74f, PushOffKnee = 30.5f;
    // The swinging leg after push-off, as a share of the cycle since its foot landed: the knee folds most, the toes clear the ground and the shin reaches out to land on the heel.
    private static readonly (float At, LegAngles Leg)[] WalkSwingKeys = {
        (.66f, new(-4, 54, 5)), (.74f, new(12, 62, -4)), (.8f, new(20, 52, -10)), (.87f, new(26, 30, -6)), (.94f, new(28, 8, 0))
    };
    private static readonly (float At, LegAngles Leg, LegAngles Rate)[] WalkSwing = SwingCurve(WalkStance, WalkPlanted, WalkSwingKeys);

    /// <summary>
    /// A walk, the left heel landing a quarter into the loop and the right three quarters in.
    /// The hips vault over each planted leg, highest over it and lowest while both feet are down, and the torso tips over the planted foot.
    /// The shoulders turn against the hips, and each arm swings with the opposite thigh, the elbow bending as it comes forward.
    /// </summary>
    private static Pose Walk(float p) {
        var left = WalkLeg(p - .25f);
        var right = WalkLeg(p - .75f);
        float settled = p - .25f - WalkStance / 2, lean = 4 + MathF.Cos(Mathf.Tau * 2 * settled);
        float raiseL = (right.Swing - 5) * .9f, raiseR = (left.Swing - 5) * .9f;
        return new Pose(Lean: lean, Head: 4 - lean, Twist: (left.Swing - right.Swing) * .15f, Sway: -3 * MathF.Cos(Mathf.Tau * settled),
            RaiseL: raiseL, OutL: 9, ElbowL: 20 + Math.Max(0, raiseL) * .9f, RaiseR: raiseR, OutR: 9, ElbowR: 20 + Math.Max(0, raiseR) * .9f,
            Hips: WalkHips(p - .25f), SplayL: -1.5f, SplayR: -1.5f).WithLegs(left, right);
    }

    /// <summary>The hip height a share <paramref name="sinceLanding"/> of the cycle after the left heel lands: highest over each planted leg, lowest while both feet are down.</summary>
    private static float WalkHips(float sinceLanding) =>
        .8f + .019f * MathF.Cos(2 * Mathf.Tau * (sinceLanding - WalkStance / 2 + .033f)) - .003f * MathF.Cos(4 * Mathf.Tau * (sinceLanding - .04f));

    /// <summary>A walking leg's angles a share <paramref name="sinceLanding"/> of the cycle after its heel lands.</summary>
    private static LegAngles WalkLeg(float sinceLanding) {
        float q = SinceLanding(sinceLanding);
        return q < WalkStance ? WalkPlanted(q) : Swinging(WalkSwing, q);
    }

    /// <summary>
    /// A planted walking leg a share <paramref name="q"/> of the cycle after its heel landed.
    /// The foot rolls down flat about the heel and stays flat while the knee straightens under the weight.
    /// Once the body has passed far enough over it that the knee would have to straighten past its bend, the heel lifts and the foot rolls onto its toe.
    /// </summary>
    private static LegAngles WalkPlanted(float q) {
        float u = q / WalkStance, hips = WalkHips(q), heel = WalkLanding - WalkStride * q;
        if (u < FootFlat) return OnHeel(heel, hips, -Mathf.DegToRad(HeelStrikeTilt) * (1 - MathF.Sin(MathF.PI / 2 * u / FootFlat)));
        float knee = StanceKnee + (PushOffKnee - StanceKnee) * Mathf.SmoothStep(0, 1, (u - KneeGives) / (1 - KneeGives));
        var flat = OnHeel(heel, hips, 0);
        float ahead = heel + Heel, below = hips - LegDrop - AboveSole;
        if (flat.Knee >= knee && ahead * ahead + below * below < (Thigh + Shin) * (Thigh + Shin)) return flat;
        float toe = heel + Heel + Toe;
        return OnToe(toe, hips, Math.Max(0, HeelLift(toe, hips, knee)));
    }

    // A hop off a ramp's tip: sunk at the edge with the arms back, pushed off with the arms coming up, tucked in the air, and landed deep on bent knees.
    private static readonly (float At, Pose Pose)[] HopKeys = {
        (0, new Pose(Lean: 16, Head: 6, RaiseL: -28, OutL: 14, ElbowL: 24, RaiseR: -28, OutR: 14, ElbowR: 24, SwingL: 38, KneeL: 70, SwingR: 38, KneeR: 70)),
        (.3f, new Pose(Lean: 8, RaiseL: 40, OutL: 22, ElbowL: 30, RaiseR: 40, OutR: 22, ElbowR: 30, SwingL: 8, KneeL: 14, SwingR: 4, KneeR: 10)),
        (.62f, new Pose(Lean: 4, Head: 8, RaiseL: 78, OutL: 34, ElbowL: 38, RaiseR: 78, OutR: 34, ElbowR: 38, SwingL: 42, KneeL: 66, SwingR: 26, KneeR: 52)),
        (1, new Pose(Lean: 20, Head: 4, RaiseL: 34, OutL: 30, ElbowL: 46, RaiseR: 34, OutR: 30, ElbowR: 46, SwingL: 44, KneeL: 78, SwingR: 40, KneeR: 74))
    };

    // ---------- Wading ----------

    /// <summary>How far toward knee-deep the water is from which nobody jogs or runs: they wade at a walk.</summary>
    public const float WadesFrom = .5f;

    /// <summary>The way of moving through water <paramref name="wading"/> of the way to knee-deep: a jog or a run turns into a walk once it is deep enough.</summary>
    public static ActorAction InWater(ActorAction action, float wading) =>
        wading >= WadesFrom && action is ActorAction.Jog or ActorAction.Run ? ActorAction.Walk : action;

    /// <summary>
    /// A pose on the move as it is made through water <paramref name="wading"/> of the way to knee-deep.
    /// The body rocks further from side to side over each planted foot, the feet land wider apart and the trunk leans into the water.
    /// Free arms come out from the sides to balance and swing less; arms carrying a load stay on it.
    /// </summary>
    internal static Pose Waded(Pose pose, ActorAction action, float wading) {
        if (wading <= 0 || action is not (ActorAction.Walk or ActorAction.Jog or ActorAction.Run or ActorAction.Carry)) return pose;
        pose = pose with {
            Sway = pose.Sway * (1 + WadeRock * wading),
            Lean = pose.Lean + WadeLean * wading,
            Head = pose.Head - WadeLean * wading,
            SplayL = pose.SplayL + WadeSplay * wading,
            SplayR = pose.SplayR + WadeSplay * wading
        };
        if (action == ActorAction.Carry) return pose;
        float swing = 1 - WadeArmStill * wading;
        return pose with {
            RaiseL = pose.RaiseL * swing,
            RaiseR = pose.RaiseR * swing,
            OutL = pose.OutL + WadeArmsOut * wading,
            OutR = pose.OutR + WadeArmsOut * wading,
            ElbowL = pose.ElbowL + WadeElbows * wading,
            ElbowR = pose.ElbowR + WadeElbows * wading
        };
    }
    // Knee-deep, the side-to-side rock grows by this many times its own size, the trunk leans this many degrees further and each thigh splays this many degrees wider.
    private const float WadeRock = 2.4f, WadeLean = 5, WadeSplay = 5;
    // The arms lose this share of their swing, and come out from the sides and bend at the elbow by this many degrees.
    private const float WadeArmStill = .5f, WadeArmsOut = 26, WadeElbows = 28;

    // ---------- Running ----------

    /// <summary>A run's timing, landing, bounce and leg swing; a sprint and a jog differ only in these.</summary>
    private sealed class RunGait {
        /// <summary>Metres and seconds of a cycle of two steps at the speed the gait is timed for.</summary>
        public readonly float Stride, Cycle;
        /// <summary>The share of the cycle each foot is down, how far ahead of the hips its toe lands, and the hip height then.</summary>
        public readonly float Stance, Landing, HipHeight;
        /// <summary>Degrees the heel has lifted the foot by push-off.</summary>
        public readonly float PushOffTilt;
        /// <summary>How fast the hips come down from each flight under gravity.</summary>
        public readonly float LandingSpeed;
        /// <summary>The trunk's lean and the feet's draw toward one line, in degrees.</summary>
        public readonly float Lean, Splay;
        /// <summary>Degrees an arm raises for each degree of the opposite thigh's swing, and the thigh swing that leaves the arm hanging.</summary>
        public readonly float ArmGain, ArmPivot;
        public readonly (float At, LegAngles Leg, LegAngles Rate)[] Swing;

        public RunGait(float speed, float cycle, float stance, float landing, float hipHeight, float pushOffTilt, float lean, float splay, float armGain, float armPivot, (float At, LegAngles Leg)[] swing) {
            (Stride, Cycle, Stance, Landing, HipHeight, PushOffTilt) = (speed * cycle, cycle, stance, landing, hipHeight, pushOffTilt);
            (Lean, Splay, ArmGain, ArmPivot) = (lean, splay, armGain, armPivot);
            LandingSpeed = Movement.Gravity * (.5f - stance) * cycle / 2;
            Swing = SwingCurve(stance, q => Planted(this, q), swing);
        }
    }

    /// <summary>
    /// The sprint, Shift's run: each foot down for under a fifth of the cycle, about a tenth of a second, landing on the front of the foot.
    /// The swinging heel folds up under the hip, the knee drives forward and up, and the shin reaches out and sweeps back to land.
    /// </summary>
    private static readonly RunGait Sprinting = new(6.72f, .55f, .18f, .35f, .795f, 45, 13, -3.5f, 1.3f, 14.3f, new (float, LegAngles)[] {
        (.3f, new(-12, 86, 30)), (.5f, new(8, 138, 8)), (.62f, new(30, 136, -4)), (.78f, new(56, 96, -10)), (.9f, new(46, 58, -6))
    });

    /// <summary>
    /// The jog, the player's pace without Shift: longer on the ground and lower knees than the sprint, with a shorter flight and less lean.
    /// </summary>
    private static readonly RunGait Jogging = new(4.2f, .64f, .26f, .34f, .795f, 55, 7, -2.5f, 1, 8, new (float, LegAngles)[] {
        (.36f, new(-14, 72, 26)), (.52f, new(6, 108, 8)), (.64f, new(26, 106, -2)), (.8f, new(40, 66, -8)), (.92f, new(32, 36, -4))
    });

    /// <summary>
    /// A run, the left foot landing a quarter into the loop and the right three quarters in, as in a walk.
    /// The hips bounce as a ball would: a dip on the planted leg, then a rise and fall under gravity while both feet are off the ground.
    /// The feet land close to one line under the body.
    /// The trunk leans into the run, the shoulders turn against the hips, and each arm swings with the opposite thigh to balance it.
    /// </summary>
    private static Pose Run(RunGait gait, float p) {
        var left = RunLeg(gait, p - .25f);
        var right = RunLeg(gait, p - .75f);
        var (raiseL, outL, elbowL) = RunArm(gait, right.Swing);
        var (raiseR, outR, elbowR) = RunArm(gait, left.Swing);
        // Leaning furthest and tipping sideways over each planted foot as it takes the landing, with the head pitching against the lean to keep the eyes level.
        float settled = p - .25f - gait.Stance / 2;
        float lean = gait.Lean + 1.5f * MathF.Cos(Mathf.Tau * 2 * settled);
        return new Pose(Lean: lean, Head: -.4f * gait.Lean - (lean - gait.Lean) * .6f, Twist: (left.Swing - right.Swing) * .12f, Sway: -2 * MathF.Cos(Mathf.Tau * settled),
            RaiseL: raiseL, OutL: outL, ElbowL: elbowL, RaiseR: raiseR, OutR: outR, ElbowR: elbowR,
            Hips: RunHips(gait, p - .25f), SplayL: gait.Splay, SplayR: gait.Splay).WithLegs(left, right);
    }

    /// <summary>
    /// An arm swinging with the opposite thigh, further back than forward.
    /// The elbow bends most in front, bringing the hand up toward the chin, and opens behind; the arm drifts in toward the middle as it comes forward.
    /// </summary>
    private static (float Raise, float Out, float Elbow) RunArm(RunGait gait, float oppositeThigh) {
        float raise = (oppositeThigh - gait.ArmPivot) * gait.ArmGain;
        return (raise, 12 - Math.Max(0, raise) * .12f, 82 + raise * .45f);
    }

    /// <summary>
    /// The hip height a share <paramref name="sinceLanding"/> of the cycle after either foot lands.
    /// The hips dip on the planted leg as far as their landing speed carries them, then rise and fall in a parabola.
    /// </summary>
    private static float RunHips(RunGait gait, float sinceLanding) {
        float q = Mathf.PosMod(sinceLanding, .5f);
        if (q < gait.Stance) return gait.HipHeight - gait.LandingSpeed * gait.Stance * gait.Cycle / MathF.PI * MathF.Sin(MathF.PI * q / gait.Stance);
        float t = (q - gait.Stance) * gait.Cycle;
        return gait.HipHeight + gait.LandingSpeed * t - Movement.Gravity * t * t / 2;
    }

    /// <summary>A running leg's angles a share <paramref name="sinceLanding"/> of the cycle after its foot lands.</summary>
    private static LegAngles RunLeg(RunGait gait, float sinceLanding) {
        float q = SinceLanding(sinceLanding);
        return q < gait.Stance ? Planted(gait, q) : Swinging(gait.Swing, q);
    }

    /// <summary>
    /// A planted running leg a share <paramref name="q"/> of the cycle after landing: the toe of the boot stays where it landed while the hips pass over it.
    /// The foot lands nearly flat, settles flat, then the heel lifts and the foot rolls onto its toe to push off.
    /// </summary>
    private static LegAngles Planted(RunGait gait, float q) {
        float u = Math.Min(q / gait.Stance, 1);
        float tilt = u < .3f ? 5 * (1 - MathF.Sin(u / .3f * MathF.PI / 2)) : u < .5f ? 0 : gait.PushOffTilt * (u - .5f) * (u - .5f) / .25f;
        return OnToe(gait.Landing - gait.Stride * q, RunHips(gait, q), Mathf.DegToRad(tilt));
    }

    /// <summary>How long a change of action blends from the old pose into the new one.</summary>
    public const float BlendSeconds = .22f;

    /// <summary>
    /// The pose part way through a change of action, eased from the old action's pose at <paramref name="blend"/> 0 to the new one's at 1.
    /// The new action's blows land on <paramref name="aim"/>'s mark and the old one's on <paramref name="fromAim"/>'s.
    /// </summary>
    public static Pose Blended(ActorAction from, float fromTime, bool fromMoving, ActorAction to, float time,
        bool moving, float blend, BlowAim? aim = null, BlowAim? fromAim = null, float eating = 1, float fromEating = 1) {
        var now = PoseAt(to, time, moving, aim, eating);
        if (blend >= 1) return now;
        var pose = Pose.Lerp(PoseAt(from, fromTime, fromMoving, fromAim, fromEating), now, Mathf.SmoothStep(0, 1, blend));
        return to == ActorAction.Rake ? RakeStroke.PoseAt(Phase(to, time), aim?.Mark, pose) : pose;
    }

    /// <summary>
    /// Loops smoothly through keys sorted by phase; the last key eases back into the first.
    /// The key at index <paramref name="strike"/>, if any, is a blow landing on something: the stroke into it speeds up
    /// all the way and stops there.
    /// </summary>
    /// <param name="by">How far the blow and the keys after it move to land on its mark (<see cref="Plus"/>).</param>
    private static Pose Keys(float phase, (float At, Pose Pose)[] keys, int strike = -1, Pose by = default) {
        bool moved = by != default;
        for (int i = 0; i < keys.Length; i++) {
            var from = keys[i];
            var (toAt, toPose) = i + 1 < keys.Length ? keys[i + 1] : (1f, keys[0].Pose);
            if (phase < from.At || phase >= toAt) continue;
            float t = (phase - from.At) / (toAt - from.At);
            var a = moved && i >= strike ? Plus(from.Pose, by) : from.Pose;
            var b = moved && i + 1 < keys.Length && i + 1 >= strike ? Plus(toPose, by) : toPose;
            return Pose.Lerp(a, b, i + 1 == strike ? 1 - MathF.Cos(t * MathF.PI / 2) : t * t * (3 - 2 * t));
        }
        return keys[0].Pose;
    }

    /// <summary>
    /// The pose a share of the way through <paramref name="keys"/>, which run from 0 to 1, carried through each key on
    /// one smooth curve, so the motion neither stops at a key nor turns a corner there.
    /// </summary>
    internal static Pose Flow(float phase, (float At, Pose Pose)[] keys) {
        int i = 0;
        while (i + 2 < keys.Length && phase >= keys[i + 1].At) i++;
        var (from, to) = (keys[i], keys[i + 1]);
        // Past either end the curve is drawn as if the pose there had been held a while.
        (float At, Pose Pose) before = i > 0 ? keys[i - 1] : (from.At - (to.At - from.At), from.Pose);
        (float At, Pose Pose) after = i + 2 < keys.Length ? keys[i + 2] : (to.At + (to.At - from.At), to.Pose);
        // A curve through four keys, built from blends of neighbours: each blend runs past its second pose where the moment lies beyond it.
        var a = Pose.Lerp(before.Pose, from.Pose, (phase - before.At) / (from.At - before.At));
        var b = Pose.Lerp(from.Pose, to.Pose, (phase - from.At) / (to.At - from.At));
        var c = Pose.Lerp(after.Pose, to.Pose, (after.At - phase) / (after.At - to.At));
        var early = Pose.Lerp(a, b, (phase - before.At) / (to.At - before.At));
        var late = Pose.Lerp(b, c, (phase - from.At) / (after.At - from.At));
        return Pose.Lerp(early, late, (phase - from.At) / (to.At - from.At));
    }

    // ---------- Aiming a blow ----------

    /// <summary>
    /// A blow that lands on something: the kinds of thing it works, the first of them the one the animation review
    /// stands it against, and the share of its loop at which it lands; a tool swung in the right fist also gives how it
    /// is swung.
    /// </summary>
    private sealed record Blow(ThingKind[] Works, float StrikeShare, ToolSwing? Swung) {
        /// <summary>A blow of a tool swung in the right fist, landing at its strike key.</summary>
        public Blow(ThingKind[] works, ToolSwing swung) : this(works, swung.Keys[swung.StrikeKey].At, swung) { }
    }

    /// <summary>
    /// How a tool in the right fist is swung in a blow: its keys and the index of the one the blow lands in, the tool's
    /// working end in the grip's own frame (<see cref="ArmReach.InRightHand"/>), whether the left fist holds the handle
    /// too, and the most, in degrees, the striking elbow folds reaching out to a mark.
    /// </summary>
    internal sealed record ToolSwing(
        (float At, Pose Pose)[] Keys, int StrikeKey, Vector3 End, bool TwoHanded, float ElbowMost);

    /// <summary>
    /// The least raise of a striking arm, in degrees from hanging, and the most its elbow folds, for a blow reaching
    /// out to a mark; both hands on an axe fold further to cut into a trunk close by.
    /// </summary>
    private const float ArmBehind = -10, ElbowMost = 120, ChopElbowMost = 140;

    // Felling a tree with an axe, picking at rock and at a mine's entrance, hammering on an anvil or bench, and digging out
    // a stump or bush.
    private static readonly Blow Felling = new(new[] { ThingKind.Tree },
        new ToolSwing(ChopKeys, 2, ActorRig.AxeHeadPoint, TwoHanded: true, ChopElbowMost));
    private static readonly Blow CuttingGroundedWood = new([ThingKind.Log, ThingKind.FallenTrunk],
        new ToolSwing(MineKeys, 2, ActorRig.AxeHeadPoint, TwoHanded: true, ChopElbowMost));
    private static readonly Blow Picking = new(new[] { ThingKind.Stone, ThingKind.Iron, ThingKind.Coal, ThingKind.Tin, ThingKind.Saltpeter, ThingKind.Mine, ThingKind.Tunnel, ThingKind.MountainStairs, ThingKind.SulfurQuarry },
        new ToolSwing(MineKeys, 2, ActorRig.PickPoint, TwoHanded: true, ElbowMost));
    private static readonly Blow Hammering = new(new[] { ThingKind.Anvil, ThingKind.Bench, ThingKind.Pier, ThingKind.WeaponStation },
        new ToolSwing(HammerKeys, 2, ActorRig.HammerFace, TwoHanded: false, ElbowMost));
    private static readonly Blow HammeringPipe = new([], new ToolSwing(PipeHammerKeys, 2, ActorRig.HammerFace, TwoHanded: false, ElbowMost));
    private static readonly Blow CuttingStoneBricks = new(new[] { ThingKind.Bench },
        new ToolSwing(BrickKeys, 2, ActorRig.SteelChiselTip, TwoHanded: false, ElbowMost));
    private static readonly Blow Digging = new(new[] { ThingKind.Stump, ThingKind.Bush, ThingKind.Hole }, DigStrike, null);

    /// <summary>The blow an action lands on what it works, or null for an action that lands none.</summary>
    private static Blow? BlowOf(ActorAction action) => action switch {
        ActorAction.Chop or ActorAction.SteelChop => Felling,
        ActorAction.Mine or ActorAction.SteelMine => Picking,
        ActorAction.CutGroundedWood => CuttingGroundedWood,
        ActorAction.Hammer => Hammering,
        ActorAction.RepairPipe => HammeringPipe,
        ActorAction.CutStoneBricks => CuttingStoneBricks,
        ActorAction.Dig => Digging,
        _ => null
    };

    /// <summary>The share of an action's loop at which its blow lands on what it works, or null for no blow.</summary>
    public static float? StrikeShare(ActorAction action) => BlowOf(action)?.StrikeShare;

    /// <summary>
    /// The kinds of thing an action's blow lands on, the first of them the one the animation review stands it against;
    /// none for an action that lands no blow.
    /// </summary>
    public static ReadOnlySpan<ThingKind> Works(ActorAction action) => BlowOf(action)?.Works;

    /// <summary>How far the trunk may lean further back or in than a blow is keyed with, to bring its mark within the arms' reach, and turn either way to face it.</summary>
    private const float AimLeanBack = 12, AimLeanIn = 30, AimTurn = 40;
    /// <summary>Degrees the trunk leans further in for each metre a mark lies past the arms' reach, or back for each metre it lies too near.</summary>
    private const float LeanPerMetre = 90;
    /// <summary>The shares of the arm and tool's full length within which a blow lands without the trunk leaning: the elbow neither locked nor folded tight.</summary>
    private const float ReachMost = .97f, ReachLeast = .55f;
    /// <summary>How far, in metres, a mark moves before the blow is aimed at it again.</summary>
    private const float AimMoves = .001f;

    /// <summary>
    /// Where an actor's blow lands, and how the blow is bent to land there, worked out once and kept while the action
    /// stays and the mark moves less than <see cref="AimMoves"/>: every aimed actor is posed every frame.
    /// </summary>
    public sealed class BlowAim {
        /// <summary>Where the blow lands its tool's working end in the rig's frame, or null to land as keyed.</summary>
        public Vector3? Mark;
        internal bool PickingWall;
        /// <summary>The action and the mark the aim below was worked out for, or null before it is.</summary>
        private (ActorAction Action, Vector3 Mark)? aimed;
        /// <summary>How far a swung tool's blow and the keys after it move to land on the mark.</summary>
        private Pose offset;
        /// <summary>A dig's keys turned and reached out to where the blade goes into the ground.</summary>
        private readonly DigKey[] dig = new DigKey[ActorAnimation.DigKeys.Length];

        /// <summary>How far the blow and keys after it move to land on <paramref name="mark"/>.</summary>
        internal Pose Offset(ActorAction action, ToolSwing swung, Vector3 mark) {
            if (Moved(action, mark)) {
                var blow = swung.Keys[swung.StrikeKey].Pose;
                offset = Minus(Struck(swung.Keys[swung.StrikeKey - 1].Pose, blow, swung, mark), blow);
            }
            return offset;
        }

        /// <summary>
        /// The dig's keys turned and reached out so the blade goes in at <paramref name="spot"/>, metres to the left
        /// and ahead of the hips.
        /// </summary>
        internal ReadOnlySpan<DigKey> AimedDigKeys(Vector2 spot) {
            if (Moved(ActorAction.Dig, new Vector3(spot.X, 0, spot.Y)))
                for (int k = 0; k < dig.Length; k++) dig[k] = Aimed(ActorAnimation.DigKeys[k], spot);
            return dig;
        }

        /// <summary>Whether the aim is to be worked out again for this action and mark, which it is kept for.</summary>
        private bool Moved(ActorAction action, Vector3 mark) {
            bool kept = aimed is (ActorAction was, Vector3 at) && was == action && at.DistanceTo(mark) <= AimMoves;
            if (!kept) aimed = (action, mark);
            return !kept;
        }
    }

    /// <summary>
    /// A blow's key pose moved so the tool's working end lands on <paramref name="mark"/>, or as near it as the body goes.
    /// The right arm is solved to put the tool's end there, as a forearm as long as forearm and tool, the left fist following on
    /// the handle where it holds one; the trunk leans further in where the mark lies past the arm's reach, or back where it lies too near.
    /// </summary>
    private static Pose StrikeAt(Pose blow, ToolSwing swung, Vector3 mark) {
        var end = swung.End;
        var held = new Basis(Vector3.Up, Mathf.DegToRad(blow.Grip)) * end;
        float along = ActorRig.Forearm - held.Y, palm = ActorRig.Palm + held.Z;
        float full = ActorRig.UpperArm + MathF.Sqrt(along * along + palm * palm);
        var shoulder = HumanShape.Standard.Shoulder(false);
        var pose = blow;
        var goal = mark;
        var (best, nearest) = (blow, float.MaxValue);
        for (int i = 0; i < 12; i++) {
            float far = ArmReach.ToTrunk(pose, goal).DistanceTo(shoulder) / full;
            float lean = far > ReachMost ? (far - ReachMost) * full * LeanPerMetre : far < ReachLeast ? (far - ReachLeast) * full * LeanPerMetre : 0;
            pose = pose with { Lean = Math.Clamp(pose.Lean + lean, blow.Lean - AimLeanBack, blow.Lean + AimLeanIn) };
            var (raise, outward, elbow) = ArmReach.ArmTo(ArmReach.ToTrunk(pose, goal), left: false, palm, along);
            pose = pose with { RaiseR = raise, OutR = outward, ElbowR = elbow };
            // The tool's end sits a little to the side of the long forearm's line: the trunk turns that much further round to the
            // mark, and the arm aims part of what is left the other way, keeping the nearest try.
            var lands = ArmReach.InRightHand(pose, end);
            float round = Mathf.RadToDeg(Mathf.AngleDifference(MathF.Atan2(lands.X, lands.Z), MathF.Atan2(mark.X, mark.Z)));
            pose = pose with { Twist = Math.Clamp(pose.Twist + round, blow.Twist - AimTurn, blow.Twist + AimTurn) };
            var miss = mark - ArmReach.InRightHand(pose, end);
            if (miss.LengthSquared() < nearest) (best, nearest) = (pose, miss.LengthSquared());
            if (nearest < 1e-5f) break;
            goal += miss * .7f;
        }
        return swung.TwoHanded ? TwoHanded(best) : best;
    }

    /// <summary>How near a blow's own swing has to pass a mark for the blow to land there by being cut short, in metres.</summary>
    private const float OnTheSwing = .03f;

    /// <summary>
    /// The pose a blow lands on <paramref name="mark"/> in, swung from <paramref name="raised"/> down to <paramref name="blow"/>:
    /// the swing cut short where its tool's working end meets the mark, which is where it first meets what is worked, or, for a
    /// mark the swing passes by, the blow reached out to it (<see cref="StrikeAt"/>).
    /// </summary>
    private static Pose Struck(Pose raised, Pose blow, ToolSwing swung, Vector3 mark) {
        var end = swung.End;
        float Off(float share) => ArmReach.InRightHand(Pose.Lerp(raised, blow, share), end).DistanceSquaredTo(mark);
        const int steps = 24;
        float best = 1, nearest = Off(1);
        for (int i = 0; i < steps; i++) if (Off(i / (float)steps) is float off && off < nearest) (best, nearest) = (i / (float)steps, off);
        // Halve the step round the nearest share until it is a hair wide.
        for (float step = .5f / steps; step > 1e-4f; step /= 2) {
            float before = best;
            if (before - step >= 0 && Off(before - step) is float early && early < nearest) (best, nearest) = (before - step, early);
            if (before + step <= 1 && Off(before + step) is float late && late < nearest) (best, nearest) = (before + step, late);
        }
        var cut = Pose.Lerp(raised, blow, best);
        if (nearest < OnTheSwing * OnTheSwing) return cut;
        // An arm swung back behind the trunk or folded tight to reach a mark close in is no blow: the swing passes as near as it goes.
        var reached = StrikeAt(blow, swung, mark);
        return reached.RaiseR < ArmBehind || reached.ElbowR > swung.ElbowMost ? cut : reached;
    }

    /// <summary>
    /// Where a blow's tool's working end is <paramref name="share"/> of the way through its swing down from the key
    /// before the blow to the blow, from the rig's root; null for an action that swings no tool onto what it works.
    /// What is worked stands in the swing's way; the blow lands where the swing first meets it.
    /// </summary>
    public static Vector3? Swing(ActorAction action, float share) {
        if (BlowOf(action)?.Swung is not ToolSwing swung) return null;
        var (raised, blow) = (swung.Keys[swung.StrikeKey - 1].Pose, swung.Keys[swung.StrikeKey].Pose);
        return ArmReach.InRightHand(Pose.Lerp(raised, blow, share), swung.End);
    }

    /// <summary>A pose with <paramref name="by"/> added to its trunk, head, arms, grip and hip height, which are what a blow moves; the legs are stood again after.</summary>
    private static Pose Plus(Pose pose, Pose by) => pose with {
        Lean = pose.Lean + by.Lean,
        Twist = pose.Twist + by.Twist,
        Head = pose.Head + by.Head,
        Sway = pose.Sway + by.Sway,
        RaiseL = pose.RaiseL + by.RaiseL,
        OutL = pose.OutL + by.OutL,
        ElbowL = pose.ElbowL + by.ElbowL,
        RaiseR = pose.RaiseR + by.RaiseR,
        OutR = pose.OutR + by.OutR,
        ElbowR = pose.ElbowR + by.ElbowR,
        Hips = pose.HipHeight + by.Hips,
        Grip = pose.Grip + by.Grip
    };

    /// <summary>How far one pose's trunk, head, arms, grip and hip height are from another's, for <see cref="Plus"/>.</summary>
    private static Pose Minus(Pose pose, Pose from) => new(
        Lean: pose.Lean - from.Lean, Twist: pose.Twist - from.Twist, Head: pose.Head - from.Head, Sway: pose.Sway - from.Sway,
        RaiseL: pose.RaiseL - from.RaiseL, OutL: pose.OutL - from.OutL, ElbowL: pose.ElbowL - from.ElbowL,
        RaiseR: pose.RaiseR - from.RaiseR, OutR: pose.OutR - from.OutR, ElbowR: pose.ElbowR - from.ElbowR,
        Hips: pose.HipHeight - from.HipHeight, Grip: pose.Grip - from.Grip);

    /// <param name="crafting">Something is being made by hand, which the player squats over while standing still.</param>
    public static ActorAction PlayerAction(
        ThingKind? resourceKind,
        bool gathering,
        bool moving,
        Inventory backpack,
        bool sprinting = false,
        RecipeDef? crafting = null,
        bool fitting = false,
        string? selected = null,
        bool clearingMine = false) {
        if (moving && Barrel.FilledIn(backpack) != null) return ActorAction.Walk;
        if (moving) return sprinting ? ActorAction.Run : ActorAction.Jog;
        if (!gathering || resourceKind == null) return crafting == null ? ActorAction.Idle : crafting.Tool == "mortar" ? ActorAction.Grind : ActorAction.Craft;

        return resourceKind switch {
            ThingKind.Tree => backpack["steel_axe"] > 0 ? ActorAction.SteelChop : ActorAction.Gather,
            ThingKind.Log when selected == HandheldSaw.Item && backpack[HandheldSaw.Item] > 0 => ActorAction.SawLog,
            ThingKind.Log or ThingKind.FallenTrunk => backpack["steel_axe"] > 0 ? ActorAction.CutGroundedWood : ActorAction.Idle,
            ThingKind.Stone or ThingKind.Iron or ThingKind.Coal or ThingKind.Tin or ThingKind.Saltpeter => backpack["steel_pick"] > 0 ? ActorAction.SteelMine : ActorAction.Gather,
            ThingKind.LeafSpot when backpack["rake"] > 0 => ActorAction.Rake,
            ThingKind.Berries or ThingKind.Water or ThingKind.WolfCorpse or ThingKind.LeafSpot or ThingKind.Nettle or ThingKind.SulfurDeposit => ActorAction.Gather,
            ThingKind.Stump or ThingKind.Bush or ThingKind.Hole => backpack["steel_shovel"] > 0 ? ActorAction.Dig : ActorAction.Idle,
            ThingKind.Mine => fitting ? ActorAction.Hammer : clearingMine ? ActorAction.Dig : ActorAction.SteelMine,
            ThingKind.MountainStairs when fitting => ActorAction.Hammer,
            ThingKind.Tunnel or ThingKind.MountainStairs when backpack["steel_pick"] > 0 => ActorAction.SteelMine,
            ThingKind.Pier => fitting ? ActorAction.Hammer : ActorAction.Idle,
            _ => ActorAction.Idle
        };
    }

    /// <summary>
    /// Rounds of work in a batch of something twisted by hand, and the share of each round its mallet blows take:
    /// for rope at a bench, 10 seconds made twice as fast, two blows in 1.2 seconds and then 1.3 seconds of twisting.
    /// </summary>
    public const float TwistRounds = 2, TwistBlowShare = .48f;

    /// <summary>What someone working at a station does there.</summary>
    public static ActorAction StationAction(Thing station, GameData data) => station.Kind switch {
        ThingKind.WeaponStation when WeaponService.Active(station) => ActorAction.Pack,
        // A shell is pressed by holding the lever down; casings are cut and a shotgun built with blows on the top.
        ThingKind.WeaponStation when station.Recipe == Shotguns.Shell => ActorAction.PressLever,
        ThingKind.SteamPress => ActorAction.PressLever,
        ThingKind.Bench when station.Recipe == "stone_brick" => ActorAction.CutStoneBricks,
        // Rope is beaten with the mallet and twisted by hand in turn, as far as the batch has come.
        ThingKind.Bench when data.Recipes.TryGetValue(station.Recipe, out var twisted) && twisted.Twists => station.Progress / twisted.Seconds * TwistRounds % 1 < TwistBlowShare ? ActorAction.Hammer : ActorAction.TwistRope,
        ThingKind.Packer => ActorAction.Pack,
        // The mortar's recipes are ground. Dough at a cooking table and a bench recipe that needs no tool are worked by hand as goods are packed.
        ThingKind.Cooktable or ThingKind.Bench when data.Recipes.TryGetValue(station.Recipe, out var ground) && ground.Tool == "mortar" => ActorAction.Grind,
        ThingKind.Cooktable => ActorAction.Pack,
        ThingKind.Bench when data.Recipes.TryGetValue(station.Recipe, out var assembled) && assembled.Tool == "" => ActorAction.Pack,
        _ => ActorAction.Hammer
    };

    public static ActorAction WorkerAction(Worker worker, Thing? assignment, bool moving, GameData data) {
        switch (worker.WaterAction) {
            case WorkerWaterAction.Fill: return ActorAction.FillVessel;
            case WorkerWaterAction.ClimbUp or WorkerWaterAction.ClimbDown: return ActorAction.ClimbLadder;
            case WorkerWaterAction.Pour: return ActorAction.PourWater;
        }
        // The sign hides any load in the worker's bag, which stays there until the strike ends.
        if (worker.WageDebt > 0 && !moving) return ActorAction.Protest;
        if (!moving && worker.WorkState is WorkerWorkState.Resting or WorkerWorkState.Perching)
            return worker.WorkState == WorkerWorkState.Perching ? ActorAction.Perch : ActorAction.Sit;
        // A gatherer filling their hands goes on working with what they already hold.
        if (!moving && worker.WorkState == WorkerWorkState.Gathering && (assignment?.IsResource == true || assignment?.Kind == ThingKind.Farm)) {
            return assignment.Kind switch {
                ThingKind.Tree => ActorAction.Chop,
                ThingKind.Log or ThingKind.FallenTrunk => ActorAction.CutGroundedWood,
                ThingKind.Stone or ThingKind.Iron or ThingKind.Coal or ThingKind.Tin or ThingKind.Saltpeter => ActorAction.Mine,
                ThingKind.Stump or ThingKind.Bush => ActorAction.Dig,
                ThingKind.LeafSpot when worker.Tool == "rake" => ActorAction.Rake,
                _ => ActorAction.Gather
            };
        }
        if (assignment is { Kind: ThingKind.Tunnel, TunnelStage: TunnelStage.UtilityTunnel or TunnelStage.BuildLining }) {
            if (worker.WorkState == WorkerWorkState.Digging) return ActorAction.SteelMine;
            if (worker.WorkState == WorkerWorkState.Hammering) return ActorAction.Hammer;
            if (worker.WorkState == WorkerWorkState.TunnelStepping) return ActorAction.Walk;
        }
        if (assignment?.Kind == ThingKind.Tunnel && worker.TunnelPile != 0) {
            if (worker.WorkState == WorkerWorkState.TunnelShoveling) return ActorAction.Dig;
            if (worker.WorkState == WorkerWorkState.TunnelPicking) return ActorAction.PickUp;
            if (worker.WorkState == WorkerWorkState.TunnelStepping) return ActorAction.Walk;
        }
        if (worker.Bag.Count > 0) return ActorAction.Carry;
        if (assignment?.Kind == ThingKind.SulfurQuarry) {
            if (worker.WorkState == WorkerWorkState.Digging) return ActorAction.SteelMine;
            if (SulfurQuarry.CarryingToPallet(worker)) return ActorAction.Carry;
            if (worker.WorkState == WorkerWorkState.QuarryCollecting) return ActorAction.PickUp;
        }
        if (assignment?.SteamPress is { } press && press.Operator == -worker.Id) return ActorAction.PressLever;
        if (moving) return ActorAction.Walk;

        return worker.WorkState switch {
            WorkerWorkState.Pumping => assignment?.Kind == ThingKind.Pump ? ActorAction.PumpWater : ActorAction.Pump,
            WorkerWorkState.Repairing => ActorAction.Hammer,
            WorkerWorkState.Hammering when assignment != null && assignment.Kind != ThingKind.SteamPress && (World.Worked(assignment.Kind) || assignment.Kind is ThingKind.Mine or ThingKind.Pier or ThingKind.Tunnel or ThingKind.MountainStairs) => StationAction(assignment, data),
            WorkerWorkState.Digging when assignment?.Kind == ThingKind.MountainStairs => ActorAction.SteelMine,
            WorkerWorkState.Digging when assignment?.Kind == ThingKind.Tunnel && worker.Tool == "steel_shovel" => ActorAction.Dig,
            WorkerWorkState.Digging when assignment?.Kind == ThingKind.Mine => worker.Tool == "steel_shovel" ? ActorAction.Dig : ActorAction.SteelMine,
            WorkerWorkState.Digging => ActorAction.Mine,
            _ => ActorAction.Idle
        };
    }
}

