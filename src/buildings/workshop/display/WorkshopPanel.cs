using Godot;

namespace ChopChopMeow;

/// <summary>The receiving shelf and the current step of the assembly in the bay.</summary>
internal partial class WorkshopPanel(PageTools tools, Thing workshop) : ThingPage(tools, workshop) {
    public override bool OpensBackpack => true;

    protected override void Body() {
        RedrawOnChange(() => (thing.WorkshopWork?.Project, thing.WorkshopWork?.Step,
            world.Workshops.Known(SteamEngines.Item), world.Automatons.Known, world.AutomatonService.At(thing)?.Id));
        if (world.AutomatonService.At(thing) is { } actor) Service(actor);
        else if (world.Workshops.Project(thing) is { } project) {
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
                string label = step != null ? "Assemble" : id == Automatons.Project ? "Move Automaton out" : "Move engine out";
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
            var status = Style.Text("", 14, Style.Beige);
            AddChild(status);
            live.Watch(() => world.Workshops.BayOccupied(thing), occupied =>
                status.Text = occupied ? "Move the Automaton out of the bay." : "The assembly bay is empty.");
            Order(SteamEngines.Item, "Build Steam engine");
            Order(Automatons.Project, "Build Automaton");
        }
        AddLabel("Receiving shelf", 16);
        Well(StorageGrid(Workshops.ShelfSlots));
        StoreBagGrid();
        JobButtons();
    }

    private void Service(Thing actor) {
        AddLabel("Automaton service", 16);
        var condition = Style.Text($"Condition {AutomatonPanel.ConditionPercent(world, actor)}%", 14, Style.Beige);
        condition.Name = "automaton_service_condition";
        AddChild(condition);
        Well(ProcessRow.ProgressColumn(live, $"{AutomatonService.Seconds:0} s", () => actor.Automaton?.Service?.Progress ?? 0, barName: "automaton_service_progress"));
        var status = Style.Text("", 14, Style.Beige);
        status.Name = "automaton_service_status";
        AddChild(status);
        var start = kit.Button("Service Automaton", () => panel.Player.ServiceAutomaton(thing, actor.Id));
        start.Name = "service_automaton";
        AddChild(start);
        live.Watch(() => (actor.Automaton?.Service?.Parking, thing.WorkshopOperator, Started: actor.Automaton?.Service?.Progress > 0), state => {
            status.Text = state.Parking != AutomatonParking.Parked ? "Parking in the Workshop bay"
                : state.WorkshopOperator != 0 ? "Service in progress" : state.Started ? "Service paused" : "Waiting for an operator";
            start.Disabled = state.Parking != AutomatonParking.Parked || state.WorkshopOperator > 0;
        });
    }

    private void Order(string project, string label) {
        if (!world.Workshops.Known(project)) return;
        var start = kit.Button(label, () => world.Workshops.StartOrder(thing, project));
        start.Name = "start_" + project;
        AddChild(start);
        live.Watch(() => world.Workshops.BayOccupied(thing), occupied => start.Disabled = occupied);
    }
}
