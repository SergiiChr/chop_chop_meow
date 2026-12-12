using System.Collections.Generic;
using System.Linq;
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
        if (thing.PierStage < PierStage.Supplied) {
            AddLabel("1 / 2 · Deliver materials", 16);
            Supplies(world.Data.PierMaterials);
            return;
        }
        AddLabel("2 / 2 · Build the Pier", 16);
        AddLabel("Hold right mouse with a hammer, or assign a worker.", 14, Style.Beige);
        ConstructionProgress(world.Piers.StageSeconds);
    }

    private void OpenPier() {
        AddLabel("Dry dock", 16);
        BoatRecipe();
        DryDockProcess();
        bool inside = world.Me.PierShed == thing.Id;
        var button = kit.BigButton(inside ? "Exit building" : "Build boat", Style.Sage, () => {
            if (world.Me.PierShed == thing.Id) world.Piers.Leave();
            else panel.Player.UsePier(thing);
        });
        button.Name = inside ? "exit_building" : "build_boat";
        AddChild(button);
        if (inside) button.Disabled = world.Piers.WalkingOut(world.Me);
        else live.Watch(() => world.Piers.BoatBlock(thing), reason => { button.Disabled = reason != null; button.TooltipText = reason ?? ""; });
        Docks(inside);
    }

    /// <summary>Shows the supplies at left and one progress bar covering all three steps of the hull.</summary>
    private void DryDockProcess() {
        var inputs = world.Data.BoatMaterials.Select(pair => (Control)SupplySlot(pair.Key, pair.Value, 36, $"×{pair.Value}"));
        int keel = Piers.BoatSeconds(BoatStage.Keel), planking = Piers.BoatSeconds(BoatStage.Planking), launch = Piers.BoatSeconds(BoatStage.Launch);
        int total = keel + planking + launch;
        float Done() => thing.BoatBerth == 0 ? 0 : thing.BoatStage switch {
            BoatStage.Keel => keel * thing.BoatProgress / total,
            BoatStage.Planking => (keel + planking * thing.BoatProgress) / total,
            _ => (keel + planking + launch * thing.BoatProgress) / total
        };
        var output = new PanelContainer { TooltipText = "Boat · launches into its reserved dock", MouseFilter = MouseFilterEnum.Stop };
        output.AddThemeStyleboxOverride("panel", Style.SlotWanted);
        output.AddChild(Style.Icon(Icons.Of("boat"), 36));
        AddChild(new ProcessRow(live, inputs, PageText.Workdays(total / world.Data.WorkdaySeconds), Done, null,
            StationSlots.Labelled(output, "×1"), []));
        if (thing.BoatBerth == 0) { SupplyBag(); return; }
        if (world.Piers.LaunchBlocked(thing)) AddLabel(Piers.LaunchBlockedText, 14);
        else AddLabel(thing.BoatStage switch {
            BoatStage.Keel => "1 / 3 · Fit the keel and ribs",
            BoatStage.Planking => "2 / 3 · Attach the hull planks",
            _ => "3 / 3 · Push the boat into the water"
        }, 14, Style.Beige);
    }

    private void Docks(bool inside) {
        AddLabel("Docks", 16);
        var docks = Row();
        docks.AddThemeConstantOverride("separation", 10);
        var filled = Icons.Of("boat");
        var outline = Icons.Of("line_boat");
        for (int berth = 0; berth < Boats.Berths; berth++) {
            int i = berth;
            var (dock, _) = ItemSlot.Create($"berth_{i + 1}", 52);
            dock.Pressed += () => kit.Run(() => { if (world.Boats.Docked(thing, i) is Thing boat) panel.Player.BoardBoat(boat); });
            docks.AddChild(dock);
            live.Watch(() => (world.Boats.Docked(thing, i)?.Id ?? 0, thing.BoatBerth == i + 1, world.Boats.Arriving(thing, i)), value => {
                var (boat, reserved, arriving) = value;
                dock.Disabled = boat == 0 || inside || arriving;
                dock.Icon = boat != 0 && !arriving ? filled : outline;
                string status = arriving ? "Boat arriving"
                    : boat != 0 ? inside ? "Boat docked · Exit building to board" : "Boat docked · Click to board"
                    : reserved ? "Reserved for the boat in the dry dock" : "Empty";
                if (boat != 0 && reserved && !arriving) status += " · Also reserved for launch";
                dock.TooltipText = $"Dock {i + 1} · {status}";
            });
        }
    }

    /// <summary>The boat recipe can be marked for workers without taking away manual work in the shed.</summary>
    private void BoatRecipe() {
        var (card, _) = ItemSlot.Create("craft_boat");
        card.CustomMinimumSize = new Vector2(0, 64);
        card.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        card.Controls = new SlotInput(cursor) { Use = () => kit.Run(() => panel.Player.UsePier(thing)) };
        var face = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        face.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.Minsize, 8);
        face.AddThemeConstantOverride("separation", 8);
        card.AddChild(face);
        var boat = Style.Icon(Icons.Of("boat"), 42);
        boat.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        face.AddChild(boat);
        var text = new VBoxContainer {
            Name = "recipe_text",
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Alignment = BoxContainer.AlignmentMode.Center
        };
        text.AddThemeConstantOverride("separation", 1);
        face.AddChild(text);
        text.AddChild(Style.Text("Boat", 13, Style.Ink));
        var inputs = new HBoxContainer { Name = "inputs", MouseFilter = MouseFilterEnum.Ignore };
        inputs.AddThemeConstantOverride("separation", 3);
        text.AddChild(inputs);
        foreach (var (item, amount) in world.Data.BoatMaterials) {
            inputs.AddChild(Style.Icon(Icons.Of(item), 18));
            inputs.AddChild(Style.Text(amount.ToString(), 13, Style.Ink));
        }
        var hat = Style.Corner(Style.Icon(Icons.Of("hardhat"), 34), .5f, 0, 18);
        hat.Name = "kept";
        card.AddChild(hat);
        live.Watch(() => thing.BoatMarked, marked => {
            hat.Visible = marked;
            var plate = marked ? Style.PlateKept : Style.PlateSelected;
            Style.Skin(card, plate, plate);
            card.TooltipText = "Double-click to build one yourself.";
        });
        AddChild(card);
    }

    /// <summary>Once the Pier is open its workers produce boats or Nothing.</summary>
    protected override Control? Producing() => thing.PierStage != PierStage.Open ? null
        : new ProduceLine(live, [new("", "Nothing", null), new("boat", "Boat", "boat")], () => thing.BoatMarked ? "boat" : "", id => kit.Run(() => world.Piers.SetBoatMark(thing, id != "")));

    private void Supplies(Dictionary<string, int> materials) {
        var row = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        row.AddThemeConstantOverride("separation", 24);
        foreach (var (item, amount) in materials) row.AddChild(SupplySlot(item, amount, 52, $"/ {amount}"));
        SupplyBag();
    }

    private VBoxContainer SupplySlot(string item, int amount, float size, string perBatch) {
        string controls = $"Put it here from your backpack · {StationSlots.SlotHint}";
        var cell = stationSlots.Slot(thing.Inventory, item, input: true, size,
            takes: held => held.Stack is { Box: 0 } stack && stack.Item == item,
            put: (good, units) => world.Piers.Supply(thing, good, units),
            status: held => $"{held} of {amount} supplied", controls: controls);
        cell.Name = $"supply_{item}";
        return StationSlots.Labelled(cell, perBatch);
    }

    private void SupplyBag() => BagGrid(id => world.Piers.Supply(thing, id, ItemMoves.Amount(world.S.Backpack, id)),
        "Shift: deliver a stack · Ctrl: all the Pier needs", wanted: id => world.Piers.Need(thing, id) > 0);
}
