using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Wolves hunting valley deer and defending the carcasses they feed on.</summary>
internal sealed class WolfDeer(World world) {
    private const float ChasePace = 10, BiteDistance = 1.16f, BiteDamage = 42;
    private const float GuardReach = 5, GuardLimit = 8, SeatWidth = .88f, SeatLength = .39f;
    private const int Seats = 4;

    internal static bool Valid(Wolf wolf) => wolf.Mode switch {
        WolfMode.HuntDeer => wolf.DeerId is > 0 && DeerHabitat.ValidRoute(wolf.DeerId - 1) && wolf.DeerSeat == 0 && wolf.Target == 0 && !wolf.Feeding,
        WolfMode.EatDeer => wolf.DeerId is > 0 && DeerHabitat.ValidRoute(wolf.DeerId - 1) && wolf.DeerSeat is >= 1 and <= Seats,
        _ => wolf.DeerId == 0 && wolf.DeerSeat == 0,
    };

    /// <summary>Takes the nearest deer the wolf can hunt or the nearest carcass with room for it.</summary>
    internal void Find(Wolf wolf) {
        ValleyDeer? nearest = null;
        int seat = 0;
        float best = world.Data.SmellRadius * world.Data.SmellRadius;
        foreach (var deer in world.Deer.Herd) {
            float distance = wolf.Pos.DistanceSquaredTo(deer.Pos);
            if (distance >= best) continue;
            int place = 0;
            if (deer.Activity == DeerActivity.Downed) {
                if (deer.MeatLeft == 0 || (place = FreeSeat(wolf, deer)) == 0) continue;
            } else if (deer.Activity == DeerActivity.Impaling || distance > world.Data.WolfSightRange * world.Data.WolfSightRange ||
                !world.Deer.Open(deer.Pos, mountain: false)) continue;
            (nearest, best, seat) = (deer, distance, place);
        }
        if (nearest == null) return;
        wolf.Mode = seat == 0 ? WolfMode.HuntDeer : WolfMode.EatDeer;
        (wolf.DeerId, wolf.DeerSeat) = (nearest.Id, seat);
        wolf.Route.Clear();
    }

    internal Wolf? Pursuer(ValleyDeer deer, float reach) {
        Wolf? nearest = null;
        float best = reach * reach;
        foreach (var wolf in world.Wolves) {
            if (wolf.Mode != WolfMode.HuntDeer || wolf.DeerId != deer.Id) continue;
            float distance = wolf.Pos.DistanceSquaredTo(deer.Pos);
            if (distance >= best || !world.WolfJumps.SameLevel(wolf.Pos, deer.Pos)) continue;
            (nearest, best) = (wolf, distance);
        }
        return nearest;
    }

    internal void Hunt(Wolf wolf, float dt) {
        if (world.Deer.Find(wolf.DeerId) is not { } deer || deer.Activity == DeerActivity.Impaling ||
            !world.Deer.Open(deer.Pos, mountain: false) || wolf.Pos.DistanceSquaredTo(deer.Pos) > world.Data.SmellRadius * world.Data.SmellRadius) {
            WolfPatrols.Patrol(wolf, wolf.Heading);
            return;
        }
        if (deer.Activity == DeerActivity.Downed) { Claim(wolf, deer); return; }

        wolf.Galloping = true;
        wolf.Attack = Math.Max(0, wolf.Attack - dt);
        var away = deer.Pos.DirectionTo(wolf.Pos);
        if (away == Vector2.Zero) away = -Vector2.FromAngle(wolf.Facing);
        float step = dt * ChasePace * world.WadingPace(wolf.Pos);
        var destination = deer.Pos + away * WolfSnap.JawsAhead;
        if (!world.WolfJumps.SameLevel(wolf.Pos, deer.Pos) || !world.CanStand(destination)) destination = deer.Pos;
        world.Travel(wolf, destination, step, step, repath: 2);
        if (wolf.Snap > 0) {
            wolf.Heading = (deer.Pos - wolf.Pos).Angle();
            wolf.Snap = Math.Max(0, wolf.Snap - dt);
            if (wolf.Snap > 0) return;
            wolf.Attack = WolfSnap.Rest;
            if (!InReach(wolf, deer)) return;
            world.Play("wolf_bite", deer.Pos);
            world.Deer.Strike(deer, BiteDamage, wolf.Pos, byWolf: true);
            if (deer.Activity == DeerActivity.Downed) Claim(wolf, deer);
        } else if (wolf.Attack == 0 && InReach(wolf, deer)) {
            wolf.Heading = (deer.Pos - wolf.Pos).Angle();
            wolf.Snap = WolfSnap.Windup + WolfSnap.Flight;
            world.Play("wolf_snarl", wolf.Pos);
        }
    }

    private bool InReach(Wolf wolf, ValleyDeer deer) => wolf.Pos.DistanceSquaredTo(deer.Pos) <= BiteDistance * BiteDistance &&
        world.WolfJumps.SameLevel(wolf.Pos, deer.Pos) && world.WolfSnap.ClearTo(wolf.Pos, deer.Pos) == deer.Pos;

    private void Claim(Wolf wolf, ValleyDeer deer) {
        int seat = deer.MeatLeft > 0 ? FreeSeat(wolf, deer) : 0;
        WolfPatrols.Patrol(wolf, wolf.Heading);
        if (seat == 0) return;
        (wolf.Mode, wolf.DeerId, wolf.DeerSeat) = (WolfMode.EatDeer, deer.Id, seat);
    }

    private static Vector2 Seat(ValleyDeer deer, int place, out Vector2 outward) {
        var along = Vector2.FromAngle(deer.Heading);
        outward = along.Orthogonal() * (place % 2 == 0 ? 1 : -1);
        return deer.Pos + along * (place <= 2 ? SeatLength : -SeatLength) + outward * SeatWidth;
    }

