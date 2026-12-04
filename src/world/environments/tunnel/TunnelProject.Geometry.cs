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

    internal float WidenedLength => Stage >= TunnelStage.ClearRubble ? TunnelTerrain.Length
        : TunnelTerrain.Length * BlastedSpots / SpotCount;

    /// <summary>The blasted span ahead of the advancing clear floor is filled wall to wall with rubble.</summary>
    internal bool RubbleBlocks(Vector2 at) {
        var stage = Stage;
        if (stage is not (TunnelStage.Blasting or TunnelStage.ClearRubble)) return false;
        float end = WidenedLength, front = ClearedLength;
        if (end <= front) return false;
        float along = TunnelTerrain.Along(at);
        return along >= front - TunnelTerrain.WallClearance && along <= end + TunnelTerrain.WallClearance
            && TunnelTerrain.OnBed(at, TunnelTerrain.WideHalfWidth + TunnelTerrain.WallClearance);
    }

    internal bool Stands(Vector2 at) => !RubbleBlocks(at)
        && TunnelTerrain.OnBed(at, HalfWidthAt(at, TunnelTerrain.WallClearance) - TunnelTerrain.WallClearance);

    /// <summary>Brings anyone still in the rubble to an open edge after the blasts or when loading a world.</summary>
    internal void ClearEmbeddedActors() {
        if (Stage is not (TunnelStage.Blasting or TunnelStage.ClearRubble) || WidenedLength <= ClearedLength) return;
        foreach (var player in world.Players) ClearPlayer(player);
        foreach (var player in world.S.Absent.Values) ClearPlayer(player);
        foreach (var worker in world.Workers) {
            if (!RubbleBlocks(worker.Pos)) continue;
            worker.Pos = OpenEdge(worker.Pos);
            worker.SurfaceCrossing = default;
            worker.Route.Clear(); worker.RouteRetry = 0;
        }
    }

    private void ClearPlayer(PlayerState player) {
        if (player.CaveFloor != null || player.RespawnIn > 0 || !RubbleBlocks(player.Pos)) return;
        player.Pos = OpenEdge(player.Pos);
        player.SurfaceCrossing = default;
        player.GatherTarget = 0;
        player.Warp++;
    }

    private Vector2 OpenEdge(Vector2 from) {
        float near = ClearedLength - .9f, far = WidenedLength + .9f, along = TunnelTerrain.Along(from);
        bool valley = along - near <= far - along;
        float side = Math.Clamp(TunnelTerrain.Across(from), -.6f, .6f);
        var close = TunnelTerrain.At(valley ? near : far, side);
        if (world.CanStand(close)) return close;
        var other = TunnelTerrain.At(valley ? far : near, -side);
        if (world.CanStand(other)) return other;
        var entrance = TunnelTerrain.At(-3);
        return world.CanStand(entrance) ? entrance : Terrain.Spawn;
    }

    /// <summary>The load waiting at either pile. Older sites have all their stone at the first pile.</summary>
    internal static int RubbleInPile(Thing site, int pile) =>
        pile == 1 ? site.TunnelRubble - site.TunnelRubbleSecond : site.TunnelRubbleSecond;

    internal Vector2 RubblePile(Thing site, int pile) =>
        PileAt((site.TunnelRubble > 0 ? site.TunnelRubbleAt * TunnelTerrain.Length : ClearedLength) - 2.1f, pile);

    /// <summary>Shows the stone being accumulated for the next hour along with the stone ready to haul.</summary>
    internal int RubbleShownInPile(Thing site, int pile) {
        int ready = RubbleInPile(site, pile);
        if (site.TunnelStage != TunnelStage.ClearRubble || site.Progress >= StageSeconds) return ready;
        float hour = world.Data.HourSeconds;
        int batch = pile == 1 ? TunnelJobs.RubbleStack - TunnelJobs.SecondPileCapacity : TunnelJobs.SecondPileCapacity;
        return ready + (int)(site.Progress % hour * batch / hour);
    }

    private static Vector2 PileAt(float along, int pile) => TunnelTerrain.At(Math.Max(-3.15f, along), pile == 1 ? -.82f : .82f);

    /// <summary>Where each worker can reach the advancing face from the floor already open.</summary>
    internal Vector2 WorkSpot(TunnelStage stage, float progress, int crewIndex) {
        float distance = Mathf.Clamp(progress, 0, 1) * TunnelTerrain.Length - .9f;
        if (stage == TunnelStage.UtilityTunnel) distance = Math.Min(progress * TunnelTerrain.Length, OpenLength) - .72f;
        if (stage == TunnelStage.ClearRubble) {
            float side = (crewIndex % 3) switch { 0 => -.84f, 1 => .84f, _ => 0 };
            return TunnelTerrain.At(distance - .55f * (crewIndex / 3), side);
        }
        if (stage == TunnelStage.BuildLining) {
            // Give each mason enough space that the workers' normal separation does not push them out of reach.
            float side = crewIndex switch { 0 => -.92f, 1 => .92f, 2 => 0, 3 => -.56f, _ => .56f };
            return TunnelTerrain.At(distance - (crewIndex < 3 ? 0 : 1.1f), side);
        }
        return TunnelTerrain.At(distance, crewIndex % 2 == 0 ? -.43f : .43f);
    }
}
