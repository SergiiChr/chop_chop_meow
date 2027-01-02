using Godot;

namespace ChopChopMeow;

/// <summary>A mine’s frame construction and the crew, depth and stone output of its passage.</summary>
public partial class MinePanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        string name = Mines.Name(thing); headingTitle.Text = char.ToUpper(name[0]) + name[1..];
        headingIcon.Texture = Icons.Of(Mines.Ore(thing)); headingIcon.Visible = true;
        var data = world.Data.Mine;
        int stage = (int)thing.MineStage; bool open = thing.MineStage == MineStage.Open;
        // Everything below is laid out for this stage.
        RedrawOnChange(() => (thing.MineStage, world.Schematics.MetalworkingRevealed));
        var tag = Style.Pill(open ? "open" : $"{stage + 1} / 2", open ? Style.TagPill : Style.Tag(Style.Mustard), open ? Style.Rim : Style.Line, 13);
        panel.AddToHeader(tag);
        if (!open) {
            (string Title, string Needs, string Icon)[] stages = {
                ("Deliver frame materials", PageText.Cost(world, data.Materials), "wood"),
                ("Fit the frame", "You or a worker with a hammer", "steel_hammer"),
            };
            var nodes = new PanelContainer[stages.Length];
            for (int i = 0; i < stages.Length; i++) {
                string needs = stages[i].Needs;
                if (i != (int)MineStage.Marked) needs += $" for {PageText.Workdays(data.StageWorkdays)}";
                nodes[i] = new PanelContainer { Name = $"stage_{i + 1}", CustomMinimumSize = new Vector2(48, 48), MouseFilter = Control.MouseFilterEnum.Pass, TooltipText = $"Stage {i + 1} · {stages[i].Title}\n{needs}" };
                var icon = Style.Icon(Icons.Of(stages[i].Icon), 30); if (i > stage) icon.Modulate = Style.Unready;
                nodes[i].AddChild(icon);
            }
            var line = new StageTrack(nodes); AddChild(line); line.At(stage);
            AddLabel($"Stage {stage + 1} · {stages[stage].Title}", 16);
            if (thing.MineStage == MineStage.Marked) {
                // Supplies: delivered on the pill, needed under the slot; a lit backpack stack put on its slot delivers it.
                var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }); row.AddThemeConstantOverride("separation", 28);
                foreach (var (item, amount) in data.Materials) {
                    var column = new VBoxContainer(); column.AddThemeConstantOverride("separation", 10); row.AddChild(column);
                    var (cell, count) = ItemSlot.Create($"supply_{item}"); cell.Icon = Icons.Of(item); column.AddChild(cell);
                    moves.TakeCell(cell, thing.Inventory, item, thing, held => held.Stack is { Box: 0 } stack && stack.Item == item, (good, units) => world.Mines.Supply(thing, good, units));
                    column.AddChild(Style.PerBatch($"/ {amount}"));
                    live.Watch(() => thing.Inventory[item], drawn => {
                        count.Text = drawn.ToString();
                        cell.AddThemeStyleboxOverride("normal", drawn >= amount ? Style.Round(Style.SlotFill, 14).Item1 : Style.SlotNormal);
                        const string controls = $"Put it here from your backpack · {StationSlots.SlotHint}";
                        if (drawn > 0) ItemTooltip.Set(cell, world, item, status: $"{drawn} of {amount} supplied", controls: $"{controls} · {RecipeMap.AltClickHint}");
                        else ItemTooltip.SetPreview(cell, world.Data, item, status: $"0 of {amount} supplied", controls: controls);
                    });
                }
            } else {
                AddLabel(stages[stage].Needs, 14, Style.Beige);
                ConstructionProgress(world.Mines.StageSeconds);
            }
            BagGrid(id => world.Mines.Supply(thing, id, ItemMoves.Amount(world.S.Backpack, id)), "Shift: deliver a stack · Ctrl: all the mine needs", wanted: id => world.Mines.Need(thing, id) > 0);
        } else {
            var hats = new WorkerHats(data.Workers, "miner"); AddChild(hats);
            var depth = Style.Wrapped("", 14, Style.Beige);
            AddChild(depth);
            live.Watch(() => MinePassage.Length(thing), length => depth.Text = $"Passage · {length:0.##} m");
            var ore = Style.Wrapped("", 14, Style.Beige);
            AddChild(ore);
            live.Watch(() => (Clearing: thing.MineRubble > 0, FullyExcavated: Mines.Finished(thing), HasOre: world.Mines.HasExposedOre(thing)), state => {
                ore.Text = state.Clearing ? "Clear mine rubble with a shovel. Fit replacement supports as the passage reopens."
                    : state.HasOre ? "Mine exposed ore deposits with a pickaxe."
                    : state.FullyExcavated ? "The mine is exhausted." : "Excavate farther to expose ore deposits.";
            });
            var board = Style.Wrapped("", 14, Style.Beige);
            board.Name = "mine_incident_board";
            AddChild(board);
            live.Watch(() => MineCaveIns.DaysSinceIncident(thing, world.Day), days => board.Text = MineCaveIns.BoardText(days));
            Safety();
            var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
            row.AddThemeConstantOverride("separation", 28);
            Supply(row);
            var output = new VBoxContainer();
            row.AddChild(output);
            output.AddChild(Style.WellLabel("Stone output"));
            var (cell, count) = ItemSlot.Create("output_stone", 64);
            cell.Icon = Icons.Of("stone");
            cell.AddThemeStyleboxOverride("normal", Style.SlotWanted);
            output.AddChild(cell);
            moves.TakeCell(cell, thing.Output!, "stone", thing);
            live.Watch(() => thing.Output!["stone"], drawn => {
                count.SetStack(drawn, -1);
                string status = $"{drawn}/{thing.Output!.StackSize} capacity";
                if (drawn > 0) ItemTooltip.Set(cell, world, "stone", status: status, controls: $"{StationSlots.SlotHint} · {RecipeMap.AltClickHint}");
                else ItemTooltip.SetPreview(cell, world.Data, "stone", status: status);
            });
            live.Add(() => hats.Refresh(world, thing, Mines.AtWork));
        }
        JobButtons();
    }

    private void Safety() {
        var safety = new OptionButton { Name = "mine_safety", FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 40) };
        safety.AddItem("Work safely", (int)MineSafety.WorkSafely);
        safety.AddItem("Dig past the timber limit", (int)MineSafety.DigPastTimberLimit);
        safety.AddItem("Dig without supports", (int)MineSafety.DigWithoutSupports);
        safety.ItemSelected += index => world.Mines.SetSafety(thing, (MineSafety)safety.GetItemId((int)index));
        AddLabel("Ignore safety", 16);
        AddChild(safety);
        live.Add(() => {
            int selected = (int)thing.MineSafety;
            if (safety.Selected != selected) safety.Selected = selected;
        });
        var explanation = Style.Wrapped("", 14, Style.Beige);
        explanation.Name = "mine_safety_detail";
        AddChild(explanation);
        live.Watch(() => thing.MineSafety, mode => explanation.Text = mode switch {
            MineSafety.WorkSafely => "The crew fits timber supports every 5 m. At 20 m, steel supports are needed.",
            MineSafety.DigPastTimberLimit => "Timber past 20 m has a 5% collapse risk per new section. Workers caught in rubble die. Everyone inside earns double wages for the day.",
            _ => "Each unsupported section has a 30% collapse risk. Workers caught in rubble die. Everyone inside earns double wages for the day."
        });
        var stop = Style.Wrapped("", 14, Style.Warn);
        stop.Name = "mine_support_stop";
        AddChild(stop);
        live.Watch(() => world.Mines.SupportBlock(thing), reason => {
            stop.Visible = reason != null;
            stop.Text = reason ?? "";
        });
    }

    private void Supply(HBoxContainer row) {
        const string item = MineSupports.Timber;
        var supply = new VBoxContainer();
        row.AddChild(supply);
        supply.AddChild(Style.WellLabel("Supply"));
        var slots = new HBoxContainer();
        supply.AddChild(slots);
        var (cell, count) = ItemSlot.Create("support_supply", 64);
        cell.Icon = Icons.Of(item);
        cell.AddThemeStyleboxOverride("normal", Style.SlotWanted);
        slots.AddChild(cell);
        moves.TakeCell(cell, thing.Inventory, item, thing, held => held.Stack is { Box: 0, Item: item },
            (good, units) => world.Mines.Supply(thing, good, units));
        live.Watch(() => thing.Inventory[item], stock => {
            count.SetStack(stock, -1);
            const string status = "Wood for timber supports";
            if (stock > 0) ItemTooltip.Set(cell, world, item, status: status, controls: StationSlots.SlotHint);
            else ItemTooltip.SetPreview(cell, world.Data, item, status: status, controls: StationSlots.SlotHint);
        });
        if (!world.Schematics.MetalworkingRevealed) return;
        var (beam, beams) = ItemSlot.Create("steel_beam_supply", 64);
        beam.Icon = Icons.Of(IndustrialCokeFurnace.Beam);
        beam.AddThemeStyleboxOverride("normal", Style.SlotWanted);
        slots.AddChild(beam);
        live.Watch(() => world.Mines.Steel.Supplied(thing), stock => {
            beams.SetStack(stock, -1);
            ItemTooltip.Set(beam, world, IndustrialCokeFurnace.Beam, status: "Steel beam for a steel support",
                controls: "Order a carry from a Steel beam and choose the mine entrance.");
        });
    }
}
