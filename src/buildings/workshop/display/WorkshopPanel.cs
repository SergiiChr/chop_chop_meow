using Godot;

namespace ChopChopMeow;

/// <summary>The receiving shelf and the current step of the assembly in the bay.</summary>
internal partial class WorkshopPanel(PageTools tools, Thing workshop) : ThingPage(tools, workshop) {
    public override bool OpensBackpack => true;

    protected override void Body() {
        RedrawOnChange(() => (thing.WorkshopWork?.Project, thing.WorkshopWork?.Step,
            world.Workshops.Known(SteamEngines.Item), world.Automatons.Known, world.Workshops.Known(SteamCarAssembly.Project)));
        if (world.Workshops.Project(thing) is { } project) {
            AddLabel(project.Name, 16);
            var step = world.Workshops.Step(thing);
            Well(ProcessRow.ProgressColumn(live, step?.Name ?? "Move the assembly out", () => thing.WorkshopWork?.Progress ?? 0));
            if (step != null) {
                var needs = Style.Wrapped("", 14, Style.Beige);
                AddChild(needs);
                string requirements = $"Needs {world.Goods(step.Materials)} on the receiving shelf.";
                live.Watch(() => thing.WorkshopWork?.Progress == 0 && !thing.Inventory.Has(step.Materials),
                    waiting => { needs.Text = waiting ? requirements : ""; needs.Visible = waiting; });
            }
            string id = thing.WorkshopWork!.Project;
            if (world.Workshops.Known(id)) {
                int index = thing.WorkshopWork.Step;
                string label = step != null ? "Assemble" : id switch {
                    Automatons.Project => "Move Automaton out",
                    SteamCarAssembly.Project => "Move car out",
                    _ => "Move engine out",
                };
                var work = kit.Button(label, () => panel.Player.OperateWorkshop(thing, id, index));
                work.Name = "assemble_" + id;
                AddChild(work);
                var blocked = step == null ? Style.Wrapped("", 14, Style.Beige) : null;
                if (blocked != null) AddChild(blocked);
                live.Watch(() => world.Workshops.Blocked(thing, id), reason => {
                    work.Disabled = reason != null;
                    work.TooltipText = reason ?? "";
                    if (blocked == null) return;
                    blocked.Text = reason ?? "";
                    blocked.Visible = reason != null;
                });
            } else if (step == null) {
                var blocked = Style.Wrapped("Clear the Workshop’s exit.", 14, Style.Beige);
                AddChild(blocked);
                live.Watch(() => !world.Workshops.ExitClear(thing), value => blocked.Visible = value);
            }
        } else {
            AddLabel("The assembly bay is empty.", 14, Style.Beige);
            Order(SteamEngines.Item, "Build Steam engine");
            Order(Automatons.Project, "Build Automaton");
            Order(SteamCarAssembly.Project, "Build Steam car");
        }
        AddLabel("Receiving shelf", 16);
        Well(StorageGrid(Workshops.ShelfSlots));
        StoreBagGrid();
        JobButtons();
    }

    private void Order(string project, string label) {
        if (!world.Workshops.Known(project)) return;
        var start = kit.Button(label, () => world.Workshops.StartOrder(thing, project));
        start.Name = "start_" + project;
        AddChild(start);
    }
}
