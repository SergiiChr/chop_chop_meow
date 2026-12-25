using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Finishes the cutter's last swing, then scatters the split Wood from the grounded Log.</summary>
internal sealed class LogSplitMotion(HeavyCarryProp log, int cutter, Vector2? stance, float swingStart, float untilStrike) {
    internal static readonly float Strike = ActorAnimation.StrikeShare(ActorAction.CutGroundedWood)!.Value * ActorAnimation.Duration(ActorAction.CutGroundedWood);
    private const float ContactLead = .075f, ContactTolerance = .02f;
    private const float FollowThrough = .14f, ScatterSeconds = .32f, FadeAt = .48f, EndAt = .85f;
    private static readonly HeavyLoad Load = HeavyLoad.Of(ThingKind.Log)!.Value;
    private static readonly Mesh Piece = ItemShape.Build("wood");
    private static readonly Vector3 PieceHalf = Piece.GetAabb().Size * .5f;
    private static readonly Material Grain = ItemShape.Material("wood", "af8053")!;
    private static readonly (float Along, float Spread, float Turn, float Rise, float Length)[] Poses = [
        (-1.02f, -.32f, -27, .08f, 1.58f), (-.34f, .38f, 34, .15f, 1.71f),
        (.34f, -.40f, 28, .12f, 1.66f), (1.02f, .25f, -19, .07f, 1.52f)
    ];

    private MeshInstance3D[]? pieces;
    private float age;
    private float? splitAt;

    internal bool AtStrike { get; private set; }
    internal bool ShowingPieces => pieces != null;
    internal int Cutter => cutter;
    internal bool FinishingSwing => age <= untilStrike + FollowThrough;
    internal bool Finished => age - splitAt >= EndAt;
    internal Vector2 Center => log.Center;
    internal Vector3 AxeMark => log.Root.GlobalPosition + Vector3.Up * (Load.Height * .5f);
    internal bool AtAimedStrike { get; private set; }
    internal float SwingTime => AtAimedStrike ? Strike : age < untilStrike
        ? Mathf.Lerp(swingStart, Strike, age / untilStrike) : Strike + age - untilStrike;

    // Keep the cutter's feet planted until the blow lands, then ease back to their walking position.
    internal Vector2 StandAt(Vector2 at) => stance is Vector2 feet
        ? feet.Lerp(at, AtAimedStrike ? 0 : Mathf.SmoothStep(0, FollowThrough, age - untilStrike)) : at;

    internal static void Warm(Node3D stage) {
        Add(stage, Piece, Grain, Vector3.Zero);
        WarmFades(Grain);
    }

    internal void Advance(float dt) {
        AtAimedStrike = (age < untilStrike || age == 0) && age + dt >= untilStrike;
        age += dt;
        AtStrike = false;
    }

    /// <summary>Tests the axe head against the grounded Log, allowing for its faceted bark and a frame of travel.</summary>
    internal bool Touches(Vector3 head) {
        var local = log.Root.ToLocal(head);
        float radius = Load.Width * .5f + ContactTolerance;
        return Math.Abs(local.X) <= Load.HalfLength + ContactTolerance && local.Y * local.Y + local.Z * local.Z <= radius * radius;
    }

    // When the axe meets the bark early, split there. The aimed strike still finishes off screen or on a skipped pose.
    internal Vector3? Contact(ActorRig? rig) {
        if (splitAt.HasValue) return null;
        Vector3? hit = null;
        if (SwingTime >= Strike - ContactLead && rig is { ToolShown: "steel_axe", Root.Visible: true }) {
            var head = rig.Root.GlobalTransform * rig.AxeHead;
            if (Touches(head)) hit = head;
        }
        if (hit == null && age >= untilStrike) hit = AxeMark;
        if (hit.HasValue) { splitAt = age; AtStrike = true; }
        return hit;
    }

    internal bool ShowPieces(World world) {
        if (splitAt is not float hit) return true;
        float sinceStrike = age - hit;
        if (Finished) return false;
        if (pieces == null) {
            log.Body.Hide();
            pieces = new MeshInstance3D[Poses.Length];
            for (int i = 0; i < pieces.Length; i++) pieces[i] = Add(log.Root, Piece, Grain, Vector3.Zero);
        }
        float flight = Math.Min(1, sinceStrike / ScatterSeconds);
        float outwards = 1 - (1 - flight) * (1 - flight);
        var along = Vector2.FromAngle(log.Angle);
        var across = new Vector2(-along.Y, along.X);
        float rest = log.Root.GlobalPosition.Y - Load.Height * .5f;
        for (int i = 0; i < pieces.Length; i++) {
            var (offset, spread, turn, rise, length) = Poses[i];
            Vector2 at = log.Center + along * (offset * (1 + .18f * outwards)) + across * (spread * outwards);
            var turnOnGround = new Basis(Vector3.Up, -log.Angle + Mathf.Pi / 2 + Mathf.DegToRad(turn) * outwards);
            var tumble = new Basis(Vector3.Right, MathF.Sign(spread) * .65f * 4 * flight * (1 - flight));
            var basis = (turnOnGround * tumble).ScaledLocal(new Vector3(1.27f, 1.32f, length));
            // Support the lowest corner as the pieces tip, even where the Log was cut beside a tread.
            float support = Math.Abs(basis.X.Y) * PieceHalf.X + Math.Abs(basis.Y.Y) * PieceHalf.Y + Math.Abs(basis.Z.Y) * PieceHalf.Z;
            float lift = rise * 4 * flight * (1 - flight);
            pieces[i].GlobalTransform = new Transform3D(basis, WorldView.To3(at, world.WalkingHeight(at, rest) + support + lift));
            SetFade(pieces[i], Grain, Mathf.SmoothStep(FadeAt, EndAt, sinceStrike));
        }
        return true;
    }
}
