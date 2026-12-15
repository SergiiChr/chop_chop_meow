using Godot;

namespace ChopChopMeow;

/// <summary>The engine fitting, wheat hopper, supplies and Flour at the mill.</summary>
internal sealed partial class GrainMillPanel(PageTools tools, Thing mill) : ThingPage(tools, mill) {
    protected override Control? Producing() => null;

    protected override void Body() {
        var engine = kit.Button("", () => world.GrainMills.SetEngine(thing, !thing.GrainMillEngine!.Installed));
        engine.Name = "grain_mill_engine";
        engine.Icon = Icons.Of(SteamEngines.Item);
        engine.AddThemeConstantOverride("icon_max_width", 36);
        Style.SkinPill(engine, Style.Sage);
        live.Watch(() => thing.GrainMillEngine!.Installed, fitted => engine.Text = fitted ? "Remove Steam engine" : "Fit Steam engine");
        AddChild(engine);

        var batch = world.Data.Recipes[GrainMill.Recipe];
        string time = LiveText.Of(text => PageText.AppendDuration(text, batch.Seconds));
        var output = stationSlots.Slot(thing.Inventory, GrainMill.Flour, false, controls: StationSlots.SlotHint);
        var row = new ProcessRow(live, [StationSlots.Labelled(Input(GrainMill.Wheat), $"{GrainMill.BatchSize} wheat")], time,
            () => thing.Progress / batch.Seconds, null, StationSlots.Labelled(output, $"{batch.Amount} Flour"), []);
        AddChild(row);

        var supplies = new HBoxContainer();
        supplies.AddThemeConstantOverride("separation", 12);
        supplies.AddChild(StationSlots.Labelled(Input(SteamEngineSlot.Coal), "Coal"));
        supplies.AddChild(StationSlots.Labelled(Input(Water.Liquid), "Water"));
        var status = Style.Wrapped("", 14, Style.Ink);
        status.VerticalAlignment = VerticalAlignment.Center;
        status.Name = "grain_mill_status";
        status.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        supplies.AddChild(status);
        live.Watch(() => world.GrainMills.Status(thing), text => status.Text = text);
        AddChild(Style.InWell(supplies));

        BagGridWithPlumbingSlot(id => {
            if (id == SteamEngines.Item) world.GrainMills.SetEngine(thing, fit: true);
            else world.LoadInput(thing, id, ItemMoves.Amount(world.S.Backpack, id));
        }, "Shift: fit the engine or load a stack · Ctrl: all of it", wanted: id => id == SteamEngines.Item || world.Takes(thing, id));
        JobButtons();
    }

    private ItemSlot Input(string item) => stationSlots.Slot(thing.Inventory, item, true,
        takes: held => held.Stack is { Box: 0 } stack && (stack.Item == item ||
            item == Water.Liquid && world.PoursInto(thing, thing.Inventory, stack.Item, world.S.Backpack.Object(stack.Item)) != null),
        put: (id, count) => world.LoadInput(thing, id, count), controls: StationSlots.SlotHint);
}