    private int FreeSeat(Wolf wolf, ValleyDeer deer) {
        int nearest = 0;
        float best = float.PositiveInfinity;
        for (int place = 1; place <= Seats; place++) {
            var at = Seat(deer, place, out _);
            float distance = at.DistanceSquaredTo(wolf.Pos);
            if (distance >= best || !world.Deer.Open(at, mountain: false) || !world.WolfJumps.SameLevel(at, deer.Pos) ||
                world.WolfSnap.ClearTo(at, deer.Pos) != deer.Pos) continue;
            bool free = true;
            foreach (var other in world.Wolves)
                if (other != wolf && other.DeerId == deer.Id && other.DeerSeat == place) { free = false; break; }
            if (free) (nearest, best) = (place, distance);
        }
        return nearest;
    }

    internal bool Guarding(ValleyDeer deer) {
        foreach (var wolf in world.Wolves)
            if (wolf.Mode == WolfMode.EatDeer && wolf.DeerId == deer.Id && (wolf.Feeding || wolf.Target != 0)) return true;
        return false;
    }

    private static bool Exposed(PlayerState player) => player.RespawnIn <= 0 && player.Health > 0 && player.CaveFloor == null &&
        player.BoatId == 0 && !Doorways.Indoors(player);

    /// <summary>Resumes eating after the intruder gets clear, letting a committed bite and its landing finish.</summary>
    internal void CheckGuard(Wolf wolf) {
        if (world.Deer.Find(wolf.DeerId) is not { MeatLeft: > 0 } deer) { EndClaim(wolf); return; }
        if (world.PlayerById(wolf.Target) is PlayerState target && Exposed(target) &&
            (target.Pos.DistanceSquaredTo(deer.Pos) <= GuardLimit * GuardLimit || WolfSnap.InAir(wolf) || wolf.Recover > 0 ||
                wolf.Skid > 0 || wolf.Pinning || wolf.Tugging || wolf.Side != 0)) return;
        int seat = wolf.DeerSeat;
        float stagger = wolf.Stagger;
        WolfPatrols.Patrol(wolf, wolf.Heading);
        (wolf.Mode, wolf.DeerId, wolf.DeerSeat) = (WolfMode.EatDeer, deer.Id, seat);
        wolf.Stagger = stagger;
    }

    internal void ApproachCarcass(Wolf wolf, float step) {
        if (world.Deer.Find(wolf.DeerId) is not { MeatLeft: > 0 } deer) { EndClaim(wolf); return; }
        if (wolf.Feeding && Intruder(deer, wolf) is PlayerState target) {
            wolf.Feeding = false;
            wolf.Target = target.Id;
            wolf.Growled = wolf.Sprinted = true;
            wolf.Route.Clear();
            using (world.ActAs(target)) world.Say("A wolf is guarding the deer.");
            world.Play("wolf_growl_approaching", wolf.Pos);
            return;
        }
        var at = Seat(deer, wolf.DeerSeat, out var outward);
        if (world.Time < deer.Until) return;
        if (!world.CanStand(at) || !world.Travel(wolf, at, step, step)) { EndClaim(wolf); return; }
        wolf.Feeding = wolf.Pos == at;
        if (wolf.Feeding) wolf.Heading = (-outward).Angle();
    }

    private PlayerState? Intruder(ValleyDeer deer, Wolf wolf) {
        PlayerState? nearest = null;
        float best = GuardReach * GuardReach;
        foreach (var player in world.Players) {
            if (!Exposed(player) || player.Mauled || wolf.Shunned.Contains(player.Id)) continue;
            float distance = player.Pos.DistanceSquaredTo(deer.Pos);
            if (distance >= best || !world.WolfJumps.SameLevel(wolf.Pos, player.Pos)) continue;
            (nearest, best) = (player, distance);
        }
        return nearest;
    }

    /// <summary>Counts this tick's eating once per carcass, however many wolves share it.</summary>
    internal void Eat(float dt) {
        int night = world.Day;
        foreach (var deer in world.Deer.Herd) {
            if (deer.MeatLeft == 0) continue;
            float eating = 0;
            foreach (var wolf in world.Wolves)
                if (wolf.DeerId == deer.Id && wolf.Mode == WolfMode.EatDeer && wolf.Feeding && wolf.Target == 0 && wolf.Stagger <= 0)
                    eating = Math.Max(eating, dt - world.HitStopLeft(wolf.Pos));
            if (eating <= 0) continue;
            world.Deer.RemoveMeat(deer, eating * ValleyDeer.CarcassMeat / world.Data.HourSeconds);
            if (world.S.LastDeerFeedingNight != night) world.S.LastDeerFeedingNight = night;
            if (deer.MeatLeft > 0) continue;
            foreach (var wolf in world.Wolves) {
                if (wolf.DeerId != deer.Id || wolf.Mode != WolfMode.EatDeer) continue;
                if (wolf.Feeding && wolf.Target == 0) WolfPatrols.GoHome(wolf);
                else EndClaim(wolf);
            }
        }
    }

    private static void EndClaim(Wolf wolf) {
        if (wolf.Target == 0) WolfPatrols.Patrol(wolf, wolf.Heading);
        else (wolf.Mode, wolf.DeerId, wolf.DeerSeat) = (WolfMode.Patrol, 0, 0);
    }

    internal static void HitByPlayer(Wolf wolf) {
        if (wolf.Mode == WolfMode.HuntDeer) {
            (wolf.Mode, wolf.DeerId) = (WolfMode.Patrol, 0);
        } else if (wolf.Mode == WolfMode.EatDeer) wolf.Feeding = false;
    }
}
