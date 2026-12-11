using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ChopChopMeow;

/// <summary>How panels word durations and costs; each writes into a reused buffer, so live text can use it.</summary>
public static class PageText {
    /// <summary>Seconds as a short duration: seconds up to a minute and a half, then minutes, then hours.</summary>
    public static StringBuilder AppendDuration(StringBuilder text, float seconds) {
        if (seconds < 90) return text.Append((int)MathF.Ceiling(seconds)).Append(" s");
        if (seconds < 5400) return text.Append((int)MathF.Round(seconds / 60)).Append(" min");
        return text.Append((int)MathF.Round(seconds / 3600)).Append(" h");
    }

    /// <summary>Burn time as in-game hours and minutes.</summary>
    public static StringBuilder AppendGameHours(World world, StringBuilder text, float seconds) {
        int minutes = world.Data.GameMinutes(seconds);
        return text.Append(minutes / 60).Append(" h ").Append(minutes % 60).Append(" min");
    }

    internal static string FirebugLife(int minutes) => $"Average life left: {minutes / 60} h {minutes % 60} min";
    /// <summary>The firebugs' average life left on a line of its own, or nothing for a negative number, which stands for no firebugs.</summary>
    internal static string FirebugLifeLine(int minutes) => minutes < 0 ? "" : "\n" + FirebugLife(minutes);

    /// <summary>Each input with how many the backpack holds of how many are needed, a liquid in liters across its vessels.</summary>
    public static void AppendNeeds(World world, StringBuilder text, Dictionary<string, int> cost) {
        bool first = true;
        foreach (var (item, amount) in cost) {
            if (!first) text.Append("  ·  ");
            first = false;
            text.Append($"{world.Data.Name(item)} {world.Carried(item)}/{amount}");
        }
    }

    public static string Needs(World world, Dictionary<string, int> cost) => LiveText.Of(text => AppendNeeds(world, text, cost));

    /// <summary>What a mine takes from marking to mining, stage by stage, and what it makes once complete.</summary>
    public static string MinePlan(World world, bool explainMarking = true) {
        var (opening, finishing, complete) = MinePlanStages(world);
        string materials = Cost(world, world.Data.Mine.Materials);
        return (explainMarking ? "Marking the mine spot is free. It is built in stages, with tools and materials brought along the way.\n\n" : "")
            + $"{opening}\nStage 2 · delivered: {materials}.\n{finishing}\n{complete}";
    }

    /// <summary>The mine's work and output around the stage when materials are delivered.</summary>
    internal static (string Opening, string Finishing, string Complete) MinePlanStages(World world) {
        var mine = world.Data.Mine;
        int perHour = (int)MathF.Round(world.Data.HourSeconds / mine.Seconds * mine.Workers);
        string days = Workdays(mine.StageWorkdays);
        return ($"Stage 1 · a worker with a pickaxe digs out an opening, in {days}.",
            $"Stage 3 · a worker with a hammer finishes the build, in {days}.",
            $"Complete · {mine.Workers} miners work it at the same time, each with a pickaxe, and bring out about {perHour} ore and {perHour} stone an hour.");
    }

    /// <summary>A number of working days in words, such as "1 working day".</summary>
    public static string Workdays(float days) => days == 1 ? "1 working day" : $"{days:0.##} working days";

    /// <summary>Each input with how many it takes.</summary>
    public static string Cost(World world, Dictionary<string, int> cost) {
        var text = new StringBuilder();
        foreach (var (item, amount) in cost) text.Append(text.Length > 0 ? "  ·  " : "").Append($"{amount} {world.Data.Name(item)}");
        return text.ToString();
    }
}
