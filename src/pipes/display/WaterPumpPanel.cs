using Godot;

namespace ChopChopMeow;

/// <summary>The pump's pressure gauge, handle, Steam engine and supplies, and assigned workers.</summary>
public partial class WaterPumpPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        var controls = Row();
        controls.AddThemeConstantOverride("separation", 16);
        var dial = new PressureGauge { Name = "pump_pressure" };
        controls.AddChild(dial);
        live.Watch(() => thing.FlowRate, flow => { dial.Value = flow; dial.QueueRedraw(); });
        var column = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        column.AddThemeConstantOverride("separation", 6);
        controls.AddChild(column);
        column.AddChild(Style.Heading("Pressure", 20));
        var row = new HBoxContainer();
        column.AddChild(row);
        var handle = kit.Button("Pump", () => panel.Player.UsePump(thing));
        handle.Name = "pump"; handle.TooltipText = "Pump the handle · Space";
        Style.SkinPill(handle, Style.Sage);
        row.AddChild(handle);
        row.AddChild(Style.Pill("Space", Style.KeyPill, Style.Line, 12));
        SteamControls();
        BagGrid(item => {
            if (item == SteamEngines.Item) world.SlotTool(thing, item);
            else moves.Stack(world.S.Backpack, thing.Inventory, item, thing);
        }, "Shift or Ctrl: load supplies or fit a Steam engine", wanted: item => item == SteamEngines.Item
            ? thing.PumpEngine is not { Installed: true } : world.Holds(thing, item));
        JobButtons();
    }

    private void SteamControls() {
        var controls = Well(new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        controls.AddThemeConstantOverride("separation", 18);
        var (engine, _) = ItemSlot.Create("steam_engine_slot", 44);
        engine.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        controls.AddChild(StationSlots.Labelled(engine, "Steam engine slot"));
        string item = SteamEngines.Item;
        engine.Icon = Icons.Of(item);
        kit.LinkRecipeMap(engine, () => item);
        void FitOrRemove() => kit.Run(() => {
            if (thing.PumpEngine is { Installed: true }) world.UnslotTool(thing, item);
            else world.SlotTool(thing, item);
        });
        engine.Controls = new SlotInput(cursor) {
            Click = FitOrRemove,
            Batch = FitOrRemove,
            Takes = held => held.Stack is { Box: 0 } stack && stack.Item == item && thing.PumpEngine is not { Installed: true },
            Put = (_, _) => kit.Run(() => world.FromHeldStack(() => world.SlotTool(thing, item)))
        };
        live.Watch(() => thing.PumpEngine is { Installed: true }, installed => {
            engine.AddThemeColorOverride(ItemSlot.IconNormal, installed ? Colors.White : Style.Ghost);
            ItemTooltip.Set(engine, world, item, status: installed ? "Fitted" : "Empty", shortcuts: [
                new("", installed ? "Return the Steam engine to the backpack" : "Fit a Steam engine from the backpack"),
                ItemTooltip.RecipeMapShortcut
            ]);
        });

        var coal = stationSlots.Slot(thing.Inventory, SteamEngineSlot.Coal, true, 44,
            takes: held => held.Stack is { Box: 0, Item: SteamEngineSlot.Coal }, status: count => $"{count} in reserve", controls: StationSlots.SlotHint);
        controls.AddChild(StationSlots.Labelled(coal, world.Data.Name(SteamEngineSlot.Coal)));
        var status = Style.Text("", 14, Style.Beige);
        status.Name = "pump_steam_status";
        AddChild(status);
        live.Watch(SteamStatus, text => { status.Text = text; status.Visible = text.Length > 0; });
    }

    private string SteamStatus() {
        if (thing.PumpEngine is not { Installed: true }) return "";
        if (!WaterPumps.HasIntake(thing)) return "Steam engine needs a lake intake";
        return WaterPumps.UnderSteam(thing) ? "Running under steam · Draws water from the lake" : "Steam engine needs Coal";
    }
}
