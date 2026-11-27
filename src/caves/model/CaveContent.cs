using System;
using Godot;

namespace ChopChopMeow;

public sealed partial class World {
    internal const int CaveDiary = -1, CaveAshes = -2, CaveDroppings = -3;
    internal const float CaveFindReach = 1.8f, CaveFarMusicDistance = 12;
    internal const string CaveFarEndMessage = "The tunnel leads to the other side of the valley, but the exit is blocked.";

    internal Vector2 CaveDroppingsAt => new(S.CaveDroppingsX, S.CaveDroppingsZ);
    internal bool CaveFireLit => S.CaveFireUntil > Time;
    internal bool CaveLootTaken(int end) => (S.CaveLoot & (1 << end)) != 0;

    internal void UseCaveFind(int find) {
        if (Downed || Forwarded(Verb.CaveFind, find)) return;
        if (find == CaveDroppings) {
            if (CaveLocation == null && CaveDroppingsAt != Vector2.Zero && Player.DistanceTo(CaveDroppingsAt) <= 3)
                Diary.Discover(DiaryFind.Droppings);
            return;
        }
        if (CaveLocation is not { } at || CavePursuit is { Immobilized: true }) return;
        int node = find switch {
            CaveDiary => ValleyCaves.Diary,
            CaveAshes => ValleyCaves.Campfire,
            >= 0 when find < ValleyCaves.DeadEnds.Length => ValleyCaves.DeadEnds[find],
            _ => -1,
        };
        if (node < 0 || ValleyCaves.Layout.Distance(at, node) > CaveFindReach) return;
        if (find == CaveDiary) { Diary.Discover(DiaryFind.Book); return; }
        if (find == CaveAshes) {
            if (!S.Actor.DiaryFinds.Contains(DiaryFind.Ashes)) { Diary.Discover(DiaryFind.Ashes); return; }
            if (S.Backpack.Remove(CampfireFuel, 1) == 0) { Say("You need wood to feed the fire."); return; }
            if (!CaveFireLit) Play("start_fire", Player);
            S.CaveFireUntil = Math.Max(Time, S.CaveFireUntil) + Data.CampfireSeconds;
            Say($"Campfire fed: +{Data.CampfireHours:0} hours of light.");
            return;
        }
        if (CaveLootTaken(find) || CaveFinds.DeadEnd(find).Loot is not { } loot) return;
        var item = CaveFinds.Item(loot)!;
        if (S.Backpack.Add(item, 1) == 0) { Say("Your backpack is full."); return; }
        S.CaveLoot |= 1 << find;
        Got(item);
        Play("wood_rocks_inventory", Player);
        Say($"You pick up a {Data.Name(item).ToLowerInvariant()}.");
    }

    private void CheckCaveEnd(CaveLocation at) {
        bool reached = ValleyCaves.Layout.Distance(at, ValleyCaves.FarSide) <= .55f;
        if (reached && !S.Actor.CaveFarMessage) Say(CaveFarEndMessage);
        S.Actor.CaveFarMessage = reached;
    }

    private void PlaceCaveDroppings(bool growTree = false) {
        if (CaveDroppingsAt != Vector2.Zero) return;
        var entrance = ValleyCaves.Entrance;
        Vector2 tree = Vector2.Zero;
        float choice = -1;
        foreach (var candidate in S.Things.Of(ThingKind.Tree)) {
            float id = Thing.Variation(candidate.Id, 17);
            if (candidate.Pos.DistanceSquaredTo(entrance) > 24 || id <= choice) continue;
            tree = candidate.Pos; choice = id;
        }
        if (tree == Vector2.Zero) {
            if (!growTree) return;
            var beside = entrance + Terrain.Sideways * 2.2f + Terrain.Seaward * 2.7f;
            if (!CanStand(beside)) return;
            tree = Add(ThingKind.Tree, beside, TreeWood).Pos;
        }
        var at = tree + Terrain.Sideways * .42f;
        S.CaveDroppingsX = at.X;
        S.CaveDroppingsZ = at.Y;
    }
}
