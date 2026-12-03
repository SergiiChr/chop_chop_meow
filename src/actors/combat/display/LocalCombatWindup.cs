using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A guest begins raising their weapon while the host checks the order. Only the host's swing can strike.</summary>
internal sealed class LocalCombatWindup {
    private const float DrawSeconds = .09f, WaitSeconds = .36f, ReleaseSeconds = .10f;
    private enum Grip { Fist, Axe, Torch, Weapon }
    private int order, actor, warp;
    private Grip grip;
    private string? axe;
    private WeaponSwing? weapon;
    private Vector2 aim;
    private float age, release;
    private float? drawnYaw;
    private bool pending, accepted, fromReady;
    private (ActorAction Action, Vector2 Aim)? confirmation;

    public void Request(World world, int order, Command command, bool fromReady) {
        string? item = string.IsNullOrEmpty(command.Item) ? null : command.Item;
        Grip grip;
        if (command.Verb == Verb.Torch) {
            if (!world.TorchLit || world.Me.TorchStowed || world.Me.TorchKindling > 0) return;
            grip = Grip.Torch;
        } else if (command.Verb == Verb.Attack) {
            if (item != null && (world.Me.Backpack.Free(item) == 0 || !world.IsWeapon(item) || item == World.TorchItem)) return;
            item ??= world.BestTool("axe");
            grip = item == null ? Grip.Fist : WeaponSwing.ForItem(item) != null ? Grip.Weapon : Grip.Axe;
        } else return;
        (this.order, actor, warp) = (order, world.Me.Id, world.Me.Warp);
        this.fromReady = fromReady;
        (this.grip, axe, weapon) = (grip, grip == Grip.Axe ? item : null, grip == Grip.Weapon ? WeaponSwing.ForItem(item!) : null);
        aim = command.At.IsZeroApprox() ? Vector2.Down : command.At.Normalized();
        age = release = 0; drawnYaw = null;
        pending = true; accepted = false; confirmation = null;
    }

    public void Confirm(int order, ActorAction action, Vector2 aim) {
        if (pending && this.order == order && Swings.IsSwing(action)) confirmation = (action, aim);
    }

    public void Acted(ActorAction action, Vector2 aim) {
        if (!Swings.IsSwing(action)) return;
        if (pending && confirmation == (action, aim)) {
            pending = false; accepted = true; confirmation = null;
        } else Clear();
    }

    public void Reject(int order) {
        if (!pending || this.order != order) return;
        pending = false; confirmation = null;
    }

    public void Clear() {
        pending = accepted = false; confirmation = null;
        age = 0; release = ReleaseSeconds; drawnYaw = null;
    }

    public void RememberYaw(float? yaw) {
        if (pending) drawnYaw = yaw;
    }

    /// <summary>On confirmation, finish turning from the heading that was actually drawn, before the swing can land.</summary>
    public float? Heading(float aimYaw) => accepted && release < ReleaseSeconds && drawnYaw is float from
        ? from + Mathf.AngleDifference(from, aimYaw) * Mathf.SmoothStep(0, ReleaseSeconds, release) : null;

    public void Step(World world, float dt) {
        if (world.Me.Id != actor || world.Me.Warp != warp || world.Occupied || world.Sheltered != 0 || world.Me.SurfaceCrossing.Crossing != null) {
            Clear();
            return;
        }
        if (!pending) { release += dt; return; }
        age += dt;
        if (age >= WaitSeconds) Reject(order);
    }

    public Drawing Shown(bool firstPerson, bool underground, bool low) {
        if (age <= 0 || release >= ReleaseSeconds) return default;
        float phase = Math.Min(1, age / DrawSeconds);
        float raise = 1 - (1 - phase) * (1 - phase);
        // These hands start below the eye. Bring them just onto the lower edge of the picture, not back through it a frame later.
        if (firstPerson && fromReady && grip != Grip.Weapon && !low) raise = Math.Max(.87f + .13f * phase, raise);
        float weight = raise * (1 - Mathf.SmoothStep(0, ReleaseSeconds, release));
        var keys = (firstPerson && !low, grip) switch {
            (true, Grip.Fist) => EyeFistKeys,
            (true, Grip.Axe) => EyeAxeKeys,
            (true, Grip.Torch) => EyeTorchKeys,
            (_, Grip.Axe) => AxeKeys,
            (_, Grip.Torch) => TorchKeys,
            _ => FistKeys
        };
        return new(ActorAnimation.Flow(phase, keys), weight, aim, axe, weapon, grip == Grip.Torch,
            accepted, firstPerson && underground, low);
    }

    // Raise to a guard, then draw the elbow back. The forward blow belongs to the authoritative swing.
    private static readonly (float At, Pose Pose)[] FistKeys = [
        (0, new Pose(RaiseL: 36, OutL: -7, ElbowL: 68, RaiseR: 35, OutR: -6, ElbowR: 75)),
        (.55f, new Pose(Twist: 7, RaiseL: 55, OutL: -11, ElbowL: 98, RaiseR: 53, OutR: -11, ElbowR: 91)),
        (1, new Pose(Twist: 15, RaiseL: 54, OutL: -12, ElbowL: 109, RaiseR: 46, OutR: -9, ElbowR: 120))
    ];

