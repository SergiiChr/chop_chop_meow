using System;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static SteelPipeSteps;
using static WorldSteps;

/// <summary>Checks of the lake: water from anywhere on its shore, and its shallows, where people wade but nothing is worked from.</summary>
public static class LakeChecks {
    public static void Run(GameData data) {
        Test(CheckWinterIceReachesTheBankBeforeTheCenter, data);
        Test(CheckRefreezingClosesTheRimBeforeTheCenterAndSurvivesLoading, data);
        Test(CheckSteppingAwayLeavesTheCracksBehind, data);
        Test(CheckThinIceGivesWayAndThePlayerDrowns, data);
        Test(CheckTheShallowsAndIceAFullDayOldHoldThePlayer, data);
        Test(CheckARefrozenHoleCanBreakAgainAndLeavesTheBoxOnThickIce, data);
        Test(CheckCracksSurviveLoadingAndTwoPlayersCanFallTogether, data);
        Test(CheckTheHandsBraceOnTheRimBeforeEachSlip);
        Test(CheckWalkingOnThinIceAllocatesNothing, data);
        Test(CheckEveryPartOfTheShoreFillsABottleOrQuenchesThirst, data);
        Test(CheckUnbrokenWinterIceKeepsWaterOutOfTheBottle, data);
        Test(CheckTheSameIceHoleCanBeUsedAfterLoadingUntilTheNextDawn, data);
        Test(CheckPlayersCrossSolidIceAndReturnToTheBankAtThaw, data);
        Test(CheckWorkerCollectsFromAnIceHoleAndReturnsWithWater, data);
        Test(CheckTheBankSidePumpPutsWaterIntoAPipeUnderUnbrokenIce, data);
        Test(CheckEveryoneWadesTwoMetresIntoTheLake, data);
        Test(CheckBuildingsAreWorkedFromDryGroundOnly, data);
    }

