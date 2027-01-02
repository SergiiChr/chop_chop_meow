using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>What the crew overview and the worker page share.</summary>
public abstract partial class WorkerPage(PageTools tools) : PagePanel(tools) {
    protected static readonly Texture2D? Hardhat = Icons.Of("hardhat");

    protected void ShowMedicalLeave(Worker worker, Control parent, string name) {
        var leave = Style.Text("", 13, Style.Brick, Style.Bold, wrap: true);
        leave.Name = name;
        parent.AddChild(leave);
        live.Watch(() => worker.MedicalLeaveReturnDay, day => {
            leave.Text = day > 0 ? $"Medical leave · back Day {day}" : "";
            leave.Visible = day > 0;
        });
    }

    /// <summary>A number that changes with the jobs, their order, haul groups and stage-specific titles.</summary>
    protected int DutyCode(Worker w) {
        int code = 0;
        foreach (var entry in w.Jobs) {
            if (entry is Duty duty) {
                int boats = duty.Job == JobKind.Build && JobRow.BuildsBoats(duty.Job, world.Find(duty.Thing)) ? 1 : 0;
                code = (code * 31 + duty.Thing * 32 + (int)duty.Job * 2 + boats) * 31 + duty.GatherOrderId;
                if (duty.PipeIndex is int pipe) code = code * 31 + pipe * 2 + (world.SteelPipes.Insulated(SteelPipes.Tile(pipe)) ? 1 : 0);
                if (duty.Job == JobKind.TunnelWork) code = code * 31 + (int)world.Tunnel.Stage;
                continue;
            }
            var group = (HaulGroup)entry;
            code = code * 31 + group.Id * 7919;
            foreach (var haul in group.Hauls) code = code * 31 + haul.Thing;
        }
        return code;
    }

    /// <summary>Keeps a worker's two icon cells on what they carry and the tool they hold.</summary>
    protected void WatchKit(Worker w, ItemSlot carry, Badge carried, ItemSlot tool) {
        // A vessel keeps its key as it fills or empties, so each icon follows the look of what it holds.
        live.Watch(() => {
            int count = w.Bag.Count;
            string? item = count > 0 ? w.Bag.First() : null;
            return (count, item, item == null ? null : Vessels.LookOf(world.Data, w.Bag, item), w.Tool, Vessels.LookOf(world.Data, w.ToolSlot, w.Tool));
        }, now => {
            var (count, item, carryLook, held, toolLook) = now;
            carry.Icon = carryLook == null ? null : Icons.Of(carryLook); carried.Text = count > 1 ? count.ToString() : ""; carry.Visible = item != null;
            carry.TooltipText = item == null ? "Carrying nothing" : $"Carrying {count} {world.NameIn(w.Bag, item)}";
            tool.Icon = held == "" ? null : Icons.Of(toolLook); tool.Visible = held != "";
            tool.TooltipText = held == "" ? "No tool in hand" : world.NameIn(w.ToolSlot, held);
        });
    }
}

/// <summary>
/// The crew overview, one card per worker.
/// A card shows the worker's hat, name, wage, what they carry and the tool they hold, what they are doing, and their jobs as chips with each place's icon.
/// </summary>
public partial class CrewPanel(PageTools tools) : WorkerPage(tools) {
    /// <summary>The side of a card's carry and tool slots.</summary>
    private const int KitSlot = 44;

