using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorkerSteps;

/// <summary>World setup and passing time for the simulation checks.</summary>
internal static class WorldSteps {
    /// <summary>A player as an update's entry carries them.</summary>
    public static byte[] PlayerEntry(PlayerState player) => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(player, UpdateJson.Default.PlayerState);

    public const float Step = .25f;
    /// <summary>The id a guest has in the checks that host one.</summary>
    public const int GuestId = 7;

    /// <summary>Puts in each of a station's tool slots the plainest tool that slot takes.</summary>
    public static void SlotPlainestTools(World world, Thing station) {
        foreach (var slot in world.SlotRules(station.Kind)) station.Tools!.Add(world.Data.PlainestTool(slot.Tool, slot.Tier, station.Kind), 1);
    }

    /// <summary>The player sets a chest's, placed crate's, tool station's, trading post's or compost's input filter to Everything, so workers bring it anything it holds.</summary>
    public static Thing TakeEverything(World world, Thing store) {
        world.SetFilter(store, Inventory.Everything, false, true);
        Require(store.Inventory.InputFilter.SequenceEqual([Inventory.Everything]), $"the {store.Kind} input filter should hold Everything alone");
        return store;
    }

    /// <summary>
    /// A world without its starting map, with a fed and healthy player on the first morning, where gathering turns up no
    /// diary page (<see cref="Diary.Quiet"/>).
    /// </summary>
    public static World EmptyWorld(GameData data) => new(data, false) { Diary = { Quiet = true } };

    /// <summary>An empty map with coins enough to pay every wage, so no worker strikes.</summary>
    public static World FundedWorld(GameData data) {
        var world = EmptyWorld(data);
        Give(world, Inventory.Coins, 1000);
        return world;
    }

    public static World NightWorld(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        RunUntilNight(world);
        ShutDens(world);
        world.Firebugs.KeepIn();
        return world;
    }

    public static World TorchNight(GameData data) {
        var world = NightWorld(data);
        Give(world, "torch", 1); world.UseTorch(Vector2.Zero); world.Tick(World.KindleSeconds + .1f);
        Require(world.TorchLit, "the torch fixture should be lit");
        return world;
    }

    public static World WorkDay(GameData data) {
        var world = FundedWorld(data);
        RunUntilDawn(world);
        return world;
    }

    /// <summary>The names of the sounds a world plays from now on, in order.</summary>
    public static List<string> Listen(World world) {
        var heard = new List<string>();
        world.Sound = (name, _) => heard.Add(name);
        return heard;
    }

    /// <summary>What a world tells its player from now on, in order.</summary>
    public static List<string> Told(World world) {
        var said = new List<string>();
        world.Notify = said.Add;
        return said;
    }

    /// <summary>An empty world hosting one guest, and the messages that guest has heard.</summary>
    public static (World World, PlayerState Guest, List<string> Heard) Hosted(GameData data) {
        var world = EmptyWorld(data);
        var heard = new List<string>();
        world.Relay = (to, message) => { if (to == null || to.Id == GuestId) heard.Add(message); };
        var guest = world.Arrive("guest", GuestId);
        return (world, guest, heard);
    }

