using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Whether the filter window is open, whether its item list is shown, and which row that list adds to.</summary>
public sealed class FilterState {
    public bool Open, Picking, Output;
}

/// <summary>
/// The one filter window for any storage that has filters: a row of what workers bring and one of what they take.
/// Drop an item on a row to add it, click one to take it off; a row shows its items in the order they were added.
/// An empty row lets nothing through, and Everything (an "A" cell, first in the item list) lets all through and stands alone in its row.
/// The item list runs in <see cref="GameData.ListOrder"/>, with crates of goods after the items in their goods' order, and crates of mixed goods last.
/// A crate of a good Town buys can be named too; a trading post has only the row of crates workers bring, and an empty one takes no deliveries.
/// A plain pile has only the row of what workers bring, naming one resource, which also sets what they take.
/// A barrel has the same single row and names one liquid. Neither offers Everything.
/// A placed crate's filters name no crate.
/// All filled vessels for a liquid count as the same filter entry for a barrel.
/// </summary>
/// <param name="redraw">Draws the page again after a change to this window; the page does so itself when the filters change.</param>
/// <param name="scrolls">Takes the item list's scroll area and the list, so the panel fits it to the screen.</param>
public partial class FilterWindow(UiKit kit, HeldCursor cursor, Thing t, FilterState state, Action redraw, Action<ScrollContainer, Control> scrolls) : VBoxContainer {
    private readonly World world = kit.World;

