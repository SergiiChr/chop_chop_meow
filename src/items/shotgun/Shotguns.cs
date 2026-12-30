using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Makeshift shotguns in <paramref name="world"/>: two barrels, each holding a shell or the spent casing of one.
/// A shot throws pellets in a narrow cone from the muzzles through the spot the player aims at, each stopping in the first solid thing, body or ground in its way.
/// A reload drops the spent casings on the ground and loads shells from the backpack.
/// </summary>
public sealed class Shotguns(World world) {
    public const string Item = "shotgun", Shell = "shotgun_shell", Casing = "shell_casing";
    public const int Barrels = 2;
    /// <summary>The number of shots that leaves a shotgun Damaged.</summary>
    public const int ShotsToDamage = 10;
    /// <summary>A Damaged shotgun misfires on one of twenty attempts with a shell in its barrels.</summary>
    private const int MisfireOdds = 20;
    /// <summary>Metres the blast reaches from the shooter and the share of full health it takes.</summary>
    private const float MisfireRadius = 1, MisfireDamageShare = .5f;
    /// <summary>Pellets in one shell, and the health each takes off what it hits.</summary>
    public const int Pellets = 9;
    public const float PelletDamage = 27;
    /// <summary>
    /// Degrees to either side of the aim, and above and below it, the pellets stay within: a metre across 20 m out, at the edge of sight.
    /// Most fly near the middle.
    /// </summary>
    public const float SpreadDegrees = 1.43f;
    /// <summary>The steepest a shotgun points up or down, in radians: as far as a player looks in first person.</summary>
    public const float MostPitch = 1.45f;
    /// <summary>The steepest one pellet flies: a spread further than the gun points.</summary>
    public const float MostPelletPitch = MostPitch + SpreadDegrees * MathF.PI / 180;
    /// <summary>How high the middle of a standing wolf's body is: where a shot at a wolf is aimed.</summary>
    public const float WolfMiddle = .45f;
    /// <summary>How high a pellet still meets a wolf on its feet, and one in the air in a leap.</summary>
    private const float WolfTop = .85f, LeapTop = 1.6f;
    /// <summary>Metres within which a kill takes a limb off or tears a hole in the body.</summary>
    public const float CloseRange = 5;
    /// <summary>Kills in ten from close by that tear a hole in the torso or the head; the rest take a limb off.</summary>
    private const int HolesInTen = 3;
    /// <summary>Seconds between one shot and the next.</summary>
    public const float ShotSeconds = .5f;
    /// <summary>Seconds a held press lever takes to press one shell.</summary>
    public const float PressSeconds = 2;
    /// <summary>
    /// Seconds a reload spends opening the barrels, on each shell and closing them.
    /// The spent casings fall <see cref="EjectAt"/> into the opening, and a shell is in its barrel
    /// <see cref="SeatAt"/> into its turn.
    /// </summary>
    public const float OpenSeconds = .5f, ShellSeconds = .6f, CloseSeconds = .45f, EjectAt = .38f, SeatAt = .45f;
    /// <summary>Seconds into the opening the barrels drop with a clack, and into the closing they snap shut.</summary>
    private const float BreakAt = .26f, ShutAt = .14f;
    /// <summary>Seconds the casings thrown out of the opened barrels take to reach the ground.</summary>
    public const float CasingsFall = .34f;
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
        gun.Kind == Item && gun.Id > 0 && gun.ShotsSinceService <= ShotsToDamage && gun.Contents is { Slots: Barrels, StackSize: Barrels, CarriedBy: Inventory.Carrier.None } barrels
        && barrels.Count == barrels[Shell] + barrels[Casing] && barrels.Count <= Barrels && barrels.ValidUnits(_ => false);

