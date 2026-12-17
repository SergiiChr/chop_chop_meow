using System;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

/// <summary>Checks of death: the recovery box, respawning and skipping to morning.</summary>
public static class DeathChecks {
    public static void Run(GameData data) {
        Test(CheckRecoveryBoxesStayPrivate, data);
        Test(CheckDeathLeavesRecoveryBoxAndRespawns, data);
        HumanCorpseChecks.Run(data);
        SkipToMorningChecks.Run(data);
    }

    private static void CheckRecoveryBoxesStayPrivate(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(12, 10);
        Give(world, "wood", 5);
        var tree = world.Add(ThingKind.Tree, new Vector2(13, 10), 30);
        var chest = TakeEverything(world, world.Add(ThingKind.Chest, new Vector2(20, 10)));
        var worker = AddWorker(world, new Vector2(14, 10));
        worker.Tool = "steel_axe";
        world.Assign(worker, tree);
        world.Deaths.Die();
        var box = world.Things.Last(t => t.Kind == ThingKind.Grave);
        SafeTick(world, 25);
        Require(box.Inventory["wood"] == 5 && chest.Inventory["wood"] > 0,
                "workers must store gathered goods in chests, not in the player's recovery box");

        var furnace = world.Add(ThingKind.Furnace, new Vector2(13, 13));
        world.Player = box.Pos;
        Give(world, "iron_ore", 4);
        world.Deaths.Die();
        var oreBox = world.Things.Last(t => t.Kind == ThingKind.Grave);
        world.Assign(worker, furnace);
        SafeTick(world, 15);
        Require(oreBox.Inventory["iron_ore"] == 4, "workers must not haul inputs out of a recovery box");

        SafeTick(world, data.RespawnSeconds);
        world.Player = box.Pos;
        foreach (var id in box.Inventory.Items.Keys.ToArray()) world.Transfer(box.Inventory, world.Backpack, id, 999);
        SafeTick(world, .1f);
        Require(world.Things.All(t => t.Id != box.Id), "an emptied recovery box should disappear");
    }

    private static void CheckDeathLeavesRecoveryBoxAndRespawns(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(9, 12);
        Give(world, "iron_ore", 7);
        Give(world, "berries", 3);
        world.Deaths.Die();
        Require(world.ThingsOf(ThingKind.HumanCorpse).Count == 0, "A collapse unrelated to combat must leave no combat corpse.");
        var grave = world.Things.LastOrDefault(t => t.Kind == ThingKind.Grave);
        Require(grave != null, "death should leave a recovery box");
        Require(grave.Pos == new Vector2(9, 12), "death should place the box at the death location");
        Require(grave.Inventory["iron_ore"] == 7, "death should put carried items in the box");
        Require(world.Dead, "death should mark the player dead");
        Require(world.RespawnIn == data.RespawnSeconds, "death should start the full respawn timer");
        Require(world.Backpack.Count == 0, "death should replace the emptied backpack");
        world.MovePlayer(Vector2.One);
        Require(world.Player == new Vector2(9, 12), "a collapsed player must not move before respawning");
        SafeTick(world, data.RespawnSeconds - .5f);
        Require(world.Dead && world.Player == new Vector2(9, 12), "the player must stay down for the whole respawn timer");
        SafeTick(world, 1);
        Require(!world.Dead, "the player should come back once the timer ends");
        Require(world.Player == Terrain.Spawn, "the player should respawn at the clearing");
        Require(world.Health == 100, "the player should respawn healthy");
    }
}
