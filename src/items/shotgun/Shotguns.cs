using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Makeshift shotguns in <paramref name="world"/>: two barrels, each holding a shell or the spent casing of one.
/// A shot throws pellets in a narrow cone, each stopping in the first solid thing or body in its way.
/// A reload drops the spent casings on the ground and loads shells from the backpack.
/// </summary>
public sealed class Shotguns(World world) {
    public const string Item = "shotgun", Shell = "shotgun_shell", Casing = "shell_casing";
    public const int Barrels = 2;
    /// <summary>Pellets in one shell, and the health each takes off what it hits.</summary>
    public const int Pellets = 9;
    public const float PelletDamage = 27;
    /// <summary>
    /// Degrees to either side of the aim the pellets stay within: a metre across 13 m out, where the screen ends at the
    /// default zoom. Most fly near the middle.
    /// </summary>
    public const float SpreadDegrees = 2.2f;
    /// <summary>Metres within which a kill takes a limb off or tears a hole in the body.</summary>
    public const float CloseRange = 5;
    /// <summary>Kills in ten from close by that tear a hole in the torso or the head; the rest take a limb off.</summary>
    private const int HolesInTen = 3;
    /// <summary>Seconds between one shot and the next.</summary>
    public const float ShotSeconds = .5f;
    /// <summary>Seconds a held press lever takes to press one shell, and seconds the lever is let up between shells.</summary>
    public const float PressSeconds = 2, LeverUpSeconds = .6f;
    /// <summary>
    /// Seconds a reload spends opening the barrels, on each shell and closing them.
    /// The spent casings fall <see cref="EjectAt"/> into the opening, and a shell is in its barrel
    /// <see cref="SeatAt"/> into its turn.
    /// </summary>
    public const float OpenSeconds = .5f, ShellSeconds = .6f, CloseSeconds = .45f, EjectAt = .38f, SeatAt = .45f;
    /// <summary>Seconds into the opening the barrels drop with a clack, into the closing they snap shut, and after they drop that the casings reach the ground.</summary>
    private const float BreakAt = .26f, ShutAt = .14f, CasingsFall = .3f;
    /// <summary>Seconds after the last shell's shot before the reload starts by itself.</summary>
    public const float ReloadDelay = .35f;
    /// <summary>Metres within which spent casings fall onto a heap already lying there.</summary>
    private const float HeapReach = 1;
    internal const string NoShells = "No shotgun shells in your backpack.";
    // Seeded, so a recording of a fight plays the same every time.
    private readonly Random rolls = new(7933);
    private readonly List<(object Body, int Pellets)> struck = new(8);

    /// <summary>Whether an item is a shotgun: its kind or one shotgun's key.</summary>
    public static bool Is(string? item) => item != null && ChopChopMeow.Item.IsKind(item, Item);

    /// <summary>A new shotgun with both barrels empty, for a box to take.</summary>
    internal ChopChopMeow.Item NewEmpty() => Empty(world.S.NextId++);
    internal static ChopChopMeow.Item Empty(int id) => new() { Kind = Item, Id = id, Contents = new Inventory { Slots = Barrels, StackSize = Barrels } };

    /// <summary>A shotgun whose barrels hold nothing but shells and spent casings, two at most in all.</summary>
    internal static bool Valid(ChopChopMeow.Item gun) =>
        gun.Kind == Item && gun.Id > 0 && gun.Contents is { Slots: Barrels, StackSize: Barrels, CarriedBy: Inventory.Carrier.None } barrels
        && barrels.Count == barrels[Shell] + barrels[Casing] && barrels.Count <= Barrels && barrels.ValidUnits(_ => false);