    /// <summary>The shells in a shotgun's barrels, and the spent casings left in them.</summary>
    public static int Loaded(ChopChopMeow.Item? gun) => gun?.Contents?[Shell] ?? 0;
    public static int Spent(ChopChopMeow.Item? gun) => gun?.Contents?[Casing] ?? 0;
    /// <summary>What a shotgun's slot counts: the shells in its barrels out of two.</summary>
    internal static string Badge(ChopChopMeow.Item? gun) => Badges[Math.Clamp(Loaded(gun), 0, Barrels)];
    private static readonly string[] Badges = ["0/2", "1/2", "2/2"];
    /// <summary>Whether firing has left this shotgun Damaged.</summary>
    internal static bool Damaged(ChopChopMeow.Item? gun) => gun?.ShotsSinceService == ShotsToDamage;
    /// <summary>A shotgun's name with what its barrels hold and whether it is Damaged.</summary>
    internal static string Name(GameData data, ChopChopMeow.Item? gun) {
        string[] shown = Damaged(gun)
            ? damagedNames ??= [$"{data.Name(Item)} (empty) · Damaged", $"{data.Name(Item)} (1 shell) · Damaged", $"{data.Name(Item)} (2 shells) · Damaged"]
            : names ??= [$"{data.Name(Item)} (empty)", $"{data.Name(Item)} (1 shell)", $"{data.Name(Item)} (2 shells)"];
        return shown[Math.Clamp(Loaded(gun), 0, Barrels)];
    }
    private static string[]? names, damagedNames;
    public static int Loaded(InventoryView box, string? item) => item == null ? 0 : Loaded(box.Inventory.Object(item));
    public static int Spent(InventoryView box, string? item) => item == null ? 0 : Spent(box.Inventory.Object(item));

    /// <summary>The shotgun the acting player carries by this key.</summary>
    private ChopChopMeow.Item? Carried(string gun) => Is(gun) ? world.S.Backpack.Object(gun) : null;

    /// <summary>
    /// Whether a player can hold a shotgun up at the pointer: not while sprinting, downed, at a door, asleep, in a boat or on hands and knees.
    /// </summary>
    public static bool Ready(PlayerState player) => !player.Sprinting && player.RespawnIn <= 0 && !player.Mauled && !player.BoarHit.HasValue
        && player.Sheltered == 0 && player.Door == Doorway.None && player.SleepingAt == 0 && player.BoatId == 0
        && Caves.StanceOf(player) != CaveStance.Crawling;

    /// <summary>Whether a player holds their selected shotgun up at the pointer.</summary>
    public static bool Aims(PlayerState player) => Is(player.Selected) && Ready(player);

    /// <summary>Whether a player has their shotgun open: to reload it, or only to throw its spent casings out.</summary>
    public static bool Reloading(PlayerState player) => player.ReloadShells > 0 || player.Emptying;

    /// <summary>Seconds a reload of so many shells takes.</summary>
    public static float ReloadSeconds(int shells) => OpenSeconds + shells * ShellSeconds + CloseSeconds;

    /// <summary>How high the acting player holds a shotgun's muzzles.</summary>
    public float Muzzles => world.Footing.Of(world.S.Actor) + MuzzleHeight;

    /// <summary>
    /// The way on the ground and the tilt, in radians up, from the acting player's muzzles to a spot
    /// <paramref name="height"/> high over <paramref name="at"/>.
    /// </summary>
    public (Vector2 Way, float Pitch) AimAt(Vector2 at, float height) {
        var way = at - world.Player;
        return (way, Math.Clamp(MathF.Atan2(height - Muzzles, way.Length()), -MostPitch, MostPitch));
    }

    /// <summary>The same for a spot at the middle of a wolf's body standing at <paramref name="at"/>.</summary>
    public (Vector2 Way, float Pitch) AimAtBody(Vector2 at) => AimAt(at, Ground(at) + WolfMiddle);

