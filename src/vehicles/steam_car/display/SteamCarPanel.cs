namespace ChopChopMeow;

/// <summary>The driver's seat and the car's independent engine, supplies and cargo.</summary>
internal sealed partial class SteamCarPanel(PageTools tools, Thing car) : ThingPage(tools, car) {
    public override bool OpensBackpack => world.Me.SteamCarId != thing.Id;

    protected override bool PoursFromBag(string item) =>
        world.PoursInto(thing, thing.SteamCar!.WaterTank, item, world.S.Backpack.Object(item)) != null;

    protected override void Body() {
        var state = thing.SteamCar!;
        RedrawOnChange(() => (world.SteamCars.Driver(thing)?.Id, thing.SteamCar!.Engine.Installed));
        var driver = world.SteamCars.Driver(thing);
        if (driver?.Id == world.Me.Id) {
            AddLabel("W/S to drive forward or backward · A/D to steer");
            var leave = kit.Button("Get out", world.SteamCars.Leave);
            leave.Name = "leave_steam_car";
            AddChild(leave);
        } else if (driver == null) {
            var board = kit.Button("Drive", () => panel.Player.BoardSteamCar(thing));
            board.Name = "board_steam_car";
            AddChild(board);
        } else AddLabel("Someone is driving.");

        var status = Style.Wrapped("Steam engine", 16);
        AddChild(status);
        live.Watch(() => EngineStatus(thing.SteamCar!), text => status.Text = text);
        if (driver == null) {
            bool install = !state.Engine.Installed;
            var fit = kit.Button(install ? "Install Steam engine" : "Remove Steam engine", () => world.SteamCars.SetEngine(thing, install));
            fit.Name = "fit_steam_car_engine";
            AddChild(fit);
        }

        var supplies = Row();
        var bunker = stationSlots.Slot(state.CoalBunker, SteamEngineSlot.Coal, true,
            takes: held => held.Stack?.Item == SteamEngineSlot.Coal, controls: StationSlots.SlotHint);
        bunker.Name = "steam_car_coal";
        supplies.AddChild(bunker);
        supplies.AddChild(Style.Text("Coal bunker", 14, Style.Beige));
        var tank = stationSlots.Slot(state.WaterTank, Water.Liquid, true,
            takes: held => held.Stack is HeldStack stack && (stack.Item == Water.Liquid || Barrels.CanPourWater(world.Data, stack.Item, world.HeldBox?.Object(stack.Item))),
            status: count => $"{count}/{SteamCars.WaterCapacity} L", controls: StationSlots.SlotHint);
        tank.Name = "steam_car_water";
        supplies.AddChild(tank);
        supplies.AddChild(Style.Text("Water tank", 14, Style.Beige));

        AddLabel("Cargo", 16);
        Well(StorageGrid(SteamCars.CargoSlots));
        if (driver?.Id == world.Me.Id) return;
        BagGrid(item => {
            var store = item == SteamEngineSlot.Coal ? state.CoalBunker : PoursFromBag(item) ? state.WaterTank : thing.Inventory;
            moves.Stack(world.S.Backpack, store, item, thing);
        }, "Shift: store a stack · Ctrl: all of it");
    }

    private static string EngineStatus(SteamCarState state) {
        if (!state.Engine.Installed) return "Steam engine missing";
        bool coal = state.Engine.CoalLeft > 0 || state.CoalBunker.Count > 0;
        bool water = state.Engine.WaterLeft > 0 || state.WaterTank.Count > 0;
        if (!coal && !water) return "Steam engine needs Coal and water";
        if (!coal) return "Steam engine needs Coal";
        return water ? "Steam engine ready" : "Steam engine needs water";
    }
}
