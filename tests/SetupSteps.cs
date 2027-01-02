using System;
using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static Checks;

/// <summary>
/// Steps that write the raw save or a player's goods and needs.
/// Each is for a state real play cannot reach or cannot reach quickly enough, and says why.
/// <c>./build.py check</c> fails on the raw save anywhere else in the checks.
/// Checks also set fields directly on things and workers they placed and on players they build as save text.
/// Placing the player with <c>world.Player</c>, or <see cref="Warp"/> on a server's world, and holding a player's input are allowed too.
/// </summary>
internal static class SetupSteps {
    /// <summary>
    /// Holds the tide at one level while days pass, so trips by sea take as long on each day: in play the tide follows
    /// the moon and never stands still.
    /// </summary>
    public static void HoldTide(World world, float tide) => world.Beach.HeldTide = tide;

    /// <summary>Sets the seed and clock to reach a known day's rain without waiting through unrelated days or drawing a random seed.</summary>
    public static void SetWeather(World world, int seed, float at) { world.S.WeatherSeed = seed; world.S.Time = at; }

    /// <summary>Keeps rain off a dry fixture today and tomorrow and restores the original weather when the check ends.</summary>
    public static Action UseDryWeather(World world) {
        int seed = world.S.WeatherSeed;
        world.S.WeatherSeed = 0;
        while (world.Weather.RainWindow(world.Day).Kind != Precipitation.None || world.Weather.RainWindow(world.Day + 1).Kind != Precipitation.None)
            world.S.WeatherSeed++;
        return () => world.S.WeatherSeed = seed;
    }

    /// <summary>Returns a step that puts back the clock and seed changed by a rain fixture.</summary>
    public static Action RestoreWeatherFor(World world) {
        int seed = world.S.WeatherSeed;
        float at = world.Time;
        return () => SetWeather(world, seed, at);
    }

    /// <summary>Whether a backpack holds what a new guest starts with and nothing else.</summary>
    public static bool HoldsNewcomerKit(InventoryView bag) => bag.Count == 2 && bag["steel_axe"] == 1 && bag["empty_bottle"] == 1;

    public static bool HoldsNewcomerKit(Inventory bag) => HoldsNewcomerKit(new InventoryView(bag));

    /// <summary>Puts goods in the backpack: gathering or buying each would take a day of ticks, and many goods are not sold.</summary>
    public static int Give(World world, string item, int count = 1) => Give(world.S.Actor, item, count);

    /// <summary>
    /// Puts a new lantern in the backpack, its jar holding this many freshly caught firebugs, without crafting it at a
    /// bench or catching each bug at night; returns the key it is found by.
    /// </summary>
    public static string GiveLantern(World world, int bugs = 0) => GiveLantern(world, world.S.Actor, bugs);

    public static string GiveLantern(World world, PlayerState player, int bugs = 0) {
        var lantern = world.Lanterns.NewEmpty();
        world.Lanterns.FillForReview(lantern, bugs);
        Require(player.Backpack.Add(lantern), "a backpack with room should take a new lantern");
        return lantern.Key;
    }

    /// <summary>
    /// Puts a new shotgun in a player's backpack with this many shells already in its barrels, without making it at a
    /// weapon station and reloading it; returns the key it is found by.
    /// </summary>
    public static string GiveShotgun(World world, int loaded = 0) => GiveShotgun(world, world.S.Actor, loaded);

    public static string GiveShotgun(World world, PlayerState player, int loaded = 0) {
        var gun = world.Shotguns.NewEmpty();
        Require(gun.Contents!.Add(Shotguns.Shell, loaded) == loaded, "a shotgun's barrels should take the shells");
        Require(player.Backpack.Add(gun), "a backpack with room should take a new shotgun");
        return gun.Key;
    }

    /// <summary>Starts a window check with a Damaged shotgun, without waiting for ten shots and their reloads on the line.</summary>
    public static string GiveDamagedShotgun(World world, int loaded = 0, int spent = 0) => GiveDamagedShotgun(world, world.S.Actor, loaded, spent);

