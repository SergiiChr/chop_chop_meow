using Godot;

namespace ChopChopMeow;

/// <summary>A campfire: how long its light lasts, the wood in it, and feeding it.</summary>
public partial class CampfirePanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        var row = Well(new HBoxContainer()); row.AddThemeConstantOverride("separation", 12);
        row.AddChild(Style.Glyph("line_flame", 30, Style.Ember));
        var light = Style.Text("", 16, Style.Ink); light.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(light);
        live.Bind(light, text => PageText.AppendGameHours(world, text, thing.Burn).Append(" of light · wolves keep 5 tiles off"));
        var (wood, count) = ItemSlot.Create("fire_wood"); wood.Icon = Icons.Of("wood"); row.AddChild(wood);
        moves.TakeCell(wood, thing.Inventory, "wood", thing, held => held.Stack is { Box: 0, Item: "wood" });
        const string woodControls = $"{StationSlots.SlotHint} · put wood here from your backpack";
        live.Watch(() => thing.Inventory["wood"], held => {
            count.SetStack(held, -1);
            if (held > 0) ItemTooltip.Set(wood, world, "wood", controls: $"{woodControls} · {RecipeMap.AltClickHint}");
            else ItemTooltip.SetPreview(wood, world.Data, "wood", status: "Empty", controls: woodControls);
        });
        AddButton($"Feed · 1 wood · +{world.Data.CampfireHours:0} h", () => world.FuelFire(thing));
        StoreBagGrid(id => id == "wood");
        JobButtons();
    }
}
