using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The ladder up a cabin's side to its roof barrel, in the cabin's own frame, and the way a worker carrying water goes
/// up it, across the roof to pour and back down. The game moves the worker along this way and the view poses them on it,
/// so a worker is drawn where the game has them.
/// </summary>
internal static class CabinLadder {
    public const float LadderX = 1.58f, LadderWidth = .48f;
    public static readonly float LadderZ = BarrelHaul.LadderApproach.Y;
    public const float FirstRung = .24f, RungSpacing = .28f;
    public const int RungCount = 10;
    /// <summary>How far the top of a rung, where a boot stands, is above its middle.</summary>
    private const float RungTop = .02f;
    /// <summary>Where a worker stands at the ladder's foot, steps off it onto the roof, and stands to pour.</summary>
    public static readonly Vector3 LadderApproach = new(BarrelHaul.LadderApproach.X, 0, LadderZ);
    public static readonly Vector3 RoofEntry = new(1.18f, CabinRoof.RoofSurface(LadderZ), LadderZ);
    public static readonly Vector3 PourStand = new(.25f, CabinRoof.RoofSurface(.62f), .62f);
    /// <summary>The share of a climb spent on the rungs, and by which the worker has stepped off them onto the roof.</summary>
    public const float LadderShare = .69f, RoofEdgeShare = .82f;

    /// <summary>How high above the cabin's floor a boot stands on rung <paramref name="index"/>, counted from 0 at the bottom; the ground below that.</summary>
    public static float Rung(int index) => index < 0 ? 0 : FirstRung + index * RungSpacing + RungTop;

    /// <summary>
    /// How high the top rung's boot is above where a worker's body is held while they step off it onto the roof.
    /// </summary>
    private const float StepOffDrop = .20f;

    /// <summary>
    /// Where the ground point under a worker's body is, in the cabin's frame, <paramref name="climb"/> of the way from the
    /// ladder's foot to the pouring spot on the roof: up the rungs, over the top onto the roof and two short steps across it.
    /// </summary>
    public static Vector3 Climb(float climb) {
        if (climb > RoofEdgeShare) {
            var onRoof = RoofEntry.Lerp(PourStand, (climb - RoofEdgeShare) / (1 - RoofEdgeShare));
            return onRoof with { Y = CabinRoof.RoofSurface(onRoof.Z) };
        }
        var foot = LadderApproach;
        if (climb > LadderShare) {
            float move = Mathf.SmoothStep(0, 1, (climb - LadderShare) / (RoofEdgeShare - LadderShare));
            return new Vector3(foot.X, Rung(RungCount - 1) - StepOffDrop, foot.Z).Lerp(RoofEntry, move);
        }
        float rungs = climb / LadderShare * RungCount;
        int stepIndex = Math.Min((int)rungs, RungCount - 1);
        float phase = rungs - stepIndex;
        float nearRoof = Mathf.SmoothStep(RungCount - 2, RungCount, rungs);
        return foot + Vector3.Up * Math.Max(0, Mathf.Lerp(Rung(stepIndex - 1), Rung(stepIndex), phase) - .10f - .10f * nearRoof);
    }

    /// <summary>
    /// Where the ground point under a worker's body is, in the cabin's frame, <paramref name="progress"/> through a step of
    /// a roof barrel's filling: climbing up, pouring at the barrel, or climbing back down.
    /// </summary>
    public static Vector3 Feet(WorkerWaterAction action, float progress) => action switch {
        WorkerWaterAction.Pour => PourStand,
        WorkerWaterAction.ClimbDown => Climb(1 - progress),
        _ => Climb(progress)
    };
}
