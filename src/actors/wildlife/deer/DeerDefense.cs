using System;
using Godot;

namespace ChopChopMeow;

internal enum DeerAggression { Low, High }

/// <summary>A valley deer breaks away from a threat or stands its ground with another deer nearby.</summary>
internal sealed class DeerDefense(World world) {
    internal const float KickSeconds = .92f, KickContact = .52f, ChargeWarning = .85f, ChargeSeconds = .62f,
        RecoverSeconds = .44f, FallSeconds = .65f, ImpaleRelease = 1.12f, ImpaleSeconds = 1.77f;
    private const float Notice = 4.6f, HerdReach = 9, FleeSeconds = 2.1f, FleePace = 8.6f, ChargePace = 7.6f;
    private const float FleeClearance = 9;
    private const float KickFrom = .88f, KickReach = .89f, ChargeReach = 1.40f, BodyClearance = .36f,
        DefenseHeight = 1.05f, KickDamage = 22, ChargeDamage = 36;

    private DeerAggression Aggression(ValleyDeer deer) {
        foreach (var other in world.Deer.Herd)
            if (other != deer && other.Activity != DeerActivity.Downed &&
                other.Pos.DistanceSquaredTo(deer.Pos) < HerdReach * HerdReach) return DeerAggression.High;
        return DeerAggression.Low;
    }

    /// <summary>The inspection line and the decision use the same nearby herd.</summary>
    internal string Inspect(ValleyDeer deer) => Aggression(deer) == DeerAggression.High ? "Aggression: High · Another deer is nearby."
        : "Aggression: Low · Alone.";

    internal void Strike(ValleyDeer deer, float damage, Vector2 from, bool byWolf, bool topples = false) {
        if (deer.Activity == DeerActivity.Downed) return;
        float before = deer.Health;
        deer.Health = Math.Max(0, before - damage);
        float chest = ValleyGround.CliffHeight(deer.Pos) - world.WalkingHeight(deer.Pos) + DeerBody.ChestHeight;
        world.ReportCombatImpact(CombatantKind.Deer, deer.Id, deer.Pos, chest, null, from, before, deer.Health);
        if (deer.Health <= 0) {
            Start(deer, DeerActivity.Downed, FallSeconds);
            deer.DownedByWolf = byWolf;
            if (!byWolf) world.Say("The deer falls.");
        } else if (topples && deer.Activity is not (DeerActivity.Impaling or DeerActivity.Toppled)) {
            Start(deer, DeerActivity.Toppled, Shove.KnockdownSeconds);
        } else if (deer.Activity is not (DeerActivity.Impaling or DeerActivity.Toppled)) {
            deer.Heading = (deer.Pos - from).Angle();
            Start(deer, DeerActivity.Fleeing, FleeSeconds);
        }
    }

    /// <summary>True while the deer is reacting to danger, leaving its habitat walk to resume after it gets clear.</summary>
    internal bool Tick(ValleyDeer deer, float dt) {
        float now = world.Time;
        if (deer.Activity is not (DeerActivity.Downed or DeerActivity.Toppled or DeerActivity.Impaling)) {
            var (at, heading) = (deer.Pos, deer.Heading);
            bool was = world.TreeFalls.Escape.IsSpooked(deer);
            // A ledge slows it as on any other walk.
            float pace = Mathf.Lerp(1, .2f, DeerHabitat.LedgeBlend(deer.Pos));
            if (world.TreeFalls.Escape.Run(deer, deer.Id, ref at, ref heading, deer.Activity == DeerActivity.Fleeing ? FleePace : 0, TreeEscape.ValleyDeerRun, dt * pace)) {
                Start(deer, DeerActivity.Fleeing, FleeSeconds);
                deer.Distance += at.DistanceTo(deer.Pos);
                (deer.Pos, deer.Heading) = (at, heading);
                return true;
            }
            if (was) deer.Until = now;
        }
        var facing = Vector2.FromAngle(deer.Heading);
        switch (deer.Activity) {
            case DeerActivity.Downed:
                return true;
            case DeerActivity.Kick:
                if (now < deer.Until - (KickSeconds - KickContact)) return true;
                deer.Activity = DeerActivity.KickFollowThrough;
                if (Along(deer, facing, KickReach, .31f) is { } kicked)
                    world.HurtByDeer(kicked, deer.Pos, KickDamage);
                goto case DeerActivity.KickFollowThrough;
            case DeerActivity.KickFollowThrough:
                if (now >= deer.Until) Start(deer, DeerActivity.Recovering, RecoverSeconds);
                return true;
            case DeerActivity.ChargeWarning:
                if (now >= deer.Until) Start(deer, DeerActivity.Charging, ChargeSeconds);
                return true;
            case DeerActivity.Charging:
                Charge(deer, facing, Math.Clamp(deer.Until - (now - dt), 0, dt));
                if (deer.Activity == DeerActivity.Charging && now >= deer.Until) Start(deer, DeerActivity.Recovering, RecoverSeconds);
                return true;
            case DeerActivity.Impaling:
                if (now >= deer.Until) Start(deer, DeerActivity.Recovering, RecoverSeconds);
                return true;
            case DeerActivity.Toppled:
            case DeerActivity.Recovering:
                if (now >= deer.Until) Start(deer, DeerActivity.Fleeing, FleeSeconds);
                return true;
            case DeerActivity.Fleeing:
                var pursuer = Nearest(deer, FleeClearance);
                if (pursuer != null)
                    facing = world.BodyOf(pursuer).DirectionTo(deer.Pos);
                else if (world.WolfDeer.Pursuer(deer, FleeClearance) is Wolf hunting)
                    facing = hunting.Pos.DirectionTo(deer.Pos);
                else if (now >= deer.Until) {
                    deer.Activity = Terrain.FromMountains(deer.Pos) <= 0 ? DeerActivity.Leaving : DeerActivity.Returning;
                    return false;
                }
                Flee(deer, facing, dt);
                return true;
        }
        if (Nearest(deer, Notice) is not { } threat) {
            if (world.WolfDeer.Pursuer(deer, Notice) is not Wolf wolf) return false;
            Start(deer, DeerActivity.Fleeing, FleeSeconds);
            Flee(deer, wolf.Pos.DirectionTo(deer.Pos), dt);
            return true;
        }
        var from = world.BodyOf(threat);
        if (Aggression(deer) == DeerAggression.Low) {
            Start(deer, DeerActivity.Fleeing, FleeSeconds);
            Flee(deer, from.DirectionTo(deer.Pos), dt);
        } else {
            deer.Heading = (from - deer.Pos).Angle();
            if (from.DistanceSquaredTo(deer.Pos) <= KickFrom * KickFrom)
                Start(deer, DeerActivity.Kick, KickSeconds);
            else if (deer.Antlers)
                Start(deer, DeerActivity.ChargeWarning, ChargeWarning);
            else {
                // A doe with support stands until approached within kicking distance.
                deer.Bush = 0;
                deer.Activity = DeerActivity.Watching;
            }
        }
        return true;
    }