    private static void CheckWinterIceReachesTheBankBeforeTheCenter(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 90 * data.DaySeconds - world.Time - 1);
        RunUntilDawn(world);
        Require(!world.CanStand(Terrain.Lake) && world.WaterDepth(Terrain.Lake) > 0,
            "the center should still be open water when winter begins");
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Right);
        SkipClock(world, data.DaySeconds / 2);
        var edge = bank - Vector2.Right * 4;
        Require(world.CanStand(edge) && world.WaterDepth(edge) == 0 && !world.CanStand(Terrain.Lake),
            "the outer ice should support a walker while the middle is still water");
        SkipClock(world, data.DaySeconds / 2 + 1);
        Require(world.CanStand(Terrain.Lake) && world.WaterDepth(Terrain.Lake) == 0,
            "the freeze should reach the center");
    }

    private static void CheckRefreezingClosesTheRimBeforeTheCenterAndSurvivesLoading(GameData data) {
        var world = FishingRodSteps.OnWinterLake(data, out var hole, secondsToDawn: 1);
        FishingRodSteps.BreakIceOverSchool(world, hole);
        var insideRim = hole + Vector2.Left * .34f;
        Require(!world.CanStand(insideRim), "the hole must start fully open");
        RunUntilDawn(world);
        SafeTick(world, data.HourSeconds / 2);
        Require(world.CanStand(insideRim) && !world.CanStand(hole) && world.WaterDepth(hole) > 0,
            "a new rim should carry feet while water still shows at the center");
        var save = world.Serialize();
        SafeTick(world, data.HourSeconds / 2 + 1);
        Require(world.CanStand(hole), "ice should close over the center last");
        world.Deserialize(save);
        Require(world.CanStand(insideRim) && !world.CanStand(hole), "loading should restore the partial opening");
        SafeTick(world, data.HourSeconds / 2 + 1);
        Require(world.CanStand(hole), "the restored opening should finish closing");
    }

    private static void CheckSteppingAwayLeavesTheCracksBehind(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 91 * data.DaySeconds - world.Time + 10);
        world.Player = Terrain.Lake.Round();
        var crack = world.Player;
        SafeTick(world, 2);
        for (int step = 0; step < 15; step++) world.MovePlayer(Vector2.Right * .1f);
        SafeTick(world, 1.5f);
        Require(!world.Downed && world.Player.DistanceTo(crack) > 1, "moving to fresh ice should buy time");
        for (int step = 0; step < 15; step++) world.MovePlayer(Vector2.Left * .1f);
        SafeTick(world, 1.3f);
        Require(world.Downed && !world.Dead, "returning to weakened ice should break it sooner");
    }

    private static void CheckThinIceGivesWayAndThePlayerDrowns(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 91 * data.DaySeconds - world.Time + 10);
        var start = Terrain.Lake.Round();
        world.Player = start;
        Give(world, "wood", 3);
        SafeTick(world, 2.8f);
        Require(!world.Downed, "the player should have time to step off the cracking ice");
        SafeTick(world, .4f);
        Require(world.Downed && !world.Dead && !world.CanStand(start), "the ice should give way before the drowning");
        var save = world.Serialize();
        world.MovePlayer(Vector2.Right);
        SafeTick(world, 3.5f);
        Require(!world.Dead && world.Player == start, "walking must not escape the struggle");
        SafeTick(world, .6f);
        Require(world.Dead && world.Me.Drowned && world.Backpack["wood"] == 0, "the player should drown after struggling");
        var boxes = world.ThingsOf(ThingKind.Grave);
        Require(boxes.Count == 1 && boxes[0].Inventory["wood"] == 3 && world.CanStand(boxes[0].Pos)
            && !Terrain.InLake(boxes[0].Pos, -1.1f), "the pack should be a metre beyond the start of the safe shallows");
        world.Deserialize(save);
        Require(world.Downed && !world.Dead && world.Backpack["wood"] == 3, "loading should resume the struggle");
        SafeTick(world, 4);
        Require(world.Dead && world.Me.Drowned && world.ThingsOf(ThingKind.Grave).Count == 1,
            "the restored struggle should end once, leaving one recovery box");
    }

    private static void CheckTheShallowsAndIceAFullDayOldHoldThePlayer(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 90.5f * data.DaySeconds - world.Time);
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Right);
        world.Player = bank - Vector2.Right * 1.8f;
        SafeTick(world, 9);
        Require(!world.Downed && world.WaterDepth(world.Player) == 0, "a new sheet over the shallows should be safe");
        SkipClock(world, 91.5f * data.DaySeconds - world.Time);
        world.Player = bank - Vector2.Right * 4;
        SafeTick(world, 9);
        Require(!world.Downed, "the older outer ice should hold the player on the second day");
        world.Player = Terrain.Lake.Round();
        SafeTick(world, 2);
        SkipClock(world, 92 * data.DaySeconds - world.Time);
        SafeTick(world, 9);
        Require(!world.Downed, "the last patch should stop cracking as it thickens");
    }

    private static void CheckARefrozenHoleCanBreakAgainAndLeavesTheBoxOnThickIce(GameData data) {
        var world = FishingRodSteps.OnWinterLake(data, out var hole, secondsToDawn: 1);
        FishingRodSteps.BreakIceOverSchool(world, hole);
        RunUntilDawn(world);
        SafeTick(world, 36);
        world.Player = hole;
        SafeTick(world, 7.2f);
        var boxes = world.ThingsOf(ThingKind.Grave);
        Require(world.Dead && world.LakeIce.IsOpenHole(hole) && boxes.Count == 1, "the new patch should break back into open water");
        Require(boxes[0].Pos.DistanceTo(hole) is >= 1.42f and < 1.55f && world.CanStand(boxes[0].Pos),
            "the box should be a metre beyond the fragile patch on the surrounding ice");
        SafeTick(world, 31);
        world.Player = boxes[0].Pos;
        SafeTick(world, 8);
        Require(!world.Downed && world.Near(boxes[0]), "the player should be able to stand at the box and recover their gear");
    }

    private static void CheckCracksSurviveLoadingAndTwoPlayersCanFallTogether(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 91.25f * data.DaySeconds - world.Time);
        world.Player = Terrain.Lake.Round();
        SafeTick(world, 2.5f);
        var save = world.Serialize();
        SafeTick(world, 1);
        Require(world.Downed, "the first crack should have given way");
        world.Deserialize(save);
        var other = world.Arrive("second", 2);
        other.Pos = world.Player;
        SafeTick(world, .75f);
        Require(world.Downed && other.IceFall.HasValue, "both players should fall through the same saved crack");
        world.Depart(other.Id);
        SafeTick(world, 4);
        Require(world.Me.Drowned && world.Arrive("second", 3).Drowned, "disconnecting after the fall must not cancel drowning");
    }

    private static void CheckWalkingOnThinIceAllocatesNothing(GameData data) {
        var world = EmptyWorld(data);
        SkipClock(world, 91.2f * data.DaySeconds - world.Time);
        var start = Terrain.Lake.Round();
        world.Player = start;
        float step = .08f;
        AllocationChecks.Check("tick: walking on thin ice", () => {
            if (Math.Abs(world.Player.X - start.X) > 2) step = -step;
            world.MovePlayer(Vector2.Right * step);
            world.Tick(1 / 60f);
        }, warmup: 150, runs: 240);
        Require(!world.Downed, "the player should still be crossing the ice");
    }

    private static void CheckTheHandsBraceOnTheRimBeforeEachSlip() {
        foreach (float time in new[] { 1.0f, 1.2f, 1.38f, 2.25f, 2.5f, 2.64f }) {
            var (pose, drop) = IceFallView.Struggle(time);
            foreach (bool left in new[] { true, false }) {
                var hand = ArmReach.FromTrunk(pose, ArmReach.PastFist(pose, left, 0));
                float reach = new Vector2(hand.X, hand.Z).Length();
                Require(Math.Abs(hand.Y - drop - .042f) < .005f && reach is > .38f and < .46f,
                    $"the hand should press the rim at {time}s, but was {hand.Y - drop} m high at radius {reach}");
            }
        }
    }

    private static void CheckUnbrokenWinterIceKeepsWaterOutOfTheBottle(GameData data) {
        var world = EmptyWorld(data);
        var shore = Terrain.WaterPoint(Terrain.Spawn);
        var lake = world.Add(ThingKind.Water, shore, 9999);
        world.Player = shore;
        Give(world, Water.Empty, 1);
        SkipClock(world, 90 * data.DaySeconds);
        Require(world.Season == Season.Winter, "the lake should be in winter");
        Require(world.GatherBlock(lake, worker: true) == null, "existing worker lake assignments should still be accepted");
        world.Gather(lake, data.GatherSeconds);
        Require(world.Backpack[Water.Empty] == 1, "unbroken winter ice should keep water out of the bottle");
    }

    private static void CheckTheSameIceHoleCanBeUsedAfterLoadingUntilTheNextDawn(GameData data) {
        var world = EmptyWorld(data);
        var hole = Terrain.Lake.Round();
        int site = LakeIce.SiteAt(hole);
        var shore = hole + Vector2.Down;
        var lake = world.Add(ThingKind.Water, shore, 9999);
        world.Player = shore;
        Give(world, Water.Empty, 1);
        SkipClock(world, 94 * data.DaySeconds - world.Time - 2);
        world.Gather(lake, data.GatherSeconds, -(site + 1));
        Require(!world.LakeIce.IsOpenHole(hole), "bare hands should not open an ice hole");
        Give(world, "steel_pick", 1);
        world.Gather(lake, data.GatherSeconds, -(site + 1));
        Require(world.LakeIce.IsOpenHole(hole) && !world.CanStand(hole), "the pickaxe should open water without making it walkable");
        world.ResetGather();
        var save = world.Serialize();
        RunUntilDawn(world);
        Require(!world.LakeIce.IsOpenHole(hole), "dawn should freeze over the hole");
        world.Deserialize(save);
        Require(world.LakeIce.IsOpenHole(hole) && !world.LakeIce.IsOpenHole(shore), "the saved hole should reopen at its exact spot");
        world.Gather(world.Find(lake.Id)!, data.GatherSeconds, site + 1);
        Require(Vessels.Count(world.Backpack, Water.Empty, Water.Liquid, Water.Capacity) == 1, "an open ice hole should fill the bottle");
    }

    private static void CheckPlayersCrossSolidIceAndReturnToTheBankAtThaw(GameData data) {
        var world = EmptyWorld(data);
        var from = Terrain.WaterPoint(Terrain.Lake + Vector2.Down);
        world.Player = from;
        SkipClock(world, 120 * data.DaySeconds - world.Time - 2);
        for (int i = 0; i < 160; i++) world.MovePlayer(world.Player.DirectionTo(Terrain.Lake) * .1f);
        Require(world.Player.DistanceTo(Terrain.Lake) < .11f && world.WaterDepth(world.Player) == 0,
            "the player should walk out over the center of the frozen lake without wading");
        var worker = AddWorker(world, world.Player + Vector2.Right);
        var box = world.Add(ThingKind.Grave, Terrain.Lake);
        box.Inventory.Add("wood", 1);
        RunUntilDawn(world);
        Require(!world.CanStand(Terrain.Lake) && world.CanStandDry(world.Player) && world.CanStandDry(worker.Pos),
            "the thaw should return people over deep water to dry shore");
        Require(world.CanStandDry(box.Pos) && box.Inventory["wood"] == 1, "a recovery box left on the ice should reach dry shore at the thaw with its contents");
    }

    private static void CheckWorkerCollectsFromAnIceHoleAndReturnsWithWater(GameData data) {
        var world = EmptyWorld(data);
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Right);
        var hole = (bank - Vector2.Right * 4).Round();
        var lake = world.Add(ThingKind.Water, bank, 9999);
        var store = TakeEverything(world, world.Add(ThingKind.Chest, bank + Vector2.Right * 2));
        store.Inventory.Add(Water.Empty, 1);
        var worker = AddWorker(world, store.Pos);
        Give(world, Inventory.Coins, worker.Wage);
        world.Player = bank;
        world.Look();
        world.GiveGatherOrder(worker, ThingKind.Water);
        SkipClock(world, 93 * data.DaySeconds);
        Work(world, 5);
        Require(Vessels.Count(store.Inventory, Water.Empty, Water.Liquid, Water.Capacity) == 0 && worker.Bag.Count == 0,
            "a water collector should wait for an ice hole");
        world.Player = hole + Vector2.Right;
        Give(world, "steel_pick", 1);
        world.Gather(lake, data.GatherSeconds, -(LakeIce.SiteAt(hole) + 1));
        world.ResetGather();
        Work(world, 20, () => Vessels.Count(store.Inventory, Water.Empty, Water.Liquid, Water.Capacity) == 1);
        Require(Vessels.Count(store.Inventory, Water.Empty, Water.Liquid, Water.Capacity) == 1,
            $"the worker should walk to the hole and return a full bottle, but says '{worker.Status}'");
    }

    private static void CheckTheBankSidePumpPutsWaterIntoAPipeUnderUnbrokenIce(GameData data) {
        var world = EmptyWorld(data);
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Up * 25);
        var intake = Terrain.TileAt(bank + Vector2.Down * 1.1f);
        world.Player = (Vector2)intake + World.BellowsStand;
        Give(world, world.Data.Buildings[ThingKind.Pump].Cost);
        var pump = world.Construction.Build(ThingKind.Pump, intake);
        Require(pump != null, "the pump must be built from the bank with its intake in the shallows");
        LayPipe(world, intake);
        world.SteelPipes.Insulate(intake);
        SkipClock(world, 90 * data.DaySeconds);
        Require(world.Season == Season.Winter && !world.LakeIce.IsOpenHole(intake), "the pump's intake must be under ice");
        world.Pump(pump!);
        SafeTick(world, 1);
        Require(world.PipeLiquid(intake) == Water.Liquid && world.PipeReading(intake).Liters >= .49f,
            "one stroke of the hand pump should send half a liter from under the ice into the intake pipe");
    }

    private static void CheckEveryPartOfTheShoreFillsABottleOrQuenchesThirst(GameData data) {
        for (int side = 0; side < 24; side++) {
            float angle = side * MathF.Tau / 24;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var world = new World(data, false);
            var lake = world.Add(ThingKind.Water, Terrain.WaterPoint(Terrain.Spawn), 9999);
            world.Player = Terrain.WaterPoint(Terrain.Lake + direction * 30) + direction;
            Give(world, "empty_bottle", 1);
            Require(world.Near(lake) && Terrain.WaterRing(world.Player), "Every part of the lake shore must collect water.");
            world.Gather(lake, data.GatherSeconds / 2);
            Require(Vessels.Count(world.Backpack, Water.Empty, Water.Liquid, 3) == 0, "A bottle must take the whole gathering time to fill.");
            world.Gather(lake, data.GatherSeconds / 2);
            Require(Vessels.Count(world.Backpack, Water.Empty, Water.Liquid, 3) == 1 && world.Backpack.Count == 1, "Collecting must fill the existing bottle exactly once.");
            DropVessels(world, Water.Empty, Water.Liquid, Water.Capacity); SetNeeds(world, thirst: 0);
            world.Gather(lake, data.GatherSeconds / 2);
            Require(world.Thirst == 0, "Direct drinking must take as long as filling a bottle.");
            world.Gather(lake, data.GatherSeconds / 2);
            Require(Math.Abs(world.Thirst - Water.LiterThirst) <= .01 && world.Backpack.Count == 0, "Direct drinking must grant one liter and no bottle.");
        }
        Require(!Terrain.WaterRing(Terrain.Lake) && !Terrain.WaterRing(Terrain.Spawn), "The collection ring must not cover the lake center or distant ground.");
    }

    private static void CheckEveryoneWadesTwoMetresIntoTheLake(GameData data) {
        var world = EmptyWorld(data);
        foreach (float angle in new[] { 0f, 1.7f, 3.4f, 5.1f }) {
            var way = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            float shore = Terrain.Shore(angle);
            Require(world.CanStand(Terrain.Lake + way * (shore - Terrain.Wade + .1f)), $"anyone should stand in the shallows {Terrain.Wade} m in from the shore");
            Require(!world.CanStand(Terrain.Lake + way * (shore - Terrain.Wade - .1f)), $"nobody should wade further than {Terrain.Wade} m in");
        }
    }

    private static void CheckBuildingsAreWorkedFromDryGroundOnly(GameData data) {
        var world = EmptyWorld(data);
        var bank = Terrain.WaterPoint(Terrain.Lake + Vector2.Up * 25);
        var intake = (Vector2)Terrain.TileAt(bank + Vector2.Down * 1.1f);
        world.Player = intake + new Vector2(0, -3);
        Give(world, "steel_bar", 4); Give(world, "stone", 10); Give(world, "wood_parts", 4);
        // Turned along the shore, the pump's handle comes in the shallows, where people wade.
        var handle = intake + World.BellowsStand.Rotated(Mathf.Pi / 2);
        Require(world.CanStand(handle) && Terrain.InLake(handle), "a handle turned along the shore should come in the shallows");
        Require(world.Construction.PlacementBlock(ThingKind.Pump, intake, rotation: Mathf.Pi / 2) == "Turn the handle toward open ground on the bank.",
            "a pump's handle should be worked from dry ground, not the shallows");
        // A furnace on dry ground just up the bank, turned with its bellows toward the lake.
        var furnace = bank + Vector2.Up;
        world.Player = furnace + new Vector2(3, -1);
        var bellows = furnace + World.BellowsStand.Rotated(Mathf.Pi);
        Require(world.CanStand(bellows) && Terrain.InLake(bellows), "a furnace's bellows turned toward the lake should come in the shallows");
        Require(world.Construction.PlacementBlock(ThingKind.Reinforced, furnace, rotation: Mathf.Pi) == "Leave dry, open ground at the furnace's bellows.",
            "a furnace's bellows should be worked from dry ground, not the shallows");
    }
}
