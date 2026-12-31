using Godot;

namespace ChopChopMeow;

/// <summary>The Coal at the steps, the batch in the oven, and its Coke ready to take away.</summary>
internal sealed partial class BeehiveCokeOvenPanel(PageTools tools, Thing oven) : ThingPage(tools, oven) {
    protected override Control? Producing() => null;

    protected override void Body() {
        var input = stationSlots.Slot(thing.Inventory, BeehiveCokeOven.Coal, true,
            takes: held => held.Stack is { Box: 0, Item: BeehiveCokeOven.Coal },
            put: (item, count) => world.LoadInput(thing, item, count), controls: StationSlots.SlotHint);
        var output = stationSlots.Slot(thing.Inventory, BeehiveCokeOven.Coke, false,
            controls: "LMB: rake into backpack · RMB: rake half · Shift or Ctrl: rake a stack");
        void RakeStack() => panel.Player.RakeCoke(thing, thing.Inventory.Free(BeehiveCokeOven.Coke));
        output.Controls = new SlotInput(cursor) {
            Click = RakeStack,
            Batch = RakeStack,
            RightClick = () => panel.Player.RakeCoke(thing, (thing.Inventory.Free(BeehiveCokeOven.Coke) + 1) / 2)
        };
        var load = kit.Button("Load hatch", () => panel.Player.LoadCokeOven(thing));
        load.Name = "load_coke_oven";
        Style.SkinPill(load, Style.Sage);
        var recipe = world.Data.Recipes[BeehiveCokeOven.Coke];
        var row = new ProcessRow(live, [StationSlots.Labelled(input, $"×{BeehiveCokeOven.CoalPerBatch}")],
            LiveText.Of(text => PageText.AppendDuration(text, recipe.Seconds)),
            () => thing.Processing ? thing.Progress / recipe.Seconds : 0, null,
            StationSlots.Labelled(output, $"×{recipe.Amount}"), [], craft: load);
        AddChild(row);
        var status = Style.Wrapped("", 14, Style.Beige);
        status.Name = "coke_oven_status";
        AddChild(status);
        live.Watch(() => world.CokeOven.Status(thing), text => status.Text = text);
        live.Watch(() => (thing.Processing, thing.CokeOvenLoading?.OperatorId), state => {
            load.Disabled = state.Processing || state.OperatorId > 0;
            load.Text = state.OperatorId == 0 && !state.Processing ? "Start new load" : "Load hatch";
        });
        BagGridWithPlumbingSlot(id => world.LoadInput(thing, id, ItemMoves.Amount(world.S.Backpack, id)),
            "Shift: bring a stack to the steps · Ctrl: all of it", wanted: id => id == BeehiveCokeOven.Coal);
        JobButtons();
    }
}