    protected override void Build() {
        var count = Style.Pill("", Style.BlueTag, Style.Rim, 13); count.MouseFilter = Control.MouseFilterEnum.Pass; count.TooltipText = "Townsfolk hired, of the most who will come";
        var wages = Style.Pill("", Style.Tag(Style.Brick), Style.Rim, 13); wages.MouseFilter = Control.MouseFilterEnum.Pass; wages.TooltipText = "Wages paid each dawn";
        foreach (var pill in new[] { count, wages }) { pill.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; panel.AddToHeader(pill); }
        live.Watch(() => (world.Workers.Count, world.DailyWages), now => {
            count.Text = $"{now.Item1} / {World.MaxWorkers}";
            wages.Text = $"−{now.Item2} /day";
        });
        if (world.Workers.Count == 0) {
            RedrawOnChange(() => world.Workers.Count);
            var empty = Well(new HBoxContainer()); empty.AddThemeConstantOverride("separation", 14);
            empty.AddChild(Style.Icon(Hardhat, 40));
            var hint = Style.Text("No crew yet. Hire townsfolk at a trading post.", 15, Style.Ink, wrap: true);
            hint.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; empty.AddChild(hint);
            return;
        }
        var order = new WorkerListOrder(world, this);
        foreach (var w in world.Workers) order.Add(w, WorkerCard(w));
        RedrawOnChange(order.CrewChanged);
        live.Add(order.Refresh);
    }

    /// <summary>A worker's card in the crew overview. Clicking it opens the worker page.</summary>
    private PanelContainer WorkerCard(Worker w) {
        var card = new PanelContainer(); card.AddThemeStyleboxOverride("panel", Style.Well);
        var column = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; column.AddThemeConstantOverride("separation", 10); card.AddChild(column);
        // As tall as the carry and tool slots, so the card keeps its height as they show and hide.
        var top = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, KitSlot) }; top.AddThemeConstantOverride("separation", 12); column.AddChild(top);
        top.AddChild(Style.Icon(Hardhat, 40));
        var text = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore }; text.AddThemeConstantOverride("separation", 0); top.AddChild(text);
        text.AddChild(Style.Text(w.Name, 18, Style.Ink, Style.Head));
        var status = Style.Text("", 13, Style.Tan); status.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; status.ClipText = true; text.AddChild(status);
        var (carry, carried) = ItemSlot.Create($"carry_{w.Id}", KitSlot); carry.MouseFilter = Control.MouseFilterEnum.Ignore; top.AddChild(carry);
        var (tool, _) = ItemSlot.Create($"tool_{w.Id}", KitSlot); tool.MouseFilter = Control.MouseFilterEnum.Ignore; top.AddChild(tool);
        var wage = Style.Pill("", Style.BeigePill, Style.Ink, 13); wage.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; top.AddChild(wage);
        live.Watch(() => w.WageDue, due => wage.Text = $"{due} /day");
        ShowMedicalLeave(w, column, $"medical_leave_{w.Id}");
        var medical = Style.Pill(TemperatureRescue.MedicalDuty, Style.BlueTag, Style.Rim, 12);
        medical.SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin;
        column.AddChild(medical);
        live.Watch(() => w.MedicalDuty, assigned => medical.Visible = assigned);
        var chips = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; chips.AddThemeConstantOverride("h_separation", 6); chips.AddThemeConstantOverride("v_separation", 6); column.AddChild(chips);
        int number = 0;
        bool showHaulGroups = JobList.ShowsHaulGroups(w);
        foreach (var entry in w.Jobs) {
            if (entry is HaulGroup group) {
                if (showHaulGroups) chips.AddChild(GroupChip(++number, w, group));
                continue;
            }
            var duty = (Duty)entry;
            if (duty.PipeIndex is int index) {
                var row = Chip(++number, Style.Chip);
                row.AddChild(Style.Icon(Icons.Of(world.SteelPipes.SectionId(index)), 20));
                row.AddChild(Style.Text(World.Def(JobKind.Repair).Title, 13, Style.Ink, Style.Bold));
                chips.AddChild(row.GetParent<Control>());
            } else if (world.DutyPlace(w, duty.Thing) is Thing at) chips.AddChild(DutyChip(++number, at, duty.Job));
        }
        if (number == 0) chips.AddChild(Style.Pill("No jobs", Style.Tag(Style.Tan), Style.Rim, 12));
        // A flat button over the whole card takes the click and rings it on hover.
        var open = new Button { Flat = false, FocusMode = Control.FocusModeEnum.None, MouseDefaultCursorShape = Control.CursorShape.PointingHand, Name = $"crew_{w.Id}" };
        Style.Skin(open, Style.None, Style.CardHover); open.Pressed += () => panel.SelectFromCrew(w); card.AddChild(open);
        RedrawOnChange(() => DutyCode(w));
        live.Watch(() => w.Status, shown => status.Text = shown);
        WatchKit(w, carry, carried, tool);
        return card;
    }

    /// <summary>A job as a small chip: its number in the worker's list, the place's icon, the job's name and what the place is set to make.</summary>
    private Control DutyChip(int number, Thing at, JobKind job) {
        var row = Chip(number, Style.Chip);
        row.AddChild(Style.Icon(JobList.PlaceIcon(at), 20));
        row.AddChild(Style.Text(JobRow.JobTitle(world, job, at), 13, Style.Ink, Style.Bold));
        var made = Style.Icon(null, 18); row.AddChild(made);
        live.Watch(() => JobList.Made(world, at), item => { made.Texture = item == null ? null : Icons.Of(item); made.Visible = item != null; });
        return row.GetParent<Control>();
    }

    /// <summary>A haul group as one chip: its number in the worker's list and the icons of its places.</summary>
    private Control GroupChip(int number, Worker w, HaulGroup group) {
        var row = Chip(number, Style.GroupChip);
        row.AddChild(Style.Text(World.Def(JobKind.Haul).Title, 13, Style.Ink, Style.Bold));
        foreach (var haul in group.Hauls) if (world.DutyPlace(w, haul.Thing) is Thing at) row.AddChild(Style.Icon(JobList.PlaceIcon(at), 20));
        return row.GetParent<Control>();
    }

    /// <summary>An empty chip that starts with a job's number; returns the row to fill.</summary>
    private static HBoxContainer Chip(int number, StyleBox look) {
        var chip = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; chip.AddThemeStyleboxOverride("panel", look);
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore }; row.AddThemeConstantOverride("separation", 6); chip.AddChild(row);
        row.AddChild(Style.Text(number.ToString(), 12, Style.Tan, Style.Bold));
        return row;
    }
}

