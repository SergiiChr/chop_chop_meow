using ChopChopMeow;
using Godot;
using static Checks;
using static MachineryTemperatureSteps;
using static RainSteps;
using static SetupSteps;
using static WorldSteps;

internal static class MachineryTemperatureChecks {
    internal static void Run(GameData data) {
        Test(CheckAWorkingSteamPressCanOverheatAndStopMidBatch, data);
        Test(CheckStoppingTheSteamPressHoldsWorkAndLetsItCool, data);
        Test(CheckAStaffedSawmillStopsCoolsAndCanOverheatAfterResuming, data);
        Test(CheckOneTentKeepsTwoSteamPressDrivesDry, data);
        Test(CheckRainReachesAnExposedDriveCornerAndThePressDries, data);
    }

    private static void CheckAWorkingSteamPressCanOverheatAndStopMidBatch(GameData data) {
        var world = EmptyWorld(data);
        var press = QueuePipes(world);
        world.Player = SteamPresses.Stand(press);
        SafeTick(world, 12, until: () => press.Repair is { Needed: true });
        Require(press.Temperature == 100 && press.Repair is { Needed: true } && press.Progress > 0 && press.Inventory["steel_pipe"] == 3,
            "A continuously powered press should finish three pipes, then overheat during the fourth and need Repair.");

        var engine = press.SteamPress!.Engine;
        var interrupted = (press.Progress, engine.CoalLeft, engine.WaterLeft);
        world.Deserialize(world.Serialize());
        press = world.Find(press.Id)!;
        SafeTick(world, 1);
        engine = press.SteamPress!.Engine;
        Require(press.Repair is { Needed: true } && press.Temperature < 100
            && interrupted == (press.Progress, engine.CoalLeft, engine.WaterLeft),
            "After loading, the broken press should cool and hold the unfinished pipe and charged supplies.");
        world.Player = press.Pos + Vector2.Down * 2.5f;
        var worker = PutRepairerAtPress(world, press);
        Work(world, 16, () => press.Repair is { Needed: false });
        Require(press.Repair is { Needed: false } && worker.Tool == "steel_hammer", "The Repair worker should fetch the hammer and fix the press.");
        world.Player = SteamPresses.Stand(press);
        SafeTick(world, 3, until: () => press.Inventory["steel_pipe"] == 4);
        Require(press.Inventory["steel_pipe"] == 4, "The same interrupted pipe should finish once the press is repaired.");
    }

    private static void CheckStoppingTheSteamPressHoldsWorkAndLetsItCool(GameData data) {
        var world = EmptyWorld(data);
        var press = QueuePipes(world);
        world.Player = SteamPresses.Stand(press);
        SafeTick(world, 8, until: () => press.Temperature >= 73);
        float hot = press.Temperature;
        Require(hot is >= 73 and < 100 && press.Repair == null, "A working press should get hot before taking any damage.");
        MachineryCondition.SetStopped(world, press, true);
        var held = (press.Progress, press.Batches, press.SteamPress!.Engine.CoalLeft, press.SteamPress.Engine.WaterLeft);
        string saved = world.Serialize();
        MachineryCondition.SetStopped(world, press, false);
        world.Deserialize(saved);
        press = world.Find(press.Id)!;
        Require(press.StoppedForCooling && press.Temperature == hot, "Loading should restore the stopped press at the saved temperature.");
        SafeTick(world, 6);
        Require(press.StoppedForCooling && press.Temperature < 70 && press.Repair == null
            && held == (press.Progress, press.Batches, press.SteamPress!.Engine.CoalLeft, press.SteamPress.Engine.WaterLeft),
            "The saved stop should cool the press into the safe range without spending supplies or losing any work.");
        MachineryCondition.SetStopped(world, press, false);
        SafeTick(world, 2, until: () => press.Inventory["steel_pipe"] == 3);
        Require(press.Inventory["steel_pipe"] == 3 && press.Temperature > hot - 12, "Resuming should power the same unfinished pipe.");
    }

