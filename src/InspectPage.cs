using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Picks the page for what the side panel inspects.</summary>
public static class InspectPage {
    public static PagePanel For(PageTools tools, Selection selection) {
        var world = tools.Kit.World;
        if (selection.Pipe is Vector2I tile) return new PipePanel(tools, tile);
        if (selection.Worker > 0) return new WorkerPanel(tools, world.Workers.FirstOrDefault(w => w.Id == selection.Worker));
        return world.Find(selection.Thing) switch {
            null => new NothingSelectedPage(tools),
            { Kind: ThingKind.Hole } t => new HolePanel(tools, t),
            { Kind: ThingKind.Log or ThingKind.SteelBeam } t => new HeavyCarryPanel(tools, t),
            { IsResource: true } t => new ResourcePanel(tools, t),
            { Kind: ThingKind.Tent } tent => new TentPanel(tools, tent),
            { Kind: ThingKind.StrawBed } bed => new StrawBedPanel(tools, bed),
            { Kind: ThingKind.Hut } t => new CabinPanel(tools, t),
            { Kind: ThingKind.Signpost } t => new MarketPanel(tools, t),
            { Kind: ThingKind.SulfurQuarry } t => new SulfurQuarryPanel(tools, t),
            { Kind: ThingKind.Mine } t => new MinePanel(tools, t),
            { Kind: ThingKind.MountainStairs } t => new MountainStairsPanel(tools, t),
            { Kind: ThingKind.Tunnel } t => new TunnelPanel(tools, t),
            { Kind: ThingKind.TunnelSpot } t => new TunnelSpotPanel(tools, t),
            { Kind: ThingKind.TunnelFuse } t => new ChargePanel(tools, t),
            { Kind: ThingKind.Pier } t => new PierPanel(tools, t),
            { Kind: ThingKind.Workshop } t => new WorkshopPanel(tools, t),
            { Kind: ThingKind.Farm } t => new FarmPanel(tools, t),
            { Kind: ThingKind.IndustrialCokeFurnace } t => new IndustrialCokeFurnacePanel(tools, t),
            { Kind: ThingKind.GrainMill } t => new GrainMillPanel(tools, t),
            { Kind: ThingKind.BeehiveCokeOven } t => new BeehiveCokeOvenPanel(tools, t),
            { Kind: ThingKind.Campfire } t => new CampfirePanel(tools, t),
            { Kind: ThingKind.Boat } t => new BoatPanel(tools, t),
            { Kind: ThingKind.Pump } t => new WaterPumpPanel(tools, t),
            { Kind: ThingKind.SawingStation } t => new SawingStationPanel(tools, t),
            { Kind: ThingKind.Packer } t => new PackerPanel(tools, t),
            { Kind: ThingKind.Crate } t => new CratePanel(tools, t),
            { Kind: ThingKind.Barrel } t => new BarrelPanel(tools, t),
            { Kind: ThingKind.Lantern } t => new LanternPanel(tools, t.Lantern?.Id ?? 0, t),
            { Kind: ThingKind.ExplosiveCharge } t => new ChargePanel(tools, t),
            { Kind: ThingKind.Grave } t => new RecoveryBoxPanel(tools, t),
            { Kind: ThingKind.Toolstation } t => new ToolRackPanel(tools, t),
            { Kind: ThingKind.Pile } t => new PilePanel(tools, t),
            { IsStorage: true } t => new StoragePanel(tools, t),
            var t => new StationPanel(tools, t)
        };
    }
}

/// <summary>The inspect page with nothing to inspect.</summary>
public partial class NothingSelectedPage(PageTools tools) : PagePanel(tools) {
    protected override void Build() => AddLabel("Select a building or resource in the world.");
}

/// <summary>
/// A page about one thing in the world: its name and icon, how far it is, and what the page for that kind adds.
/// The page keeps which job list and filters are open while it shows.
/// </summary>
public abstract partial class ThingPage(PageTools tools, Thing subject) : PagePanel(tools) {
    /// <summary>What the page is about.</summary>
    protected readonly Thing thing = subject;
    private readonly JobChoice job = new();
    private readonly FilterState filters = new();
    private bool jobButtonsShown;

