using System;
using Godot;

namespace ChopChopMeow;

public enum EagleStage { None, Waiting, Startled, Swoop, Lift, Drop, Impact }

/// <summary>The eagle takes players who venture seven metres onto the open steppe, one at a time.</summary>
internal static class EagleEncounter {
    internal const float Reach = 7;
    internal static readonly Vector2 Approach = new(-10, -6);
    internal const float StartledSeconds = 1.6f, SwoopSeconds = .72f, LiftSeconds = 1.05f, DropSeconds = 2.2f, ImpactSeconds = .4f;

    /// <summary>Stops the step at the edge even while the window waits for the server to send the scream.</summary>
    internal static void StopAtBoundary(World world) {
        var player = world.S.Actor;
        if (player.CaveFloor != null || !BadlandsTerrain.Contains(player.Pos)) return;
        var offset = player.Pos - BadlandsTerrain.Mouth;
        if (offset.LengthSquared() < (Reach - .001f) * (Reach - .001f)) return;
        player.Pos = BadlandsTerrain.Mouth + offset.Normalized() * Reach;
        if (world.Remote) return;
        player.EagleStage = EagleStage.Waiting;
        player.Warp++;
        player.Braking = player.Sprinting = false;
        world.ResetGather();
        GroundHoles.Clear(player);
    }

    /// <summary>Finishes an airborne player's flight even if their line drops, then calls for the longest waiting player.</summary>
    internal static void Tick(World world, float dt) {
        PlayerState? flying = null, next = null;
        foreach (var player in world.S.Players) {
            if (player.EagleStage > EagleStage.Waiting) flying = player;
            else if (player.EagleStage == EagleStage.Waiting) {
                player.EagleTime += dt;
                if (next == null || player.EagleTime > next.EagleTime) next = player;
            }
        }
        if (flying == null)
            foreach (var absent in world.S.Absent.Values)
                if (absent.EagleStage > EagleStage.Waiting) { flying = absent; break; }
        if (flying != null) {
            using (world.ActAs(flying)) Advance(world, flying, dt);
        } else if (next != null) {
            next.EagleStage = EagleStage.Startled;
            next.EagleTime = 0;
            world.Play("eagle_scream", next.Pos + Approach);
        }
    }

    private static float Duration(EagleStage stage) => stage switch {
        EagleStage.Startled => StartledSeconds,
        EagleStage.Swoop => SwoopSeconds,
        EagleStage.Lift => LiftSeconds,
        EagleStage.Drop => DropSeconds,
        EagleStage.Impact => ImpactSeconds,
        _ => 0
    };

    private static void Advance(World world, PlayerState player, float dt) {
        player.EagleTime += dt;
        while (player.EagleTime >= Duration(player.EagleStage)) {
            player.EagleTime -= Duration(player.EagleStage);
            switch (player.EagleStage) {
                case EagleStage.Startled: player.EagleStage = EagleStage.Swoop; break;
                case EagleStage.Swoop: player.EagleStage = EagleStage.Lift; break;
                case EagleStage.Lift:
                    var cabin = world.Doorways.NearestFreeCabin(player.Pos);
                    player.Pos = cabin == null ? Terrain.Spawn : world.Doorways.Doorstep(cabin);
                    player.Warp++;
                    player.EagleStage = EagleStage.Drop;
                    break;
                case EagleStage.Drop:
                    player.EagleStage = EagleStage.Impact;
                    player.Health = player.BonusHealth = 0;
                    world.Play("eagle_plop", player.Pos);
                    world.Die();
                    break;
                default:
                    player.EagleStage = EagleStage.None;
                    player.EagleTime = 0;
                    return;
            }
        }
    }

    internal static bool Valid(PlayerState player) => Enum.IsDefined(player.EagleStage) && float.IsFinite(player.EagleTime)
        && player.EagleTime >= 0 && (player.EagleStage switch {
            EagleStage.None => player.EagleTime == 0,
            EagleStage.Waiting => player.RespawnIn == 0 && player.CaveFloor == null,
            _ => player.CaveFloor == null && player.EagleTime < Duration(player.EagleStage)
                && (player.EagleStage == EagleStage.Impact) == (player.RespawnIn > 0)
        });
}
