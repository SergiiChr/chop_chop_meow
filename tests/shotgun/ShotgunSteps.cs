using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WolfSteps;
using static WorldSteps;

/// <summary>Steps that arm a player with a makeshift shotgun and follow its shots and reloads.</summary>
internal static class ShotgunSteps {
    /// <summary>
    /// A night with the player holding a shotgun at the ready, this many shells in its barrels and this many more in the backpack; returns the shotgun's key.
    /// </summary>
    public static (World World, string Gun) Armed(GameData data, int loaded = Shotguns.Barrels, int spare = 0) {
        var world = NightWorld(data);
        return (world, Arm(world, loaded, spare));
    }

    /// <summary>The same in the caves' campfire room, where a player stands upright with a few steps of open floor round them.</summary>
    public static (World World, string Gun) ArmedInACave(GameData data) {
        var world = EmptyWorld(data);
        PutInCave(world, ValleyCaves.Campfire + new Vector3(0, 0, 1.2f));
        world.Tick(.05f);
        return (world, Arm(world));
    }

    /// <summary>Gives the player a shotgun and shells and selects it, as its hotbar slot does.</summary>
    public static string Arm(World world, int loaded = Shotguns.Barrels, int spare = 0) {
        string gun = GiveShotgun(world, loaded);
        if (spare > 0) Require(Give(world, Shotguns.Shell, spare) == spare, "the backpack should take the spare shells");
        world.Me.Selected = gun;
        return gun;
    }

    /// <summary>Every shot fired in the world from now on, as the windows are told of them.</summary>
    public static List<Shot> WatchShots(World world) {
        var shots = new List<Shot>();
        world.ShotFired = shots.Add;
        return shots;
    }

    /// <summary>Fires the shotgun with its barrels level, and lets it come ready for the next shot.</summary>
    public static void Fire(World world, string gun, Vector2 aim) => Fire(world, gun, aim, 0);

    /// <summary>Fires the shotgun at the middle of a wolf's body standing at a spot, as with the aim dot on that wolf.</summary>
    public static void FireAt(World world, string gun, Vector2 spot) {
        var (way, pitch) = world.Shotguns.AimAtBody(spot);
        Fire(world, gun, way, pitch);
    }

    /// <summary>Fires the shotgun at the ground at a spot, as with the aim dot on bare ground.</summary>
    public static void FireAtTheGround(World world, string gun, Vector2 spot) {
        var (way, pitch) = world.Shotguns.AimAt(spot, world.WalkingHeight(spot));
        Fire(world, gun, way, pitch);
    }

    private static void Fire(World world, string gun, Vector2 aim, float pitch) {
        int loaded = Shotguns.Loaded(world.Backpack, gun);
        world.Shotguns.Shoot(aim, pitch, gun);
        Require(Shotguns.Loaded(world.Backpack, gun) == loaded - 1, $"a shot should spend one of the {loaded} shells in the barrels");
        SnapTick(world, Shotguns.ShotSeconds);
    }

    /// <summary>Fires this many rounds upwards, waiting for the automatic reload whenever the barrels are empty.</summary>
    public static void FireRounds(World world, string gun, int count) {
        world.Me.Selected = gun;
        for (int round = 0; round < count; round++) {
            if (Loaded(world, gun) == 0) SnapTick(world, Shotguns.ReloadDelay + Shotguns.ReloadSeconds(2) + .1f);
            Require(Loaded(world, gun) > 0, "the shotgun should have a shell to fire");
            Fire(world, gun, Vector2.Right, 1);
        }
    }

    /// <summary>Fires upwards until the Damaged shotgun misfires, with enough rounds that even 500 safe attempts in a row would be unusual.</summary>
    public static void FireUntilMisfire(World world, string gun, Action? beforeShot = null) {
        world.Me.Selected = gun;
        var shots = WatchShots(world);
        var heard = Listen(world);
        for (int round = 0; round < 510 && world.Backpack[gun] != 0; round++) {
            if (Loaded(world, gun) == 0) SnapTick(world, Shotguns.ReloadDelay + Shotguns.ReloadSeconds(2) + .1f);
            beforeShot?.Invoke();
            int before = shots.Count;
            world.Shotguns.Shoot(Vector2.Right, 1, gun);
            if (world.Backpack[gun] == 0) {
                Require(round >= 10 && shots.Count == before && heard.Contains("explosion"), "a Damaged shotgun should explode instead of firing its pellets");
                return;
            }
            Require(shots.Count == before + 1, "an attempt without a misfire should fire a shell");
            SnapTick(world, Shotguns.ShotSeconds);
        }
        Require(false, "the Damaged shotgun should have misfired by now");
    }

    /// <summary>The shells in the barrels of the player's shotgun.</summary>
    public static int Loaded(World world, string gun) => Shotguns.Loaded(world.Backpack, gun);

    /// <summary>The spent casings lying on the ground, all heaps together.</summary>
    public static int CasingsOnTheGround(World world) => world.ThingsOf(ThingKind.SpentCasing).ToList().Sum(heap => heap.Remaining);

    /// <summary>A weapon station with the player standing at it, its tool slots empty.</summary>
    public static Thing WeaponStation(World world) {
        var station = world.Add(ThingKind.WeaponStation, Site(0, 4));
        world.Player = station.Pos + new Vector2(1.1f, 0);
        return station;
    }

    /// <summary>The drawn body of a worker a close shot killed with this wound.</summary>
    public static HumanCorpseProp WoundedBody(Wound wound) => (HumanCorpseProp)WorldModels.Build(new Thing {
        Id = 41,
        Kind = ThingKind.HumanCorpse,
        HumanCorpse = new HumanCorpse(HumanCorpseKind.Worker, 0, 0, 0, Wound: wound),
    });

    /// <summary>The wound on the body a killed person left nearest a spot.</summary>
    public static Wound WoundOfTheBodyNear(World world, Vector2 at) {
        var body = world.ThingsOf(ThingKind.HumanCorpse).ToList().OrderBy(t => t.Pos.DistanceTo(at)).FirstOrDefault();
        Require(body is { HumanCorpse: not null } && body.Pos.DistanceTo(at) < 2, "the killed person should leave a body where they fell");
        return body!.HumanCorpse!.Value.Wound;
    }

    /// <summary>The wolf carcass lying nearest a spot.</summary>
    public static Thing CarcassNear(World world, Vector2 at) {
        var carcass = world.ThingsOf(ThingKind.WolfCorpse).ToList().OrderBy(t => t.Pos.DistanceTo(at)).FirstOrDefault();
        Require(carcass != null && carcass.Pos.DistanceTo(at) < 2, "the wolf should leave a carcass where it fell");
        return carcass!;
    }
}
