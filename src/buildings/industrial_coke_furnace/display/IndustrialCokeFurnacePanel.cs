using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;

namespace ChopChopMeow;

/// <summary>Stocks the furnace and sends the player to refill, pour or remelt the active mold.</summary>
internal sealed partial class IndustrialCokeFurnacePanel(PageTools tools, Thing furnace) : ThingPage(tools, furnace) {
    protected override Control? Producing() => null;

    protected override void Body() {
        RedrawOnChange(() => (PatternId(thing), world.Automatons.Known));
        string mold = PatternId(thing);
        var pattern = world.CokeFurnace.Pattern(thing);
        var moldLabel = Style.Heading(world.Data.Name(mold) + " mold", 17);
        AddChild(moldLabel);
        if (world.Data.Castings.Count > 1) {
            var choices = new HFlowContainer();
            foreach (var (part, casting) in world.Data.Castings) {
                if (part == mold || !world.Schematics.Knows(casting.Schematic)) continue;
                var choose = kit.Button(world.Data.Name(part), () => world.CokeFurnace.SelectMold(thing, part));
                choose.Name = "mold_" + part;
                live.Watch(() => thing.Casting != null, working => choose.Disabled = working);
                choices.AddChild(choose);
            }
            AddChild(choices);
        }
        var button = kit.Button("Refill furnace", () => panel.Player.OperateCokeFurnace(thing, NextAction(thing)));
        button.Name = "operate_coke_furnace";
        Style.SkinPill(button, Style.Sage);
        Control output = pattern.HeavyPart != null
            ? StationSlots.Labelled(MoldProduct(mold), "×1")
            : StationSlots.Labelled(stationSlots.Slot(thing.Inventory, mold, false, controls: StationSlots.SlotHint), "×1");
        AddChild(new ProcessRow(live, [
                StationSlots.Labelled(Input(SteelBar), $"×{pattern.SteelBars}"),
                StationSlots.Labelled(Input(BeehiveCokeOven.Coke), $"×{pattern.Coke}")
            ],
            LiveText.Of(text => PageText.AppendDuration(text, pattern.MeltSeconds)),
            () => thing.Casting?.Phase == CastingPhase.Molten ? 1 : thing.Progress, null, output, [], craft: button));
        var status = Style.Wrapped("", 14, Style.Beige);
        status.Name = "coke_furnace_status";
        AddChild(status);
        StockOutput(Waste, showEmpty: true);
        foreach (var (part, casting) in world.Data.Castings)
            if (part != mold && casting.HeavyPart == null) StockOutput(part, showEmpty: false);
        live.Watch(() => (Action: NextAction(thing), Status: world.CokeFurnace.Status(thing),
            Blocked: world.CokeFurnace.Blocked(thing, NextAction(thing)) != null), state => {
                status.Text = state.Status;
                button.Text = state.Action switch {
                    CastingAction.Remelt => "Remelt casting",
                    CastingAction.Pour => "Pour mold",
                    CastingAction.Refill => "Refill furnace",
                    _ => "Working"
                };
                button.Disabled = state.Action == CastingAction.None || state.Blocked;
            });
        BagGridWithPlumbingSlot(id => world.LoadInput(thing, id, ItemMoves.Amount(world.S.Backpack, id)),
            "Shift: stock the furnace · Ctrl: all of it", wanted: Takes);
        JobButtons();
    }

    private void StockOutput(string item, bool showEmpty) {
        var row = new HBoxContainer();
        row.AddChild(stationSlots.Slot(thing.Inventory, item, false, controls: StationSlots.SlotHint));
        row.AddChild(Style.Text(world.Data.Name(item), 14, Style.Beige));
        AddChild(row);
        if (!showEmpty) live.Watch(() => thing.Inventory[item] > 0, stocked => row.Visible = stocked);
    }

    private static TextureRect MoldProduct(string item) => new() {
        Texture = Icons.Of(item),
        CustomMinimumSize = new(42, 42),
        ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
        MouseFilter = MouseFilterEnum.Ignore
    };

    private ItemSlot Input(string item) => stationSlots.Slot(thing.Inventory, item, true,
        takes: held => held.Stack is { Box: 0 } stack && stack.Item == item,
        put: (id, count) => world.LoadInput(thing, id, count), controls: StationSlots.SlotHint);
}
