using Godot;

namespace ChopChopMeow;

/// <summary>
/// Every building plan as a cell: hovering shows what it needs, a click picks it up for placing or for a hotbar slot, and a double click starts placing it.
/// After them a red trash can, which hands the player the remove selector.
/// </summary>
public partial class PlansPanel(PageTools tools) : PagePanel(tools) {
    private static readonly TooltipTemplate.Shortcut[] GridPlanShortcuts = [new("", "Pick up plan"), new("Double", "Build")];

    protected override void Build() {
        RedrawOnChange(() => (world.Reached(TunnelProject.Discovery), world.Construction.PlanUnavailable(ThingKind.SawingStation), world.Construction.PlanUnavailable(ThingKind.BeehiveCokeOven), world.Schematics.MetalworkingRevealed, world.SteamPresses.Known, world.Construction.PlanUnavailable(ThingKind.GrainMill)));
        var grid = NewGrid(); AddChild(grid);
        var details = Style.Wrapped("Hover a plan to see what it needs. Pick it up and click open ground nearby, or put it on a hotbar slot.", 14, Style.Beige);
        ThingKind? selected = null;
        void ShowDetails(ThingKind id) {
            selected = id;
            var def = world.Data.Buildings[id];
            // Staged plans list what their work and supply stages take, separately from marking.
            details.Text = id switch {
                ThingKind.Tunnel or ThingKind.SulfurQuarry => $"{def.Name}\n{def.Description}",
                ThingKind.MountainStairs => $"{def.Name}\n{PlanNeeds(world, id)}",
                ThingKind.Mine => $"{def.Name}\n{PlanNeeds(world, id, explainMineMarking: true)}",
                _ => $"{def.Name}\n{def.Description}\n\n{PlanNeeds(world, id)}"
            };
        }
        live.Watch(() => (world.Carried("pipe_insulation"), world.Carried("steel_pipe")), _ => {
            if (selected is ThingKind id && SteelPipes.IsPlan(id)) ShowDetails(id);
        });
        foreach (var (id, def) in world.Data.Buildings) {
            if (world.Construction.PlanUnavailable(id) != null) continue;
            if (id == ThingKind.Tunnel && world.Goals.Status(GoalId.BuildTunnel) == GoalStatus.Hidden) continue;
            var (cell, _) = ItemSlot.Create($"build_{id.Id()}"); cell.Icon = Icons.Of(id.Id());
            SetPlanTooltip(cell, world, id, GridPlanShortcuts);
            cell.Controls = new SlotInput(cursor) {
                Click = () => cursor.PickUp(id.Id()),
                Use = () => { panel.Player.Mode = new ClickMode.Build(id); panel.Close(); kit.Refresh(); },
                Takes = held => held.Plan != null,
                Put = (held, _) => held.Release(),
            };
            cell.MouseEntered += () => ShowDetails(id);
            live.Watch(() => world.Backpack.Has(def.Cost) || id == ThingKind.InsulatedPipe
                && world.SteelPipes.InsulatedCount < world.SteelPipes.Tiles.Count && world.Backpack.Has(world.Data.PipeUpgrade),
                ready => cell.Modulate = ready ? Colors.White : Style.Unready);
            grid.AddChild(cell);
        }
        var (remove, _) = ItemSlot.Create("remove"); remove.Icon = Icons.Of("line_trash");
        TooltipTemplate.Set(remove, "Remove", shortcuts: [new("", "Pick buildings to take down")]);
        remove.AddThemeColorOverride(ItemSlot.IconNormal, Style.Brick); remove.AddThemeColorOverride("icon_hover_color", Style.Brick); remove.AddThemeColorOverride("icon_pressed_color", Style.Brick);
        void StartRemoving() { panel.Player.Mode = new ClickMode.Remove(); panel.Close(); kit.Refresh(); }
        // A click with a plan held on the cursor lets go of the plan first.
        remove.Controls = new SlotInput(cursor) { Click = StartRemoving, Takes = held => held.Plan != null, Put = (held, _) => { held.Release(); StartRemoving(); } };
        remove.MouseEntered += () => selected = null;
        remove.MouseEntered += () => details.Text = "Remove\nLeft click to take down a building or tile within reach. Right click switches between the surface and underground. Esc puts the selector away.";
        grid.AddChild(remove);
        AddChild(details);
    }