    public static string GiveDamagedShotgun(World world, PlayerState player, int loaded = 0, int spent = 0) {
        string gun = GiveShotgun(world, player, loaded);
        var carried = player.Backpack.Object(gun)!;
        carried.ShotsSinceService = Shotguns.ShotsToDamage;
        Require(carried.Contents!.Add(Shotguns.Casing, spent) == spent && loaded + spent <= Shotguns.Barrels, "the shotgun's barrels should take the spent casings");
        return gun;
    }

    /// <summary>
    /// Puts containers holding liters of a liquid in a player's backpack, such as full water bottles, without filling them at
    /// the lake or a station; returns the key of the last one, or the plain container for 0 liters.
    /// </summary>
    public static string GiveVessel(World world, string container, string liquid, int liters, int count = 1) => GiveVessel(world, world.S.Actor, container, liquid, liters, count);

    public static string GiveVessel(World world, PlayerState player, string container, string liquid, int liters, int count = 1) =>
        StockVessel(world, player.Backpack, container, liquid, liters, count);

    /// <summary>
    /// Puts containers holding liters of a liquid in any box, such as a chest a check placed, for the same reason; returns the
    /// key of the last one, or the plain container for 0 liters.
    /// Each new container takes its number from the save, as the world numbers every object it makes.
    /// </summary>
    public static string StockVessel(World world, Inventory box, string container, string liquid, int liters, int count = 1) {
        if (liters <= 0) { Require(box.Add(container, count) == count, $"a box with room should take {count} {container}"); return container; }
        int capacity = world.Data.CapacityOf(container, liquid)!.Value;
        string key = "";
        for (int i = 0; i < count; i++) {
            var vessel = Vessels.Holding(container, world.S.NextId++, capacity, liquid, liters);
            Require(box.Add(vessel), $"a box with room should take a {container} holding {liters} L of {liquid}");
            key = vessel.Key;
        }
        return key;
    }

    /// <summary>Puts water bottles holding so many liters in the backpack, full unless told.</summary>
    public static string GiveWater(World world, int liters = Water.Capacity, int count = 1) => GiveVessel(world, Water.Empty, Water.Liquid, liters, count);

    /// <summary>Reveals map entries without crafting a chain and returns how to remove only these fixture discoveries.</summary>
    public static Action TemporarilyDiscover(World world, params string[] items) {
        var known = world.S.Obtained;
        var added = new List<string>(items.Length);
        foreach (string item in items) if (known.Add(item)) added.Add(item);
        return () => { foreach (string item in added) known.Remove(item); };
    }

    /// <summary>Puts freshly caught firebugs in the backpack, without finding and catching each at night.</summary>
    public static int GiveFirebugs(World world, int count) => world.Firebugs.Catch(world.S.Backpack, count);

    /// <summary>Stocks a Fishing rod for a check that skips the Trading post's ferry trip.</summary>
    public static string GiveFishingRod(World world) {
        var rod = Item.Empty(FishingRod.Item, world.S.NextId++);
        Require(world.S.Backpack.Add(rod), "the backpack should take a Fishing rod");
        return rod.Key;
    }

    /// <summary>Puts goods in one player's backpack, for the same reason.</summary>
    public static int Give(PlayerState player, string item, int count = 1) => player.Backpack.Add(item, count);

    /// <summary>Puts a list of goods in the backpack, such as a building's cost.</summary>
    public static void Give(World world, IReadOnlyDictionary<string, int> goods) { foreach (var (item, count) in goods) Give(world, item, count); }

    /// <summary>Puts newly caught firebugs in a guest's backpack for a network check of what happens after a catch.</summary>
    public static int GiveFirebugs(World world, PlayerState player, int count) => world.Firebugs.Catch(player.Backpack, count);

    /// <summary>Takes goods out of the backpack to clear the ground for the next check: the game can only move them somewhere else.</summary>
    public static int Drop(World world, string item, int count = int.MaxValue) => Drop(world.S.Actor, item, count);

