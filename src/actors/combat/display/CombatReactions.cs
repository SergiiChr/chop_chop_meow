using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Shapes a brief directional flinch over the actor's current pose without moving their feet.</summary>
internal sealed class CombatReactions {
    private const float Frame = 1 / 60f;
    private const float Duration = 24 * Frame;
    private static readonly Key[] Flinch = [
        new(0,  new(.16f, .11f, .08f, .12f, .05f, .06f)),
        new(2,  new(.73f, .61f, .50f, .20f, .28f, .26f)),
        new(4,  new(1,    1,    .86f, .60f, .68f, .70f)),
        new(7,  new(.70f, .82f, 1,    1,    .85f, 1)),
        new(12, new(.29f, .32f, .56f, .54f, .47f, .52f)),
        new(17, new(-.08f, -.06f, -.09f, .13f, .07f, .16f)),
        new(24, default)
    ];
    private readonly Dictionary<(CombatantKind Kind, int Id), HitAt> reactions = new(8);

    private readonly record struct Key(int Frame, Shape Shape);

    internal readonly record struct Shape(float Lean, float Sway, float Twist, float Head, float Arms, float Elbows) {
        internal static Shape Between(Shape a, Shape b, float t) => new(
            Mathf.Lerp(a.Lean, b.Lean, t), Mathf.Lerp(a.Sway, b.Sway, t), Mathf.Lerp(a.Twist, b.Twist, t),
            Mathf.Lerp(a.Head, b.Head, t), Mathf.Lerp(a.Arms, b.Arms, t), Mathf.Lerp(a.Elbows, b.Elbows, t));
    }

    internal readonly record struct Reaction(Vector2 Direction, float Strength, Shape Shape) {
        internal Pose Apply(Pose pose, float yaw, bool freeHands) {
            if (Strength <= 0) return pose;
            var forward = new Vector2(MathF.Sin(yaw), MathF.Cos(yaw));
            float along = Direction.Dot(forward), across = Direction.Dot(BodySide.Out(forward, BodySide.Right));
            float left = freeHands ? Strength * (.65f + across * .35f) : 0;
            float right = freeHands ? Strength * (.65f - across * .35f) : 0;
            return pose with {
                Lean = pose.Lean + 29 * along * Shape.Lean * Strength,
                Sway = pose.Sway + 22 * across * Shape.Sway * Strength,
                Twist = pose.Twist - 24 * across * Shape.Twist * Strength,
                Head = pose.Head + 21 * Shape.Head * Strength,
                RaiseL = pose.RaiseL + 23 * Shape.Arms * left,
                ElbowL = pose.ElbowL + 19 * Shape.Elbows * left,
                RaiseR = pose.RaiseR + 23 * Shape.Arms * right,
                ElbowR = pose.ElbowR + 19 * Shape.Elbows * right
            };
        }
    }

    internal void Hit(CombatImpact hit, float now) {
        if (hit.Kind is not (CombatantKind.Player or CombatantKind.Worker)) return;
        var actor = (hit.Kind, hit.Id);
        if (hit.Fatal || hit.BoarCharge) { reactions.Remove(actor); return; }
        reactions[actor] = new(hit.At, hit.Direction, now, Mathf.Lerp(.66f, 1, Math.Clamp(hit.Damage / 10, 0, 1)));
    }

    /// <summary>Where the worker took a blow that is still playing, even if their next step has reached the window.</summary>
    internal Vector2? WorkerHit(int id, Vector2 from) => reactions.TryGetValue((CombatantKind.Worker, id), out var hit)
        && hit.Direction.IsEqualApprox(from.DirectionTo(hit.At)) ? hit.At : null;

    internal Reaction At(CombatantKind kind, int id, float now) {
        if (!reactions.TryGetValue((kind, id), out var hit)) return default;
        float frame = (now - hit.Time) / Frame;
        for (int i = 1; i < Flinch.Length; ++i) {
            var next = Flinch[i];
            if (frame > next.Frame) continue;
            var prior = Flinch[i - 1];
            float ease = Mathf.SmoothStep(prior.Frame, next.Frame, frame);
            return new(hit.Direction, hit.Strength, Shape.Between(prior.Shape, next.Shape, ease));
        }
        return default;
    }

    internal void Expire(float now) {
        foreach (var (id, hit) in reactions)
            if (now - hit.Time >= Duration) reactions.Remove(id);
    }

    internal void Clear() => reactions.Clear();

    private readonly record struct HitAt(Vector2 At, Vector2 Direction, float Time, float Strength);
}
