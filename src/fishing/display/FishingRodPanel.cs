using System;
using Godot;
using Shortcut = ChopChopMeow.TooltipTemplate.Shortcut;

namespace ChopChopMeow;

/// <summary>The lure slot of a Fishing rod opened from the backpack or hotbar.</summary>
public partial class FishingRodPanel(PageTools tools, string rod) : PagePanel(tools) {
    internal const string OpenForLure = "Open lure slot";
    private static readonly Shortcut[] UnloadShortcuts = [new("", "Return stack to backpack"), new("", "Return one to backpack", MouseButton.Right)];

    public override bool Current => world.Backpack[rod] > 0 && world.Held?.Item != rod;
    public override bool OpensBackpack => true;
    public override Page GivesWayTo => Page.Backpack;
    protected override bool StoresFromHotbar => true;
    protected override bool ShowsInventoryHint(string item) => FishingRod.IsLure(item);

    protected override void Build() {
        headingIcon.Texture = Icons.Of(FishingRod.Item); headingIcon.Visible = true;
        var row = Row(); row.AddThemeConstantOverride("separation", 12);
        var (cell, count) = ItemSlot.Create("rod_lure");
        cell.Controls = new SlotInput(cursor) {
            Takes = held => held.Stack is { Box: 0 } stack && CanLoad(stack.Item),
            Put = (_, units) => kit.Run(() => {
                if (cursor.Stack is HeldStack stack)
                    world.FromHeldStack(() => world.FishingRod.MoveLure(rod, stack.Item, Math.Min(units, stack.Count), true));
            }),
            Click = () => kit.Run(() => Unload(FishingRod.LureCapacity)),
            RightClick = () => kit.Run(() => Unload(1)),
            Batch = () => kit.Run(() => Unload(FishingRod.LureCapacity)),
        };
        row.AddChild(cell);
        row.AddChild(Style.Text("Lure", 15, Style.Rim));
        live.Watch(() => world.FishingRod.LoadedLure(rod), load => {
            cell.Icon = load.Lure is string lure ? Icons.Of(lure) : null;
            count.SetStack(load.Count, -1);
            if (load.Lure is string item) ItemTooltip.Set(cell, world, item, shortcuts: UnloadShortcuts);
            else TooltipTemplate.Set(cell, "Lure", status: "Empty", description: "Load a lure from the backpack.");
        });
        BagGrid(item => {
            if (CanLoad(item)) world.FishingRod.MoveLure(rod, item, ItemMoves.Amount(world.S.Backpack, item), true);
        }, "Shift: load a stack · Ctrl: load spares", wanted: FishingRod.IsLure);
    }

    private bool CanLoad(string item) {
        var (lure, count) = world.FishingRod.LoadedLure(rod);
        return FishingRod.IsLure(item) && (lure == null || lure == item) && count < FishingRod.LureCapacity;
    }

    private void Unload(int count) {
        if (world.FishingRod.LoadedLure(rod).Lure is string lure)
            world.FishingRod.MoveLure(rod, lure, count, false);
    }
}