    /// <summary>Takes every container holding exactly so many liters of a liquid out of the backpack, for the same reason; returns how many it took.</summary>
    public static int DropVessels(World world, string container, string liquid, int liters) {
        if (liters <= 0) return Drop(world, container);
        int dropped = 0;
        while (Vessels.First(world.S.Backpack, container, liquid, liters) is string key && Drop(world, key) > 0) dropped++;
        return dropped;
    }

    /// <summary>Takes goods out of one player's backpack, for the same reason.</summary>
    public static int Drop(PlayerState player, string item, int count = int.MaxValue) => player.Backpack.Remove(item, count);

    /// <summary>Empties the backpack: the game can only move goods somewhere else.</summary>
    public static void EmptyBackpack(World world) => world.S.Backpack.Clear();
    /// <summary>Settles every fish school back where it first lies, as an earlier check may have sent one elsewhere.</summary>
    public static void ResettleFishSchools(World world) => world.S.FishSchoolRelocations.Clear();

    /// <summary>Sets the backpack's size so a check can fill it with a few goods: in the game it is always 24 slots.</summary>
    public static void SetBackpackSlots(World world, int slots) => world.S.Backpack.Slots = slots;

    /// <summary>Sets coins exactly: wages and sales only change them by amounts the check does not control.</summary>
    public static void SetCoins(World world, int coins) {
        Drop(world, Inventory.Coins);
        Give(world, Inventory.Coins, coins);
    }

    /// <summary>Sets needs: hunger and thirst only fall together with the clock and health falls only with them, so ticking cannot set one alone.</summary>
    public static void SetNeeds(World world, float? hunger = null, float? thirst = null, float? health = null) => SetNeeds(world.S.Actor, hunger, thirst, health);

    /// <summary>Sets one player's needs, for the same reason.</summary>
    public static void SetNeeds(PlayerState player, float? hunger = null, float? thirst = null, float? health = null) {
        if (hunger is float h) player.Hunger = h;
        if (thirst is float t) player.Thirst = t;
        if (health is float life) player.Health = life;
    }

    /// <summary>Tops up hunger and thirst for a run that is about something else, which would otherwise need a supply of food.</summary>
    public static void Nourished(World world) => SetNeeds(world, 100, 100);

    /// <summary>Restores every need for a run that is about something else.</summary>
    public static void Fed(World world) => SetNeeds(world, 100, 100, 100);

    /// <summary>Tops up every player, each with their own needs that only eating restores.</summary>
    public static void NourishEveryone(World world) { foreach (var p in world.Players) SetNeeds(p, 100, 100); }

    /// <summary>Moves the player on a server's world as a respawn does: a window walks its own player, and only takes a move the server counts as one.</summary>
    public static void Warp(World world, Vector2 at) => Warp(world.Me, at);

    /// <summary>Moves a named player on the server, so that player's window takes the new position.</summary>
    public static void Warp(PlayerState player, Vector2 at) { player.Pos = at; player.Warp++; }

    /// <summary>Puts a wolf where the check needs it: real ones come out of the dens. One placed without a target hunts the local player, as if it had smelled them.</summary>
    /// <remarks>One the check gives no heading faces the player it hunts, as a wolf that came for them would.</remarks>
    public static Wolf PlaceWolf(World world, Wolf wolf) {
        if (wolf.Target == 0) wolf.Target = world.Me.Id;
        if (wolf.Heading == 0 && world.PlayerById(wolf.Target) is PlayerState prey && prey.Pos != wolf.Pos) wolf.Facing = (prey.Pos - wolf.Pos).Angle();
        world.S.Wolves.Add(wolf);
        return wolf;
    }

    /// <summary>Puts a wolf out patrolling where the check needs it, hunting nobody until it smells someone.</summary>
    public static Wolf PatrolWolf(World world, Wolf wolf) { world.S.Wolves.Add(wolf); return wolf; }

    /// <summary>Keeps every den shut this patrol window so a check meets only the wolves it places.</summary>
    public static void ShutDens(World world) => world.WolfPatrols.KeepDensShut();

