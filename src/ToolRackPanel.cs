using Godot;

namespace ChopChopMeow;

/// <summary>The tool station's slots, filters and job controls.</summary>
public partial class ToolRackPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        HeaderAction("stash", "Hang spare tools · keeps your best of each", () => moves.StoreAll(thing, SpareTools), Style.ActionRound, "deposit");
        FilterButton();
        Well(new VBoxContainer()).AddChild(StorageGrid(World.ToolSlots, 60));
        StoreBagGrid(id => world.Holds(thing, id));
        JobButtons();
    }

    private int SpareTools(string item) {
        string kind = world.Data.ItemDefinition(item)!.Tool;
        if (kind == "") return 0;
        return world.Backpack[item] - (world.BestTool(kind) == item ? 1 : 0);
    }
}
