using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>One assembly in the bay, with its five-slot receiving shelf below.</summary>
internal partial class WorkshopPanel(PageTools tools, Thing workshop) : AssemblyPage(tools, workshop) {
    public override bool OpensBackpack => true;

    protected override void Body() {
        RedrawOnChange(() => (thing.WorkshopWork?.Project, thing.WorkshopWork?.Step, thing.WorkshopWork?.Builder, world.SteamEngines.Known));
        AddLabel("Assembly bay", 16);
        if (world.Workshops.Project(thing) is { } project) ShowProject(project);
        else if (world.SteamEngines.Known) ShowProject(SteamEngines.Project);
        else AddLabel("The assembly bay is empty.", 14, Style.Beige);
        AddLabel("Receiving shelf", 16);
        Well(StorageGrid(Workshops.ShelfSlots));
        StoreBagGrid();
        JobButtons();
    }

    private void ShowProject(WorkshopProject project) {
        var work = thing.WorkshopWork;
        bool engine = project.Icon == SteamEngines.Item;
        var materials = new Dictionary<string, int>();
        foreach (var step in project.Steps)
            foreach (var (item, count) in step.Materials) materials[item] = materials.GetValueOrDefault(item) + count;
        var stages = project.Steps.Select(step => (step.Name, step.Seconds)).Append(("Move the assembly out", Workshops.CheckoutSeconds)).ToArray();
        bool building = work?.Builder == world.Me.Id;
        var current = world.Workshops.Step(thing);
        bool Waiting() => current != null && thing.WorkshopWork?.Progress == 0 && !thing.Inventory.Has(current.Materials);
        string? ExitBlock() {
            if (current != null || work == null) return null;
            if (engine) return world.SteamEngines.Blocked(thing);
            return world.Workshops.ExitClear(thing) ? null : "Clear the Workshop’s exit.";
        }
        RedrawOnChange(ExitBlock);
        string? obstruction = ExitBlock();
        string? Block() {
            if (building) return null;
            if (work is { Builder: not 0 }) return "Someone is already building.";
            if (current != null && (engine ? world.SteamEngines.Blocked(thing) != null : Waiting())) return "Waiting for materials.";
            if (obstruction != null) return obstruction;
            return engine || world.Workshops.AtWorkStand(thing, world.Player) ? null : "Stand beside the assembly.";
        }
        void Use() {
            if (Block() is string reason) kit.Notify(reason);
            else if (project.Use != null && engine && !building)
                panel.Player.ApproachAssembly(thing, world.SteamEngines.Stand(thing), place => project.Use(world, place));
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
            building ? "Pause building" : engine ? work == null ? "Build Steam engine" : "Resume building" : $"Build {project.Name.ToLowerInvariant()}", Use, Block);
    }
}
