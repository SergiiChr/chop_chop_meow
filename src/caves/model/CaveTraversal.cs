using System;
using Godot;

namespace ChopChopMeow;

public sealed partial class World {
    public CaveLocation? CaveLocation => S.Actor.Cave;
    public Vector2 CaveHeading => Vector2.FromAngle(S.Actor.CaveYaw);
    public float CaveBurnAge => S.Actor.CaveBurnAge;
    public float CaveSpeed => CaveLocation is { } at ? ValleyCaves.Layout.Height(at) switch {
        CaveHeight.Crawling => CaveDenEncounter.CrawlSpeed,
        CaveHeight.BentOver => 1.45f,
        _ => 2.25f,
    } : Data.WalkSpeed;

    /// <summary>The walkable threshold in the cliff, measured at the narrowest part of the opening.</summary>
    private static bool CrossesCaveMouth(Vector2 from, Vector2 to) {
        var a = from - ValleyCaves.Entrance;
        var b = to - ValleyCaves.Entrance;
        float depth = a.Dot(ValleyCaves.Inward), into = b.Dot(ValleyCaves.Inward);
        if (into < ValleyCaves.Threshold || depth >= ValleyCaves.Threshold || depth < -3) return false;
        var threshold = a.Lerp(b, (ValleyCaves.Threshold - depth) / (into - depth));
        return MathF.Abs(threshold.Dot(Terrain.Seaward)) <= .57f;
    }

    private void WalkIntoCave(Vector2 from, Vector2 step) {
        var mouth = ValleyCaves.Entrance + ValleyCaves.Inward * ValleyCaves.Threshold;
        float crossing = (mouth - from).Dot(ValleyCaves.Inward) / step.Dot(ValleyCaves.Inward);
        var side = Terrain.Seaward * (from + step * crossing - mouth).Dot(Terrain.Seaward);
        var start = ValleyCaves.Layout.Walk(new(ValleyCaves.EntryPassage, 0), side);
        SetCavePosition(start, ValleyCaves.Inward);
        WalkCave(start, step * (1 - crossing));
        ResetGather();
    }

    private void WalkCave(CaveLocation before, Vector2 step) {
        if (CavePursuit is { Immobilized: true }) return;
        var layout = ValleyCaves.Layout;
        var after = layout.Walk(before, step);
        var from = ValleyCaves.Ground(layout.Position(before));
        var to = ValleyCaves.Ground(layout.Position(after));
        if (before.Passage == ValleyCaves.EntryPassage && after.Passage == ValleyCaves.EntryPassage
            && CrossesCaveMouth(to, from)) {
            LeaveCave(to);
            return;
        }
        var heading = to - from;
        if (heading.LengthSquared() > .00000001f) SetCavePosition(after, heading);
    }

    private void SetCavePosition(CaveLocation at, Vector2 heading) {
        S.Actor.Cave = at;
        if (heading != Vector2.Zero) S.Actor.CaveYaw = heading.Angle();
        Player = ValleyCaves.Ground(ValleyCaves.Layout.Position(at));
        playerBusy = true;
    }

    internal void FaceCave(Vector2 heading) {
        if (CaveLocation != null && CavePursuit is not { Immobilized: true }
            && heading.IsFinite() && heading.LengthSquared() > .00000001f) S.Actor.CaveYaw = heading.Angle();
    }

    private void LeaveCave(Vector2 from) {
        ClearCave(S.Actor);
        float lateral = Math.Clamp((from - ValleyCaves.Entrance).Dot(Terrain.Seaward), -.57f, .57f);
        Player = ValleyCaves.Entrance + ValleyCaves.Inward * (ValleyCaves.Threshold - .17f) + Terrain.Seaward * lateral;
    }

    private static void ClearCave(PlayerState person) {
        person.Cave = null;
        person.CaveYaw = 0;
        person.CaveHeat = default;
        person.CaveHunt = null;
        person.CaveFarMessage = false;
        person.CaveBurnAge = 1;
    }

    /// <summary>Apply a guest's reported cave movement only along the route they are already on or from X1's opening.</summary>
    internal bool MoveCaveGuest(Vector2 at, CaveLocation? cave, float yaw) {
        if (Occupied || Sheltered != 0 || !at.IsFinite() || !float.IsFinite(yaw)) return true;
        if (CaveLocation is null && cave is null) return false;
        if (CavePursuit is { Immobilized: true }) return true;
        var layout = ValleyCaves.Layout;
        if (cave is { } goal && layout.Contains(goal)) {
            if (ValleyCaves.Ground(layout.Position(goal)).DistanceSquaredTo(at) <= .01f
                && (CaveLocation is { } from ? layout.Distance(from, goal) <= 3
                    : goal.Passage == ValleyCaves.EntryPassage && goal.Metres <= 2 && CrossesCaveMouth(Player, at))) {
                var heading = Vector2.FromAngle(yaw);
                SetCavePosition(goal, heading);
            }
        } else if (cave is null && CaveLocation is { Passage: ValleyCaves.EntryPassage, Metres: <= .5f }
            && (at - ValleyCaves.Entrance).LengthSquared() < 9
            && (at - ValleyCaves.Entrance).Dot(ValleyCaves.Inward) < ValleyCaves.Threshold) LeaveCave(at);
        return true;
    }

    private void CaveNeeds(float dt) {
        if (CaveLocation is not { } at || Dead) return;
        var person = S.Actor;
        person.CaveBurnAge = Math.Min(1, person.CaveBurnAge + dt);
        TickCaveWolf(dt, at);
        CheckCaveEnd(at);
        if (!person.CaveHeat.Tick(dt, TorchLit && ValleyCaves.Layout.Height(at) == CaveHeight.Crawling)) return;
        person.CaveBurnAge = 0;
        if (person.CaveBurns++ == 0) Say("Torch burns you in tight spaces");
        person.Health = Math.Max(0, person.Health - CaveTorchHeat.Hit);
    }
}
