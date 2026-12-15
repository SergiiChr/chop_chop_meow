using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A station's page: the recipe board, the work of its current recipe or service, the bellows of a reinforced furnace
/// and the hard hat that opens its jobs, with its tool slots in a window of their own to the left.
/// </summary>
public partial class StationPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    // The board opens the group of what the station makes when the page opens, and keeps the groups as the player leaves them after that.
    private bool opened;
    // The work of the recipe the station is on, as drawn now.
    private ProcessRow work = null!;
    private Control? serviceWork;
    private bool servicing, shakeRecipeSlots;

    protected override bool PoursFromBag(string item) => base.PoursFromBag(item)
        || thing.SteamPress is { } steamPress && world.PoursInto(thing, steamPress.Supplies, item, world.S.Backpack.Object(item)) != null;

    public override void _Ready() {
        base._Ready();
        world.RecipePickRefused += RecipePickRefused;
    }

    public override void _ExitTree() => world.RecipePickRefused -= RecipePickRefused;

    protected override void Body() {
        // A station's own tool slots sit in the Tools window beside the page: what is slotted sets which recipes workers can run and how fast.
        var slotted = world.SlotRules(thing.Kind);
        if (slotted.Length > 0) ToolSlots(slotted);
        var steamPress = thing.SteamPress;
        if (steamPress != null) SteamPressControls(steamPress);
        if (thing.Kind == ThingKind.Bench) headingIcon.TooltipText = $"Works {world.Data.BenchSpeed:0.#}× as fast as by hand, at the speed of the slotted tool, or of the one you carry while you work it. Someone has to work it.";
        string? openOn = opened ? null : world.Selected(thing);
        opened = true;
        var service = thing.WeaponService;
        AddChild(new RecipeBoard(kit, live, memory, panel, Redraw, thing, openOn,
            () => servicing ? "" : world.Selected(thing), SelectRecipe, service != null ? (() => servicing, SelectService) : null));
        work = stationSlots.Machine(id => panel.Player.WalkToWork(thing, id));
        AddChild(work);
        if (service != null) {
            serviceWork = ServiceRow(service);
            serviceWork.CustomMinimumSize = new Vector2(work.GetCombinedMinimumSize().X, 0);
            serviceWork.Visible = servicing;
            AddChild(serviceWork);
            RedrawOnChange(() => servicing ? 1 + service.Input.Count : 0);
        }
        work.Visible = !servicing;
        if (shakeRecipeSlots) {
            shakeRecipeSlots = false;
            // Shake the new row after the redraws that bring back the server's recipe.
            Callable.From(() => { if (panel.Shows(this)) work.Shake(); }).CallDeferred();
        }
        RedrawOnChange(() => shakeRecipeSlots);
        // The side slots are the leftovers the station held when the page was drawn.
        RedrawOnChange(stationSlots.SideCode);
        RedrawOnChange(stationSlots.ShowsFuel);
        // The batch time and how long the fuel lasts follow the tool the station is worked with.
        RedrawOnChange(stationSlots.RateCode);
        if (thing.Kind == ThingKind.Reinforced) {
            Bellows();
            RedrawOnChange(() => world.Selected(thing) == GlassBlowing.Item ? 1 : 0);
        }
        // A tool of a slot's kind goes to that slot while crafting. While servicing, the same click loads the Service input.
        bool SlotKind(string id) => world.Data.Items.GetValueOrDefault(id) is ItemDef def && Array.Exists(slotted, slot => slot.Matches(id, def));
        string moveHint = servicing ? "Shift: load one weapon · Ctrl: load one not on the hotbar"
            : slotted.Length > 0 ? "Shift: slot a tool, or load a stack · Ctrl: all of it" : "Shift: load a stack · Ctrl: all of it";
        BagGridWithPlumbingSlot(id => {
            if (servicing && service != null) moves.Stack(world.S.Backpack, service.Input, id, thing);
            else if (steamPress != null && id == SteamEngines.Item) world.SteamPresses.SetEngine(thing, install: true);
            else if (steamPress != null && Supply(id) != null) moves.Stack(world.S.Backpack, steamPress.Supplies, id, thing);
            else if (SlotKind(id)) world.SlotTool(thing, id);
            else world.LoadInput(thing, id, ItemMoves.Amount(world.S.Backpack, id));
        }, moveHint,
            wanted: id => servicing ? service is { Input.Count: 0 } && world.IsWeapon(id)
                : steamPress != null && id == SteamEngines.Item ? !steamPress.Engine.Installed
                : steamPress != null && Supply(id) is string supply ? steamPress.Supplies.SlotRoom(supply) > 0
                : world.Takes(thing, id) || world.SlotBlock(thing, id) == null);
        JobButtons();
    }

    private string? Supply(string item) => Barrel.Is(item) ? null : SteamPresses.SupplyItem(item, world.S.Backpack.Object(item));

    private void SteamPressControls(SteamPressState state) {
        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", 10);
        var engine = kit.Button("", () => world.SteamPresses.SetEngine(thing, install: !state.Engine.Installed));
        engine.Icon = Icons.Of(SteamEngines.Item);
        engine.AddThemeConstantOverride("icon_max_width", 30);
        engine.Name = "steam_press_engine";
        engine.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        engine.SizeFlagsVertical = SizeFlags.ShrinkBegin;
        engine.CustomMinimumSize = new Vector2(0, 42);
        controls.AddChild(engine);
        live.Watch(() => (state.Engine.Installed, Carried: world.Backpack[SteamEngines.Item] > 0), fit => {
            engine.Text = fit.Installed ? "Remove engine" : "Fit engine";
            engine.Disabled = !fit.Installed && !fit.Carried;
        });
        controls.AddChild(SteamSupplySlot(SteamEngineSlot.Coal, "Coal", ""));
        controls.AddChild(SteamSupplySlot(Water.Liquid, "Water", " L"));
        AddChild(Style.InWell(controls));

        AddChild(new MachineryConditionPanel(world, thing, kit, live));
        var cover = Style.Text("", 14, Style.Beige);
        cover.Name = "steam_press_drive_cover";
        live.Watch(() => (state.Engine.Installed, Exposed: world.Weather.IsExposed(thing, SteamPresses.Drive)), shown => {
            cover.Visible = shown.Installed;
            cover.Text = shown.Exposed ? "Steam engine exposed to rain" : "Steam engine covered";
            cover.AddThemeColorOverride("font_color", shown.Exposed ? Style.Warn : Style.Beige);
        });
        AddChild(cover);

        var line = Row();
        var status = Style.Wrapped("", 14, Style.Beige);
        status.Name = "steam_press_status";
        status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var operate = kit.Button("Operate", () => panel.Player.WalkToWork(thing, world.Selected(thing)));
        operate.Name = "operate_steam_press";
        line.AddChild(status);
        line.AddChild(operate);
        live.Watch(() => {
            bool waiting = thing.Processing || thing.Batches > 0;
            string? blocked = MachineryCondition.StopReason(thing) ?? (
                world.Data.Recipes.TryGetValue(thing.Making, out var recipe) && World.Stalled(thing, recipe) ? "Output slot is full"
                : waiting && !thing.Processing && !world.Stocked(thing) ? "Waiting for materials" : SteamPresses.Short(thing, free: false));
            return (Text: blocked ?? (state.Operator != 0 ? "Pressing" : waiting ? "Waiting for operator" : "Ready"),
                CanOperate: waiting && state.Operator == 0 && blocked == null);
        }, shown => {
            status.Text = shown.Text;
            operate.Disabled = !shown.CanOperate;
        });

        Control SteamSupplySlot(string item, string label, string units) {
            var slot = stationSlots.Slot(state.Supplies, item, true, 48,
                takes: held => held.Stack is { Box: 0 } stack && Supply(stack.Item) == item,
                status: count => $"{count}/{SteamPressState.SupplyStack}{units}",
                controls: item == Water.Liquid ? "Pour from a filled vessel" : "Load Coal from your backpack");
            slot.Name = $"steam_supply_{item}";
            return StationSlots.Labelled(slot, label);
        }
    }

    private void RecipePickRefused(int station) {
        if (station == thing.Id && panel.Shows(this)) shakeRecipeSlots = true;
    }

    /// <summary>Opens the clicked recipe, or shakes the slots if the station is still using them.</summary>
    private void SelectRecipe(string recipe) {
        SelectService(false);
        if (!world.Remote && world.PickRecipeBlocked(thing, recipe)) { work.Shake(); return; }
        kit.Run(() => world.PickRecipe(thing, recipe));
    }

    /// <summary>Shows one work area below the cards, without interrupting work in either.</summary>
    private void SelectService(bool selected) {
        if (servicing == selected || serviceWork == null) return;
        servicing = selected;
        work.Visible = !selected;
        serviceWork.Visible = selected;
        if (selected) panel.Details.Close();
        Refresh();
    }

    /// <summary>The weapon to service, the work it takes, and the same weapon once the work is done.</summary>
    private Control ServiceRow(WeaponServiceState service) {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        row.AddChild(StationSlots.Labelled(ServiceSlot(service.Input, input: true), "To service"));
        string time = LiveText.Of(text => PageText.AppendDuration(text, WeaponService.Seconds));
        var progress = ProcessRow.ProgressColumn(live, time, () => WeaponService.Active(thing) ? thing.Progress / WeaponService.Seconds : 0, barName: "service_progress");
        progress.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(progress);
        row.AddChild(StationSlots.Labelled(ServiceSlot(service.Output, input: false), "Serviced"));
        return Style.InWell(row);
    }

    /// <summary>Takes any weapon in the input slot, and gives back the exact weapon each slot holds.</summary>
    private ItemSlot ServiceSlot(Inventory box, bool input) {
        var (cell, count) = ItemSlot.Create(input ? "service_input" : "service_output");
        if (!input) cell.AddThemeStyleboxOverride("normal", Style.SlotWanted);
        moves.TakeCell(cell, box, box.First, thing,
            input ? held => box.Count == 0 && held.Stack is { Box: 0 } stack && world.IsWeapon(stack.Item) : null);
        live.Watch(() => {
            string? item = box.First();
            var gun = item != null && Shotguns.Is(item) ? box.Object(item) : null;
            return (Item: item, Loaded: Shotguns.Loaded(gun), Damaged: Shotguns.Damaged(gun));
        }, now => {
            cell.Icon = Icons.Of(now.Item ?? Shotguns.Item);
            cell.AddThemeColorOverride(ItemSlot.IconNormal, now.Item != null ? Colors.White : Style.Ghost);
            if (now.Item is string gun && Shotguns.Is(gun)) count.SetCount(Shotguns.Badge(box.Object(gun)));
            else count.SetStack(0, -1);
            if (now.Item is string item) ItemTooltip.Set(cell, world, item, box.Object(item), controls: $"{StationSlots.SlotHint} · {RecipeMap.AltClickHint}");
            else TooltipTemplate.Set(cell, input ? "Service input" : "Service output", status: "Empty",
                details: input ? "Put a weapon here to service it." : "Take the weapon here once it is serviced.");
        });
        return cell;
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
        moves.TakeCell(cell, thing.Tools!, HeldTool, thing,
            held => held.Stack is { Box: 0 } stack && world.Data.Items.GetValueOrDefault(stack.Item) is ItemDef def && slot.Takes(stack.Item, def),
            (item, _) => world.SlotTool(thing, item), shown: () => HeldTool() ?? plainest);
        live.Watch(HeldTool, held => {
            cell.Icon = Icons.Of(held ?? plainest);
            cell.AddThemeColorOverride(ItemSlot.IconNormal, held != null ? Colors.White : Style.Ghost);
            if (held != null) ItemTooltip.Set(cell, world, held, status: $"{world.Data.Items[held].Speed:0.#}× speed", controls: $"{StationSlots.SlotHint} · {RecipeMap.AltClickHint}");
            else ItemTooltip.SetPreview(cell, world.Data, plainest, status: $"Empty {tool} slot", controls: emptyControls);
        });
        return cell;
    }

    /// <summary>The reinforced furnace's heat dial in degrees Celsius, with the bellows' pump and its key.</summary>
    private void Bellows() {
        var row = Row(); row.AddThemeConstantOverride("separation", 18);
        bool glass = world.Selected(thing) == GlassBlowing.Item;
        string heatRange = glass ? "Glass requires 1,300–1,600 °C" : $"Steel requires {World.Celsius(World.SteelHeat)}+ °C";
        var dial = new HeatDial { Glass = glass, Level = () => thing.Heat, CustomMinimumSize = new Vector2(132, 132), Name = "heat", TooltipText = heatRange };
        row.AddChild(dial);
        var column = new VBoxContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter }; column.AddThemeConstantOverride("separation", 8); row.AddChild(column);
        var degrees = Style.Heading("", 30); column.AddChild(degrees);
        column.AddChild(Style.Text(heatRange, 14, Style.Beige));
        if (glass) {
            var hint = Style.Text("Stand behind the furnace to pump.", 14, Style.Beige, wrap: true); hint.Name = "bellows_hint"; column.AddChild(hint);
            var status = Style.Text("", 14, Style.Beige, wrap: true); status.Name = "glass_status"; column.AddChild(status);
            live.Watch(() => GlassBlowing.Status(world, thing), text => status.Text = text);
        }
        var pumpRow = new HBoxContainer(); pumpRow.AddThemeConstantOverride("separation", 8); column.AddChild(pumpRow);
        var pump = kit.Button("Pump", () => panel.Player.UsePump(thing));
        pump.Name = "pump"; pump.TooltipText = "Pump the bellows · Space"; pump.CustomMinimumSize = new Vector2(84, 38);
        Style.SkinPill(pump, Style.Sage);
        pumpRow.AddChild(pump); pumpRow.AddChild(Style.Pill("Space", Style.KeyPill, Style.Line, 12));
        // Redrawn only when the shown degrees change.
        live.Watch(() => glass ? GlassBlowing.Celsius(thing.Heat) : World.Celsius(thing.Heat), celsius => { dial.QueueRedraw(); degrees.Text = $"{celsius} °C"; });
    }
}