    // An axe's first lift is shared by the overhead blow and the sweep, whose order only the host knows.
    private static readonly (float At, Pose Pose)[] AxeKeys = [
        (0, new Pose(RaiseR: 30, OutR: -12, ElbowR: 28, Grip: 10)),
        (.55f, new Pose(Twist: 8, RaiseR: 54, OutR: -21, ElbowR: 34, Grip: 22)),
        (1, new Pose(Twist: 15, Lean: 2, RaiseR: 67, OutR: -27, ElbowR: 42, Grip: 36))
    ];

    private static readonly (float At, Pose Pose)[] TorchKeys = [
        (0, new Pose(RaiseL: 30, OutL: 4, ElbowL: 60)),
        (.55f, new Pose(Twist: 7, RaiseL: 41, OutL: 15, ElbowL: 55)),
        (1, new Pose(Twist: 17, RaiseL: 47, OutL: 28, ElbowL: 44))
    ];

    private static readonly (float At, Pose Pose)[] EyeFistKeys = [
        (0, new Pose(RaiseL: 77, OutL: -8, ElbowL: 64, RaiseR: 78, OutR: -9, ElbowR: 64)),
        (.55f, new Pose(Twist: 5, RaiseL: 81, OutL: -9, ElbowL: 66, RaiseR: 80, OutR: -7, ElbowR: 62)),
        (1, new Pose(Twist: 9, RaiseL: 84, OutL: -7, ElbowL: 65, RaiseR: 77, OutR: -8, ElbowR: 75))
    ];

    private static readonly (float At, Pose Pose)[] EyeAxeKeys = [
        (0, new Pose(RaiseR: 68, OutR: -17, ElbowR: 48, Grip: 16)),
        (.55f, new Pose(Twist: 6, RaiseR: 75, OutR: -22, ElbowR: 49, Grip: 24)),
        (1, new Pose(Twist: 12, RaiseR: 79, OutR: -27, ElbowR: 54, Grip: 34))
    ];

    private static readonly (float At, Pose Pose)[] EyeTorchKeys = [
        (0, new Pose(RaiseL: 63, OutL: 7, ElbowL: 52)),
        (.55f, new Pose(Twist: 5, RaiseL: 67, OutL: 16, ElbowL: 50)),
        (1, new Pose(Twist: 11, RaiseL: 68, OutL: 25, ElbowL: 46))
    ];

    internal readonly record struct Drawing(Pose Key, float Weight, Vector2 Aim, string? Axe, WeaponSwing? Weapon,
        bool Torch, bool Accepted, bool FixedEyes, bool Low) {
        public bool Active => Weight > 0;

        public Pose Apply(Pose pose, float yaw, bool leftHeld, bool rightHeld, out WeaponSwing.Frame? held) {
            held = null;
            float turn = Math.Clamp(Mathf.RadToDeg(Mathf.AngleDifference(yaw, ActorAnimation.Yaw(Aim, yaw))), -65, 65);
            var upper = FixedEyes ? pose : pose with { Twist = Key.Twist + turn * .55f, Lean = pose.Lean + Key.Lean };
            if (Weapon is WeaponSwing weapon && !rightHeld) {
                // Sample only the beginning of the existing grip path. Even a long wait cannot enter an active swing.
                float time = Math.Min(.19f * weapon.Duration, weapon.ActiveFrom * .6f);
                var key = weapon.PoseAt(time);
                if (!FixedEyes) upper = upper with { Twist = key.Twist + turn * .55f, Lean = pose.Lean + key.Lean * .3f };
                upper = Right(upper, key);
                if (!leftHeld) upper = Left(upper, key);
                var frame = weapon.At(time);
                if (Low) {
                    var bent = weapon.BentSwing(upper, time, out var tilt);
                    upper = leftHeld ? Left(bent, pose) : bent;
                    frame = frame with { Turn = tilt * frame.Turn };
                }
                held = frame;
            } else if (Torch) {
                if (!leftHeld) upper = Left(upper, Key);
            } else if (!rightHeld) {
                upper = Right(upper, Key);
                if (!leftHeld) {
                    if (Axe != null) upper = ActorAnimation.TwoHanded(upper);
                    else upper = Left(upper, Key);
                }
            }
            return Pose.Lerp(pose, upper, Weight);
        }

        private static Pose Left(Pose pose, Pose key) => pose with {
            RaiseL = key.RaiseL,
            OutL = key.OutL,
            ElbowL = key.ElbowL,
            ArmRollL = key.ArmRollL
        };

        private static Pose Right(Pose pose, Pose key) => pose with {
            RaiseR = key.RaiseR,
            OutR = key.OutR,
            ElbowR = key.ElbowR,
            ArmRollR = key.ArmRollR,
            Grip = key.Grip
        };
    }
}