    /// <summary>A plan's requirements, read again when the popup opens so the materials shown match the backpack.</summary>
    internal static void SetPlanTooltip(ItemSlot slot, World world, ThingKind kind, TooltipTemplate.Shortcut[] shortcuts) {
        const float width = 390;
        var plan = world.Data.Buildings[kind];
        TooltipTemplate.Set(slot, plan.Name, "Building plan", plan.Description, details: PlanNeeds(world, kind),
            detailBody: kind is ThingKind.Tunnel or ThingKind.SulfurQuarry or ThingKind.SteelSupport ? null : () => PlanMaterials(world, kind, width),
            descriptionWidth: width, shortcuts: shortcuts);
        slot.CurrentTooltip = () => TooltipTemplate.PlainText(plan.Name, "Building plan", plan.Description, PlanNeeds(world, kind), shortcuts: shortcuts);

    }

    private static Control PlanMaterials(World world, ThingKind kind, float width) {
        if (kind == ThingKind.Pier) return TooltipTemplate.Requirements(world, world.Data.PierMaterials, "Build with");
        if (kind is not (ThingKind.Mine or ThingKind.MountainStairs or ThingKind.InsulatedPipe)) return TooltipTemplate.Requirements(world, world.Data.Buildings[kind].Cost);
        var body = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        body.AddThemeConstantOverride("separation", 5);
        if (kind == ThingKind.InsulatedPipe) {
            body.AddChild(TooltipTemplate.Requirements(world, world.Data.Buildings[kind].Cost, "New pipe"));
            body.AddChild(TooltipTemplate.Requirements(world, world.Data.PipeUpgrade, "Upgrade"));
            return body;
        }
        if (kind == ThingKind.MountainStairs) {
            body.AddChild(Note("Mark for free\nStage 1 · Trim with a pickaxe"));
            body.AddChild(TooltipTemplate.Requirements(world, world.Data.MountainStairMaterials, "Stage 2\nDeliver"));
            body.AddChild(Note("Stage 3 · Fit the steps with a hammer"));
            return body;
        }
        var (finishing, complete) = PageText.MinePlanStages(world);
        body.AddChild(TooltipTemplate.Requirements(world, world.Data.Mine.Materials, "Stage 1\nDeliver"));
        body.AddChild(Note(finishing));
        body.AddChild(Note(complete));
        return body;

        Label Note(string text) {
            var note = Style.Text(text, 14, Style.Rim, wrap: true);
            note.CustomMinimumSize = new Vector2(width, 0);
            return note;
        }
    }

    private static string PlanNeeds(World world, ThingKind kind, bool explainMineMarking = false) => kind switch {
        ThingKind.Tunnel or ThingKind.SulfurQuarry => "",
        ThingKind.InsulatedPipe => $"New pipe · {PageText.Needs(world, world.Data.Buildings[kind].Cost)}\nUpgrade · {PageText.Needs(world, world.Data.PipeUpgrade)}",
        ThingKind.MountainStairs => $"Mark for free\nStage 1 · Trim with a pickaxe\nStage 2 · Deliver {PageText.Cost(world, world.Data.MountainStairMaterials)}\nStage 3 · Fit the steps with a hammer",
        ThingKind.Mine => PageText.MinePlan(world, explainMineMarking),
        ThingKind.SteelSupport => "Needs one Steel beam in mine Supply and an available worker.",
        ThingKind.Pier => $"Build with: {PageText.Needs(world, world.Data.PierMaterials)}",
        _ => $"Needs: {PageText.Needs(world, world.Data.Buildings[kind].Cost)}"
    };
}
