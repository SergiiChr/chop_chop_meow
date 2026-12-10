using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static WolfHitSteps;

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

    private static void CheckAWolfsDrawnSlicesFollowItsModel() {
        var points = WolfPoints();
        int measured = 0;
        foreach (var (from, half, low, high) in WolfBodies.Drawn) {
            float wide = 0, bottom = float.MaxValue, top = float.MinValue;
            int count = 0;
            foreach (var p in points)
                if (p.Z >= from && p.Z < from + WolfBodies.Slice) { wide = Math.Max(wide, Math.Abs(p.X)); bottom = Math.Min(bottom, p.Y); top = Math.Max(top, p.Y); count++; }
            // A slice between the legs has too few points of its own to measure its belly by.
            if (count < 20) continue;
            measured++;
            Require(Math.Abs(wide - half) < .05f && Math.Abs(top - high) < .05f && Math.Abs(Math.Max(0, bottom) - low) < .06f,
                $"the wolf's slice from {from:0.0} m should be as its model is, {wide:0.00} m to a side and {Math.Max(0, bottom):0.00} to {top:0.00} m up, not {half}, {low} to {high}");
        }
        Require(measured >= 12, $"most of the wolf's {WolfBodies.Drawn.Length} slices should be measured on its model, not {measured}");
    }

    /// <summary>
    /// A drawn tool within this of the model's skin has gone into it, since the skin's points lie this far apart, and must
    /// count as a hit to within as much again; one further off than <see cref="Clear"/> has plainly missed and must not.
    /// Between the two the model alone does not settle it.
    /// </summary>
    private const float Touching = .03f, Clear = .12f;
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