    public override void _Ready() {
        AddThemeConstantOverride("separation", 12);
        bool post = t.Kind == ThingKind.Signpost, pile = World.IsPlainPile(t), barrel = t.Kind == ThingKind.Barrel;
        bool single = World.IsSingleResourceStore(t);
        var top = new HBoxContainer(); top.AddThemeConstantOverride("separation", 10); AddChild(top);
        top.AddChild(Style.Glyph("line_filter", 28, Style.Rim));
        var title = Style.Heading("Filters", 22); title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; top.AddChild(title);
        top.AddChild(Style.Icon(Icons.Of(t.Kind.Id()), 32));
        top.AddChild(kit.HeaderButton("close", "Close the filters", () => { state.Open = false; state.Picking = false; redraw(); }, Style.CloseRound, "filters_close"));
        foreach (bool output in post || single ? new[] { false } : new[] { false, true }) {
            var filter = output ? t.Inventory.OutputFilter : t.Inventory.InputFilter;
            var row = new HFlowContainer { Name = output ? "filter_out" : "filter_in" }; row.AddThemeConstantOverride("h_separation", 10); row.AddThemeConstantOverride("v_separation", 10); AddChild(Style.InWell(row));
            var glyph = Style.Glyph(output ? "line_out" : "line_in", 30, Style.Ink); glyph.MouseFilter = Control.MouseFilterEnum.Pass;
            glyph.TooltipText = output ? "Workers take only these from here" : post ? "Workers bring these crates here to sell" : "Workers bring only these here";
            row.AddChild(glyph);
            IReadOnlyList<string> entries = pile ? (world.PileFilter(t) is string entry ? [entry] : []) : filter;
            foreach (string item in entries) {
                var cell = FilterCell($"filter_{(output ? "out" : "in")}_{item}", item, "Click to take it off");
                string id = item;
                cell.Pressed += () => world.SetFilter(t, id, output, false);
                row.AddChild(cell);
            }
            if (filter.Count == 0) { var any = Style.Text(post ? "no deliveries" : "nothing", 14, Style.Tan); any.CustomMinimumSize = new Vector2(0, 44); row.AddChild(any); }
            // Take the named resource off before adding another.
            if (single && filter.Count > 0) continue;
            var (add, _) = ItemSlot.Create($"filter_add_{(output ? "out" : "in")}", 44);
            Letter(add, "+", Style.Tan);
            add.TooltipText = "Add an item · or put a held one here";
            // A held stack goes back where it was: a filter only names it, or for a packed crate the kind of crate it is.
            add.Controls = new SlotInput(cursor) {
                Click = () => { state.Picking = !state.Picking; state.Output = output; redraw(); },
                Takes = held => held.Stack is HeldStack stack && CanName(stack.Item),
                Put = (held, _) => {
                    string item = barrel ? Barrels.PouredLiquid(world.Data, held.Item!, world.HeldBox?.Object(held.Item!))! : World.FilterEntry(held.Item!, world.HeldBox?.Object(held.Item!));
                    world.SetFilter(t, item, output, true); held.Release();
                },
            };
            row.AddChild(add);
        }
        if (state.Picking && !(single && t.Inventory.InputFilter.Count > 0)) {
            var picker = new GridContainer { Columns = 6 }; picker.AddThemeConstantOverride("h_separation", 6); picker.AddThemeConstantOverride("v_separation", 6);
            // The list of every item outgrows short screens, so it scrolls.
            var list = new ScrollContainer { Name = "item_list", HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
            list.AddChild(picker); AddChild(Style.InWell(list));
            scrolls(list, picker);
            var crates = world.Data.ListOrder.Where(world.Data.Market.Sells.ContainsKey).Select(World.CrateOf).Where(id => post || Holds(id));
            if (pile) crates = crates.Append(World.MixedCrate);
            var items = world.Data.ListOrder.Where(Holds);
            if (pile) items = items.Select(id => world.PileEntry(id)).Distinct();
            // Storage names no bare liquid: a container's own entry takes it empty, and one for a liquid takes it holding that liquid at any fill.
            var holding = world.HoldingEntries.Where(id => world.HoldsHolding(t, id));
            var choices = barrel ? items.Where(id => world.Data.VesselFor(id) != null)
                : post ? crates : items.Where(id => world.Data.VesselFor(id) == null && world.Data.Items[id].FullOf == null).Concat(holding).Concat(crates);
            if (!single) choices = choices.Prepend(Inventory.Everything);
            foreach (var id in choices) {
                var cell = FilterCell($"pick_{id}", id);
                cell.Pressed += () => { world.SetFilter(t, id, state.Output, true); state.Picking = false; redraw(); };
                picker.AddChild(cell);
            }
        }
        var clear = kit.Button("Clear", () => world.ClearFilters(t)); clear.SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd; AddChild(clear);

        // A placed crate's filters name no crate, since a crate never goes into one.
        bool Holds(string item) => world.Holds(t, item) && !World.Nests(t, item);

        bool CanName(string item) {
            if (barrel) return Barrels.PouredLiquid(world.Data, item, world.HeldBox?.Object(item)) != null;
            if (World.Nests(t, item)) return false;
            string? good = World.PackedGood(world.HeldBox?.Object(item));
            return good != null && (pile || good != "") || !post && world.Data.HasItem(item);
        }
    }

    /// <summary>Shows a letter in a cell in place of an item's icon: "+" to add an item, "A" for Everything.</summary>
    private static void Letter(ItemSlot cell, string letter, Color color) {
        cell.Text = letter; cell.AddThemeFontSizeOverride("font_size", 22); cell.AddThemeColorOverride("font_color", color);
    }

    /// <summary>A filter entry's cell shows the item or the letter A for Everything. A corner icon marks a crate of a good or a liquid without a separate filled icon.</summary>
    private ItemSlot FilterCell(string name, string id, string hint = "") {
        var (cell, _) = ItemSlot.Create(name, 44);
        string title = world.FilterName(id);
        if (id == Inventory.Everything) {
            TooltipTemplate.Set(cell, title, controls: hint);
            Letter(cell, "A", Style.Ink);
            return cell;
        }
        kit.LinkRecipeMap(cell, () => id);
        string recipeEntry = world.Data.MapEntryOf(id);
        if (world.Data.Items.ContainsKey(recipeEntry) || world.Data.IsBuilding(recipeEntry))
            hint = hint == "" ? RecipeMap.AltClickHint : $"{hint}\n{RecipeMap.AltClickHint}";
        ItemTooltip.SetPreview(cell, world.Data, id, controls: hint, title: title);
        string? good = world.CrateGood(id);
        string icon = good ?? (id == World.MixedCrate ? World.Crate : id);
        string? badge = good != null ? World.Crate : null;
        if (world.HoldingIn(id) is var (container, liquid)) {
            var vessel = world.Data.VesselOf(container, liquid);
            icon = vessel?.Look(vessel.Capacity) ?? container;
            if (icon == container) badge = liquid;
        }
        cell.Icon = Icons.Of(icon);
        if (badge != null) {
            var corner = Style.Icon(Icons.Of(badge), 22);
            corner.Name = "filter_badge";
            corner.AnchorLeft = corner.AnchorTop = corner.AnchorRight = corner.AnchorBottom = 1;
            corner.OffsetLeft = corner.OffsetTop = -20; corner.OffsetRight = corner.OffsetBottom = 2;
            cell.AddChild(corner);
        }
        return cell;
    }
}