    /// <summary>Keeps deer off the valley floor for a den timing check so a fed wolf cannot go home before the count.</summary>
    public static void KeepDeerInMountains(World world) {
        world.S.ValleyDeer.Clear();
        world.S.NextDeerVisit = world.Time + world.Data.DaySeconds;
    }

    /// <summary>Places an already downed deer for each occupied route to reproduce a valley whose visits have stopped.</summary>
    public static void OccupyEveryDeerRoute(World world, Vector2 clearing) {
        world.S.ValleyDeer.Clear();
        for (int route = 0; route < DeerHabitat.RouteCount; route++)
            world.S.ValleyDeer.Add(new ValleyDeer {
                Id = route + 1,
                Route = route,
                Antlers = route % 3 == 0,
                Pos = clearing + Vector2.Right * (route * 3),
                Health = 0,
                Activity = DeerActivity.Downed,
            });
    }

    /// <summary>Provides a lone visitor for the final multiplayer hunt even if earlier nights left carcasses on its route.</summary>
    public static ValleyDeer PlaceLoneDeer(World world) {
        world.S.ValleyDeer.Clear();
        world.S.NextDeerVisit = world.Time + world.Data.HourSeconds;
        var deer = new ValleyDeer { Id = 1, Route = 0, Antlers = true };
        world.S.ValleyDeer.Add(deer);
        return deer;
    }

    /// <summary>Takes wolves away, which the game does only at dawn or on a respawn.</summary>
    public static void RemoveWolves(World world, Predicate<Wolf> match) => world.S.Wolves.RemoveAll(match);

    /// <summary>Removes things from the map: the game has no way to clear a building or a tree off the ground.</summary>
    public static void RemoveThings(World world, Predicate<Thing> match) => world.S.Things.RemoveAll(match);

    /// <summary>
    /// Plants a tree among the tallest or among the shortest.
    /// A tree's height comes from its id, which a check cannot choose, so trees are planted and pulled up until one fits.
    /// </summary>
    public static Thing PlantTree(World world, Vector2 at, bool tall) {
        while (true) {
            var tree = world.Add(ThingKind.Tree, at, 42);
            float height = TreePlanting.Tallness(tree.Id);
            if (tall ? height > .85f : height < .15f) return tree;
            RemoveThings(world, t => t == tree);
        }
    }

    /// <summary>Fells a tree at once, away from the player, and returns the stump it leaves: a woodcutter out of the player's sight would take minutes over it.</summary>
    public static Thing Fell(World world, Thing tree) {
        world.TreeFalls.Fell(tree, world.Player, axe: false);
        foreach (var stump in world.ThingsOf(ThingKind.Stump)) if (stump.OfTree == tree.Id) return stump;
        throw new InvalidOperationException("a felled tree left no stump");
    }

    /// <summary>Clears the valley of deer and has the next one come now by the given route, which takes days in play.</summary>
    public static void CallDeer(World world, int route) {
        world.S.ValleyDeer.Clear();
        (world.S.NextDeerVisit, world.S.NextDeerRoute) = (world.Time, route);
    }

    /// <summary>Puts a rat with its burrow and an owl on no hunt into the world: where either turns up in play is left to chance.</summary>
    public static (RatBurrow Burrow, Owl Owl) PlaceRatAndOwl(World world, Vector2 burrow) {
        var home = new RatBurrow { Id = world.S.NextId++, X = burrow.X, Y = burrow.Y, Rat = new Rat() };
        var owl = new Owl { Id = world.S.NextId++ };
        world.S.RatBurrows.Add(home);
        world.S.Owls.Add(owl);
        return (home, owl);
    }

    /// <summary>
    /// Sets a cart beside its trading post with an exact value, which a real sale's changing price would not give.
    /// One marked <see cref="TradeOrder.Back"/> is home from Town and settles on the next tick.
    /// </summary>
    public static TradeOrder PlaceOrder(World world, TradeOrder order) { order.Pos = world.Carts.Home(order); world.S.Orders.Add(order); return order; }