    /// <summary>The shells in a shotgun's barrels, and the spent casings left in them.</summary>
    public static int Loaded(ChopChopMeow.Item? gun) => gun?.Contents?[Shell] ?? 0;
    public static int Spent(ChopChopMeow.Item? gun) => gun?.Contents?[Casing] ?? 0;
    /// <summary>What a shotgun's slot counts: the shells in its barrels out of two.</summary>
    internal static string Badge(ChopChopMeow.Item? gun) => Badges[Math.Clamp(Loaded(gun), 0, Barrels)];
    private static readonly string[] Badges = ["0/2", "1/2", "2/2"];
    /// <summary>A shotgun's name with what its barrels hold.</summary>
    internal static string Name(GameData data, ChopChopMeow.Item? gun) => (names ??= [$"{data.Name(Item)} (empty)", $"{data.Name(Item)} (1 shell)", $"{data.Name(Item)} (2 shells)"])[Math.Clamp(Loaded(gun), 0, Barrels)];
    private static string[]? names;
    public static int Loaded(InventoryView box, string? item) => item == null ? 0 : Loaded(box.Inventory.Object(item));
    public static int Spent(InventoryView box, string? item) => item == null ? 0 : Spent(box.Inventory.Object(item));

    /// <summary>The shotgun the acting player carries by this key.</summary>
    private ChopChopMeow.Item? Carried(string gun) => Is(gun) ? world.S.Backpack.Object(gun) : null;

    /// <summary>
    /// Whether a player can hold a shotgun up at the pointer: not while sprinting, downed, at a door, asleep, in a
    /// boat or on hands and knees.
    /// </summary>
    public static bool Ready(PlayerState player) => !player.Sprinting && player.RespawnIn <= 0 && !player.Mauled
        && player.Sheltered == 0 && player.Door == Doorway.None && player.SleepingAt == 0 && player.BoatId == 0
        && Caves.StanceOf(player) != CaveStance.Crawling;

    /// <summary>Whether a player holds their selected shotgun up at the pointer.</summary>
    public static bool Aims(PlayerState player) => Is(player.Selected) && Ready(player);

    /// <summary>Whether a player is reloading, and how far into it they are, from 0 to 1.</summary>
    public static bool Reloading(PlayerState player) => player.ReloadShells > 0;
    public static float ReloadShare(PlayerState player) => Reloading(player) ? player.ReloadTime / ReloadSeconds(player.ReloadShells) : 0;

    /// <summary>Seconds a reload of so many shells takes.</summary>
    public static float ReloadSeconds(int shells) => OpenSeconds + shells * ShellSeconds + CloseSeconds;

    /// <summary>
    /// Fires the carried shotgun <paramref name="gun"/> along <paramref name="aim"/>, south when none is given.
    /// An empty one clicks and starts its reload.
    /// </summary>
    public void Shoot(Vector2 aim, string gun) {
        var player = world.S.Actor;
        if (!Is(gun) || !Ready(player) || world.Busy() || world.Forwarded(Verb.Shoot, item: gun, at: aim)) return;
        if (player.ShotClock > 0 || Reloading(player) || player.Swing != null || Carried(gun) is not { } carried) return;
        player.ShotClock = ShotSeconds;
        if (Loaded(carried) == 0) {
            world.Play("shotgun_empty", world.Player);
            StartReload(gun, carried, tell: true);
            return;
        }
        var barrels = carried.Contents!;
        barrels.Remove(Shell, 1); barrels.Add(Casing, 1);
        if (Loaded(carried) == 0) { player.ReloadIn = ReloadDelay; player.ReloadGun = gun; }
        var direction = aim == Vector2.Zero ? Vector2.Down : aim.Normalized();
        world.Play("shotgun_shot", world.Player);
        Fire(direction);
    }

    /// <summary>Starts reloading the carried shotgun <paramref name="gun"/> from the backpack's shells.</summary>
    public void Reload(string gun) {
        var player = world.S.Actor;
        if (!Is(gun) || !Ready(player) || world.Busy() || world.Forwarded(Verb.Reload, item: gun)) return;
        if (Reloading(player) || player.Swing != null || Carried(gun) is not { } carried) return;
        StartReload(gun, carried, tell: true);
    }

