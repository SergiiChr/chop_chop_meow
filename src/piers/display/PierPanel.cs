using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The Pier's supply and work stages, then the shed and its three berths.</summary>
public partial class PierPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        RedrawOnChange(() => (thing.PierStage, thing.BoatStage, thing.BoatBerth, world.Me.PierShed, world.Piers.LaunchBlocked(thing)));
        if (thing.PierStage == PierStage.Open) OpenPier();
        else Construction();
        JobButtons();
    }

    private void Construction() {
        string stage = thing.PierStage switch {
            PierStage.Marked => "1 / 3 · Prepare the shore",
            PierStage.Prepared => "2 / 3 · Deliver materials",
            _ => "3 / 3 · Build the Pier"
        };
        AddLabel(stage, 16);
        if (thing.PierStage == PierStage.Prepared) { Supplies(world.Data.PierMaterials); return; }
        string tool = thing.PierStage == PierStage.Marked ? "pickaxe" : "hammer";
        Dynamic(text => text.Append("Hold right mouse with a ").Append(tool).Append(", or assign a worker · ")
            .Append((int)(100 * thing.Progress / world.Piers.StageSeconds)).Append("% done"), 14, Style.Beige);
    }

    private void OpenPier() {
        AddLabel("Dry dock", 16);
        if (thing.BoatBerth == 0) Supplies(world.Data.BoatMaterials);
        else {
            string step = thing.BoatStage switch {
                BoatStage.Keel => "1 / 3 · Fit the keel and ribs",
                BoatStage.Planking => "2 / 3 · Attach the hull planks",
                _ => "3 / 3 · Push the boat into the water"
            };
            if (world.Piers.LaunchBlocked(thing)) AddLabel("Move the boat out of the launch berth.", 14);
            Dynamic(text => text.Append(step).Append(" · ").Append((int)(thing.BoatProgress * 100)).Append("% done"), 14, Style.Beige);
        }
        bool inside = world.Me.PierShed == thing.Id;
        var button = kit.BigButton(inside ? "Exit building" : "Build boat", Style.Sage, () => {
            if (world.Me.PierShed == thing.Id) world.Piers.Leave();
            else panel.Player.UsePier(thing);
        });
        button.Name = inside ? "exit_building" : "build_boat";
        AddChild(button);
        if (!inside) live.Watch(() => world.Piers.BoatBlock(thing), reason => { button.Disabled = reason != null; button.TooltipText = reason ?? ""; });
        AddLabel("Berths", 16);
        var berths = Row();
        for (int berth = 0; berth < Boats.Berths; berth++) {
            int i = berth;
            var dock = kit.Button("", () => { if (world.Boats.Docked(thing, i) is Thing boat) panel.Player.BoardBoat(boat); });
            dock.Name = $"berth_{i + 1}";
            berths.AddChild(dock);
            live.Watch(() => (world.Boats.Docked(thing, i)?.Id ?? 0, thing.BoatBerth == i + 1), value => {
                var (boat, reserved) = value;
                dock.Disabled = boat == 0 || inside;
                dock.Text = boat != 0 ? $"Board {i + 1}" : reserved ? $"{i + 1} · Building" : $"{i + 1} · Open";
            });
        }
    }

    private void Supplies(Dictionary<string, int> materials) {
        var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        row.AddThemeConstantOverride("separation", 24);
        foreach (var (item, amount) in materials) {
            var column = new VBoxContainer();
            row.AddChild(column);
            var (cell, count) = ItemSlot.Create($"supply_{item}");
            cell.Icon = Icons.Of(item);
            column.AddChild(cell);
            column.AddChild(Style.PerBatch($"/ {amount}"));
            moves.TakeCell(cell, thing.Inventory, item, thing, held => held.Stack is { Box: 0 } stack && stack.Item == item,
                (good, units) => world.Piers.Supply(thing, good, units));
            live.Watch(() => thing.Inventory[item], drawn => {
                count.Text = drawn.ToString();
                cell.TooltipText = $"{world.Data.Name(item)} · {drawn} of {amount}\nPut it here from your backpack · {StationSlots.SlotHint}";
            });
        }
        BagGrid(id => world.Piers.Supply(thing, id, ItemMoves.Amount(world.S.Backpack, id)),
            $"{BagHint}\nShift: deliver a stack · Ctrl: all the Pier needs", wanted: id => world.Piers.Need(thing, id) > 0);
    }
}
