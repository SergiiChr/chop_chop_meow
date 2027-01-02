using System;
using System.Linq;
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
        Test(CheckThreeHoursOfPeakSunKnockThePlayerOut, data);
        Test(CheckCollapseSettlesOntoOneSide);
        Test(CheckCollapseStopsGlassBlowing, data);
        Test(CheckALevelShotPassesOverACollapsedPlayer, data);
        Test(CheckShadeBreaksUninterruptedExposure, data);
        Test(CheckOneMoreHourOfSunKillsAfterRepeatedLoads, data);
        Test(CheckAMovingShadowRecoversACollapsedPlayer, data);
        Test(CheckTentShadeRecoversACollapsedPlayer, data);
        Test(CheckAutumnSunLetsAReturningPlayerRecover, data);
        Test(CheckTemperatureLoadsWithoutCollapseFields, data);
        Test(CheckCollapseTravelsInTheTemperatureUpdate, data);
        Test(CheckDangerousColdRecoversBesideABurningFire, data);
        Test(CheckDangerousColdRecoversInsideACabin, data);
        Test(CheckHostAndGuestKeepTheirOwnTemperatureAfterLoading, data);
        Test(CheckWinterExposureCoolsThePlayer, data);
        Test(CheckTemperatureUpdatesAllocateNothing, data);
    }

    private static void CheckCollapseSettlesOntoOneSide() {
        var rig = new ActorRig(ActorSkin.Player);
        var actor = new ActorState();
        try {
            var support = Vector3.Zero;
            for (int frame = 0; frame <= 270; frame++) {
                actor.Update(Vector2.Zero, ActorAction.FallBack, Vector2.Down, 1f / 60);
                TemperatureCollapseView.Draw(rig, actor, Vector3.Zero, frame / 60f, false);
                var root = rig.Root.Transform;
                foreach (bool left in (ReadOnlySpan<bool>)[true, false]) {
                    var (toe, heel) = rig.BootSole(left);
                    var hand = root * rig.Fist(left);
                    Require((root * toe).Y >= -.01f && (root * heel).Y >= -.01f && hand.Y >= .025f,
                        $"a collapsing player should keep boots and hands above ground at frame {frame}");
                    if (frame < 30) Require((root * heel).DistanceTo(new Vector3(left ? .09f : -.09f, 0, -.065f)) < .005f,
                        $"a boot bearing weight should stay planted at frame {frame}");
                    if (frame >= 90) Require(hand.Y < .07f, $"both hands should settle on the ground after collapse, got {hand}");
                }
                var lowerHand = root * rig.Fist(true);
                if (frame == 45) {
                    support = lowerHand;
                    Require(support.Y < .06f && (root * rig.Fist(false)).Y > .3f, "one hand should land before the other");
                }
                if (frame > 45) Require(lowerHand.DistanceTo(support) < .005f, "the lower hand should stay put as the shoulder settles");
                if (frame < 90) continue;
                var lower = root * rig.KneeJoint(true);
                var upper = root * rig.KneeJoint(false);
                Require(lower.Y is > .06f and < .1f && upper.Y > .17f && upper.X - lower.X > .12f,
                    $"the player should rest on one side with the upper knee folded forward, got {lower} and {upper}");
            }
            rig.Show(new Pose(), null, false);
            Require(rig.FaceMarks.Scale == Vector3.One && rig.FaceMarks.Position == Vector3.Zero, "the eyes should open again after collapse");
        } finally { rig.Root.Free(); }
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

    private static void CheckThreeHoursOfPeakSunKnockThePlayerOut(GameData data) {
        var world = BeforePeakSun(data, CabinShadow);
        SafeTick(world, data.HourSeconds * 2.9f, step: .25f);
        Require(!world.Downed, "the player should remain conscious until three hours of peak sun have elapsed");
        Require(world.Temperature is { SunExposure: SunExposure.DirectSun, Exposure: TemperatureExposure.Hot, Level: > .96 and < .98 },
            $"after 2.9 hours of peak sun, the player should be just below the hot end, got {world.Temperature}");
        SafeTick(world, data.HourSeconds * .1f, step: .25f);
        Require(world.Temperature is { Collapse: TemperatureCollapseCause.Heat, Level: > .9999 } && world.Health == 100 && world.Downed && !world.Dead,
            $"three hours of peak sun should knock the player unconscious without killing them, got {world.Temperature}");
        world.MovePlayer(Vector2.Right);
        world.MoveTo(CabinShadow + Vector2.Right);
        Require(world.Player == CabinShadow && world.RespawnIn == 0, "an unconscious player should stay down and keep their position");
    }

    private static void CheckCollapseStopsGlassBlowing(GameData data) {
        var world = BeforePeakSun(data, CabinShadow);
        var furnace = GlassJarSteps.GlassFurnace(world, CabinShadow - GlassBlowing.BlowStand);
        world.Player = CabinShadow;
        SafeTick(world, data.HourSeconds * 3 - 1, step: .25f);
        furnace.Burner!.Add("coal", 1);
        var neighbor = world.Arrive("bellows", 2);
        neighbor.Pos = furnace.ToWorld(World.BellowsStand);
        GlassJarSteps.TickGlassAt(world, furnace, 80, 3);
        Require(furnace.GlassBlower == world.Me.Id && furnace.Progress > 0, "the player should be blowing glass just before collapse");
        float progress = furnace.Progress;
        GlassJarSteps.TickGlassAt(world, furnace, 80, 4);
        Require(world.Temperature.Collapse == TemperatureCollapseCause.Heat, "the player should collapse in sunlight at the furnace");
        Require(furnace.GlassBlower == 0 && furnace.Progress == progress, "collapse should leave the unfinished jar waiting for a glass blower");
    }

    private static void CheckALevelShotPassesOverACollapsedPlayer(GameData data) {
        var world = BeforePeakSun(data, CabinShadow);
        SafeTick(world, data.HourSeconds * 3, step: .25f);
        Require(world.Temperature.Collapse == TemperatureCollapseCause.Heat, "the player should be lying down before the shot");
        var neighbor = world.Arrive("neighbor", 2);
        neighbor.Pos = CabinShadow - Vector2.Right * 3;
        string gun = world.As(neighbor, () => ShotgunSteps.Arm(world));
        world.As(neighbor, () => ShotgunSteps.Fire(world, gun, Vector2.Right));
        Require(world.Health == 100 && !world.Dead, "a level shot should pass above the unconscious player");
        world.As(neighbor, () => ShotgunSteps.FireAt(world, gun, CabinShadow));
        Require(world.Health < 100, "a shot aimed low should still reach the unconscious player");
    }

    private static void CheckShadeBreaksUninterruptedExposure(GameData data) {
        var open = CabinShadow + Vector2.Right * 4;
        var world = BeforePeakSun(data, open);
        world.Add(ThingKind.Hut, CabinSite);
        SafeTick(world, data.HourSeconds * 2.9f, step: .25f);
        world.Player = CabinShadow;
        world.Tick(.25f);
        Require(world.Temperature.SunExposure == SunExposure.Shade, "the brief break should be in the cabin's real shadow");
        world.Player = open;
        SafeTick(world, data.HourSeconds * .25f, step: .25f);
        Require(!world.Downed && world.Temperature.Level > .99, "a break in shade should reset the exposure even if the player is still hot");
    }

    private static void CheckOneMoreHourOfSunKillsAfterRepeatedLoads(GameData data) {
        var world = BeforePeakSun(data, CabinShadow);
        Give(world, "wood", 2);
        SafeTick(world, data.HourSeconds * 2, step: .25f);
        world.Deserialize(world.Serialize());
        SafeTick(world, data.HourSeconds * 1.5f, step: .25f);
        Require(world.Downed && !world.Dead && world.Backpack["wood"] == 2, "loading should preserve exposure and the unconscious player should keep their belongings");
        string save = world.Serialize();
        world.Tick(data.HourSeconds);
        Require(world.Dead, "the original timeline should advance to death in direct sun");
        world.Deserialize(save);
        SafeTick(world, data.HourSeconds * .49f, step: .25f);
        Require(world.Downed && !world.Dead, "just under one further hour in direct sun should leave the player alive");
        world.Deserialize(world.Serialize());
        string? notice = null;
        world.Notify = message => notice = message;
        SafeTick(world, data.HourSeconds * .02f, step: .25f);
        Require(world.Dead && world.Player == CabinShadow && world.Backpack["wood"] == 0
            && world.ThingsOf(ThingKind.Grave).Any(t => t.Inventory["wood"] == 2),
            "the remaining seconds should survive loading and death should drop belongings at the body");
        Require(notice == "You died from overheating.", "heat death should post only its cause at the top of the screen");
    }

    private static void CheckAMovingShadowRecoversACollapsedPlayer(GameData data) {
        var world = BeforePeakSun(data, MovingCabinShadow);
        world.Add(ThingKind.Hut, CabinSite);
        SafeTick(world, data.HourSeconds * 3, step: .25f);
        Require(world.Temperature is { Collapse: TemperatureCollapseCause.Heat, SunExposure: SunExposure.DirectSun },
            $"the spot beside the cabin should still be open at collapse, got {world.Temperature}");
        SafeTick(world, data.HourSeconds, step: .25f, until: () => world.Dead || world.Temperature.Recovering);
        Require(world.Player == MovingCabinShadow && world.Temperature is { Recovering: true, SunExposure: SunExposure.Shade, Trend: TemperatureTrend.Cooling },
            $"the cabin's moving shadow should reach the unconscious player before they die, got {world.Temperature} at {world.Hour:0.00}");
        SafeTick(world, data.HourSeconds * 3.1f, step: .25f, until: () => !world.Downed);
        Require(!world.Downed && world.Player == MovingCabinShadow, "the player should regain consciousness without being moved");
    }

    private static void CheckTentShadeRecoversACollapsedPlayer(GameData data) {
        var world = BeforePeakSun(data, CabinShadow);
        SafeTick(world, data.HourSeconds * 3, step: .25f);
        Require(world.Temperature is { Collapse: TemperatureCollapseCause.Heat, SunExposure: SunExposure.DirectSun },
            "the player should collapse before the Tent is pitched");
        world.Add(ThingKind.Tent, CabinShadow - new Vector2(1.5f, .5f));
        world.Tick(.25f);
        Require(world.Temperature is { Recovering: true, SunExposure: SunExposure.Shade, Trend: TemperatureTrend.Cooling },
            "the Tent's actual roof shadow should cool the player");
        SafeTick(world, data.HourSeconds * 3.1f, step: .25f, until: () => !world.Downed);
        Require(!world.Downed && world.Player == CabinShadow, "the player should wake in the Tent's shade");
    }

    private static void CheckAutumnSunLetsAReturningPlayerRecover(GameData data) {
        var world = BeforePeakSun(data, CabinShadow);
        world.Vacate();
        var guest = world.Arrive("heat-guest", 2);
        world.Arrive("heat-host", 1);
        SafeTick(world, data.HourSeconds * 3, step: .25f);
        Require(guest.TemperatureReading.Collapse == TemperatureCollapseCause.Heat, "the player should collapse in summer before leaving");
        world.Depart(guest.Id);
        SkipClock(world, (60 + .5f * data.Sunset) * data.DaySeconds - world.Time);
        var returned = world.Arrive("heat-guest", 3);
        world.Tick(.25f);
        Require(returned.TemperatureReading is { SunExposure: SunExposure.DirectSun, Recovering: true },
            "the player should still be down after rejoining and the autumn sun should let them cool");
    }

    private static void CheckTemperatureLoadsWithoutCollapseFields(GameData data) {
        var world = EmptyWorld(data);
        world.Player = CabinShadow;
        SkipClock(world, 90 * data.DaySeconds + data.HourSeconds * 5 - world.Time);
        world.Tick(data.HourSeconds / 4);
        var winter = world.Temperature;
        string save = world.Serialize();
        Require(!save.Contains("\"TemperatureCollapse\"") && !save.Contains("\"UninterruptedTemperatureExposure\"") && !save.Contains("\"TemperatureExposureAfterCollapse\""),
            "a standing player without continuous exposure should save in the format that predates collapse");
        world.Deserialize(EmptyWorld(data).Serialize());
        world.Deserialize(save);
        Require(world.Player == CabinShadow && world.Temperature == winter && !world.Downed,
            "loading a save without collapse fields should keep the player's existing temperature and position");
    }

    private static void CheckCollapseTravelsInTheTemperatureUpdate(GameData data) {
        var world = BeforePeakSun(data, CabinShadow);
        SafeTick(world, data.HourSeconds * 3.5f, step: .25f);
        var updates = new WorldUpdates();
        var entries = updates.Capture(world);
        int id = world.Me.Id;
        var player = WorldUpdates.Read<PlayerState>(entries[new EntryKey(EntryKey.Player, id)]);
        var temperature = WorldUpdates.Read<PlayerTemperature>(entries[new EntryKey(EntryKey.Temperature, id)]);
        Require(temperature == world.Temperature && temperature.Collapse == TemperatureCollapseCause.Heat,
            "the separate temperature update should tell the guest the player collapsed from heat");
        Require(player.TemperatureReading == default && player.TemperatureExposureAfterCollapse == 0,
            "the player update should carry neither the temperature reading nor the server's exposure clock");
        SafeTick(world, data.HourSeconds * .51f, step: .25f);
        Require(world.Dead, "sending updates should preserve the server's remaining exposure time");
        var deathEntries = updates.Capture(world);
        var dead = WorldUpdates.Read<PlayerState>(deathEntries[new EntryKey(EntryKey.Player, id)]);
        var afterDeath = WorldUpdates.Read<PlayerTemperature>(deathEntries[new EntryKey(EntryKey.Temperature, id)]);
        Require(dead.Health == 0 && dead.RespawnIn > 0 && dead.TemperatureReading == default && afterDeath.Collapse == TemperatureCollapseCause.None,
            "death should change the player entry and clear collapse in the separate temperature entry");
        Require(Snapshot.Same(deathEntries[new EntryKey(EntryKey.FishNets, 0)], entries[new EntryKey(EntryKey.FishNets, 0)]),
            "a temperature death should leave the separate sea nets entry unchanged");
    }

    private static void CheckDangerousColdRecoversBesideABurningFire(GameData data) {
        var world = WithDangerousCold(data);
        world.Add(ThingKind.Tent, world.Player);
        var fire = world.Add(ThingKind.Campfire, world.Player + Vector2.Right * 2);
        SafeTick(world, data.HourSeconds * .3f, step: .25f);
        Require(world.Temperature is { Collapse: TemperatureCollapseCause.Cold, Recovering: false },
            "a Tent and unlit fire should leave the player unconscious from cold");
        var neighbor = world.Arrive("fire-tender", 2);
        world.As(neighbor, () => {
            world.Player = fire.Pos + Vector2.Right;
            Give(world, "wood", 1);
            world.FuelFire(fire);
        });
        Require(fire.Burn > 0, "the neighbor should light the fire while the cold player cannot act");
        SafeTick(world, data.HourSeconds / 8, step: .25f);
        Require(world.Temperature is { Collapse: TemperatureCollapseCause.Cold, Recovering: true, Trend: TemperatureTrend.Warming },
            "a burning fire in reach should warm the unconscious player");
        SafeTick(world, data.HourSeconds, step: .25f, until: () => !world.Downed);
        Require(!world.Downed, "the player should wake once the fire warms them to comfort");
    }

    private static void CheckDangerousColdRecoversInsideACabin(GameData data) {
        var world = WithDangerousCold(data);
        var cabin = world.Add(ThingKind.Hut, CabinSite);
        Require(!world.TemperatureCollapse.TryMove(world.Me.Id, Vector2.Zero, cabin.Id), "a standing player should not be moved by rescue");
        SafeTick(world, data.HourSeconds * .3f, step: .25f);
        Require(world.Temperature.Collapse == TemperatureCollapseCause.Cold, "fixture cold should bring the player down outdoors");
        Require(world.TemperatureCollapse.TryMove(world.Me.Id, Vector2.Zero, cabin.Id), "rescue should be able to set the same player inside a cabin");
        world.Tick(.25f);
        Require(world.Sheltered == cabin.Id && world.Temperature is { Recovering: true, SunExposure: SunExposure.Sheltered },
            "a player brought inside should warm while still unconscious");
        string save = world.Serialize();
        SafeTick(world, data.HourSeconds, step: .25f, until: () => !world.Downed);
        Require(!world.Downed, "the player should wake up in the cabin");
        world.Deserialize(save);
        SafeTick(world, data.HourSeconds, step: .25f, until: () => !world.Downed);
        Require(!world.Downed && world.Sheltered == cabin.Id, "after loading, the same player should again wake up in the cabin");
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