    private void StartReload(string gun, ChopChopMeow.Item carried, bool tell) {
        var player = world.S.Actor;
        player.ReloadIn = 0;
        int shells = Math.Min(Barrels - Loaded(carried), world.S.Backpack[Shell]);
        if (shells <= 0) {
            if (tell && Loaded(carried) < Barrels) world.Say(NoShells);
            return;
        }
        player.ReloadGun = gun; player.ReloadShells = shells; player.ReloadTime = 0;
    }

    /// <summary>Stops the acting player's reload where it is: shells already in the barrels stay there.</summary>
    internal void StopReload() {
        var player = world.S.Actor;
        player.ReloadTime = 0; player.ReloadShells = 0; player.ReloadIn = 0; player.ReloadGun = "";
    }

    /// <summary>
    /// Counts the acting player's shot and reload clocks on, dropping the casings and seating each shell at its moment.
    /// A sprint, a melee hit or another item selected stops the reload.
    /// </summary>
    internal void Tick(float dt) {
        var player = world.S.Actor;
        player.ShotClock = Math.Max(0, player.ShotClock - dt);
        if (!Reloading(player) && player.ReloadIn <= 0) return;
        if (player.Selected != player.ReloadGun || !Ready(player) || world.Occupied || player.Swing != null || Carried(player.ReloadGun) is not { } gun) { StopReload(); return; }
        if (player.ReloadIn > 0) {
            player.ReloadIn = Math.Max(0, player.ReloadIn - dt);
            if (player.ReloadIn == 0) StartReload(player.ReloadGun, gun, tell: false);
            return;
        }
        float before = player.ReloadTime, now = before + dt, total = ReloadSeconds(player.ReloadShells);
        if (Passes(before, now, BreakAt) || Passes(before, now, total - CloseSeconds + ShutAt)) world.Play("shotgun_break", world.Player);
        if (Passes(before, now, EjectAt)) player.CasingsDropped = Eject(gun);
        if (Passes(before, now, EjectAt + CasingsFall) && player.CasingsDropped) world.Play("rail_clink", world.Player);
        for (int shell = 0; shell < player.ReloadShells; shell++)
            if (Passes(before, now, OpenSeconds + shell * ShellSeconds + SeatAt)) Seat(gun);
        if (now >= total) StopReload(); else player.ReloadTime = now;
    }

    private static bool Passes(float before, float now, float moment) => before < moment && now >= moment;

    /// <summary>The spent casings drop out of the opened barrels onto the ground by the player's feet; tells whether any did.</summary>
    private bool Eject(ChopChopMeow.Item gun) {
        int spent = gun.Contents!.Remove(Casing, Barrels);
        if (spent == 0) return false;
        var at = world.Player;
        Thing? heap = null;
        foreach (var lying in world.ThingsOf(ThingKind.SpentCasing))
            if (lying.CaveFloor == world.S.Actor.CaveFloor && lying.Pos.DistanceSquaredTo(at) <= HeapReach * HeapReach) { heap = lying; break; }
        if (heap != null) heap.Remaining += spent;
        else {
            // A step behind the right heel, where an opened gun throws them.
            var facing = Vector2.FromAngle(world.S.Actor.Aim);
            var spot = at - facing * .35f + BodySide.Out(facing, BodySide.Right) * .3f;
            heap = world.Add(ThingKind.SpentCasing, world.CanStand(spot) ? spot : at, spent);
            if (world.S.Actor.CaveFloor != null) world.Caves.Rest(heap);
        }
        return true;
    }

    /// <summary>One shell goes from the backpack into a barrel.</summary>
    private void Seat(ChopChopMeow.Item gun) {
        if (gun.Contents!.Count >= Barrels || world.S.Backpack.Remove(Shell, 1) == 0) return;
        gun.Contents.Add(Shell, 1);
        world.Play("shotgun_shell_in", world.Player);
    }