    /// <summary>Pins the player down as a wolf's leap does: the real leap also kills within seconds, and this check needs them alive.</summary>
    public static void SetMauled(World world, bool mauled) => world.S.Mauled = mauled;

    /// <summary>Calls the wolves off a pinned player, since a real mauling ends in death; runs in allocation checks, so it loops by index.</summary>
    public static void FreePlayer(World world) {
        SetMauled(world, false);
        for (int i = 0; i < world.Wolves.Count; i++) { var w = world.Wolves[i]; w.Leap = 0; w.Feeding = w.Pinning = false; }
    }

    /// <summary>Opens a mine at once: the real way is days of a crew digging, hauling and framing at the cliff, for each ore.</summary>
    public static void OpenMine(Thing mine) => mine.MineStage = MineStage.Open;

    /// <summary>Stages an exposed layer with its original ore, as held in a mine worked before deep deposits could contain another ore.</summary>
    public static void KeepOriginalMineDeposit(World world, Thing deposit, ThingKind original, int remaining) {
        var things = world.S.Things;
        Require(things.Remove(deposit), "the layer must already be exposed");
        things.Add(new Thing { Id = deposit.Id, Kind = original, Pos = deposit.Pos, Remaining = remaining, MineDepositOf = deposit.MineDepositOf });
    }

    /// <summary>Starts a respawn timer of a set length: dying always sets the full length and drops the backpack.</summary>
    public static void SetRespawn(World world, float seconds) => SetRespawn(world.S.Actor, seconds);

    /// <summary>Starts one player's respawn timer, for the same reason.</summary>
    public static void SetRespawn(PlayerState player, float seconds) => player.RespawnIn = seconds;

    /// <summary>Puts every find in a player's diary without a full search across the valley and caves.</summary>
    public static void TakeEveryFind(PlayerState player) {
        foreach (var def in DiaryFindDef.All) if (!player.DiaryFinds.Contains(def.Find)) player.DiaryFinds.Add(def.Find);
    }

    /// <summary>Lays a page fallen off a tree for a player: in play one falls one chop in twenty, which a check of the window cannot wait for.</summary>
    public static Thing DropPage(World world, PlayerState player, Vector2 at) => world.Diary.Drop(player, at);

    /// <summary>Brings up a find's pop-up for a player: in play it turns up one gather in twenty, which a check of the window cannot wait for.</summary>
    public static void TurnUpFind(PlayerState player, DiaryFind find) => player.DiaryFinding = find;

    /// <summary>Marks goals as done: reaching them for real takes a whole playthrough.</summary>
    public static void Achieve(World world, params IEnumerable<string> milestones) => world.S.Milestones.UnionWith(milestones);

    /// <summary>Sets the day's takings exactly: a real sale's price moves with demand.</summary>
    public static void SetDayRevenue(World world, int coins) => world.S.DayRevenue = coins;

    /// <summary>Sets exact market values, so a load that restores them cannot pass on a default.</summary>
    public static void SetMarket(World world, string item, float price, float demand) { world.S.Prices[item] = price; world.S.Demand[item] = demand; }

    /// <summary>Moves the clock without running the settlement, so a check can start at a chosen time.</summary>
    public static void SkipClock(World world, float seconds) => world.S.Time += seconds;

    /// <summary>Breaks continuous temperature exposure while a fixture ticks an unplayed part of the day.</summary>
    public static void BreakTemperatureExposureDuringClockSkip(World world) {
        foreach (var player in world.Players) player.UninterruptedTemperatureExposure = 0;
    }

    /// <summary>Sets earlier exposure so the short checkout on a sunny apron reaches the normal heat collapse.</summary>
    public static void SetHeatExposureBeforeCollapse(World world) {
        Require(world.Temperature.Exposure == TemperatureExposure.Hot, "the player must be in direct summer sun before testing collapse");
        world.Me.UninterruptedTemperatureExposure = PlayerTemperature.PeakHeatHours * world.Data.HourSeconds - .1;
    }

