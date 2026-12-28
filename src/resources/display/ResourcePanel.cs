using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows what a resource yields, any gathering requirements, and its worker jobs.</summary>
public partial class ResourcePanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        if (thing.Kind == ThingKind.FallenTrunk) {
            AddLabel(FallenTrunk.LogCount(thing.Remaining) == 1 ? "Yields 1 Log." : "Yields 2 Logs.");
            GatherNote();
            JobButtons();
            return;
        }
        if (thing.Kind == ThingKind.Tree) {
            TreeStatus();
            RedrawOnChange(() => (thing.TreeStage == 1, TreePlanting.NeedsWater(thing), TreePlanting.IsAdult(thing)));
        }
        var stock = new HBoxContainer();
        stock.AddThemeConstantOverride("separation", 8);
        AddChild(stock);
        if (thing.Kind == ThingKind.Water) StockSlot(stock, Water.Liquid, null);
        else StockSlot(stock, World.ResourceItem(thing), () => thing.Remaining);
        if (thing.Kind == ThingKind.LeafSpot) StockSlot(stock, TreePlanting.Acorn, () => LeafSpots.Acorns(thing));

        if (TreePlanting.NeedsWater(thing)) TreeWater();
        if (thing is not { Kind: ThingKind.Tree, TreeStage: 1 }) {
            GatherNote();
            if (thing.CaveFloor != null) AddLabel(World.WorkersStayAbove);
            else JobButtons();
        }
    }

    private void StockSlot(HBoxContainer stock, string item, Func<int>? amount) {
        var (slot, count) = ItemSlot.Create($"resource_{item}");
        slot.Icon = Icons.Of(item);
        kit.LinkRecipeMap(slot, () => item);
        ItemTooltip.SetPreview(slot, world.Data, item, controls: RecipeMap.AltClickHint);
        stock.AddChild(slot);
        if (amount != null) live.Watch(amount, units => count.Text = units.ToString());
    }

    private void GatherNote() {
        var shortcut = thing.Kind == ThingKind.FallenTrunk
            ? TooltipTemplate.ShortcutRow(new("Hold", "Cut with an axe", MouseButton.Right), fontSize: 14) : null;
        if (shortcut != null) AddChild(shortcut);
        var breakIce = thing.Kind == ThingKind.Water
            ? TooltipTemplate.ShortcutRow(new("Hold", "Break ice with a pickaxe", MouseButton.Right), fontSize: 14) : null;
        if (breakIce != null) AddChild(breakIce);
        string? hint = thing.Kind == ThingKind.Water ? "Hold RMB to drink or fill a container." : null;
        var note = Style.Wrapped("", 14, Style.Beige);
        AddChild(note);
        live.Watch(() => thing.Kind == ThingKind.Water && world.LakeIce.Frozen ? "Collect water through an open ice hole." : world.GatherBlock(thing) ?? hint, message => {
            if (shortcut != null) shortcut.Visible = message == null;
            if (breakIce != null) breakIce.Visible = world.LakeIce.Frozen;
            note.Text = message ?? "";
            note.Visible = message != null;
        });
    }

    private void TreeStatus() {
        var status = Style.Text("", 15, Style.Rim);
        AddChild(status);
        live.Watch(() => TreePlanting.IsAdult(thing) ? "Adult tree" : TreePlanting.NeedsWater(thing) ? "Planted" : "Growing",
            shown => status.Text = shown);
    }

    private void TreeWater() {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        row.AddChild(stationSlots.Slot(thing.Inventory, Water.Liquid, true,
            takes: held => held.Stack is { Box: 0 } stack && TreePlanting.NeedsWater(thing) && Barrels.CanPourWater(world.Data, stack.Item, world.S.Backpack.Object(stack.Item)),
            status: count => $"{count}/{TreePlanting.WaterNeeded} L", controls: "Put a filled vessel here to pour"));
        var need = Style.Text("", 13, Style.Ink, wrap: true);
        need.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        need.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        row.AddChild(need);
        var water = Style.InWell(row);
        AddChild(water);
        live.Bind(need, line => line.Append("Needs ").Append(TreePlanting.WaterNeeded - thing.Inventory[Water.Liquid]).Append(" L of water to start growing."));
        StoreBagGrid(item => TreePlanting.NeedsWater(thing) && Barrels.CanPourWater(world.Data, item, world.S.Backpack.Object(item)));
    }
}
