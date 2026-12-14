using System;
using Godot;
using Shortcut = ChopChopMeow.TooltipTemplate.Shortcut;

namespace ChopChopMeow;

/// <summary>An item hover shows its name, optional status and description, then the available controls.</summary>
internal static class ItemTooltip {
    internal static readonly Shortcut RecipeMapShortcut = new("Alt", RecipeMap.ShortcutAction);
    internal static readonly Shortcut[] RecipeMapOnly = [RecipeMapShortcut];

    internal static void Set(ItemSlot slot, World world, string item, Item? unit = null, string status = "", string controls = "", Shortcut[]? shortcuts = null) {
        var data = world.Data;
        string kind = Item.KindOf(item);
        string name = data.Name(item);
        if (World.IsPacked(item) && unit?.Contents is Inventory contents)
            status = TooltipTemplate.Rows(world.Goods(contents.Items), status);
        else if (Shotguns.Is(item) && unit != null) {
            status = TooltipTemplate.Rows($"{Shotguns.Loaded(unit)}/{Shotguns.Barrels} shells", status);
            if (Shotguns.Damaged(unit)) status = TooltipTemplate.Rows("Damaged", status);
        } else if (unit?.LineSnapped == true) status = TooltipTemplate.Rows("Line snapped", status);
        else if (Lanterns.IsItem(item) && Lanterns.BugCount(unit) == 0) status = TooltipTemplate.Rows("Empty", status);
        else if (Barrel.Is(item) || data.VesselOf(kind) is VesselDef) {
            name = data.NameOnMap(kind);
            if (Vessels.LiquidIn(unit) is string liquid) status = TooltipTemplate.Rows($"{data.Name(liquid)} · {Vessels.LitersIn(unit)} L", status);
            else if (name != data.Name(kind)) status = TooltipTemplate.Rows("Empty", status);
        }
        Set(slot, data, item, name, status, controls, unit, shortcuts);
    }

    internal static void Set(ItemSlot slot, GameData data, string item, string status, string controls) =>
        Set(slot, data, item, data.Name(item), status, controls);

    /// <summary>A named item shown without a live instance, such as a filter entry or an empty input for that item.</summary>
    internal static void SetPreview(ItemSlot slot, GameData data, string item, string status = "", string controls = "", string? title = null) =>
        (slot.TooltipText, slot.Popup) = Preview(data, item, status, controls, title);

    internal static void SetPreview(ItemTooltipIcon icon, GameData data, string item, string status = "", string controls = "", string? title = null) =>
        (icon.TooltipText, icon.Popup) = Preview(data, item, status, controls, title);

    internal static void SetPreview(ItemTooltipRow row, GameData data, string item, string status = "", string controls = "", string? title = null) =>
        (row.TooltipText, row.Popup) = Preview(data, item, status, controls, title);

    private static (string Text, Func<Control> Popup) Preview(GameData data, string item, string status, string controls, string? title) =>
        TooltipTemplate.Create(title ?? data.Name(item), status, data.DescriptionOf(item), controls: controls);

    private static void Set(ItemSlot slot, GameData data, string item, string name, string status, string controls, Item? unit = null, Shortcut[]? shortcuts = null) {
        var food = FoodDescription.Of(data, item, unit);
        string description = data.DescriptionOf(item);
        if (food == null) {
            (slot.TooltipText, slot.Popup) = TooltipTemplate.Create(name, status, description, controls: controls, shortcuts: shortcuts);
            return;
        }
        if (description.Length == 0) description = food.Description;
        string eaten = FoodDescription.Eaten(item, unit);
        // In storage the food panel keeps its compact effects view; the backpack still names its context shortcuts.
        (slot.TooltipText, slot.Popup) = TooltipTemplate.Create(name, status, description,
            details: FoodDescription.Text(eaten, food, bold: false, includeDescription: false),
            controls: shortcuts == null ? "" : controls, detailBody: () => FoodEffectsBody(eaten, food), shortcuts: shortcuts);
    }

    private static Control FoodEffectsBody(string eaten, ItemDef food) {
        var body = FoodDescription.Body(eaten, food, 15, Style.Rim, includeDescription: false);
        body.CustomMinimumSize = new Vector2(390, 0);
        body.AutowrapMode = TextServer.AutowrapMode.Off;
        return body;
    }
}