    /// <summary>Eats or drinks an item from one backpack cell, as a hotbar slot bound to that stack does.</summary>
    public static void EatFrom(World world, int cell, string item) {
        world.S.Backpack.PreferredSlot = cell;
        try { world.Consume(item); } finally { world.S.Backpack.PreferredSlot = -1; }
    }

    /// <summary>
    /// Names an item or plan on a hotbar slot, ending any binding it had, as an old save's slot does; the slot then waits for a stack of the item to bind.
    /// The real way is putting a held stack on the slot, which these checks are not about.
    /// </summary>
    public static void SetHotbarSlot(World world, int slot, string item) {
        foreach (var s in world.S.Backpack.Layout) if (s.Hotbar == slot + 1) s.Hotbar = 0;
        world.S.HotbarSlots[slot] = item;
    }

    /// <summary>The same for one player by their state, such as a guest on the host.</summary>
    public static void SetHotbarSlot(PlayerState player, int slot, string item) {
        foreach (var s in player.Backpack.Layout) if (s.Hotbar == slot + 1) s.Hotbar = 0;
        player.HotbarSlots[slot] = item;
    }

    /// <summary>Places a finished Pier when the check needs its deck or dry dock, rather than its construction.</summary>
    public static Thing PlaceFinishedPier(World world, float across = 0) {
        var anchor = PierSite.Snap(Terrain.Point(Terrain.CoastLine, across));
        var pier = world.Add(ThingKind.Pier, anchor, rotation: PierSite.RotationAt(anchor));
        pier.PierStage = PierStage.Open;
        return pier;
    }

    /// <summary>Adds a worker directly at a spot: hiring needs a signpost and coins, starts them at the post and counts as the hiring goal.</summary>
    public static Worker AddWorker(World world, Vector2 position, WorkerTier tier = WorkerTier.Base) {
        var worker = new Worker { Id = world.S.NextId++, Name = $"Worker {world.Workers.Count + 1}", Pos = position, Tier = tier };
        world.S.Workers.Add(worker);
        return worker;
    }

    /// <summary>Puts the acting player inside a cabin as a saved game has them, without the walk in.</summary>
    public static void SetSheltered(World world, Thing hut) => world.S.Sheltered = hut.Id;
    /// <summary>
    /// Puts the acting player on the cave floor at a spot, as a saved game has them: the far passages are minutes of
    /// walking from X1, more than a check's time.
    /// </summary>
    internal static void PutInCave(World world, Vector3 at) {
        world.S.Actor.CaveFloor = at.Y;
        world.Player = new Vector2(at.X, at.Z);
    }

    /// <summary>Has a den a blast brought down stand again.</summary>
    internal static void StandDenAgain(World world, int den) => world.S.DensDestroyed &= ~(1 << den);

    /// <summary>Moves a player straight onto the cave floor at a spot, facing a way: the far passages are minutes of walking from the surface.</summary>
    internal static void WarpIntoCave(PlayerState player, Vector3 at, float yaw) {
        (player.CaveFloor, player.CaveYaw) = (at.Y, yaw);
        Warp(player, new Vector2(at.X, at.Z));
    }

    /// <summary>Moves a player straight from the caves back to a spot on the surface, minutes of walking from where they were.</summary>
    internal static void WarpOutOfCave(PlayerState player, Vector2 home) {
        Caves.Leave(player);
        Warp(player, home);
    }

    /// <summary>Puts a lit torch in the acting player's hand without the minutes of kindling.</summary>
    public static void LightCaveTorch(World world) {
        world.S.Backpack.Add(World.TorchItem, 1);
        world.S.Torch = 30;
        world.S.TorchLit = true;
    }

    /// <summary>Takes the acting player's torch away again, lit or not, with what was left of its burn time.</summary>
    public static void TakeTorchAway(World world) {
        world.PutOutTorch();
        world.S.Torch = 0;
        Drop(world, World.TorchItem);
    }
}
