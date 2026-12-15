using ChopChopMeow;
using Godot;
using static Checks;
using static PlayerTemperatureSteps;
using static SetupSteps;
using static WorldSteps;

public static class PlayerTemperatureChecks {
    public static void Run(GameData data) {
        Test(CheckCabinShadowReachesAStationaryPlayer, data);
        Test(CheckTreeShadowReachesAStationaryPlayer, data);
        Test(CheckMountainShadowReachesAStationaryPlayer, data);
        Test(CheckSummerSunWarmsFromComfortToTheHotEndInThreeHours, data);
        Test(CheckHostAndGuestKeepTheirOwnTemperatureAfterLoading, data);
        Test(CheckWinterExposureCoolsThePlayer, data);
        Test(CheckTemperatureUpdatesAllocateNothing, data);
    }

    private static void CheckCabinShadowReachesAStationaryPlayer(GameData data) {
        var world = EmptyWorld(data);
        world.Add(ThingKind.Hut, CabinSite);
        world.Player = CabinShadow;
        SummerSunArc(world, .12f);
        world.Tick(data.HourSeconds / 6);
        Require(world.Temperature is { SunExposure: SunExposure.DirectSun, Trend: TemperatureTrend.Warming, Level: > 0 },
            $"the player east of the cabin should warm in morning sun, got {world.Temperature}");
        SafeTick(world, .38f * data.Sunset * data.DaySeconds, step: .5f, until: () => world.Temperature.SunExposure == SunExposure.Shade);
        Require(world.Player == CabinShadow && world.Temperature is { SunExposure: SunExposure.Shade, Trend: TemperatureTrend.Cooling },
            $"the cabin's moving shadow should reach the same spot, got {world.Temperature}");
        double before = world.Temperature.Level;
        world.Tick(.5f);
        Require(world.Temperature.Level < before, "holding the same spot as the shadow passes over it should cool the player");
    }

    private static void CheckTreeShadowReachesAStationaryPlayer(GameData data) {
        var world = EmptyWorld(data);
        world.Add(ThingKind.Tree, TreeSite, World.TreeWood);
        world.Player = TreeShadow;
        SummerSunArc(world, .12f);
        world.Tick(0);
        Require(world.Temperature.SunExposure == SunExposure.DirectSun, $"the morning tree shadow should miss this spot, got {world.Temperature}");
        SafeTick(world, .38f * data.Sunset * data.DaySeconds, step: .5f, until: () => world.Temperature.SunExposure == SunExposure.Shade);
        Require(world.Player == TreeShadow && world.Temperature.SunExposure == SunExposure.Shade,
            $"the tree's moving shadow should reach the same spot, got {world.Temperature}");
    }

    private static void CheckMountainShadowReachesAStationaryPlayer(GameData data) {
        var world = EmptyWorld(data);
        world.Player = MountainShadow;
        SummerSunArc(world, .5f);
        world.Tick(.5f);
        Require(world.Temperature.SunExposure == SunExposure.DirectSun, $"the fixed spot near the western range should start in sunlight, got {world.Temperature}");
        SafeTick(world, .25f * data.Sunset * data.DaySeconds, step: .5f, until: () => world.Temperature.SunExposure == SunExposure.Shade);
        Require(world.Player == MountainShadow && world.Temperature is { SunExposure: SunExposure.Shade, Trend: TemperatureTrend.Cooling },
            $"by late afternoon the western range should cast a shadow over the same spot, got {world.Temperature}");
    }

    private static void CheckSummerSunWarmsFromComfortToTheHotEndInThreeHours(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CabinShadow;
        SummerSunArc(world, .5f);
        SkipClock(world, -data.HourSeconds * 1.5f);
        SafeTick(world, data.HourSeconds * 2.9f, step: .2f);
        Require(world.Temperature is { SunExposure: SunExposure.DirectSun, Exposure: TemperatureExposure.Hot, Level: > .96 and < .98 },
            $"after 2.9 hours of peak sun, the player should be just below the hot end, got {world.Temperature}");
        SafeTick(world, data.HourSeconds * .1f, step: .1f);
        Require(world.Temperature.Level > .9999 && world.Health == 100,
            $"after three hours of peak sun, the player should reach the hot end while still healthy, got {world.Temperature}");
    }

    private static void CheckHostAndGuestKeepTheirOwnTemperatureAfterLoading(GameData data) {
        var world = EmptyWorld(data);
        world.Vacate();
        var owner = world.Arrive("owner-temperature", 1);
        var guest = world.Arrive("guest-temperature", 2);
        world.Add(ThingKind.Hut, CabinSite);
        world.As(owner, () => world.Player = CabinShadow + Vector2.Right * 4);
        world.As(guest, () => world.Player = CabinShadow);
        SummerSunArc(world, .5f);
        SafeTick(world, data.HourSeconds / 2, step: .2f);
        var warm = owner.TemperatureReading;
        var shaded = guest.TemperatureReading;
        Require(warm is { SunExposure: SunExposure.DirectSun, Level: > .15 } && shaded is { SunExposure: SunExposure.Shade, Level: 0 },
            $"the owner should warm and the guest stay comfortable in shade, got {warm} and {shaded}");
        string save = world.Serialize();
        world.As(owner, () => world.Player = CabinShadow);
        SafeTick(world, data.HourSeconds / 4, step: .2f);
        Require(owner.TemperatureReading != warm, "cooling in shade should change the owner's saved temperature");
        world.Deserialize(save);
        var returned = world.Arrive("guest-temperature", 9);
        Require(world.Temperature == warm && returned.TemperatureReading == shaded,
            $"reloading should restore the separate readings, got {world.Temperature} and {returned.TemperatureReading}");
    }

    private static void CheckWinterExposureCoolsThePlayer(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CabinShadow;
        SkipClock(world, 90 * data.DaySeconds + data.HourSeconds * 5 - world.Time);
        SafeTick(world, data.HourSeconds / 4, step: .2f);
        Require(world.Temperature is { Exposure: TemperatureExposure.Cold, Trend: TemperatureTrend.Cooling, Level: < 0 } && world.Health == 100,
            $"winter exposure should move the player toward the cold end while still healthy, got {world.Temperature}");
    }

    private static void CheckTemperatureUpdatesAllocateNothing(GameData data) {
        var world = EmptyWorld(data);
        world.Add(ThingKind.Hut, CabinSite);
        SummerSunArc(world, .5f);
        var open = CabinShadow + Vector2.Right * 4;
        world.Player = open;
        bool shade = false;
        AllocationChecks.Check("tick: alternating between sun and shade", () => {
            shade = !shade;
            world.Player = shade ? CabinShadow : open;
            world.Tick(1 / 60f);
        });
    }
}
