using Godot;

namespace ChopChopMeow;

/// <summary>The receiving shelf and the current step of the assembly in the bay.</summary>
internal partial class WorkshopPanel(PageTools tools, Thing workshop) : ThingPage(tools, workshop) {
    public override bool OpensBackpack => true;

    protected override void Body() {
        RedrawOnChange(() => (thing.WorkshopWork?.Project, thing.WorkshopWork?.Step, world.SteamEngines.Known));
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
            } else if (!SteamEngines.Active(thing) && !SteamCarAssembly.Active(thing)) {
                var blocked = Style.Wrapped("Clear the Workshop’s exit.", 14, Style.Beige);
                AddChild(blocked);
                live.Watch(() => !world.Workshops.ExitClear(thing), value => blocked.Visible = value);
            }
            bool car = SteamCarAssembly.Active(thing);
            if (car || SteamEngines.Active(thing)) {
                int index = thing.WorkshopWork!.Step;
                var work = kit.Button(step != null ? "Assemble" : car ? "Move car out" : "Move engine out",
                    car ? () => panel.Player.AssembleSteamCar(thing, index) : () => panel.Player.AssembleSteamEngine(thing, index));
                work.Name = car ? "assemble_steam_car" : "assemble_steam_engine";
                AddChild(work);
                var blocked = step == null ? Style.Wrapped("", 14, Style.Beige) : null;
                if (blocked != null) AddChild(blocked);
                live.Watch(() => car ? world.SteamCarAssembly.Blocked(thing) : world.SteamEngines.Blocked(thing), reason => {
                    work.Disabled = reason != null;
                    work.TooltipText = reason ?? "";
                    if (blocked == null) return;
                    blocked.Text = reason ?? "";
                    blocked.Visible = reason != null;
                });
            }
        } else {
            AddLabel("The assembly bay is empty.", 14, Style.Beige);
            if (world.SteamEngines.Known) {
                var start = kit.Button("Build Steam engine", () => world.SteamEngines.Start(thing));
                start.Name = "start_steam_engine";
                AddChild(start);
                var car = kit.Button("Build Steam car", () => world.SteamCarAssembly.Start(thing));
                car.Name = "start_steam_car";
                AddChild(car);
            }
        }
        AddLabel("Receiving shelf", 16);
        Well(StorageGrid(Workshops.ShelfSlots));
        StoreBagGrid();
        JobButtons();
    }
}
