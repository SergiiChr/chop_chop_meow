using System;
using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static Checks;

/// <summary>
/// Checks that a blow counts where it is drawn to land: the game's verdict on a swing against the wolf's own model and the
/// tool as the player's model holds it, for wolves all round the swing, near and far, turned every way.
/// </summary>
public static class WolfHitChecks {
    public static void Run() {
        Test(CheckAWolfsDrawnSlicesFollowItsModel);
        Test(CheckABlowCountsWhereItIsDrawnToLand);
        Test(CheckASweepClipsAHeadAndPassesOverABack);
    }

    /// <summary>The points of a standing wolf's model, from its middle: X to its side, Y up, Z the way it faces.</summary>
    private static Vector3[] WolfPoints() {
        var model = new WolfModel();
        model.Stand(0, 1, false);
        var mesh = (MeshInstance3D)model.Root.FindChildren("*", "MeshInstance3D", true, false)[0];
        var points = (Vector3[])mesh.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex];
        model.Root.Free();
        return points;
    }

    private static void CheckAWolfsDrawnSlicesFollowItsModel() {
        var points = WolfPoints();
        foreach (var (from, half, low, high) in WolfBodies.Drawn) {
            float wide = 0, bottom = float.MaxValue, top = float.MinValue;
            int count = 0;
            foreach (var p in points)
                if (p.Z >= from && p.Z < from + WolfBodies.Slice) { wide = Math.Max(wide, Math.Abs(p.X)); bottom = Math.Min(bottom, p.Y); top = Math.Max(top, p.Y); count++; }
            // A slice between the legs has too few points of its own to measure its belly by.
            if (count < 20) continue;
            Require(Math.Abs(wide - half) < .05f && Math.Abs(top - high) < .05f && Math.Abs(Math.Max(0, bottom) - low) < .06f,
                $"the wolf's slice from {from:0.0} m should be as its model is, {wide:0.00} m to a side and {Math.Max(0, bottom):0.00} to {top:0.00} m up, not {half}, {low} to {high}");
        }
    }

    /// <summary>
    /// The axe's head and handle through its stroke as the player's model carries them, from the player's feet: X to
    /// their left, Y up, Z the way they aim, each with how far round it reaches.
    /// </summary>
    private static List<(Vector3 At, float Reach)> DrawnStroke(ActorRig rig, ActorAction action) {
        var stroke = new List<(Vector3, float)>();
        var (from, until) = Swings.BladeStroke(action);
        for (float time = from; time <= until + .0001f; time += 1 / 160f) {
            rig.Show(ActorAnimation.PoseAt(action, time, false), ActorAnimation.Tool(action), false);
            Vector3 head = rig.AxeHead, fist = rig.Fist(false);
            stroke.Add((head, Swings.BladeRadius));
            for (int i = 0; i < 4; i++) stroke.Add((fist.Lerp(head, i / 4f), Swings.HandleRadius));
        }
        return stroke;
    }

    /// <summary>
    /// How far the drawn tool stays from the wolf's model through its stroke, beyond its reach, in metres.
    /// A blow lands as near as it cannot be told from touching: a chop anywhere on the wolf, and a <paramref name="sweep"/>
    /// only from the shoulders forward, where the wolf stands at its blade's height.
    /// </summary>
    private static float DrawnGap(List<(Vector3 At, float Reach)> stroke, Vector3[] wolfPoints, Wolf wolf, bool sweep) {
        var ahead = Vector2.FromAngle(wolf.Heading);
        var side = BodySide.Out(ahead, BodySide.Left);
        float gap = float.MaxValue;
        // The swing is aimed along +X of the ground from its middle, its left toward -Y.
        var aim = Vector2.Right;
        var left = BodySide.Out(aim, BodySide.Left);
        foreach (var (at, reach) in stroke) {
            var ground = left * at.X + aim * at.Z - wolf.Pos;
            var inWolf = new Vector3(ground.Dot(side), at.Y, ground.Dot(ahead));
            float nearest = float.MaxValue, front = float.MaxValue;
            for (int i = 0; i < wolfPoints.Length; i += Thinned) {
                float away = wolfPoints[i].DistanceSquaredTo(inWolf);
                nearest = Math.Min(nearest, away);
                if (wolfPoints[i].Z >= WolfBodies.Shoulders) front = Math.Min(front, away);
            }
            gap = Math.Min(gap, sweep ? Math.Min(MathF.Sqrt(nearest), MathF.Sqrt(front) - Swings.NearMiss) - reach : MathF.Sqrt(nearest) - reach - Swings.NearMiss);
        }
        return gap;
    }

    /// <summary>
    /// A drawn tool within this of the model's skin has gone into it, since the skin's points lie this far apart, and must
    /// count as a hit to within as much again; one further off than <see cref="Clear"/> has plainly missed and must not.
    /// Between the two the model alone does not settle it.
    /// </summary>
    private const float Touching = .03f, Clear = .12f;
    /// <summary>Every how many of the model's points the tool is measured against, which keeps the check quick.</summary>
    private const int Thinned = 6;

    private static void CheckABlowCountsWhereItIsDrawnToLand() {
        var wolfPoints = WolfPoints();
        var rig = new ActorRig(ActorSkin.Player);
        foreach (var action in new[] { ActorAction.SteelAxeSwing, ActorAction.SteelAxeSweep }) {
            var stroke = DrawnStroke(rig, action);
            int hits = 0, misses = 0;
            for (float distance = .5f; distance <= 2.01f; distance += .15f)
                for (float bearing = -60; bearing <= 60; bearing += 20)
                    for (float turn = 0; turn < 360; turn += 45) {
                        var wolf = new Wolf { Pos = Vector2.Right.Rotated(Mathf.DegToRad(bearing)) * distance, Heading = Mathf.DegToRad(turn) };
                        float drawn = DrawnGap(stroke, wolfPoints, wolf, action == ActorAction.SteelAxeSweep);
                        float counted = Swings.BladeGap(action, Vector2.Zero, Vector2.Right, wolf, 0, 9);
                        string where = $"{action} at a wolf {distance:0.00} m off, {bearing:0} degrees off the aim, turned {turn:0}";
                        if (drawn <= Touching) { hits++; Require(counted <= Touching, $"{where} is drawn {drawn:0.00} m into it but counts as {counted:0.00} m clear"); }
                        if (drawn >= Clear) { misses++; Require(counted > 0, $"{where} is drawn {drawn:0.00} m clear of it but counts as a hit"); }
                    }
            Require(hits > 20 && misses > 20, $"{action} should be drawn both into and clear of wolves round it, not {hits} and {misses} times");
        }
        rig.Root.Free();
    }

    /// <summary>
    /// The sideways sweep is drawn at the height a wolf carries its head: it clips that, the neck and the shoulders, and
    /// passes over the back behind them.
    /// </summary>
    private static void CheckASweepClipsAHeadAndPassesOverABack() {
        float Gap(float distance, float turn) => Swings.BladeGap(ActorAction.SteelAxeSweep, Vector2.Zero, Vector2.Right,
            new Wolf { Pos = Vector2.Right * distance, Heading = Mathf.DegToRad(turn) }, 0, 9);
        Require(Gap(1.7f, 180) <= 0, "a sweep should clip the head of a wolf facing the player from 1.7 m, where the blade passes");
        Require(Gap(.6f, 0) <= 0, "a sweep should clip the head of a wolf facing away at the player's feet, where the blade passes");
        Require(Gap(1.1f, 180) <= 0, "a sweep should clip a wolf facing the player from 1.1 m, whose head and neck the axe passes just over");
        Require(Gap(1.4f, 0) > 0, "a sweep should pass over the back of a wolf facing away, whose shoulders the blade does not reach");
        // As a player met it: a wolf walking past and away, the blade passing a hand over its shoulders beside the neck.
        var passing = new Wolf { Pos = new Vector2(1.143f, .06f), Heading = Mathf.DegToRad(44) };
        Require(Swings.BladeGap(ActorAction.SteelAxeSweep, Vector2.Zero, Vector2.Right, passing, 0, 9) <= 0,
            "a sweep that passes a hand over a wolf's shoulders, beside its neck, should clip it");
    }
}
