using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static FriendlyFireSteps;
using static SetupSteps;
using static WorldSteps;
using static WorkerSteps;

/// <summary>Human bodies left by combat stay separate from the living players and their belongings.</summary>
public static class HumanCorpseChecks {
    public static void Run(GameData data) {
        Test(CheckCombatDeathsLeaveBodiesAndRecoveryBoxes, data);
        Test(CheckABodyExpiresOneDayAfterDeathAcrossASave, data);
    }

    private static void CheckCombatDeathsLeaveBodiesAndRecoveryBoxes(GameData data) {
        var (world, guest, _) = Hosted(data);
        world.Player = new Vector2(20, 20);
        guest.Pos = world.Player + Vector2.Right * 1.3f;
        var worker = AddWorkerOnStrike(world, world.Player + Vector2.Right * .8f);
        SetNeeds(guest, health: 2);
        worker.HealthLost = 98;
        worker.WorkState = WorkerWorkState.Resting;
        Give(world, "steel_axe");
        Give(guest, "berries", 3);
        worker.Bag.Add("wood", 2);

        world.Attack(Vector2.Right);
        world.Tick(.45f);

        var corpses = world.ThingsOf(ThingKind.HumanCorpse);
        Require(corpses.Count == 2, "A lethal chop through the player and worker must leave two bodies.");
        var player = corpses.Single(t => t.HumanCorpse?.Kind == HumanCorpseKind.Player);
        var crew = corpses.Single(t => t.HumanCorpse?.Kind == HumanCorpseKind.Worker);
        Require(player.Pos == guest.Pos && player.HumanCorpse?.Shirt == guest.Shirt && crew.Pos == worker.Pos,
            "Each body must stay where its actor died and the player's body must keep their shirt.");
        Require(player.HumanCorpse?.Start == HumanCorpseStart.Standing && crew.HumanCorpse?.Start == HumanCorpseStart.Seated,
            "The bodies' falls must begin from the victims' standing and seated poses.");
        Require(corpses.All(t => !t.TakesGround && !t.IsResource && t.Inventory.Count == 0),
            "Bodies must not block walking or building, be gatherable, or hold what the victims carried.");
        var update = new WorldUpdates().Capture(world);
        RequireReadsBackAs(update, new EntryKey(EntryKey.Thing, player.Id), player);
        RequireReadsBackAs(update, new EntryKey(EntryKey.Thing, crew.Id), crew);
        var boxes = world.ThingsOf(ThingKind.Grave);
        Require(boxes.Count == 2 && boxes.Any(t => t.Inventory["berries"] == 3 && t.HumanCorpseId == player.Id)
            && boxes.Any(t => t.Inventory["wood"] == 2 && t.HumanCorpseId == crew.Id),
            "The two recovery boxes must still carry the victims' belongings.");

        RunUntil(world, world.Time + data.RespawnSeconds + .25f);
        Require(guest.RespawnIn == 0 && guest.Pos == Terrain.Spawn && world.Workers.Count == 0
            && world.Find(player.Id) == player && world.Find(crew.Id) == crew,
            "The player must respawn and the worker must stay gone while both bodies remain where they fell.");
    }

    private static void CheckABodyExpiresOneDayAfterDeathAcrossASave(GameData data) {
        var world = EmptyWorld(data);
        world.Player = new Vector2(20, 20);
        var worker = AddWorkerOnStrike(world, world.Player + Vector2.Right * 1.1f);
        worker.HealthLost = 98;
        worker.Bag.Add("wood", 2);
        Give(world, "steel_axe");
        world.Attack(Vector2.Right);
        world.Tick(.45f);
        var corpse = world.ThingsOf(ThingKind.HumanCorpse).Single();
        float expiry = corpse.HumanCorpse!.Value.DiedAt + data.DaySeconds;

        RunUntil(world, expiry - .1f);
        Require(world.Find(corpse.Id) == corpse, "The body must still be there shortly before a full day has passed.");
        string saved = world.Serialize();
        RunUntil(world, expiry + .1f);
        Require(world.Find(corpse.Id) == null, "The body must disappear once a full day has passed.");

        world.Deserialize(saved);
        Require(world.Find(corpse.Id)?.HumanCorpse == corpse.HumanCorpse, "Loading must restore the body's pose and death time.");
        RunUntil(world, expiry + .1f);
        Require(world.Find(corpse.Id) == null && world.ThingsOf(ThingKind.Grave).Single().Inventory["wood"] == 2,
            "The saved body must expire at the original time and leave the recovery box alone.");
    }
}