    /// <summary>The slots bound to this thing.</summary>
    protected StationSlots stationSlots => field ??= new StationSlots(kit, moves, live, thing);

    public override bool Current => world.Find(thing.Id) == thing;
    protected override bool StoresFromHotbar => true;
    public override bool OpensBackpack => thing.IsStorage;
    protected override bool PoursFromBag(string item) => world.PoursInto(thing, thing.Inventory, item, world.S.Backpack.Object(item)) != null;
    protected virtual bool ShowsPlumbing => true;

    protected override void Build() {
        jobButtonsShown = false;
        Headline();
        Reach();
        if (thing.Repair != null) {
            var status = Style.Text("Needs repair", 15, Style.Warn);
            AddChild(status);
            live.Watch(() => thing.Repair is { Needed: true }, needed => status.Visible = needed);
        }
        var slots = world.SlotRules(thing.Kind);
        if (slots.Length > 0) ToolSlots(slots);
        Body();
        if (thing.Repair != null) JobButtons();
        if (ShowsPlumbing && thing.PlumbingSlot is Inventory plumbingSlot) {
            var window = panel.ShowTools(190);
            window.AddChild(Style.Heading("Plumbing", 19));
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 8);
            window.AddChild(Style.InWell(row));
            var slot = stationSlots.Slot(plumbingSlot, Plumbing.InstallMaterial, true,
                takes: held => held.Stack?.Item == Plumbing.InstallMaterial, status: count => $"Plumbing: {count}/{Plumbing.InstallCost} pipes",
                controls: StationSlots.SlotHint);
            slot.Name = "plumbing_slot";
            row.AddChild(slot);
            var label = Style.Text("", 13, Style.Ink, wrap: true);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            row.AddChild(label);
            live.Watch(() => plumbingSlot[Plumbing.InstallMaterial], count => label.Text =
                count == Plumbing.InstallCost ? "Installed" : $"{count}/{Plumbing.InstallCost} pipes");
        }
        RedrawOnChange(() => (thing.Packs, world.Selected(thing), thing.Compost, thing.Repair != null, FilterCode()));
    }

    /// <summary>The station's tool slots in the Tools window left of the page, each named with the tool it holds.</summary>
    private void ToolSlots(ToolSlotRule[] slots) {
        var window = panel.ShowTools(190);
        window.AddChild(Style.Heading("Available tools", 19));
        var column = new VBoxContainer(); column.AddThemeConstantOverride("separation", 10); window.AddChild(Style.InWell(column));
        foreach (var slot in slots) {
            string tool = slot.Tool;
            var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 8); column.AddChild(row);
            row.AddChild(ToolSlot(slot));
            var words = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center }; words.AddThemeConstantOverride("separation", 0); row.AddChild(words);
            words.AddChild(Style.Text($"{char.ToUpperInvariant(tool[0])}{tool[1..]} slot", 12, Style.Tan));
            var held = Style.Text("", 13, Style.Ink, wrap: true); held.Name = $"tool_name_{tool}"; words.AddChild(held);
            live.Watch(() => world.BenchTool(thing, tool), now => held.Text = now != null ? world.Data.Name(now) : "Empty");
        }
    }

    /// <summary>
    /// A station's slot for one tool kind; while empty it shows a faint picture of the plainest tool it takes.
    /// </summary>
    private ItemSlot ToolSlot(ToolSlotRule slot) {
        string tool = slot.Tool;
        var (cell, _) = ItemSlot.Create($"tool_{tool}");
        cell.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        string plainest = world.Data.PlainestTool(tool, slot.Tier, thing.Kind);
        // A slot that asks for a better tool than the plainest of its kind names it.
        string emptyControls = slot.Item != null ? $"Put one {world.Data.Name(slot.Item).ToLowerInvariant()} here · {RecipeMap.AltClickHint}"
            : slot.Tier > 0 ? RecipeMap.AltClickHint : $"Put a {tool} here from your backpack · {RecipeMap.AltClickHint}";
        string? HeldTool() => world.BenchTool(thing, tool);
        moves.TakeCell(cell, thing.ToolInventory!, HeldTool, thing,
            held => held.Stack is { Box: 0 } stack && world.Data.Items.GetValueOrDefault(stack.Item) is ItemDef def && slot.Takes(stack.Item, def),
            (item, _) => world.SlotTool(thing, item), shown: () => HeldTool() ?? plainest);
        live.Watch(HeldTool, held => {
            cell.Icon = Icons.Of(held ?? plainest);
            cell.AddThemeColorOverride(ItemSlot.IconNormal, held != null ? Colors.White : Style.Ghost);
            if (held != null) ItemTooltip.Set(cell, world, held, status: held == SteamEngines.Item ? "Fitted" : $"{world.Data.Items[held].Speed:0.#}× speed", controls: $"{StationSlots.SlotHint} · {RecipeMap.AltClickHint}");
            else ItemTooltip.SetPreview(cell, world.Data, plainest, status: $"Empty {tool} slot", controls: emptyControls);
        });
        return cell;
    }

    /// <summary>A number that changes with the filters' contents and their order.</summary>
    private int FilterCode() {
        var code = new HashCode();
        code.Add(thing.Inventory.InputFilter.Count);
        foreach (string item in thing.Inventory.InputFilter) code.Add(item);
        foreach (string item in thing.Inventory.OutputFilter) code.Add(item);
        return code.ToHashCode();
    }

    /// <summary>What this kind of thing shows under its name.</summary>
    protected abstract void Body();

    /// <summary>Names the page after the building it shows, with the building's own icon; its description becomes the icon's tooltip.</summary>
    private void Headline() {
        headingTitle.Text = WorldModels.Label(world.Data, thing);
        headingIcon.Texture = Icons.Of(thing.Kind switch {
            ThingKind.Water => Water.Liquid,
            ThingKind.TunnelSpot => Explosives.Item,
            ThingKind.LeafSpot => World.ResourceItem(thing),
            _ when ShotgunParts.Is(thing.Kind) => World.ResourceItem(thing),
            _ => thing.Kind.Id()
        });
        headingIcon.Visible = headingIcon.Texture != null;
        headingIcon.TooltipText = world.Data.Buildings.TryGetValue(thing.Kind, out var def) ? def.Description : "";
    }

    /// <summary>How far away a building is, shown only while it is out of reach.</summary>
    private void Reach() {
        var label = Style.Text("", 14, Style.Warn); label.Visible = false; AddChild(label);
        // Rewritten only when the distance moves a tenth of a tile or the building comes into reach.
        live.Watch(() => world.Reaches(thing) ? -1 : (int)(world.Player.DistanceTo(world.GatherAt(thing, world.Player)) * 10), tenths => {
            label.Visible = tenths >= 0;
            if (tenths >= 0) label.Text = $"{tenths / 10}.{tenths % 10} tiles away · walk closer";
        });
    }

    /// <summary>The working days one builder needs above the progress of the current stage.</summary>
    protected void ConstructionProgress(float seconds) =>
        Well(ProcessRow.ProgressColumn(live, PageText.Workdays(seconds / world.Data.WorkdaySeconds), () => thing.Progress / seconds));

    /// <summary>The thing's slots in a grid; Shift takes the stack clicked to the backpack and Ctrl all of that item.</summary>
    protected GridContainer StorageGrid(int columns = GridColumns, float size = 52) =>
        NewInventoryGrid(() => thing.Inventory, thing, id => moves.Stack(thing.Inventory, world.S.Backpack, id, thing), StationSlots.SlotHint, columns: columns, size: size, eats: true);

    /// <summary>The backpack drawer, where Shift and Ctrl store into this thing.</summary>
    protected void StoreBagGrid(Func<string, bool>? wanted = null) =>
        BagGridWithPlumbingSlot(id => moves.Stack(world.S.Backpack, thing.Inventory, id, thing), "Shift: store a stack · Ctrl: all of it", wanted);

    /// <summary>Moves steel pipes to the building's Plumbing slot when a player Shift-clicks or Ctrl-clicks a stack.</summary>
    protected void BagGridWithPlumbingSlot(Action<string> move, string hint, Func<string, bool>? wanted) {
        if (thing.PlumbingSlot is not Inventory plumbingSlot) { BagGrid(move, hint, wanted: wanted); return; }
        BagGrid(item => {
            if (item == Plumbing.InstallMaterial) moves.Stack(world.S.Backpack, plumbingSlot, item, thing);
            else move(item);
        }, hint, wanted: item => item == Plumbing.InstallMaterial ? plumbingSlot.Room(item) > 0 : wanted?.Invoke(item) == true);
    }

    /// <summary>The backpack drawer, where Shift and Ctrl load this station.</summary>
    protected void LoadBagGrid(Func<string, bool> wanted) =>
        BagGrid(id => world.LoadInput(thing, id, ItemMoves.Amount(world.S.Backpack, id)), "Shift: load a stack · Ctrl: all of it", wanted: wanted);

    /// <summary>Whether the filter window is open.</summary>
    protected bool FiltersOpen => filters.Open;

    /// <summary>The funnel that opens the filter window, ringed while it is open.</summary>
    protected void FilterButton((StyleBoxFlat Normal, StyleBoxFlat Hover)? look = null, bool inPage = false) {
        var button = HeaderAction("filter", "Filters: what workers bring and take", () => { filters.Open = !filters.Open; filters.Picking = false; Redraw(); }, look ?? Style.FilterRound, "filters");
        if (!filters.Open) return;
        if (look == null) Style.Skin(button, Style.Round(Style.Mustard, 18).Item1, Style.FilterRound.Hover);
        Action<ScrollContainer, Control> fit = inPage ? panel.ShowPageRows : (list, rows) => panel.ShowSheetRows(list, rows, hidesDrawer: true);
        var window = new FilterWindow(kit, cursor, thing, filters, Redraw, fit);
        if (inPage) {
            var plate = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };
            plate.AddThemeStyleboxOverride("panel", Style.Plate); plate.AddChild(window); AddChild(plate);
        } else panel.SideBoard(Style.Board, 340).AddChild(window);
    }

    /// <summary>
    /// The hard hat in the header, for a place that offers jobs, ringed while the Worker assignment window it opens is open.
    /// The window holds the safety warning and production controls where applicable, before its jobs.
    /// </summary>
    protected void JobButtons() {
        if (jobButtonsShown || world.Jobs(thing).Length == 0) return;
        jobButtonsShown = true;
        WorkerAssignment(job, window => {
            if (world.WorkerSafety.WarningFor(thing) is { } warning) window.ShowSafetyWarning(warning);
            if (Producing() is Control producing) window.Content.AddChild(producing);
            window.Content.AddChild(new JobRow(world, live, window, thing, job, Redraw));
        });
    }

    /// <summary>The Currently producing line of the Worker assignment window, or null for a place that makes nothing.</summary>
    protected virtual Control? Producing() {
        var recipes = world.RecipesAt(thing).ToList();
        if (recipes.Count == 0) return null;
        var choices = new List<ProduceChoice> { new("", "Nothing", null) };
        foreach (var group in GameData.RecipeGroups)
            foreach (string id in recipes)
                if (world.Data.Recipes[id] is { } r && r.Group == group) choices.Add(new(id, RecipeBoard.Title(world, r), r.Output, group.ToString()));
        return new ProduceLine(live, choices, () => thing.Keep, id => kit.Run(() => world.SetRecipe(thing, id)));
    }
}