    /// <summary>
    /// Fires the carried shotgun <paramref name="gun"/> along <paramref name="aim"/> on the ground, south when none is given, tilted <paramref name="pitch"/> radians up.
    /// An empty one clicks and starts its reload when the backpack holds a shell.
    /// </summary>
    public void Shoot(Vector2 aim, float pitch, string gun) {
        var player = world.S.Actor;
        // A guest's command is taken as it comes: an aim that is no number is no aim.
        if (!aim.IsFinite()) aim = Vector2.Zero;
        if (!float.IsFinite(pitch)) pitch = 0;
        if (!Is(gun) || !Ready(player) || world.Busy() || world.Forwarded(Verb.Shoot, item: gun, at: aim, rotation: pitch)) return;
        if (player.ShotClock > 0 || Reloading(player) || player.Swing != null || world.S.Backpack.Free(gun) == 0 || Carried(gun) is not { } carried) return;
        player.ShotClock = ShotSeconds;
        if (Loaded(carried) == 0) {
            world.Play("shotgun_empty", world.Player);
            StartReload(gun, carried);
            return;
        }
        if (Damaged(carried)) {
            if (Random.Shared.Next(MisfireOdds) == 0) { Misfire(carried); return; }
        } else carried.ShotsSinceService++;
        var barrels = carried.Contents!;
        barrels.Remove(Shell, 1); barrels.Add(Casing, 1);
        if (Loaded(carried) == 0) { player.ReloadIn = ReloadDelay; player.ReloadGun = gun; }
        var direction = aim == Vector2.Zero ? Vector2.Down : aim.Normalized();
        world.Play("shotgun_shot", world.Player);
        Fire(direction, Math.Clamp(pitch, -MostPitch, MostPitch));
    }

    /// <summary>Breaks this shotgun into its parts and hurts people and wolves near the shooter instead of firing.</summary>
    internal void Misfire(ChopChopMeow.Item gun) {
        if (world.S.Backpack.TakeObject(gun.Key) == null) return;
        var shooter = world.S.Actor;
        var from = world.Player;
        StopReload();
        world.Explosives.ShotgunBlast();
        ShotgunParts.Drop(world);
        world.Say("The Damaged shotgun misfired and broke apart.");
        // Hurt the wolves before a player's death sends the wolves hunting them back to their patrol.
        var wolves = world.Wolves;
        for (int i = wolves.Count - 1; i >= 0; i--)
            if (Level(shooter.CaveFloor, wolves[i].CaveFloor) && InMisfireReach(from, wolves[i].Pos)) world.Strike(wolves[i], world.Data.WolfHealth * MisfireDamageShare);
        if (shooter.CaveFloor == null) {
            var workers = world.Workers;
            for (int i = workers.Count - 1; i >= 0; i--) {
                var worker = workers[i];
                if (!world.Ferries.Hides(worker) && InMisfireReach(from, worker.Pos))
                    world.HurtByPlayer(worker, Worker.FullHealth * MisfireDamageShare);
            }
            if (world.GeologicalSurveys.Outside is Worker geologist && InMisfireReach(from, geologist.Pos))
                world.HurtByPlayer(geologist, Worker.FullHealth * MisfireDamageShare);
        }
        foreach (var player in world.Players) {
            if (player.RespawnIn > 0 || player.CaveFloor.HasValue != shooter.CaveFloor.HasValue
                || (player.CaveFloor, shooter.CaveFloor) is (float there, float here) && Math.Abs(there - here) >= CaveMap.StepHeight
                || !InMisfireReach(from, player.Pos)) continue;
            world.HurtByPlayer(player, FoodEffects.HealthLimitAt(player, 0) * MisfireDamageShare, player == shooter ? Wound.BothHands : Wound.None);
        }
    }

    private static bool InMisfireReach(Vector2 from, Vector2 at) => from.DistanceSquaredTo(at) <= MisfireRadius * MisfireRadius;

    /// <summary>
    /// Starts reloading the carried shotgun <paramref name="gun"/> from the backpack's shells.
    /// With no shell to load it still opens to throw its spent casings out.
    /// </summary>
    public void Reload(string gun) {
        var player = world.S.Actor;
        if (!Is(gun) || !Ready(player) || world.Busy() || world.Forwarded(Verb.Reload, item: gun)) return;
        if (Reloading(player) || player.Swing != null || Carried(gun) is not { } carried) return;
        StartReload(gun, carried, asked: true);
    }

