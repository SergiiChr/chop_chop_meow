using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Godot;

namespace ChopChopMeow;

/// <summary>Applies cave-ins on the host as miners open sections and records the lasting damage.</summary>
internal sealed class MineCaveIns(World world) {
    internal const string Cue = "mine_cave_in";
    private const float Injury = 30;
    private const float ShallowestFall = MineSupports.Interval * .5f;

    internal Random Rolls { private get; set; } = Random.Shared;

    internal void SectionOpened(Thing mine, MineSection section, Worker? miner) {
        if (world.Remote || mine.MineSafety == MineSafety.WorkSafely || section.CollapseChance <= 0
            || Rolls.NextSingle() >= section.CollapseChance) return;

        var before = new MinePassage(mine);
        int broken = MineSupports.NearestInstalled(mine, section.StartDepth);
        int intact = MineSupports.NearestInstalled(mine, broken - MineSupports.Interval);
        float edge = ((broken > 0 ? broken : section.StartDepth) + intact) * .5f;
        if (broken > 0) MineSupports.Destroy(mine, broken);

        mine.MineRubble += (int)((before.OpenLength - edge) / MinePassage.AdvancePerStone);
        mine.MineLastIncidentDay = world.Day;
        mine.MineSafety = MineSafety.WorkSafely;
        var after = new MinePassage(before.Cliff, edge);
        foreach (var player in world.Players) ClearPlayer(player, before, after);
        foreach (var player in world.S.Absent.Values) ClearPlayer(player, before, after);

        var injuries = new List<WorkerSafetyInjury>();
        foreach (var worker in world.Workers) {
            if (world.Ferries.Hides(worker) || !before.Contains(worker.Pos)) continue;
            worker.UnsafeMineWage = true;
            if (after.Contains(worker.Pos)) continue;
            bool digging = Mines.AtWork(worker, mine) || worker.WorkState == WorkerWorkState.Gathering
                && world.Find(worker.Assignment)?.MineDepositOf == mine.Id;
            // The cave-in view times the visible blow to the falling stone. A fatal fall uses the usual corpse reaction.
            if (digging) injuries.Add(new(worker, Injury, worker.Health <= Injury ? WorkerSafetyReaction.Blood : WorkerSafetyReaction.Recoil));
            worker.Pos = OpenEdge(worker.Pos, after);
            worker.SurfaceCrossing = default;
            worker.Route.Clear();
            worker.RouteRetry = 0;
            worker.WorkState = WorkerWorkState.Idle;
            worker.Status = "Retreated from the cave-in";
        }
        world.WorkerSafety.Report(mine, after.Face, miner,
            "The roof gave way. The mine returned to Work safely.", Cue, Cue, CollectionsMarshal.AsSpan(injuries));
    }

    private void ClearPlayer(PlayerState player, MinePassage before, MinePassage after) {
        if (player.CaveFloor != null || !before.Contains(player.Pos) || after.Contains(player.Pos)) return;
        player.Pos = OpenEdge(player.Pos, after);
        player.SurfaceCrossing = default;
        player.GatherTarget = 0;
        player.GatherClock = 0;
        player.Warp++;
    }

    private Vector2 OpenEdge(Vector2 from, MinePassage passage) {
        float across = passage.Across(from);
        for (float depth = passage.OpenLength - MinePassage.StandBack; depth >= 0; depth -= .75f) {
            float edge = Math.Min(1, MinePassage.WidthAt(depth) - .15f);
            var near = passage.At(depth, Math.Clamp(across, -edge, edge));
            if (world.CanStand(near)) return near;
            var left = passage.At(depth, -edge);
            if (world.CanStand(left)) return left;
            var right = passage.At(depth, edge);
            if (world.CanStand(right)) return right;
        }
        return world.CanStand(passage.Door) ? passage.Door : Terrain.Spawn;
    }

    internal static int DaysSinceIncident(Thing mine, int day) => mine.MineLastIncidentDay == 0 ? -1 : day - mine.MineLastIncidentDay;

    internal static string BoardText(int days, bool onBoard = false) => days < 0 ? "No incidents"
        : onBoard ? $"{days} days\nsince the\nlast incident" : $"{days} days since the last incident";

    internal static bool Valid(Thing thing, int day) {
        if (thing.MineLastIncidentDay == 0) return thing.MineRubble == 0;
        return thing is { Kind: ThingKind.Mine, MineStage: MineStage.Open }
            && thing.MineLastIncidentDay > 0 && thing.MineLastIncidentDay <= day
            && MinePassage.ExcavatedLength(thing) > MineSupports.Interval
            && thing.MineRubble >= 0 && MinePassage.Length(thing) >= ShallowestFall;
    }
}
