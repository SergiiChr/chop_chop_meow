using Godot;

namespace ChopChopMeow;

/// <summary>A lantern opened from the backpack or the ground, with a slot for adding firebugs.</summary>
public partial class LanternPanel(PageTools tools, int lantern, Thing? placed = null) : PagePanel(tools) {
    private string? Item => placed?.Lantern?.Key ?? world.Lanterns.Carried(lantern);
    /// <summary>The lantern itself, wherever it is now.</summary>
    private ChopChopMeow.Item? Jar => placed?.Lantern ?? (Item is string item ? world.S.Backpack.Object(item) : null);
    public override bool Current => placed != null ? world.Find(placed.Id) == placed : Item is string item && world.Held?.Item != item;
    public override Page GivesWayTo => placed == null ? Page.Backpack : Page.None;
    internal const string OpenForRefill = "Open lantern for a refill.";
    protected override bool StoresFromHotbar => true;
    protected override bool ShowsInventoryHint(string item) => item == Firebugs.Item;

    protected override void Build() {
        headingIcon.Texture = Icons.Of(Lanterns.Item); headingIcon.Visible = true;
        var fill = Row(); fill.AddThemeConstantOverride("separation", 12);
        var (cell, count) = ItemSlot.Create("lantern_firebugs");
        count.Name = "lantern_firebug_count";
        cell.Icon = Icons.Of(Firebugs.Item);
        cell.Controls = new SlotInput(cursor) {
            Takes = held => held.Stack is { Box: 0, Item: Firebugs.Item } && CanDeposit(),
            Put = (_, units) => kit.Run(() => world.FromHeldStack(() => world.Lanterns.Refill(lantern, placed, units))),
        };
        fill.AddChild(cell);
        fill.AddChild(Style.Text("Firebugs", 15, Style.Rim));
        live.Watch(() => world.Lanterns.FirebugStack(Jar), bugs => {
            headingTitle.Text = world.Lanterns.Name(bugs.Count);
            ItemTooltip.SetPreview(headingIcon, world.Data, Lanterns.Item, status: bugs.Count == 0 ? "Empty" : "");
            count.Text = $"{bugs.Count}/{Lanterns.Capacity}";
            cell.AddThemeColorOverride(ItemSlot.IconNormal, bugs.Count > 0 ? Colors.White : Style.Ghost);
            const string deposit = "LMB: add the held stack · RMB: add one";
            if (bugs.Count > 0) {
                string life = PageText.FirebugLife(bugs.AverageMinutes);
                if (bugs.Count == Lanterns.Capacity) ItemTooltip.Set(cell, world, Firebugs.Item, status: $"{life}\nThe lantern is full.");
                else ItemTooltip.Set(cell, world, Firebugs.Item, status: life, controls: deposit);
            } else ItemTooltip.SetPreview(cell, world.Data, Firebugs.Item, status: "Empty",
                controls: "Left click to add the held stack · Right click to add one");
        });
        if (placed == null) AddButton("Put it down", () => { if (Item is string item) panel.Player.PlaceContainer(item); });
        else AddButton("Pick up", () => world.Lanterns.PickUp(placed));
        BagGrid(item => {
            if (item != Firebugs.Item) return;
            int amount = ItemMoves.Amount(world.S.Backpack, item);
            // Ctrl draws from several stacks, so it takes the oldest firebugs across those stacks, not the clicked stack first.
            if (Input.IsKeyPressed(Key.Ctrl)) panel.Hotbar.FromStack(-1, () => world.Lanterns.Refill(lantern, placed, amount));
            else world.Lanterns.Refill(lantern, placed, amount);
        }, "Shift: add a stack of firebugs · Ctrl in the backpack: add firebugs not on the hotbar");
    }

    private bool CanDeposit() => Lanterns.BugCount(Jar) < Lanterns.Capacity && (placed == null || world.Reaches(placed));
}