    /// <summary>Throws the pellets of one shell from the acting player and hurts what they hit.</summary>
    private void Fire(Vector2 direction) {
        var shooter = world.S.Actor;
        var from = world.Player;
        float range = world.Data.SightRadius, facing = direction.Angle();
        var pellets = new Pellet[Pellets];
        struck.Clear();
        for (int i = 0; i < Pellets; i++) {
            // The sum of two even rolls bunches the pellets round the aim.
            float off = Mathf.DegToRad(SpreadDegrees) * (float)(rolls.NextDouble() + rolls.NextDouble() - 1);
            var way = Vector2.FromAngle(facing + off);
            float reach = Cover(from, way, range);
            var end = reach < range ? PelletEnd.Cover : PelletEnd.Spent;
            if (Nearest(shooter, from, way, reach, out float met) is { } body) {
                reach = met; end = PelletEnd.Body;
                int at = struck.FindIndex(hit => hit.Body == body);
                if (at < 0) struck.Add((body, 1)); else struck[at] = (body, struck[at].Pellets + 1);
            }
            pellets[i] = new(facing + off, reach, end);
        }
        world.ShotFired?.Invoke(new(shooter.Id, from, direction, shooter.CaveFloor, pellets));
        foreach (var (body, count) in struck) Hurt(body, count * PelletDamage, from);
    }

    /// <summary>Whatever the pellets met takes their damage in one blow; a kill from close by also leaves a wound.</summary>
    private void Hurt(object body, float damage, Vector2 from) {
        Wound Rolled(Vector2 at) => from.DistanceTo(at) <= CloseRange ? Roll() : Wound.None;
        switch (body) {
            case Wolf wolf: world.Strike(wolf, damage, wound: Rolled(wolf.Pos)); break;
            case PlayerState player: world.HurtByPlayer(player, damage, Rolled(player.Pos)); break;
            case Worker worker: world.HurtWorker(worker, damage, Rolled(worker.Pos)); break;
            case CaveHunt hunt: world.CaveDens.Shot(hunt, damage, Rolled(hunt.Wolf)); break;
        }
    }

    private Wound Roll() => rolls.Next(10) < HolesInTen ? (rolls.Next(2) == 0 ? Wound.Torso : Wound.Head)
        : (Wound)(1 + rolls.Next(4));

    /// <summary>
    /// The first body along a pellet's way within <paramref name="reach"/> metres, and how far off it is: a wolf,
    /// another player or a worker on the shooter's own level.
    /// </summary>
    private object? Nearest(PlayerState shooter, Vector2 from, Vector2 way, float reach, out float met) {
        object? nearest = null;
        met = reach;
        float? floor = shooter.CaveFloor;
        if (floor != null) {
            if (world.CaveDens.Hunt is { Stage: CaveDenStage.Standing } hunt && Meets(from, way, hunt.Wolf, WolfBodies.WolfNose, ref met)) nearest = hunt;
        } else {
            foreach (var wolf in world.S.Wolves) {
                var (tail, nose) = WolfBodies.Body(wolf);
                for (int i = 0; i < WolfSections; i++)
                    if (Meets(from, way, tail.Lerp(nose, i / (WolfSections - 1f)), WolfBodies.WolfHalfWidth, ref met)) nearest = wolf;
            }
            foreach (var worker in world.Workers)
                if (worker.Passage is Passage.None or Passage.ToLanding && worker.WorkState != WorkerWorkState.Underground
                    && Meets(from, way, worker.Pos, CaveMap.BodyRadius, ref met)) nearest = worker;
        }
        foreach (var player in world.Players) {
            if (player == shooter || player.RespawnIn > 0 || Doorways.Indoors(player)) continue;
            if (floor.HasValue != player.CaveFloor.HasValue ||
                (floor, player.CaveFloor) is (float here, float there) && Math.Abs(here - there) >= CaveMap.StepHeight) continue;
            if (Meets(from, way, player.Pos, CaveMap.BodyRadius, ref met)) nearest = player;
        }
        return nearest;
    }

