using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The centered route a tracked machine can use through the narrow utility tunnel.</summary>
internal static class AutomatonUtilityTunnel {
    private const float LaneTolerance = .02f, ValleyApronDepth = -3.1f, BadlandsApronDepth = 2.5f;
    private const float StandBack = Automatons.Length / 2 + TunnelTerrain.WallClearance + .04f;
    internal static readonly float Heading = Vector2.Down.AngleTo(TunnelTerrain.Inward);
    internal static readonly Vector2 ValleyApron = TunnelTerrain.At(ValleyApronDepth);
    private static readonly Vector2 BadlandsApron = TunnelTerrain.At(TunnelTerrain.Length + BadlandsApronDepth);
    internal static Vector2 Stand(TunnelProject project) => project.DigFace - TunnelTerrain.Inward * StandBack;

    internal static bool Contains(Vector2 at) {
        float along = TunnelTerrain.Along(at);
        return along >= -TunnelTerrain.ValleyApron && along <= TunnelTerrain.Length + TunnelTerrain.BadlandsApron
            && TunnelTerrain.OnBed(at, TunnelTerrain.WideHalfWidth);
    }

    internal static bool InLane(Vector2 at, float openLength) => Math.Abs(TunnelTerrain.Across(at)) < LaneTolerance
        && TunnelTerrain.Along(at) > ValleyApronDepth + LaneTolerance
        && TunnelTerrain.Along(at) < (openLength < TunnelTerrain.Length ? openLength : TunnelTerrain.Length + BadlandsApronDepth - LaneTolerance);

    internal static bool InLane(TunnelProject project, Vector2 at) => project.Stage != TunnelStage.Unmarked && InLane(at, project.OpenLength);

    /// <summary>Snaps a move inside the passage to its center, or keeps the tracks aligned until the machine reaches the exit apron.</summary>
    internal static (Vector2 End, bool Exits)? MoveLeg(TunnelProject project, Vector2 from, Vector2 destination) {
        if (project.Stage == TunnelStage.Unmarked) return null;
        float along = TunnelTerrain.Along(destination);
        bool inside = along > ValleyApronDepth + LaneTolerance && along < TunnelTerrain.Length + BadlandsApronDepth - LaneTolerance
            && TunnelTerrain.OnBed(destination, project.HalfWidthAt(destination));
        bool canEnter = inside && (from.DistanceSquaredTo(ValleyApron) <= LaneTolerance * LaneTolerance
            || project.Stage > TunnelStage.UtilityTunnel && from.DistanceSquaredTo(BadlandsApron) <= LaneTolerance * LaneTolerance);
        if (!canEnter && !InLane(project, from)) return null;
        if (inside) {
            if (project.Stage == TunnelStage.UtilityTunnel) along = Math.Min(along, project.OpenLength - StandBack);
            return (TunnelTerrain.At(along), false);
        }
        return (along > TunnelTerrain.Length && project.Stage > TunnelStage.UtilityTunnel ? BadlandsApron : ValleyApron, true);
    }
}
