using Godot;

namespace ChopChopMeow;

/// <summary>The receiving shelf and the current step of the assembly in the bay.</summary>
internal partial class WorkshopPanel(PageTools tools, Thing workshop) : ThingPage(tools, workshop) {
    public override bool OpensBackpack => true;

    protected override void Body() {
        RedrawOnChange(() => (thing.WorkshopWork?.Project, thing.WorkshopWork?.Step));
        if (world.Workshops.Project(thing) is { } project) {
            AddLabel(project.Name, 16);
            var step = world.Workshops.Step(thing);
            string name = step?.Name ?? "Move the assembly out";
            Well(ProcessRow.ProgressColumn(live, name, () => thing.WorkshopWork?.Progress ?? 0));
            if (step != null) {
                var needs = Style.Wrapped("", 14, Style.Beige);
                AddChild(needs);
                string requirements = $"Needs {world.Goods(step.Materials)} on the receiving shelf.";
                live.Watch(() => thing.WorkshopWork?.Progress == 0 && !thing.Inventory.Has(step.Materials),
                    waiting => { needs.Text = waiting ? requirements : ""; needs.Visible = waiting; });
            } else {
                var blocked = Style.Wrapped("Clear the Workshop’s exit.", 14, Style.Beige);
                AddChild(blocked);
                live.Watch(() => !world.Workshops.ExitClear(thing), value => blocked.Visible = value);
            }
        } else AddLabel("The assembly bay is empty.", 14, Style.Beige);
        AddLabel("Receiving shelf", 16);
        Well(StorageGrid(Workshops.ShelfSlots));
        StoreBagGrid();
        JobButtons();
    }
}