    /// <summary>A daytime camp in the generated valley: woodcutters, a bellows crew at a hot forge, a furnace, a campfire and storage.</summary>
    public static World Settlement(GameData data) {
        var world = new World(data);
        RunUntilPhase(world, .3f);
        var at = world.Player;
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, at + new Vector2(2, 0)));
        TakeEverything(world, world.Add(ThingKind.Chest, at + new Vector2(2, -2)));
        chest.Inventory.Add("iron_bar", 20); chest.Inventory.Add("coal", 30); chest.Inventory.Add("iron_ore", 20); chest.Inventory.Add("wood", 30);
        var rack = TakeEverything(world, world.Add(ThingKind.Toolstation, at + new Vector2(-2, 0)));
        rack.Inventory.Add("steel_axe", 2);
        var fire = world.Add(ThingKind.Campfire, at + new Vector2(0, 3)); fire.Inventory.Add("wood", 20);
        var furnace = world.Add(ThingKind.Furnace, at + new Vector2(3, 3)); world.SetRecipe(furnace, "iron_bar");
        var forge = world.Add(ThingKind.Reinforced, at + new Vector2(-3, 3)); world.SetRecipe(forge, "steel_bar"); forge.Heat = 90;
        foreach (var tree in world.Things.Where(t => t.Kind == ThingKind.Tree).OrderBy(t => t.Pos.DistanceTo(at)).Take(2))
            world.Assign(AddWorker(world, rack.Pos), tree);
        world.Assign(AddWorker(world, forge.Pos + World.BellowsStand), forge);
        world.Assign(AddWorker(world, chest.Pos), forge);
        world.Assign(AddWorker(world, chest.Pos), furnace);
        return world;
    }

    /// <summary>
    /// A cooking table by the lake on meat stew, with a hauler bringing water bottles and carrying them back,
    /// a pile of water bottles at mixed fills and one of empty bottles, a water collector refilling them, and a chest of meat, wood and stew.
    /// </summary>
    public static World WaterKitchen(GameData data, out Thing stock) {
        var world = new World(data, false);
        RunUntilPhase(world, .3f);
        var shore = Terrain.WaterPoint(Terrain.Spawn);
        var inland = (shore - Terrain.Lake).Normalized();
        world.Player = shore + inland * 6;
        var lake = world.Add(ThingKind.Water, shore, 9999);
        var bottles = world.Add(ThingKind.Pile, shore + inland * 4);
        StockVessel(world, bottles.Inventory, Water.Empty, Water.Liquid, Water.Capacity, 4); StockVessel(world, bottles.Inventory, Water.Empty, Water.Liquid, 2, 2);
        world.Add(ThingKind.Pile, shore + inland * 4 + new Vector2(-3, 0)).Inventory.Add(Water.Empty, 4);
        stock = TakeEverything(world, world.Add(ThingKind.Chest, shore + inland * 4 + new Vector2(3, 0)));
        stock.Inventory.Slots = 40; stock.Inventory.Add("raw_meat", 64); stock.Inventory.Add("wood", 64);
        var table = world.Add(ThingKind.Cooktable, shore + inland * 4 + new Vector2(0, 3));
        world.SetRecipe(table, "meat_stew");
        world.SetDuty(AddWorker(world, table.Pos), table, JobKind.Haul, true);
        world.Assign(AddWorker(world, lake.Pos), lake);
        return world;
    }

    /// <summary>An open iron mine with a full crew of pickaxe-carrying miners and a chest beside it.</summary>
    public static World WorkingMine(GameData data, out Thing mine) {
        var world = new World(data, false);
        RunUntilPhase(world, .3f);
        var cliff = Cliff.Of(ThingKind.Iron);
        world.Player = cliff.MineSpot + cliff.Face * 3;
        mine = world.Add(ThingKind.Mine, cliff.MineSpot); mine.MineStage = MineStage.Open;
        TakeEverything(world, world.Add(ThingKind.Chest, mine.Pos + cliff.Face * 3));
        for (int i = 0; i < data.Mine.Workers; i++) {
            var w = AddWorker(world, mine.Pos + cliff.Face * 2);
            w.Tool = "steel_pick"; world.Assign(w, mine);
        }
        return world;
    }

    /// <summary>A packing station packing berries, its packer, a chest of berries and empty crates, and a post asking for crates of berries that sells on its own.</summary>
    public static World PackingLine(GameData data, out Thing stock) {
        var world = new World(data, false);
        RunUntilPhase(world, .3f);
        var at = Terrain.Spawn;
        world.Player = at + new Vector2(-20, 0);
        stock = TakeEverything(world, world.Add(ThingKind.Chest, at + new Vector2(2, 0)));
        var packer = world.Add(ThingKind.Packer, at); world.SetPacking(packer, "berries");
        var sign = world.Add(ThingKind.Signpost, at + new Vector2(0, 3));
        world.SetFilter(sign, World.CrateOf("berries"), false, true); world.SetAutoSell(sign, true);
        world.Assign(AddWorker(world, at + new Vector2(1, 1)), packer);
        return world;
    }

    /// <summary>A mine marked at the first cliff of an ore, with the player standing in front of it.</summary>
    public static Thing MarkMine(World world, ThingKind ore = ThingKind.Iron) {
        var cliff = Cliff.Of(ore);
        world.Player = cliff.MineSpot + cliff.Face * 3;
        var mine = world.Construction.Build(ThingKind.Mine, cliff.MineSpot + cliff.Along + cliff.Face);
        Require(mine != null, $"a mine should be marked at the {ore} cliff");
        return mine!;
    }

    /// <summary>Rewrites a save as an edit by hand would, failing when a text it rewrites is missing so the fixture cannot silently stop testing anything.</summary>
    public static string Patch(string json, params (string Old, string New)[] edits) {
        foreach (var (old, replacement) in edits) {
            Require(json.Contains(old), $"save fixture text {old} is missing");
            json = json.Replace(old, replacement);
        }
        return json;
    }

    /// <summary>A spot in the open middle of the valley, so the progression run has room to build.</summary>
    public static Vector2 Site(float x, float y) => new(x + 60, y + 60);

    /// <summary>Fails when an update's entry reads back as anything but <paramref name="value"/>, compared as a save writes them.</summary>
    public static void RequireReadsBackAs<T>(Snapshot entries, EntryKey key, T value) {
        string saved = JsonSerializer.Serialize(value, GameData.Json), read = JsonSerializer.Serialize(WorldUpdates.Read<T>(entries[key]), GameData.Json);
        Require(saved == read, $"A {typeof(T).Name} should read back from a world update as it was:\n{saved}\n{read}");
    }

    /// <summary>A player reads back from their own entry together with their separate backpack and temperature entries.</summary>
    public static void RequirePlayerReadsBack(Snapshot entries, PlayerState player) {
        var read = WorldUpdates.Read<PlayerState>(entries[new EntryKey(EntryKey.Player, player.Id)]);
        Require(read.Backpack.Count == 0, "A player's update entry should leave out the backpack, which has an entry of its own.");
        Require(read.TemperatureReading == default, "A player's update entry should leave out the temperature, which has an entry of its own.");
        read.Backpack = WorldUpdates.Read<Inventory>(entries[new EntryKey(EntryKey.Backpack, player.Id)]);
        read.TemperatureReading = WorldUpdates.Read<PlayerTemperature>(entries[new EntryKey(EntryKey.Temperature, player.Id)]);
        string saved = JsonSerializer.Serialize(player, GameData.Json), back = JsonSerializer.Serialize(read, GameData.Json);
        Require(saved == back, $"A player should read back from a world update as they were:\n{saved}\n{back}");
    }

    public static List<Thing> Known(World world) {
        var known = new List<Thing>();
        world.CollectKnown(known);
        return known;
    }

    /// <summary>Ticks to a moment on the clock with the player fed and without continuous temperature exposure. Sleeping ticks bring no wolves.</summary>
    public static void RunUntil(World world, float time) {
        while (world.Time < time) {
            Nourished(world);
            BreakTemperatureExposureDuringClockSkip(world);
            world.Tick(Math.Min(1, time - world.Time), true);
        }
        Nourished(world);
        BreakTemperatureExposureDuringClockSkip(world);
    }

    /// <summary>Ticks to the next time this fraction of a day comes round.</summary>
    public static void RunUntilPhase(World world, float phase) {
        float time = (world.Day - 1 + phase) * world.Data.DaySeconds;
        RunUntil(world, time > world.Time ? time : time + world.Data.DaySeconds);
    }

    /// <summary>Ticks to the moment the light starts to fade, when the dens open and workers head home.</summary>
    public static void RunUntilDusk(World world) => RunUntilPhase(world, world.Data.DuskStarts);

    /// <summary>Ticks to the next daytime, with no wolves about.</summary>
    public static void RunUntilMorning(World world) => RunUntilPhase(world, .3f);

    /// <summary>
    /// Ticks on to the next morning when workers would head home within <paramref name="seconds"/>, or past lunch when it
    /// falls within them, so a worker set to work now stays on duty that long (<see cref="World.OnDuty"/>).
    /// </summary>
    public static void RunUntilOnDutyFor(World world, float seconds) {
        var data = world.Data;
        float now = world.DayPhase * data.DaySeconds, lunch = data.LunchHour * data.HourSeconds;
        if (now + seconds >= data.DuskStarts * data.DaySeconds) RunUntilMorning(world);
        else if (now + seconds >= lunch && now < lunch + data.HourSeconds) RunUntilPhase(world, (lunch + data.HourSeconds) / data.DaySeconds);
    }

    /// <summary>Ticks to just after nightfall, late enough for wolves to hunt.</summary>
    public static void RunUntilNight(World world) => RunUntilPhase(world, world.Data.NightStarts + .02f);

    /// <summary>Ticks to the moment the next day begins, when wages fall due.</summary>
    public static void RunUntilDawn(World world) => RunUntil(world, world.Day * world.Data.DaySeconds);

    /// <summary>Lets the normal frame clock run until all sleepers wake from an uninterrupted sleep.</summary>
    public static void UntilAllAwake(World world) {
        for (int frame = 0; frame < 120 * 60 && world.Players.Any(p => p.SleepingAt != 0); frame++) world.Tick(1f / 60);
        Require(world.Players.All(p => p.SleepingAt == 0), "sleep should finish within two minutes of simulated frames");
    }

    /// <summary>Advances normal ticks with the player fed and watered, up to the time limit or until the condition holds.</summary>
    public static void SafeTick(World world, float seconds, float step = Step, Func<bool>? until = null) {
        Nourished(world);
        while (seconds > 0 && until?.Invoke() != true) {
            float dt = Math.Min(step, seconds);
            world.Tick(dt);
            seconds -= dt;
            Nourished(world);
        }
    }

    /// <summary>
    /// A spot ten metres up the valley from the middle of the mainland shore.
    /// A trading post here has a short way to the ferry, so a trade or a trip to Town takes about a minute.
    /// </summary>
    public static readonly Vector2 ByTheSea = Terrain.Point(Terrain.Waterline(0) - 10, 0);

    /// <summary>Seconds within which a cart from a post by the sea, or from the starting clearing, is surely home.</summary>
    private const float CartLimit = 400;

    /// <summary>Runs the world with the player fed until every trade cart is home from Town and its order settled.</summary>
    public static void UntilCartsReturn(World world) {
        Work(world, CartLimit, () => world.Orders.Count == 0);
        Require(world.Orders.Count == 0, $"every cart should be home from Town within {CartLimit} seconds");
    }

    /// <summary>Runs the world with the player fed until a worker is in the valley on no trip to Town.</summary>
    public static void UntilAshore(World world, Worker worker) {
        Work(world, CartLimit, () => worker.Passage == Passage.None);
        Require(worker.Passage == Passage.None, $"{worker.Name} should be ashore within {CartLimit} seconds, not {worker.Passage}");
    }

    /// <summary>Runs the world with the player fed and out of the wolves' way, through nights as well, until a condition holds.</summary>
    public static void Work(World world, float seconds, Func<bool>? until = null) {
        for (; seconds > 0 && until?.Invoke() != true; seconds -= Step) {
            Fed(world);
            world.Tick(Step, true);
        }
    }

    /// <summary>Ticks a night with only the given wolves, so new arrivals do not interfere.</summary>
    public static void WolfTick(World world, float seconds, params Wolf[] keep) {
        for (float t = 0; t < seconds; t += .1f) {
            Nourished(world); world.Tick(.1f);
            RemoveWolves(world, w => !keep.Contains(w));
        }
    }

    public static void FedPlayersTick(World world, float seconds) {
        for (; seconds > 0; seconds -= Step) {
            NourishEveryone(world);
            world.Tick(Step);
        }
    }

}
