using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Icon slots shared by inventory, storage, station and build pages.</summary>
public partial class PagePanel {
    protected const int GridColumns = 6;
    /// <summary>The backpack drawer is two rows of twelve, or three of eight on a narrow screen.</summary>
    protected int BagColumns => panel.ScreenWidth >= 1400 ? 12 : 8;
    /// <summary>Room between slots for the count pills that sit on their corners.</summary>
    protected const int SlotGap = 10;
    /// <summary>Whether the open page's inventory shortcuts apply to this item.</summary>
    protected virtual bool ShowsInventoryHint(string item) => true;

    /// <summary>An empty grid with room between its slots, for the caller to place.</summary>
    protected static GridContainer NewGrid(int columns = GridColumns) {
        var grid = new GridContainer { Columns = columns };
        grid.AddThemeConstantOverride("h_separation", SlotGap);
        grid.AddThemeConstantOverride("v_separation", SlotGap);
        return grid;
    }

    /// <summary>
    /// A grid with one slot per slot, refreshed live from the inventory's stacks and not yet placed anywhere.
    /// An inventory with a capacity shows only <see cref="Inventory.ShownSlots"/>; slots grow in and shrink away as that changes.
    /// <paramref name="container"/> is the building the inventory belongs to, or null for the backpack or an opened crate.
    /// A left click picks up a slot's stack and a right click half of it; a held stack put on a slot lands there, unless <paramref name="takes"/> narrows what the grid takes.
    /// A held barrel put on a bottle or bucket fills it instead.
    /// <paramref name="batch"/> is what a Ctrl- or Shift-click on a stack does, and <paramref name="use"/> what a double click does.
    /// With <paramref name="eats"/>, a double click on food or drink eats or drinks it where it lies instead.
    /// <paramref name="put"/>, given a slot and a number of units, puts them down instead of the move to that slot.
    /// With <paramref name="doubleClickLabel"/>, the tooltip shows the item's backpack shortcuts, with the label giving what double click does.
    /// The inventory is re-read on each refresh because death replaces the backpack object.
    /// With <paramref name="wanted"/>, stacks it names are rimmed in orange and the rest fade, so what the open page takes stands out.
    /// </summary>
    protected GridContainer NewInventoryGrid(Func<Inventory> inventory, Thing? container, Action<string>? batch, string hint, Func<HeldCursor, bool>? takes = null, Func<string, bool>? wanted = null, int columns = GridColumns, float size = 52, Action<string>? use = null, Action<int, string, int>? put = null, Func<string, bool>? open = null, bool eats = false, Func<string, Item?, string?>? doubleClickLabel = null, LiveUpdates? updates = null) {
        var grid = NewGrid(columns);
        if (eats) use = id => world.Consume(inventory(), id);
        if (size < 52) { grid.AddThemeConstantOverride("h_separation", 8); grid.AddThemeConstantOverride("v_separation", 8); }
        var stacks = new List<(string Item, int Count)?>();
        var cells = new List<(ItemSlot Cell, Badge Count)>();
        var shown = new List<bool>();
        bool first = true;
        for (int i = 0; i < inventory().Slots; i++) AddSlot();

        void AddSlot() {
            int slot = cells.Count;
            var made = ItemSlot.Create($"slot_{slot}", size);
            var cell = made.Cell;
            cells.Add(made); stacks.Add(null); shown.Add(false);
            cell.Hide();
            // A click on a stack acts on that very slot when the item lies in several.
            Action? On(Action<string>? act) => act == null ? null : () => {
                if (stacks[slot] is not (string id, _)) return;
                var held = inventory(); held.PreferredSlot = slot;
                try { kit.Run(() => act(id)); } finally { held.PreferredSlot = -1; }
            };
            cell.Controls = new SlotInput(cursor) {
                Pick = () => stacks[slot] != null ? (inventory(), slot) : null,
                // A building's own rules answer at once, so a slot that will not take the stack shakes; a liquid with no vessel to go into also says why.
                // A barrel dropped on a bottle or bucket it can fill pours into it, wherever the barrel may go.
                Takes = takes ?? (held => held.Stack is HeldStack stack
                    && (world.HeldBox is Inventory from && world.BarrelFill(from, stack.Item, inventory(), slot, container) > 0 || Accepts(stack.Item) && Fills(stack.Item))),
                Put = (_, units) => kit.Run(() => moves.PutDown(inventory(), slot, units, container, put == null ? null : (item, count) => put(slot, item, count))),
                Batch = On(batch),
                Use = On(use),
                CanUse = eats ? () => stacks[slot] is (string id, _) && world.Edible(inventory(), id) : null,
                Open = open == null ? null : () => stacks[slot] is (string id, _) && open(id),
            };
            kit.LinkRecipeMap(cell, () => stacks[slot]?.Item);
            grid.AddChild(cell);
        }
        bool Accepts(string item) {
            if (container == null || world.BoxBlock(container, inventory(), item) is not string refused) return true;
            if (Barrel.Is(item)) kit.Notify(refused);
            return false;
        }
        // A liquid held from another box goes only into vessels here with room for it.
        bool Fills(string item) {
            if (world.HeldBox is not Inventory from || from == inventory() || world.FillBlock(from, inventory(), item, container) is not string dry) return true;
            kit.Notify(dry); return false;
        }
        // What each slot last drew: its stack, the item's state and whether the stack is bound to the hotbar.
        var current = new List<(string Item, int Count)>();
        var drawn = new List<(string? Item, int Count, bool Bound, int Life, int Bugs, int PackedCount, bool Damaged, string? Liquid)>();
        (updates ?? live).Add(() => {
            var held = inventory();
            held.FillStacks(current);
            int visible = held.ShownSlots, changed = 0;
            while (cells.Count < visible) AddSlot();
            while (drawn.Count < cells.Count) drawn.Add(default);
            for (int i = 0; i < cells.Count; i++) {
                var (cell, count) = cells[i];
                stacks[i] = i < current.Count && current[i].Item != "" ? current[i] : null;
                bool bound = i < held.Layout.Count && held.Layout[i].Hotbar != 0;
                // An object lies alone in the cell its key names.
                var unit = stacks[i] is (string key, _) && ChopChopMeow.Item.IsKey(key) ? held.Layout[i].Units![0] : null;
                var looks = stacks[i] is (string item, int n)
                    ? (item, n, bound, item == Firebugs.Item ? world.Firebugs.AverageMinutes(held, i) : -1, Lanterns.IsItem(item) ? Lanterns.BugCount(unit) : -1, Shotguns.Is(item) ? Shotguns.Loaded(unit) : unit?.Contents?.Count ?? 0, Shotguns.Damaged(unit) || unit?.LineSnapped == true, Vessels.LiquidIn(unit))
                    : ((string?)null, 0, false, -1, -1, 0, false, null);
                if (first || looks != drawn[i]) {
                    drawn[i] = looks;
                    Redraw(cell, count, stacks[i], unit, bound, drawn[i].Life, drawn[i].Bugs);
                }
                if (shown[i] == i < visible && !first) continue;
                shown[i] = i < visible;
                if (first) cell.Visible = shown[i];
                else GrowCell(cell, shown[i], changed++ * .035f);
            }
            first = false;
        });
        return grid;
        void Redraw(ItemSlot cell, Badge count, (string Item, int Count)? stack, ChopChopMeow.Item? unit, bool bound, int life, int bugs) {
            cell.Controls!.SetItem(world.Data, stack?.Item ?? "");
            cell.Icon = stack is (string shows, _) ? Icons.Of(Vessels.LookOf(world.Data, shows, unit)) : null;
            var contents = stack is (string crate, _) && World.IsPacked(crate) ? unit?.Contents : null;
            var badge = cell.GetNode<TextureRect>("badge");
            badge.Visible = contents != null;
            if (contents != null) badge.Texture = Icons.Of(contents.Items.OrderByDescending(p => p.Value).First().Key);
            if (stack is (string barrel, 1) && Barrel.Is(barrel)) count.SetCount($"{Vessels.LitersIn(unit)}/{Barrel.Capacity} L");
            else if (stack is (string bottle, 1) && world.Data.VesselOf(bottle) is VesselDef vessel)
                count.SetCount($"{Vessels.LitersIn(unit)}/{vessel.Capacity}");
            else if (stack is (string gun, 1) && Shotguns.Is(gun)) count.SetCount(Shotguns.Badge(unit));
            else if (contents != null) count.SetCount(contents.Count.ToString());
            else count.SetStack(stack?.Count ?? 0, bugs);
            bool takes = wanted != null && stack is (string item, _) && wanted(item);
            if (wanted != null) cell.AddThemeColorOverride(ItemSlot.IconNormal, stack == null || takes ? Colors.White : Style.Faded);
            // A backpack stack bound to the hotbar has the selected hotbar slot's rim.
            cell.AddThemeStyleboxOverride("normal", takes || bound ? Style.SlotWanted : Style.SlotNormal);
            cell.Popup = null;
            if (stack is not (string named, _)) { cell.TooltipText = ""; return; }
            string status = life < 0 ? "" : PageText.FirebugLife(life);
            var shortcuts = doubleClickLabel == null ? null : BackpackShortcuts(named, doubleClickLabel(named, unit));
            string itemHint = ShowsInventoryHint(named) ? hint : "";
            ItemTooltip.Set(cell, world, named, unit, status, shortcuts == null ? $"{itemHint}\n{RecipeMap.AltClickHint}" : itemHint, shortcuts);
        }

        TooltipTemplate.Shortcut[] BackpackShortcuts(string item, string? action) {
            if (action == null) return ItemTooltip.RecipeMapOnly;
            var useItem = new TooltipTemplate.Shortcut("Double", action);
            if (open != null) {
                if (Lanterns.IsItem(item)) return [new("", LanternPanel.OpenForRefill, MouseButton.Right), useItem, ItemTooltip.RecipeMapShortcut];
                if (FishingRod.Is(item)) return [new("", FishingRodPanel.OpenForLure, MouseButton.Right), useItem, ItemTooltip.RecipeMapShortcut];
            }
            return [useItem, ItemTooltip.RecipeMapShortcut];
        }
    }

    /// <summary>A slot that springs open with a slight overshoot, or shrinks and fades before it leaves the grid.</summary>
    protected static void GrowCell(Control cell, bool open, float delay) {
        if (cell.HasMeta("tween") && cell.GetMeta("tween").As<Tween>() is Tween running && running.IsValid()) running.Kill();
        cell.PivotOffset = cell.CustomMinimumSize / 2;
        var tween = cell.CreateTween(); cell.SetMeta("tween", tween);
        tween.SetParallel();
        if (open) {
            if (!cell.Visible) { cell.Visible = true; cell.Scale = Vector2.One * .2f; cell.Modulate = new Color(1, 1, 1, 0); }
            tween.TweenProperty(cell, "scale", Vector2.One, .42f).SetDelay(delay).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            tween.TweenProperty(cell, "modulate:a", 1f, .25f).SetDelay(delay);
        } else {
            tween.TweenProperty(cell, "scale", Vector2.One * .15f, .28f).SetDelay(delay).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
            tween.TweenProperty(cell, "modulate:a", 0f, .28f).SetDelay(delay);
            tween.Chain().TweenCallback(Callable.From(() => cell.Visible = false));
        }
    }
}
