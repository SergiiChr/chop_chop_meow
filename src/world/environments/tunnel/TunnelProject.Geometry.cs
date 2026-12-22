using System;
using Godot;

namespace ChopChopMeow;

public sealed partial class TunnelProject {
    internal const float DigReach = 1.35f;
    private const float LiningStep = .60f;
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

    // Two slopes meet at the crown of the last bank of rubble before the Badlands.
    internal const float RockfallRun = 4.3f;
    internal const int RubbleLayers = 24;

    /// <summary>How many layers are still standing in the last bank, from its toe to the roof.</summary>
    internal int RemainingRubbleLayers => Mathf.Clamp(Mathf.CeilToInt((WidenedLength - ClearedLength)
        * RubbleLayers / (2 * RockfallRun)), 0, RubbleLayers);

    /// <summary>The share of the far arch above the rubble where daylight can enter from the Badlands.</summary>
    internal float BadlandsDaylightOpening => Stage switch {
        TunnelStage.ClearRubble => 1 - RemainingRubbleLayers / (float)RubbleLayers,
        TunnelStage.Blasting when BlastedSpots > 0 => 0,
        _ => OpenLength >= TunnelTerrain.Length ? 1 : 0,
    };

    /// <summary>Half the open floor's width at this distance along the tunnel, or zero in rock.</summary>
    internal float HalfWidthAt(Vector2 at, float faceClearance = 0) {
        if (Stage == TunnelStage.Unmarked) return 0;
        float along = TunnelTerrain.Along(at);
        float length = OpenLength;
        float end = length < TunnelTerrain.Length ? length - faceClearance : length + TunnelTerrain.BadlandsApron;
        if (along < -TunnelTerrain.ValleyApron || along > end) return 0;
        float cleared = ClearedLength;
        // Once the last rubble is clear, the widened floor extends through the Badlands doorway and its apron.
        return cleared >= TunnelTerrain.Length || cleared > 0 && along < cleared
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

    /// <summary>Whether the tunnel encloses the walkable ground at this point, between its two mouths.</summary>
    internal bool HasRoofAt(Vector2 at) {
        float along = TunnelTerrain.Along(at);
        return along > 0 && along < TunnelTerrain.Length && Stands(at);
    }

    /// <summary>While the fallen rock divides the two regions, a carrier can only reach stores on their side.</summary>
    internal bool RubbleSeparates(Vector2 from, Vector2 to) {
        if (Stage != TunnelStage.ClearRubble || ClearingProgress >= 1) return false;
        float middle = (ClearedLength + TunnelTerrain.Length) / 2;
        return BadlandsSide(from) != BadlandsSide(to);

        bool BadlandsSide(Vector2 at) => TunnelTerrain.OnBed(at, TunnelTerrain.WideHalfWidth)
            ? TunnelTerrain.Along(at) > middle : BadlandsTerrain.Contains(at);
    }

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

    /// <summary>The stone in front of the mason's hammer at their current stand on either wall.</summary>
    internal static Vector3 LiningStrike(Vector2 stand) {
        int side = Math.Sign(TunnelTerrain.Across(stand));
        float along = TunnelTerrain.Along(stand);
        float height = .98f + .20f * Mathf.PosMod(Mathf.RoundToInt(along / LiningStep) + side, 3);
        var wall = TunnelTerrain.At(along, side * (TunnelTerrain.WideHalfWidth - .04f));
        return new Vector3(wall.X, height, wall.Y);
    }

    /// <summary>Where each worker can reach the advancing face from the floor already open.</summary>
    internal Vector2 WorkSpot(TunnelStage stage, float progress, int crewIndex) {
        float distance = Mathf.Clamp(progress, 0, 1) * TunnelTerrain.Length - .9f;
        if (stage == TunnelStage.UtilityTunnel) distance = Math.Min(progress * TunnelTerrain.Length, OpenLength) - .72f;
        if (stage == TunnelStage.ClearRubble) {
            float side = crewIndex switch { 0 => -.84f, 1 => .84f, 2 => 0, 3 => -1.68f, _ => 1.68f };
            return TunnelTerrain.At(distance, side);
        }
        if (stage == TunnelStage.BuildLining) {
            // Alternate walls and stagger the joints along each course. The rear pair finishes earlier bricks
            // while the leading pair works the next ones. A stand moves a whole brick at a time.
            const float spacing = 2.12f;
            float front = Mathf.Clamp(progress * TunnelTerrain.Length, 2 * spacing + .35f, TunnelTerrain.Length - .35f);
            float joint = front - crewIndex / 2 * spacing - (crewIndex % 2) * .84f;
            float along = Math.Max(.12f, MathF.Floor(joint / LiningStep) * LiningStep);
            return TunnelTerrain.At(along, (crewIndex % 2 == 0 ? -1 : 1) * (TunnelTerrain.WideHalfWidth - .88f));
        }
        return TunnelTerrain.At(distance, crewIndex % 2 == 0 ? -.43f : .43f);
    }
}
