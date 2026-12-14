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
    public static bool Ready(PlayerState player) => !player.Sprinting && player.RespawnIn <= 0 && !player.Mauled
        && player.Sheltered == 0 && player.Door == Doorway.None && player.SleepingAt == 0 && player.BoatId == 0
        && Caves.StanceOf(player) != CaveStance.Crawling;

    /// <summary>Whether a player holds their selected shotgun up at the pointer.</summary>
    public static bool Aims(PlayerState player) => Is(player.Selected) && Ready(player);

    /// <summary>Whether a player has their shotgun open: to reload it, or only to throw its spent casings out.</summary>
    public static bool Reloading(PlayerState player) => player.ReloadShells > 0 || player.Emptying;

    /// <summary>Seconds a reload of so many shells takes.</summary>
    public static float ReloadSeconds(int shells) => OpenSeconds + shells * ShellSeconds + CloseSeconds;

    /// <summary>How high the acting player holds a shotgun's muzzles.</summary>
    public float Muzzles => Ground(world.Player) + MuzzleHeight;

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
        if (shooter.CaveFloor is float floor) {
            foreach (var hunted in world.Players)
                if (hunted.CaveFloor is float level && hunted.CaveHunt is { WolfOut: true } hunt && InMisfireReach(from, hunt.Wolf)
                    && ValleyCaves.Map.Spot(hunt.Wolf, level, out var spot) && Math.Abs(spot.Floor - floor) < CaveMap.StepHeight)
                    world.CaveDens.HitByBlast(hunted, hunt, from, spot.Floor, world.Data.WolfHealth * MisfireDamageShare);
        } else {
            var wolves = world.Wolves;
            for (int i = wolves.Count - 1; i >= 0; i--)
                if (InMisfireReach(from, wolves[i].Pos)) world.Strike(wolves[i], world.Data.WolfHealth * MisfireDamageShare);
            var workers = world.Workers;
            for (int i = workers.Count - 1; i >= 0; i--) {
                var worker = workers[i];
                if (!world.Ferries.Hides(worker) && InMisfireReach(from, worker.Pos))
                    world.HurtByPlayer(worker, Worker.FullHealth * MisfireDamageShare);