    private void Start(ValleyDeer deer, DeerActivity activity, float seconds) {
        deer.Activity = activity;
        deer.Bush = 0;
        deer.Until = world.Time + seconds;
    }

    private void Flee(ValleyDeer deer, Vector2 away, float dt) {
        if (away == Vector2.Zero) away = Vector2.FromAngle(deer.Heading);
        world.Deer.Walk(deer, deer.Pos + away * 10, Math.Min(dt, .12f), mountain: true, FleePace);
    }

    private bool Exposed(PlayerState player) => player.Health > 0 && player.RespawnIn <= 0 &&
        player.CaveFloor == null && player.BoatId == 0 && !Doorways.Indoors(player);

    private PlayerState? Nearest(ValleyDeer deer, float reach) {
        PlayerState? nearest = null;
        float closest = reach * reach;
        foreach (var player in world.Players) {
            if (!Exposed(player)) continue;
            var at = world.BodyOf(player);
            float distance = at.DistanceSquaredTo(deer.Pos);
            if (distance >= closest || !SameHeight(deer, player)) continue;
            (nearest, closest) = (player, distance);
        }
        return nearest;
    }

    private void Charge(ValleyDeer deer, Vector2 facing, float dt) {
        float length = dt * ChargePace;
        int steps = Math.Max(1, (int)MathF.Ceiling(length / .14f));
        var stride = facing * (length / steps);
        for (int i = 0; i < steps; i++) {
            var next = deer.Pos + stride;
            var antlers = next + facing * ChargeReach;
            if (!world.Deer.Open(next, mountain: false) || !world.Deer.Open(antlers, mountain: false)) {
                Start(deer, DeerActivity.Recovering, RecoverSeconds);
                return;
            }
            deer.Pos = next;
            deer.Distance += length / steps;
            if (Along(deer, facing, ChargeReach, .44f) is { } hit) {
                if (hit.Health <= World.TakedownHealth) {
                    Start(deer, DeerActivity.Impaling, ImpaleSeconds);
                    world.HurtByDeer(hit, deer.Pos, hit.Health, impalingStag: deer.Id);
                } else {
                    world.HurtByDeer(hit, deer.Pos, ChargeDamage);
                    Start(deer, DeerActivity.Recovering, RecoverSeconds);
                }
                return;
            }
        }
    }

    private PlayerState? Along(ValleyDeer deer, Vector2 facing, float reach, float width) {
        PlayerState? first = null;
        float nearest = float.MaxValue;
        foreach (var player in world.Players) {
            if (!Exposed(player)) continue;
            var at = world.BodyOf(player);
            var offset = at - deer.Pos;
            float distance = offset.LengthSquared();
            float forward = offset.Dot(facing);
            if (distance >= nearest || forward < 0 || forward > reach || Math.Abs(offset.Cross(facing)) > width ||
                !SameHeight(deer, player) || !world.Deer.Open(at, mountain: false)) continue;
            (first, nearest) = (player, distance);
        }
        return first;
    }

    private bool SameHeight(ValleyDeer deer, PlayerState player) {
        float rise = world.Footing.Of(player) - ValleyGround.CliffHeight(deer.Pos);
        return rise >= -DefenseHeight && rise <= BodyClearance;
    }
}
