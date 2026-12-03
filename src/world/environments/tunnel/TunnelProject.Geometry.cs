using System;
using Godot;

namespace ChopChopMeow;

public sealed partial class TunnelProject {
    internal const float DigReach = 1.35f;
    internal Vector2 DigFace => TunnelTerrain.At(OpenLength);
    internal Vector2 DigStand => TunnelTerrain.At(OpenLength - .95f);

    /// <summary>A player must be on the open side of the face and close enough for the pick to reach it.</summary>
    internal bool AtDigFace(Vector2 at) => Stands(at) && at.DistanceTo(DigFace) <= DigReach;

    /// <summary>How far the narrow excavation has reached from the valley.</summary>
    internal float OpenLength => Stage switch {
        TunnelStage.Unmarked => 0,
        TunnelStage.UtilityTunnel => ExcavationProgress * TunnelTerrain.Length,
        _ => TunnelTerrain.Length,
    };

    /// <summary>How far the widened floor is clear of rubble, measured from the valley.</summary>
    internal float ClearedLength => ClearingProgress * TunnelTerrain.Length;

    /// <summary>Half the open floor's width at this distance along the tunnel, or zero in rock.</summary>
    internal float HalfWidthAt(Vector2 at, float faceClearance = 0) {
        if (Stage == TunnelStage.Unmarked) return 0;
        float along = TunnelTerrain.Along(at);
        float length = OpenLength;
        float end = length < TunnelTerrain.Length ? length - faceClearance : length + TunnelTerrain.BadlandsApron;
        if (along < -TunnelTerrain.ValleyApron || along > end) return 0;
        return along < ClearedLength && ClearingProgress > 0
            ? TunnelTerrain.WideHalfWidth : TunnelTerrain.NarrowHalfWidth;
    }

    internal bool Stands(Vector2 at) => TunnelTerrain.OnBed(at, HalfWidthAt(at, TunnelTerrain.WallClearance) - TunnelTerrain.WallClearance);

    /// <summary>Whether walking directly along the tunnel should pass the other cave without turning into it.</summary>
    internal bool HeadsThrough(Vector2 from, Vector2 to) =>
        OpenLength >= TunnelTerrain.Length && Stands(to) && (to - from).Normalized().Dot(-TunnelTerrain.Inward) > .96f;

    /// <summary>Where each worker can reach the advancing face from the floor already open.</summary>
    internal Vector2 WorkSpot(TunnelStage stage, float progress, int crewIndex) {
        float distance = Mathf.Clamp(progress, 0, 1) * TunnelTerrain.Length - .9f;
        if (stage == TunnelStage.UtilityTunnel) distance = Math.Min(distance, OpenLength - .65f);
        return TunnelTerrain.At(distance - .48f * (crewIndex / 2), crewIndex % 2 == 0 ? -.43f : .43f);
    }
}
