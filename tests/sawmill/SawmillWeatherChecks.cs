using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static RainSteps;
using static SawmillSteps;
using static SetupSteps;
using static WorldSteps;

internal static class SawmillWeatherChecks {
    internal static void Run(GameData data) {
        Test(CheckOneTentCoversBothVulnerableSawmillComponents, data);
        Test(CheckASecondTentFitsBeforeABuildAndPartialCoverStillLetsRainIn, data);
        Test(CheckASoakedSawmillDriesBeforeItBreaks, data);
        Test(CheckRainDamageWaitsForRepairAndTheCutCanStillKickBack, data);
        Test(CheckWetnessTicksWithoutAllocating, data);
        Test(CheckAChangingWetnessUpdateKeepsTheGuestSawmillInPlace, data);
    }

    private static void CheckOneTentCoversBothVulnerableSawmillComponents(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world, Mathf.Pi / 2);
        Stock(world, mill, water: 2);
        var roof = mill.ToWorld(new Vector2(.75f, .3f));
        Give(world, data.Buildings[ThingKind.Tent].Cost);
        Require(world.Construction.Build(ThingKind.Tent, mill.ToWorld(new Vector2(.75f, 0))) == null,
            "A Tent post must stay clear of the outfeed even if the roof would cover the equipment.");
        Require(world.Construction.Build(ThingKind.Tent, roof) != null,
            "A Tent should fit over the rotated saw blade and Steam engine with its posts clear.");
        StartRain(world, Precipitation.Heavy, MorningHeavySeed);
        Require(world.Weather.RainAt(mill.ToWorld(new Vector2(-.40f, 0))) == Precipitation.None
            && world.Weather.RainAt(mill.ToWorld(new Vector2(.88f, -1.6f))) == Precipitation.None
            && world.Weather.RainAt(mill.ToWorld(new Vector2(-3, 0))) == Precipitation.Heavy,
            "One Tent should cover the working equipment while the far end of the track stays exposed.");
        SafeTick(world, 75, step: .5f);
        Require(mill.Wetness == 0 && mill.Repair == null, "Both working components should stay dry through sustained heavy rain.");
        var log = PlaceLog(world, mill);
        PlaceCarriers(world, log);
        Deliver(world, mill, log);
        var worker = AddWorker(world, mill.ToWorld(SawmillSite.Stand), WorkerTier.Skilled);
        world.SetDuty(worker, mill, JobKind.OperateSawmill, true);
        Work(world, 12, () => mill.Inventory[Sawmill.Planks] > 0);
        Require(mill.Inventory[Sawmill.Planks] == 20 && mill.Wetness == 0,
            "The covered Sawmill should accept a whole Log and cut it in the same rain.");
    }

    private static void CheckASecondTentFitsBeforeABuildAndPartialCoverStillLetsRainIn(GameData data) {
        var world = EmptyWorld(data);
        var at = SawmillSteps.Clearing;
        world.Player = at + Vector2.Down * 4.7f;
        Give(world, data.Buildings[ThingKind.Tent].Cost);
        var tent = world.Construction.Build(ThingKind.Tent, at + new Vector2(.75f, .65f));
        Require(tent != null, "The player should be able to build the Tent before placing the Sawmill.");
        var mill = BuildMill(world);
        Stock(world, mill, water: 2);
        StartRain(world, Precipitation.Heavy);
        Require(!world.Weather.IsExposed(mill) && !world.Weather.IsExposed(mill.ToWorld(new Vector2(.88f, -.96f)))
            && world.Weather.IsExposed(mill.ToWorld(new Vector2(.88f, -1.56f))),
            "The saw blade and middle of the engine should be under the edge, with part of the drive exposed.");
        SafeTick(world, 18, step: .5f);
        Require(mill.Wetness is > .24 and < .28, "Rain reaching part of the engine should wet the Sawmill even when its center is covered.");
        world.Sawmill.FitEngine(mill, false);
        double wetness = mill.Wetness;
        SafeTick(world, 18, step: .5f);
        Require(mill.Wetness == wetness && mill.Repair == null, "The covered saw blade should stay dry while the exposed engine is removed.");
    }

    private static void CheckASoakedSawmillDriesBeforeItBreaks(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        float rainEnds = StartRain(world, Precipitation.Heavy);
        SetWeather(world, HeavySeed, rainEnds - 60);
        SafeTick(world, 59, step: .5f);
        double soaked = mill.Wetness;
        Require(soaked is > .83 and < .86 && mill.Repair == null, "The shower should leave the exposed saw blade soaked but unbroken.");
        string saved = world.Serialize();
        SafeTick(world, 25, step: .5f);
        Require(world.Weather.Rain == Precipitation.None && mill.Wetness is > .49 and < .53 && mill.Repair == null,
            "After the shower, the machine should dry gradually and stay usable.");
        world.Deserialize(saved);
        var restored = world.Find(mill.Id)!;
        Require(restored.Wetness == soaked, "Loading should bring back the saved Wetness.");
        SafeTick(world, 72, step: .5f);
        Require(restored.Wetness == 0 && restored.Repair == null, "The loaded Sawmill should eventually dry out without needing repair.");
    }

    private static void CheckRainDamageWaitsForRepairAndTheCutCanStillKickBack(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        ChooseRisk(mill, kickback: true);
        var log = PlaceLog(world, mill);
        PlaceCarriers(world, log);
        Deliver(world, mill, log);
        Stock(world, mill, water: 2);
        StartRain(world, Precipitation.Heavy, MorningHeavySeed);
        SafeTick(world, 68, step: .5f);
        var stand = mill.ToWorld(SawmillSite.Stand);
        var operatorWorker = AddWorker(world, stand);
        world.SetDuty(operatorWorker, mill, JobKind.OperateSawmill, true);
        Work(world, 3, () => mill.Repair is { Needed: true });
        var state = mill.Sawmill!;
        double sawed = state.Sawed, coal = state.Engine.CoalLeft;
        Require(mill.Wetness == 1 && mill.Repair is { Needed: true } && state.Motion == SawmillMotion.Idle
            && state.LogWood == 21 && sawed is > 0 and < .27 && operatorWorker.Health == 100,
            $"Saturation should break a moving Sawmill before the Log kicks back. Feed {state.Fed:0.00}, cut {sawed:0.00}, operator {operatorWorker.Status} at {operatorWorker.Pos}.");
        var saved = world.Serialize();
        Work(world, 3);
        Require(state.Sawed == sawed && state.Engine.CoalLeft == coal && mill.Inventory[Sawmill.Planks] == 0,
            "While broken, a staffed Sawmill should spend no fuel and make no progress.");
        world.Deserialize(saved);
        var restored = world.Find(mill.Id)!;
        Require(restored.Wetness == 1 && restored.Repair is { Needed: true } && restored.Sawmill?.Sawed == sawed,
            "A load should restore the active repair and the cut it interrupted.");
        var repairStand = mill.ToWorld(SawmillSite.RepairStand);
        var rack = world.Add(ThingKind.Toolstation, repairStand + new Vector2(-1, -1.6f));
        rack.Inventory.Add("steel_hammer", 1);
        var repairer = AddWorker(world, rack.Pos + Vector2.Right * .7f);
        world.SetDuty(repairer, restored, JobKind.Repair, true);
        Work(world, 18, () => restored.Repair is { Needed: false });
        Require(restored.Repair is { Needed: false } && repairer.Tool == "steel_hammer" && restored.Wetness < .02,
            "The Repair duty should fetch a hammer and fix the saturated Sawmill.");
        Work(world, 24, () => restored.Inventory[Sawmill.Planks] > 0);
        var cutter = world.Workers.Single(w => w.Id == operatorWorker.Id);
        Require(restored.Inventory[Sawmill.Planks] == 20 && restored.Sawmill?.LogWood == 0 && cutter.Health == 70,
            $"The interrupted cut should kick back once and produce the normal output. Cut {restored.Sawmill?.Sawed:0.00}, output {restored.Inventory[Sawmill.Planks]}, worker health {cutter.Health} and status {cutter.Status} at {cutter.Pos}.");
    }

    private static void CheckWetnessTicksWithoutAllocating(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        Stock(world, mill, water: 2);
        StartRain(world, Precipitation.Heavy, MorningHeavySeed);
        AllocationChecks.Check("tick: Sawmill in heavy rain", () => { world.Tick(1 / 60f); Fed(world); }, warmup: 10, runs: 120);
        double wetness = mill.Wetness;
        Require(wetness > 0, "Wetness should increase during the measured rain ticks.");
        SetWeather(world, DrySeed, world.Time);
        AllocationChecks.Check("tick: Sawmill drying in clear weather", () => { world.Tick(1 / 60f); Fed(world); }, warmup: 10, runs: 60);
        Require(mill.Wetness > 0 && mill.Wetness < wetness, "Wetness should decrease during the measured drying ticks.");
    }

    private static void CheckAChangingWetnessUpdateKeepsTheGuestSawmillInPlace(GameData data) {
        var world = EmptyWorld(data);
        var mill = BuildMill(world);
        Stock(world, mill, water: 2);
        StartRain(world, Precipitation.Heavy);
        SafeTick(world, 20, step: .5f);
        var key = new EntryKey(EntryKey.Thing, mill.Id);
        var host = new WorldUpdates();
        var guest = new WorldUpdates();
        var before = host.Capture(world);
        var guestBefore = guest.Merge(null, host.Delta(before, null));
        var shown = WorldUpdates.Read<Thing>(guestBefore[key]);
        SafeTick(world, 15, step: .5f);
        var after = host.Capture(world);
        var guestAfter = guest.Merge(guestBefore, host.Delta(after, before));
        Require(shown.Wetness is > .27 and < .29 && mill.Wetness is > .49 and < .51, "The host should be wetter than the guest before applying the update.");

        bool applied = true;
        var earlier = guestBefore[key];
        var later = guestAfter[key];
        AllocationChecks.Check("update: Sawmill Wetness", () => applied &= guest.SetNumbers(shown, earlier, later), warmup: 10, runs: 60);
        Require(applied && shown.Wetness == mill.Wetness && shown.Sawmill?.Engine.Installed == true,
            "The guest should receive the higher Wetness while keeping the fitted Steam engine.");

        world.Sawmill.FitEngine(mill, false);
        var engineRemoved = host.Capture(world);
        Require(!guest.SetNumbers(shown, later, engineRemoved[key]),
            "The guest still needs the full Sawmill entry when the fitted engine changes.");
    }
}