    /// <summary>How many round sections along a wolf's body, from the root of its tail to its nose, a pellet is tried against.</summary>
    private const int WolfSections = 7;

    /// <summary>Whether a pellet meets a round body nearer than <paramref name="met"/>, which then becomes that distance.</summary>
    private static bool Meets(Vector2 from, Vector2 way, Vector2 body, float radius, ref float met, bool solid = false) {
        var to = body - from;
        float along = to.Dot(way), across = to.Cross(way);
        if (Math.Abs(across) > radius) return false;
        float near = along - MathF.Sqrt(radius * radius - across * across);
        // A body the muzzle is already inside is met at once, one behind the shooter is not, and a shooter standing in
        // something solid, such as a tree's trunk, shoots out of it.
        if (near < 0) { if (solid || to.LengthSquared() > radius * radius) return false; near = 0; }
        if (near >= met) return false;
        met = near;
        return true;
    }

    /// <summary>Metres a pellet flies before something solid stops it, up to <paramref name="range"/>.</summary>
    private float Cover(Vector2 from, Vector2 way, float range) {
        float reach = range;
        if (world.S.Actor.CaveFloor is float floor) {
            for (float at = Step; at < range; at += Step)
                if (!ValleyCaves.Map.Spot(from + way * at, floor, out _)) return at;
            return reach;
        }
        foreach (var kind in CoverKinds)
            foreach (var thing in world.ThingsOf(kind))
                if (thing.CaveFloor == null && Radius(thing) is float radius and > 0) Meets(from, way, thing.Pos, radius, ref reach, solid: true);
        bool badlands = BadlandsTerrain.Contains(from);
        float ground = badlands ? BadlandsTerrain.Height(from) : 0;
        for (float at = Step; at < reach; at += Step) {
            var p = from + way * at;
            bool rock = BadlandsTerrain.Contains(p) ? badlands && BadlandsTerrain.Height(p) - ground > MuzzleHeight
                : Terrain.FromMountains(p) <= 0 || World.InOutcrop(p);
            if (rock) return at;
        }
        return reach;
    }

    /// <summary>Metres between the spots along a pellet's way where the ground is tried for rock.</summary>
    private const float Step = .5f;
    /// <summary>How high above the shooter's feet the barrels are held: ground that rises more than this stops a pellet.</summary>
    public const float MuzzleHeight = 1.3f;

    /// <summary>The kinds tall and solid enough to stop a pellet: they stand at least as high as a wolf's back.</summary>
    private static readonly ThingKind[] CoverKinds = [
        ThingKind.Tree, ThingKind.Stone, ThingKind.Iron, ThingKind.Coal, ThingKind.Tin, ThingKind.Hut, ThingKind.Furnace,
        ThingKind.Reinforced, ThingKind.Anvil, ThingKind.Bench, ThingKind.Toolstation, ThingKind.Cooktable, ThingKind.Cannery,
        ThingKind.Packer, ThingKind.Barrel, ThingKind.Pump, ThingKind.WeaponStation,
    ];

    /// <summary>How far from its middle a thing stops a pellet: a tree's trunk, a rock's body or a building's footprint.</summary>
    private static float Radius(Thing thing) => thing.Kind switch {
        ThingKind.Tree => TreePlanting.IsYoung(thing) ? 0 : TreePlanting.TrunkRadius(thing.Id, thing.TreeStage),
        ThingKind.Stone => thing.Remaining > 0 ? .6f : 0,
        ThingKind.Iron or ThingKind.Coal or ThingKind.Tin => .7f,
        _ => World.Footprint(thing.Kind)
    };
}