    /// <summary>
    /// Opens the shotgun to load as many shells as its barrels and the backpack allow.
    /// With none to load it stays shut, unless the player <paramref name="asked"/> for the reload: then they are told so, and a gun with a spent casing still opens to throw it out.
    /// </summary>
    private void StartReload(string gun, ChopChopMeow.Item carried, bool asked = false) {
        var player = world.S.Actor;
        player.ReloadIn = 0;
        int shells = Math.Min(Barrels - Loaded(carried), world.S.Backpack[Shell]);
        if (shells <= 0 && asked && Loaded(carried) < Barrels) world.Say(NoShells);
        player.Emptying = shells <= 0 && asked && Spent(carried) > 0;
        if (shells <= 0 && !player.Emptying) return;
        player.ReloadGun = gun; player.ReloadShells = shells; player.ReloadTime = 0;
    }

    /// <summary>Stops the acting player's reload where it is: shells already in the barrels stay there.</summary>
    internal void StopReload() {
        var player = world.S.Actor;
        player.ReloadTime = 0; player.ReloadShells = 0; player.Emptying = false; player.ReloadIn = 0; player.ReloadGun = "";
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
            if (player.ReloadIn == 0) StartReload(player.ReloadGun, gun);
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

    /// <summary>A pellet's flight: from a spot at a height, a way on the ground, and the metres it climbs for each one it flies.</summary>
    private readonly record struct Flight(Vector2 From, float Height, Vector2 Way, float Slope) {
        /// <summary>How high the pellet is so many metres out.</summary>
        public float At(float along) => Height + Slope * along;
    }

    /// <summary>Throws the pellets of one shell from the acting player's muzzles and hurts what they hit.</summary>
    private void Fire(Vector2 direction, float pitch) {
        var shooter = world.S.Actor;
        var from = world.Player;
        float facing = direction.Angle(), height = Muzzles, spread = Mathf.DegToRad(SpreadDegrees);
        var pellets = new Pellet[Pellets];
        struck.Clear();
        for (int i = 0; i < Pellets; i++) {
            // The sum of two even rolls bunches the pellets round the aim.
            float off = spread * (float)(rolls.NextDouble() + rolls.NextDouble() - 1);
            float tilt = Math.Clamp(pitch + spread * (float)(rolls.NextDouble() + rolls.NextDouble() - 1), -MostPelletPitch, MostPelletPitch);
            var flight = new Flight(from, height, Vector2.FromAngle(facing + off), MathF.Tan(tilt));
            // A pellet flies as far as the shooter sees, measured along its own way.
            float reach = Cover(flight, world.Data.SightRadius * MathF.Cos(tilt), out var end);
            if (Nearest(shooter, flight, reach, out float met) is { } body) {
                reach = met; end = PelletEnd.Body;
                int at = struck.FindIndex(hit => hit.Body == body);
                if (at < 0) struck.Add((body, 1)); else struck[at] = (body, struck[at].Pellets + 1);
            }
            pellets[i] = new(facing + off, tilt, reach, end);
        }
        world.ShotFired?.Invoke(new(shooter.Id, from, height, direction, pitch, shooter.CaveFloor, pellets));
        foreach (var (body, count) in struck) Hurt(body, count * PelletDamage, from);
    }

    /// <summary>Whatever the pellets met takes their damage in one blow; a kill from close by also leaves a wound.</summary>
    private void Hurt(object body, float damage, Vector2 from) {
        Wound Rolled(Vector2 at) => from.DistanceTo(at) <= CloseRange ? Roll() : Wound.None;
        switch (body) {
            case Wolf wolf: world.Strike(wolf, damage, wound: Rolled(wolf.Pos)); break;
            case BadlandsBoar boar: world.BadlandsBoars.Hit(boar, damage, from); break;
            case ValleyDeer deer: world.Deer.Strike(deer, damage, from); break;
            case PlayerState player: world.HurtByPlayer(player, damage, Rolled(player.Pos)); break;
            case Worker worker: world.HurtByPlayer(worker, damage, Rolled(worker.Pos)); break;
        }
    }

    private Wound Roll() => rolls.Next(10) < HolesInTen ? (rolls.Next(2) == 0 ? Wound.Torso : Wound.Head)
        : (Wound)(1 + rolls.Next(4));

    /// <summary>
    /// The first body a pellet meets within <paramref name="reach"/> metres, and how far off it is.
    /// </summary>
    private object? Nearest(PlayerState shooter, in Flight flight, float reach, out float met) {
        object? nearest = null;
        met = reach;
        float? floor = shooter.CaveFloor;
        foreach (var wolf in world.S.Wolves) {
            if (!Level(floor, wolf.CaveFloor)) continue;
            var (tail, nose) = WolfBodies.Body(wolf);
            float top = WolfSnap.InAir(wolf) ? LeapTop : WolfTop, feet = world.Footing.Of(wolf);
            for (int i = 0; i < WolfSections; i++)
                if (Meets(flight, tail.Lerp(nose, i / (WolfSections - 1f)), WolfBodies.WolfHalfWidth, feet, top, ref met)) nearest = wolf;
        }
        if (floor == null) {
            float scale = MathF.Sqrt(1 + flight.Slope * flight.Slope);
            var origin = WorldView.To3(flight.From, flight.Height);
            var direction = WorldView.To3(flight.Way, flight.Slope) / scale;
            foreach (var deer in world.Deer.Herd) {
                if (deer.Activity == DeerActivity.Downed || deer.Pos.DistanceSquaredTo(flight.From) > (met + 1) * (met + 1)) continue;
                float along = met * scale;
                if (!DeerBody.Meets(origin, direction, deer.Pos, ValleyGround.CliffHeight(deer.Pos), deer.Heading, deer, ref along)) continue;
                met = along / scale;
                nearest = deer;
            }
            foreach (var worker in world.Workers)
                if (worker.Passage is Passage.None or Passage.ToLanding
                    && Meets(flight, worker.Pos, CaveMap.BodyRadius, world.Footing.Of(worker), Swings.TopOf(worker), ref met)) nearest = worker;
            if (world.GeologicalSurveys.Outside is Worker geologist
                && Meets(flight, geologist.Pos, CaveMap.BodyRadius, world.Footing.Of(geologist), Swings.TopOf(geologist), ref met)) nearest = geologist;
        }
        foreach (var player in world.Players) {
            if (player == shooter || player.RespawnIn > 0 || Doorways.Indoors(player)) continue;
            if (floor.HasValue != player.CaveFloor.HasValue ||
                (floor, player.CaveFloor) is (float here, float there) && Math.Abs(here - there) >= CaveMap.StepHeight) continue;
            // A pellet meets a player's body where it is drawn: at a door, along a tug, or lying pinned from the feet to the head.
            float feet = world.Footing.Of(player);
            for (int part = 0; part < (player.Mauled ? World.BodyParts : 1); part++)
                if (Meets(flight, world.BodyPart(player, part), CaveMap.BodyRadius, feet, Swings.TopOf(player), ref met)) nearest = player;
        }
        if (floor == null && BadlandsTerrain.Contains(flight.From)) {
            int boarHit = -1;
            foreach (int index in BadlandsWildlife.BoarIndices) {
                var boar = world.BadlandsAnimalAt(index);
                if (boar.Mode == BoarMode.Dead || boar.Position.DistanceSquaredTo(flight.From) > (reach + 1) * (reach + 1)) continue;
                for (int section = 0; section < BadlandsBoars.Sections; section++) {
                    var (at, radius, top) = BadlandsBoars.Body(boar, section);
                    if (Meets(flight, at, radius, Ground(at), top, ref met)) boarHit = index;
                }
            }
            if (boarHit >= 0) nearest = world.BadlandsBoars.Remember(boarHit);
        }
        return nearest;
    }

    /// <summary>Whether two levels are the same: both the valley, or cave floors less than a step apart.</summary>
    internal static bool Level(float? here, float? there) => (here, there) is (float a, float b) ? Math.Abs(a - b) < CaveMap.StepHeight : here == null && there == null;

    /// <summary>How many round sections along a wolf's body, from the root of its tail to its nose, a pellet is tried against.</summary>
    private const int WolfSections = 7;

    /// <summary>
    /// Whether a pellet meets something round standing <paramref name="height"/> high at <paramref name="body"/>, from
    /// <paramref name="bottom"/> up, nearer than <paramref name="met"/>, which then becomes that distance.
    /// A pellet high enough flies over it, and one coming down can land on its top.
    /// </summary>
    private static bool Meets(in Flight flight, Vector2 body, float radius, float bottom, float height, ref float met, bool solid = false) {
        var to = body - flight.From;
        float along = to.Dot(flight.Way), across = to.Cross(flight.Way);
        if (Math.Abs(across) > radius) return false;
        float half = MathF.Sqrt(radius * radius - across * across), near = along - half, far = along + half;
        // A body the muzzle is already inside is met at once, one behind the shooter is not, and a shooter standing in something solid, such as a tree's trunk, shoots out of it.
        if (near < 0) { if (solid || to.LengthSquared() > radius * radius) return false; near = 0; }
        if (near >= met) return false;
        float top = bottom + height, enters = flight.At(near), leaves = flight.At(far);
        if (Math.Min(enters, leaves) > top || Math.Max(enters, leaves) < bottom) return false;
        // Through its side, or through its top or from under it part of the way across.
        if (enters > top) near = (top - flight.Height) / flight.Slope; else if (enters < bottom) near = (bottom - flight.Height) / flight.Slope;
        if (near >= met) return false;
        met = near;
        return true;
    }

    /// <summary>The ground at a spot on the shooter's level, where whatever is there stands: under any water.</summary>
    private float Ground(Vector2 at) => world.S.Actor.CaveFloor ?? world.WalkingHeight(at);

    /// <summary>The ground or the water's surface at a spot on the shooter's level: what a pellet coming down ends in.</summary>
    private float Surface(Vector2 at) => world.S.Actor.CaveFloor ?? world.WalkingHeight(at) + world.WaterDepth(at);

    /// <summary>
    /// Metres over the ground a pellet flies before something stops it, up to <paramref name="range"/>, and what did:
    /// something solid, the ground, or nothing.
    /// </summary>
    private float Cover(in Flight flight, float range, out PelletEnd end) {
        float reach = range;
        end = PelletEnd.Spent;
        float? level = world.S.Actor.CaveFloor;
        bool below = level != null;
        foreach (var kind in CoverKinds)
            foreach (var thing in world.ThingsOf(kind)) {
                // Only what stands on the shooter's own level: the valley's ground, or the same cave floor.
                bool here = level is float floor ? thing.CaveFloor is float stood && Math.Abs(stood - floor) < CaveMap.StepHeight : thing.CaveFloor == null;
                if (here && Radius(thing) is float radius and > 0 && Meets(flight, thing.Pos, radius, Ground(thing.Pos), Height(thing), ref reach, solid: true))
                    end = PelletEnd.Cover;
            }
        float before = 0, over = MuzzleHeight;
        for (float step = Step; step < reach + Step; step += Step) {
            float at = Math.Min(step, reach);
            var p = flight.From + flight.Way * at;
            bool rock = below ? !ValleyCaves.Map.Spot(p, level!.Value, out _)
                : !BadlandsTerrain.Contains(p) && (Terrain.FromMountains(p) <= 0 || World.InOutcrop(p));
            if (rock) { end = PelletEnd.Cover; return at; }
            float clear = flight.At(at) - Surface(p);
            // It came down between the last spot and this one.
            if (clear <= 0) { end = PelletEnd.Ground; return Mathf.Lerp(before, at, over / (over - clear)); }
            (before, over) = (at, clear);
        }
        return reach;
    }

    /// <summary>Metres between the spots along a pellet's way where the ground is tried for rock.</summary>
    private const float Step = .5f;
    /// <summary>How high above the shooter's feet the barrels are held.</summary>
    public const float MuzzleHeight = 1.3f;

    /// <summary>The kinds solid enough to stop a pellet that does not fly over them.</summary>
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

    /// <summary>How high a thing stands in a pellet's way: a tree far over any shot, a rock, a furnace or a bench about a metre.</summary>
    private static float Height(Thing thing) => thing.Kind switch {
        ThingKind.Tree => 30,
        ThingKind.Hut => 3.4f,
        ThingKind.Reinforced => 1.45f,
        ThingKind.Furnace => 1.15f,
        _ => 1
    };
}