/// <summary>One worker: what they carry and hold, what they are doing, their jobs with a button to drop each, and what can be done with them.</summary>
public partial class WorkerPanel(PageTools tools, Worker? w, PageHeader? header = null) : WorkerPage(tools) {
    internal Worker? Subject => w;
    public override bool Current => w == null || world.Workers.Contains(w);

    protected override void Build() {
        if (w == null) { AddLabel("This worker has left."); return; }
        var pageHeader = header ?? panel.Header;
        pageHeader.Title.Text = w.Name; pageHeader.Icon.Texture = Hardhat; pageHeader.Icon.Visible = true;
        var tier = Style.Pill(w.Tier.ToString(), Style.BlueTag, Style.Rim, 13);
        tier.Name = "worker_tier"; tier.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        pageHeader.AddAction(tier);
        var wage = Style.Pill("", Style.Tag(Style.Brick), Style.Rim, 13); wage.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; wage.MouseFilter = Control.MouseFilterEnum.Pass;
        live.Watch(() => (w.WageDue, w.UnsafeMineWage), due => {
            wage.Text = $"{due.WageDue} /day";
            wage.TooltipText = due.UnsafeMineWage ? "Double wages due at dawn for time inside an unsafe mine" : "Daily wage";
        });
        pageHeader.AddAction(wage);
        var well = Well(new VBoxContainer()); well.AddThemeConstantOverride("separation", 10);
        var slots = new HBoxContainer(); slots.AddThemeConstantOverride("separation", 14); well.AddChild(slots);
        const float slotSize = 46;
        var toolColumn = new VBoxContainer { Name = "tool" }; toolColumn.AddThemeConstantOverride("separation", 6); slots.AddChild(toolColumn);
        toolColumn.AddChild(Style.WellLabel("Tool"));
        toolColumn.AddChild(NewInventoryGrid(() => w.ToolSlot, null, id => moves.Stack(w.ToolSlot, world.S.Backpack, id), $"{StationSlots.SlotHint}\nPut a tool, bucket or bottle here",
            held => held.Stack is HeldStack stack && world.FitsWorkerToolSlot(stack.Item), columns: 1, size: slotSize));
        slots.AddChild(new VSeparator());
        var hands = new VBoxContainer { Name = "hands", SizeFlagsHorizontal = SizeFlags.ExpandFill }; hands.AddThemeConstantOverride("separation", 6); slots.AddChild(hands);
        var carrying = Style.WellLabel(""); hands.AddChild(carrying);
        live.Bind(carrying, text => {
            if (Barrel.In(w.Bag) != null) text.Append("Carrying a barrel");
            else if (w.Bag.ArmsFull) text.Append("Carrying a packed crate");
            else text.Append("Carrying ").Append(w.Bag.Count).Append(" of ").Append(Worker.BagStack);
        });
        var carryingGrid = NewInventoryGrid(() => w.Bag, null, id => moves.Stack(w.Bag, world.S.Backpack, id), $"{StationSlots.SlotHint}\nPut a stack here and they carry it to where it goes", size: slotSize);
        int columns = carryingGrid.Columns, rows = (Worker.BagStack + columns - 1) / columns;
        carryingGrid.CustomMinimumSize = new Vector2(
            columns * slotSize + (columns - 1) * carryingGrid.GetThemeConstant("h_separation"),
            rows * slotSize + (rows - 1) * carryingGrid.GetThemeConstant("v_separation"));
        hands.AddChild(carryingGrid);
        var status = Style.Text("", 15, Style.Ink, wrap: true); well.AddChild(status);
        ShowMedicalLeave(w, well, "medical_leave");
        var medical = new CheckBox {
            Name = "medical_duty",
            Text = TemperatureRescue.MedicalDuty,
            ButtonPressed = w.MedicalDuty,
            FocusMode = FocusModeEnum.None,
            TooltipText = "Carry a player who collapses from heat or cold to safety."
        };
        Style.InkCheck(medical);
        well.AddChild(medical);
        live.Tick(medical, () => w.MedicalDuty, assigned => world.Rescue.SetMedicalDuty(w, assigned));
        var owed = Style.Text("", 13, Style.Brick, Style.Bold); well.AddChild(owed);
        live.Watch(() => w.Status, shown => status.Text = shown);
        live.Watch(() => (int)w.WageDebt, debt => { owed.Text = debt > 0 ? $"Owed {debt} coins · on strike" : ""; owed.Visible = debt > 0; });
        var jobs = Well(new VBoxContainer()); jobs.AddThemeConstantOverride("separation", 6);
        jobs.AddChild(new JobList(kit, live, w) { Name = "jobs" });
        RedrawOnChange(() => DutyCode(w));
        var buttons = Row(); buttons.AddThemeConstantOverride("separation", 12);
        int workerId = w.Id;
        var gather = kit.BigButton("Gather…", Style.Sage, () => panel.Player.Mode = new ClickMode.Assign(workerId, true));
        gather.Name = ResourceList.GatherButton;
        buttons.AddChild(gather);
        buttons.AddChild(kit.BigButton("Clear jobs", Style.Enamel, () => world.Assign(w, null)));
        buttons.AddChild(kit.BigButton("Dismiss", Style.Brick, () => {
            if (world.Fire(w) && !panel.CloseCrewWorker()) panel.Open(Page.Crew);
        }));
        if (w.WageDebt > 0) AddChild(kit.BigButton("Pay outstanding wages", Style.Mustard, () => world.SettleDebt(w)));
        BagGrid(id => moves.Stack(world.S.Backpack, w.Bag, id), "Shift: give a stack · Ctrl: all of it");
    }
}