    private static void CheckAStaffedSawmillStopsCoolsAndCanOverheatAfterResuming(GameData data) {
        var world = EmptyWorld(data);
        var mill = SawmillSteps.BuildMill(world);
        SawmillSteps.Stock(world, mill, water: 3);
        Give(world, "coal", 3);
        Require(world.LoadInput(mill, "coal", 3) == 3 && world.LoadInput(mill, GiveWater(world, 3), 1) == 1
            && world.LoadInput(mill, GiveWater(world, 3), 1) == 1,
            "The Sawmill should have enough Coal and water for several passes.");
        var operatorWorker = AddWorker(world, mill.ToWorld(SawmillSite.Stand), WorkerTier.Skilled);
        world.SetDuty(operatorWorker, mill, JobKind.OperateSawmill, true);
        LoadMill(world, mill);
        Work(world, 7, () => mill.Rounds == 1);
        Require(mill.Inventory[Sawmill.Planks] == 20 && mill.Temperature is > 50 and < 54, "The first cut should make 20 planks and warm the mill.");
        Require(world.Transfer(mill.Inventory, world.Backpack, Sawmill.Planks, 20) == 20, "The first output should come off the outfeed.");
        LoadMill(world, mill);
        Work(world, 6, () => mill.Temperature >= 73);
        Require(mill.Temperature is >= 73 and < 80 && mill.Sawmill is { Motion: SawmillMotion.Sawing }, "The second Log should bring the working Sawmill into the warning range.");
        MachineryCondition.SetStopped(world, mill, true);
        var state = mill.Sawmill!;
        var held = (state.Sawed, state.Engine.CoalLeft, state.Engine.WaterLeft);
        Work(world, 3);
        Require(mill.Temperature < 70 && mill.Repair == null && state.Motion == SawmillMotion.Idle
            && held == (state.Sawed, state.Engine.CoalLeft, state.Engine.WaterLeft),
            "The feed lever should stay stopped while cooling and preserve progress and supplies.");
        MachineryCondition.SetStopped(world, mill, false);
        Work(world, 5, () => mill.Rounds == 2);
        Require(mill.Rounds == 2 && world.Transfer(mill.Inventory, world.Backpack, Sawmill.Planks, 20) == 20,
            $"The interrupted cut should finish. The operator is {operatorWorker.Status}, with cut {state.Sawed:F2} at {mill.Temperature:F1} °C.");
        LoadMill(world, mill);
        Work(world, 7, () => mill.Rounds == 3);
        Require(mill.Rounds == 3 && world.Transfer(mill.Inventory, world.Backpack, Sawmill.Planks, 20) == 20,
            "The third Log should finish despite the warning.");
        LoadMill(world, mill);
        Work(world, 7, () => mill.Repair is { Needed: true });
        Require(mill.Temperature == 100 && mill.Repair is { Needed: true } && mill.Rounds == 3
            && state is { Motion: SawmillMotion.Idle, LogWood: 21, Sawed: > 0 },
            $"Ignoring the heat should stop the fourth cut and leave Repair work. The operator is {operatorWorker.Status}, with cut {state.Sawed:F2} at {mill.Temperature:F1} °C and {mill.Rounds} completed cuts.");
    }

    private static void CheckOneTentKeepsTwoSteamPressDrivesDry(GameData data) {
        var world = EmptyWorld(data);
        var shelter = new Vector2(26, 26);
        world.Player = shelter + Vector2.Down * 3;
        Give(world, data.Buildings[ThingKind.Tent].Cost);
        var tent = world.Construction.Build(ThingKind.Tent, shelter);
        Require(tent != null, "The Tent should fit on the clearing.");
        SteamEngineSteps.LearnSteamTechnology(world);
        world.Got(SteamEngines.Item);
        foreach (float offset in (System.ReadOnlySpan<float>)[-1.47f, 1.47f]) {
            var at = shelter + Vector2.Right * offset;
            world.Player = at + Vector2.Down * 3;
            Give(world, data.Buildings[ThingKind.SteamPress].Cost);
            var press = world.Construction.Build(ThingKind.SteamPress, at, offset < 0 ? 0 : Mathf.Pi);
            Require(press != null, "A press should fit under the roof with its handles clear of the Tent posts.");
            Give(world, SteamEngines.Item);
            SteamPressSteps.FitSteamEngine(world, press!);
        }
        var exposed = world.Add(ThingKind.SteamPress, shelter + Vector2.Right * 6);
        world.Player = SteamPresses.Stand(exposed);
        Give(world, SteamEngines.Item);
        SteamPressSteps.FitSteamEngine(world, exposed);
        StartRain(world, Precipitation.Heavy, MorningHeavySeed);
        SafeTick(world, 74, step: .5f);
        foreach (var press in world.ThingsOf(ThingKind.SteamPress))
            if (press != exposed) Require(press.Wetness == 0 && press.Repair == null, "One Tent should keep both fitted engines dry through heavy rain.");
        Require(exposed.Wetness == 1 && exposed.Repair is { Needed: true } && exposed.Temperature == 20,
            "The unprotected press in the same shower should need Repair even while cold and idle.");
    }

    private static void CheckRainReachesAnExposedDriveCornerAndThePressDries(GameData data) {
        var world = EmptyWorld(data);
        var press = world.Add(ThingKind.SteamPress, new Vector2(26, 26), rotation: Mathf.Pi / 2);
        world.Add(ThingKind.Tent, press.Pos + Vector2.Left * 1.55f);
        world.Player = press.Pos + Vector2.Down * 2.5f;
        float rainEnds = StartRain(world, Precipitation.Heavy);
        SetWeather(world, HeavySeed, rainEnds - 60);
        Require(!world.Weather.IsExposed(press.ToWorld(new Vector2(.48f, -.07f)))
            && world.Weather.IsExposed(press.ToWorld(new Vector2(.48f, -.74f))),
            "The rotated engine should sit mostly under the roof, with its far end past the eaves.");
        SafeTick(world, 5, step: .5f);
        Require(press.Wetness == 0, "There should be nothing for rain to reach until the Steam engine is fitted.");
        Give(world, SteamEngines.Item);
        SteamPressSteps.FitSteamEngine(world, press);
        SafeTick(world, 54, step: .5f);
        double soaked = press.Wetness;
        Require(soaked is > .76 and < .78 && press.Repair == null,
            $"Rain reaching an exposed corner should raise Wetness without reaching saturation yet. Wetness was {soaked:P1}.");
        SafeTick(world, 27, step: .5f);
        Require(world.Weather.Rain == Precipitation.None && press.Wetness < soaked - .3 && press.Repair == null,
            "The clear sky should dry the press before it takes damage.");
    }
}
