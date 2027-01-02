using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Whether a page's Worker assignment window is open, which job's list is open, and the name typed into its search field.</summary>
public sealed class JobChoice {
    public bool Open;
    public JobKind? Job;
    public string Search = "";
}

/// <summary>
/// A place's job buttons, one under another in the Worker assignment window: each shows how many workers do it, and opens a list of workers to tick under it.
/// Each worker shows how many jobs they have elsewhere, listed on hover.
/// </summary>
/// <param name="redraw">Draws the page again after a job's list opens or closes.</param>
public partial class JobRow(World world, LiveUpdates live, WorkerWindow window, Thing? t, JobChoice choice, Action redraw, Vector2I? pipe = null) : VBoxContainer {

    private static readonly StyleBoxFlat SearchField = Style.Flat(Style.SlotFill, 14, 6, Style.Line, 2, horizontal: 12);
    private static readonly JobKind[] PipeJobs = [JobKind.Repair];

    public override void _Ready() {
        var jobs = t != null ? world.Jobs(t) : PipeJobs;
        AddThemeConstantOverride("separation", 8);
        var counts = new Label[jobs.Length];
        for (int i = 0; i < jobs.Length; i++) {
            var job = jobs[i];
            var button = new Button { Name = $"job_{job.Id()}", CustomMinimumSize = new Vector2(0, 48), SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand, ToggleMode = true, ButtonPressed = choice.Job == job };
            Style.SkinPill(button, t == null ? Style.JobColors[0] : JobColor(world, t, job));
            button.TooltipText = Hint(job);
            var inner = new HBoxContainer { Alignment = AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore }; inner.AddThemeConstantOverride("separation", 8);
            inner.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); button.AddChild(inner);
            inner.AddChild(Style.Text(JobTitle(world, job, t), 16, Style.Rim, Style.Head));
            var count = Style.Pill("0", Style.BeigePill, Style.Line, 13); count.CustomMinimumSize = new Vector2(24, 24); inner.AddChild(count);
            // The label sits on the button rather than in it, so the button is widened to fit it.
            button.CustomMinimumSize = new Vector2(inner.GetCombinedMinimumSize().X + 32, 48);
            counts[i] = count;
            button.Pressed += () => { choice.Job = choice.Job == job ? null : job; choice.Search = ""; redraw(); };
            AddChild(button);
            if (choice.Job == job) WorkerList(job);
        }
        var shown = new int[jobs.Length];
        var now = new int[jobs.Length];
        Array.Fill(shown, -1);
        live.Add(() => {
            Array.Clear(now);
            foreach (var w in world.Workers)
                for (int i = 0; i < jobs.Length; i++) if (Assigned(w, jobs[i])) now[i]++;
            for (int i = 0; i < jobs.Length; i++) {
                if (now[i] == shown[i]) continue;
                shown[i] = now[i]; counts[i].Text = now[i].ToString();
            }
        });
    }

    /// <summary>The same Build job makes boats once the Pier is open.</summary>
    internal static bool BuildsBoats(JobKind job, Thing? at) =>
        job == JobKind.Build && at is { Kind: ThingKind.Pier, PierStage: PierStage.Open };

    /// <summary>What a job is called at its place, on both the place and the worker.</summary>
    internal static string JobTitle(World world, JobKind job, Thing? at) => BuildsBoats(job, at) ? "Build boats"
        : job == JobKind.TunnelWork && at?.TunnelStage == TunnelStage.ClearRubble ? "Clear"
        : job == JobKind.Produce && at != null && world.WorkerSafety.WarningFor(at) != null ? "Work" : World.Def(job).Title;

    /// <summary>The job's colour: its place in the site's job list, so a mine keeps its colours once Build is gone.</summary>
    internal static Color JobColor(World world, Thing at, JobKind job) {
        var jobs = at.Kind == ThingKind.Mine ? World.MineSiteJobs : world.Jobs(at);
        return Style.JobColors[Math.Max(0, Array.IndexOf(jobs, job)) % Style.JobColors.Length];
    }

    /// <summary>What a job does here: the table's words, with a haul's goods and a mine's crew named for the place.</summary>
    private string Hint(JobKind job) => t == null ? "Brings a hammer and repairs this pipe when it has burst." : job switch {
        JobKind.Haul when t.Kind == ThingKind.Farm => "Brings seeds and fertilizer, waters crops with a steel bucket and carries out the harvest and Organic waste.",
        JobKind.Build when BuildsBoats(job, t) => "Finishes boats in the shed. Starts new boats when the Pier is producing Boat and a berth is free.",
        JobKind.Build when t.Kind == ThingKind.Pier => "Builds the supplied Pier with a hammer, then works on boats in the shed.",
        JobKind.Build when t.Kind == ThingKind.Mine => "Fits the mine frame with a hammer.",
        JobKind.Build when t.Kind == ThingKind.MountainStairs => "Trims the rock with a pickaxe and fits the supplied steps with a hammer.",
        JobKind.Haul when t.Kind == ThingKind.Pier => "Brings materials to the Pier and its dry dock.",
        JobKind.Haul when t.Kind == ThingKind.MountainStairs => "Brings stair materials from storage once the rock is trimmed.",
        JobKind.Haul when t.TunnelStage == TunnelStage.RigExplosives => "Fetches charges and lodges one in each marked spot.",
        JobKind.Haul when t.Kind == ThingKind.Tunnel => "Brings stone bricks and sand for the tunnel lining.",
        JobKind.TunnelWork when t.TunnelStage == TunnelStage.ClearRubble => "Shovels rubble into piles or carries stone from the piles to storage.",
        JobKind.TunnelWork => $"{World.Def(job).Hint} Up to {TunnelJobs.WorkerLimit(world.Tunnel.Stage)} workers.",
        JobKind.Haul when t is { Kind: ThingKind.Mine, MineStage: MineStage.Open } => "The mine needs no more supplies. Miners carry out excavated stone when the output fills.",
        JobKind.Haul when t.Kind == ThingKind.Mine => "Brings the timber, iron and stone the mine needs.",
        JobKind.Haul when t.Kind == ThingKind.Barrel => "Hauls water to fill this barrel.",
        JobKind.Haul when t.Kind == ThingKind.Hut => "Climbs the ladder to fill the roof barrel with water.",
        JobKind.Haul when t.Kind is ThingKind.Chest or ThingKind.Crate => "Carries what its output filter lets out to places asking for it, and brings what its input filter names.",
        JobKind.Haul when t.Kind == ThingKind.SulfurQuarry => "Carries Sulfur to a station or storage that accepts it.",
        JobKind.Mine when t.Kind == ThingKind.SulfurQuarry => $"Breaks out and collects Sulfur with a pickaxe. Up to {SulfurQuarry.Workers} workers.",
        JobKind.Mine => $"{World.Def(job).Hint} Up to {world.Data.Mine.Workers} workers.",
        _ => World.Def(job).Hint
    };

    private bool Assigned(Worker worker, JobKind job) => pipe is Vector2I tile
        ? World.HasPipeRepairDuty(worker, tile) : World.HasDuty(worker, t!.Id, job);

    /// <summary>The crew in availability order, with a name search above the scrollable rows.</summary>
    private void WorkerList(JobKind job) {
        var search = new LineEdit { Name = "worker_search", Text = choice.Search, PlaceholderText = "Search workers", ClearButtonEnabled = true, FocusMode = FocusModeEnum.Click, CustomMinimumSize = new Vector2(0, 38) };
        search.AddThemeStyleboxOverride("normal", SearchField);
        search.AddThemeStyleboxOverride("focus", Style.CardHover);
        search.AddThemeColorOverride("font_color", Style.Ink);
        search.AddThemeColorOverride("font_placeholder_color", Style.Tan);
        search.AddThemeColorOverride("caret_color", Style.Ink);
        search.AddThemeColorOverride("clear_button_color", Style.Tan);
        search.AddThemeColorOverride("clear_button_color_pressed", Style.Ink);
        AddChild(search);

        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 2);
        var scroll = new ScrollContainer { Name = "worker_list", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(list);
        var box = new PanelContainer(); box.AddThemeStyleboxOverride("panel", Style.Dropdown); box.AddChild(scroll); AddChild(box);
        window.ShowWorkerList(job, scroll, list, search);

        var empty = Style.Text("", 14, Style.Ink);
        list.AddChild(empty);
        var order = new WorkerListOrder(world, list, firstRow: 1);
        var crew = new List<(Worker Worker, int Jobs, HBoxContainer Line)>();
        var ticks = new LiveUpdates();
        void Filter() {
            string query = choice.Search.Trim();
            bool matches = false;
            foreach (var (worker, _, line) in crew) {
                line.Visible = worker.Name.Contains(query, StringComparison.OrdinalIgnoreCase);
                matches |= line.Visible;
            }
            empty.Text = crew.Count == 0 ? "Hire townsfolk at a trading post." : "No workers match.";
            empty.Visible = !matches;
        }
        void Draw() {
            foreach (var (_, _, line) in crew) { list.RemoveChild(line); line.QueueFree(); }
            order.Clear();
            ticks.Clear(); crew.Clear();
            foreach (var worker in world.Workers) {
                var line = WorkerLine(worker, job, ticks);
                crew.Add((worker, worker.Jobs.Count, line));
                order.Add(worker, line);
            }
            Filter();
        }
        bool JobCountsChanged() {
            foreach (var (worker, jobs, _) in crew) if (worker.Jobs.Count != jobs) return true;
            return false;
        }
        search.TextChanged += text => { choice.Search = text; Filter(); scroll.ScrollVertical = 0; };
        Draw();
        live.Add(() => {
            // Rebuilding the checkboxes before mouse-up would drop the click in progress.
            if (!Input.IsMouseButtonPressed(MouseButton.Left) && (order.CrewChanged() || JobCountsChanged())) Draw();
            order.Refresh();
            ticks.Run();
        });
    }

    /// <summary>A worker ticked when assigned to this job, with their jobs elsewhere beside their name.</summary>
    private HBoxContainer WorkerLine(Worker worker, JobKind job, LiveUpdates ticks) {
        var line = new HBoxContainer(); line.AddThemeConstantOverride("separation", 8);
        var tick = new CheckBox { Text = worker.Name, ButtonPressed = Assigned(worker, job), FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill, Name = $"duty_{worker.Id}" };
        Style.InkCheck(tick);
        tick.AddThemeFontOverride("font", Style.Bold);
        // A full mine refuses the worker, so the box shows what actually happened.
        ticks.Tick(tick, () => Assigned(worker, job), on => {
            if (pipe is Vector2I at) world.SetPipeRepairDuty(worker, at, on);
            else world.SetDuty(worker, t!, job, on);
        });
        var definition = World.Def(job);
        if (t is Thing place && definition.RequiresSkilled != null) ticks.Watch(() => !Assigned(worker, job) && !definition.Allows(worker, place), blocked => {
            tick.Disabled = blocked;
            tick.TooltipText = blocked ? JobDef.SkilledRequired : "";
        });
        line.AddChild(tick);
        var elsewhere = new List<Duty>();
        foreach (var duty in worker.Duties) {
            bool here = pipe is Vector2I at ? duty.PipeIndex == Terrain.TileIndex(at) : duty.PipeIndex == null && duty.Thing == t!.Id;
            if (!here) elsewhere.Add(duty);
        }
        if (elsewhere.Count == 0) return line;
        var circle = Style.Pill(elsewhere.Count.ToString(), Style.Round(Style.Enamel, 11).Item1, Style.Rim, 12);
        circle.CustomMinimumSize = new Vector2(22, 22); circle.MouseFilter = MouseFilterEnum.Pass;
        string OtherJobs() => string.Join("\n", elsewhere.Select(duty => {
            if (duty.PipeIndex is int index) return $"{PipePanel.PipeName(world, index)} · repair";
            var at = world.DutyPlace(worker, duty.Thing);
            return $"{(at == null ? "?" : world.Data.Name(at.Kind))} · {JobTitle(world, duty.Job, at).ToLowerInvariant()}";
        }));
        if (elsewhere.Any(duty => duty.PipeIndex != null)) ticks.Watch(() => world.SteelPipes.Revision, _ => circle.TooltipText = OtherJobs());
        else circle.TooltipText = OtherJobs();
        line.AddChild(circle);
        return line;
    }
}
