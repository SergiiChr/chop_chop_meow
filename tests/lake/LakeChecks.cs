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
        Test(CheckEveryPartOfTheShoreFillsABottleOrQuenchesThirst, data);
        Test(CheckUnbrokenWinterIceKeepsWaterOutOfTheBottle, data);
        Test(CheckTheSameIceHoleCanBeUsedAfterLoadingUntilTheNextDawn, data);
        Test(CheckPlayersCrossSolidIceAndReturnToTheBankAtThaw, data);
        Test(CheckWorkerCollectsFromAnIceHoleAndReturnsWithWater, data);
        Test(CheckTheBankSidePumpPutsWaterIntoAPipeUnderUnbrokenIce, data);
        Test(CheckEveryoneWadesTwoMetresIntoTheLake, data);
        Test(CheckBuildingsAreWorkedFromDryGroundOnly, data);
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
        SkipClock(world, 91 * data.DaySeconds - world.Time - 2);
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
        SkipClock(world, 90 * data.DaySeconds);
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
