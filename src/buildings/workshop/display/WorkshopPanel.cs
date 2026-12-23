using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>One assembly in the bay, with its five-slot receiving shelf below.</summary>
internal partial class WorkshopPanel(PageTools tools, Thing workshop) : AssemblyPage(tools, workshop) {
    public override bool OpensBackpack => true;

    protected override void Body() {
        RedrawOnChange(() => (thing.WorkshopWork?.Project, thing.WorkshopWork?.Step, thing.WorkshopWork?.Builder));
        AddLabel("Assembly bay", 16);
        if (thing.WorkshopWork is { } work && world.Workshops.Project(thing) is { } project) ShowProject(work, project);
        else AddLabel("The assembly bay is empty.", 14, Style.Beige);
        AddLabel("Receiving shelf", 16);
        Well(StorageGrid(Workshops.ShelfSlots));
        StoreBagGrid();
        JobButtons();
    }

    private void ShowProject(WorkshopWork work, WorkshopProject project) {
        var materials = new Dictionary<string, int>();
        foreach (var step in project.Steps)
            foreach (var (item, count) in step.Materials) materials[item] = materials.GetValueOrDefault(item) + count;
        var stages = project.Steps.Select(step => (step.Name, step.Seconds)).Append(("Move the assembly out", Workshops.CheckoutSeconds)).ToArray();
        bool building = work.Builder == world.Me.Id;
        var current = world.Workshops.Step(thing);
        bool Waiting() => current != null && thing.WorkshopWork?.Progress == 0 && !thing.Inventory.Has(current.Materials);
        bool ExitBlocked() => current == null && !world.Workshops.ExitClear(thing);
        RedrawOnChange(ExitBlocked);
        string? obstruction = ExitBlocked() ? "Clear the Workshop’s exit." : null;
        string? Block() {
            if (building) return null;
            if (work.Builder != 0) return "Someone is already building.";
            if (Waiting()) return "Waiting for materials.";
            if (obstruction != null) return obstruction;
            return world.Workshops.AtWorkStand(thing, world.Player) ? null : "Stand beside the assembly.";
        }
        void Use() {
            if (Block() is string reason) kit.Notify(reason);
            else project.Use?.Invoke(world, thing);
        }
        Assembly(project.Icon, project.Name, $"{project.Name} · leaves through the Workshop exit", materials, stages,
            () => thing.WorkshopWork is { } active ? (active.Step, active.Progress) : (-1, 0),
            () => thing.WorkshopWork?.Builder < 0, project.Use != null && !building ? Use : null, blocked: obstruction);
        if (current != null) {
            var needs = Style.Wrapped($"Needs {world.Goods(current.Materials)} on the receiving shelf.", 14, Style.Beige);
            AddChild(needs);
            live.Watch(Waiting, waiting => needs.Visible = waiting);
        }
        if (project.Use == null) return;
        AssemblyButton(building ? "pause_building" : $"build_{project.Icon}",
            building ? "Pause building" : $"Build {project.Name.ToLowerInvariant()}", Use, Block);
    }
}
