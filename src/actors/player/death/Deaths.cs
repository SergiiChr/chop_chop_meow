using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// How a player in <paramref name="world"/> falls and comes back: the recovery box their belongings wait in, the respawn
/// countdown, and the skip to morning for a fallen player without a cabin to wake in.
/// </summary>
public sealed class Deaths(World world) {
    private SaveState S => world.S;

    /// <summary>
    /// The acting player falls. What they carried waits in a recovery box where they fell, unless a blast tore them
    /// apart (<paramref name="blown"/>), which leaves nothing of it.
    /// </summary>
    public void Die(bool blown = false) => Die(blown ? DeathCause.Blast : DeathCause.Collapse);

    internal void Drown(PlayerState player) {
        using var acting = world.ActAs(player);
        S.Health = S.Actor.BonusHealth = 0;
        S.Actor.Drowned = true;
        Die(DeathCause.Drowning);
    }

    internal void Die(DeathCause cause, Vector2 fallAway = default, Wound wound = Wound.None, int impalingStag = 0) {
        bool throughIce = S.Actor.IceFall.HasValue;
        S.Actor.IceFall = null;
        bool blown = cause == DeathCause.Blast;
        bool combat = cause is DeathCause.FriendlyFire or DeathCause.BoarCharge or DeathCause.Deer or DeathCause.Burn or DeathCause.FallingTree;
        bool overheated = cause == DeathCause.Temperature && S.Actor.TemperatureCollapse == TemperatureCollapseCause.Heat;
        bool prone = S.Actor.Prone || S.Actor.FatalWolfBlow?.Prone == true
            || S.Actor.Shove is { Knockdown: true, Age: >= Shove.Land and < Shove.GetUp };
        S.Actor.Shove = null;
        if (combat) S.Mauled = false;
        bool aboard = S.Actor.BoatId != 0;
        if (aboard) world.Boats.FellOverboard(S.Actor);
        world.Piers.Release(S.Actor);
        world.Rescue.Release(S.Actor);
        S.Actor.SleepingAt = 0;
        TemperatureCollapse.Clear(S.Actor);
        world.FoodEffects.Clear();
        world.Release();
        // A pinned player lies on their back the way they went over, facing the wolf that leapt, so the feet point back
        // the way it came. After a mauling the box lands past the feet, so the feeding stays visible.
        var killer = S.Mauled && !world.Caves.Underground && !blown ? world.Hunters.FirstOrDefault(w => w.Pinning) : null;
        var downed = killer == null ? Vector2.Zero : S.Actor.DownedToward != Vector2.Zero ? S.Actor.DownedToward : (killer.Pos - world.Player).Normalized();
        Thing? corpse = null;
        if (!blown && (combat || S.Actor.FatalWolfBlow != null || S.Mauled)) {
            var toward = fallAway != Vector2.Zero ? fallAway
                : killer == null ? S.Actor.FatalWolfBlow?.Direction ?? Vector2.Down : -downed;
            corpse = world.CombatCorpses.Leave(S.Actor, world.Player, toward, S.Mauled ? world.Data.RespawnSeconds : 0,
                prone ? HumanCorpseStart.Prone : HumanCorpseStart.Standing, wound, impalingStag);
        }
        S.Actor.FatalWolfBlow = null;
        var pack = S.Backpack;
        if (!blown) {
            pack.CarriedBy = Inventory.Carrier.None;
            // Keep the pack with the thrown body until it lands, even if the player disconnects.
            if (corpse?.HumanCorpse is { ImpalingStag: > 0 }) corpse.Inventory = pack;
            else {
                var box = RecoveryBox(throughIce ? world.LakeIce.RecoverySpot(world.Player)
                    : wound == Wound.Crushed ? world.TreeFalls.BoxSpot(world.Player, fallAway) : world.Player + downed * 1.5f);
                box.Inventory = pack;
                box.HumanCorpseId = corpse?.Id ?? 0;
            }
        }
        int cabin = S.Sheltered;
        S.Backpack = new Inventory { Slots = 24, CarriedBy = Inventory.Carrier.Player }; S.RespawnIn = world.Data.RespawnSeconds; S.Sheltered = 0; S.Torch = 0; world.PutOutTorch();
        world.Doorways.UnlockEmpty(cabin);
        if (blown) {
            S.Actor.Blown = true; S.Mauled = false;
            S.Health = S.Actor.BonusHealth = 0;
            world.WolfMeals.Release(S.Actor.Id);
            world.Say($"{Explosives.Blown} Respawning in {world.Data.RespawnSeconds:0} seconds.");
            return;
        }
        // A wolf that pinned the player, or bit them down without a leap, eats every scrap of food it can open: not canned food.
        bool wolfKill = cause == DeathCause.Collapse
            && (S.Mauled || world.Hunters.Any(w => w.Pos.DistanceTo(world.Player) < World.LeapRange));
        if (wolfKill)
            foreach (var item in pack.Items.Keys.Where(id => world.IsFood(pack, id) && !world.Data.IsCanned(id)).ToArray())
                world.SpendContents(pack, item, pack[item]);
        const string ate = "Wolves ate food in your backpack.";
        // The wolves that hunted the player stop hunting them and look for a body to eat: they go home only once fed.
        if (corpse != null || S.Players.Contains(S.Actor)) world.WolfMeals.Release(S.Actor.Id);
        if (S.Mauled) { world.Say(ate); return; }
        if (impalingStag != 0) {
            world.Say($"The stag impales you. Your recovery box will appear beside your body. Respawning in {world.Data.RespawnSeconds:0} seconds.");
            return;
        }
        if (overheated) { world.Say("You died from overheating."); return; }
        string location = throughIce ? "on safe ground" : aboard ? "where you boarded the boat" : "where you fell";
        string causeText = cause switch {
            _ when throughIce => "You fell through the ice and drowned.",
            DeathCause.Drowning => "The boat overturned and you drowned.",
            DeathCause.Burn => "You died from burns.",
            DeathCause.FallingTree when wound == Wound.Crushed => "A falling tree crushed you.",
            DeathCause.FallingTree => "A falling tree struck you down.",
            _ => "You collapsed."
        };
        world.Say(wolfKill ? ate : $"{causeText} Your belongings are in a recovery box {location}. Respawning in {world.Data.RespawnSeconds:0} seconds.");
    }

    /// <summary>Counts down the acting player's respawn and brings them back once it runs out.</summary>
    internal void CountDown(float dt) {
        S.RespawnIn = Math.Max(0, S.RespawnIn - dt);
        if (!world.Dead) Respawn();
    }

    private void Respawn() {
        // The player wakes inside the cabin with a place left nearest to where they fell, the last one in, or in the clearing without one.
        var cabin = world.Doorways.NearestFreeCabin(world.Player);
        if (cabin != null) S.Actor.CabinEntry = S.Actor.DoorQueued = ++S.DoorArrivals;
        Caves.Leave(S.Actor);
        S.Actor.Temperature = PlayerTemperature.Comfortable;
        S.Health = 100; S.Hunger = 65; S.Thirst = 65; world.Player = cabin == null ? Terrain.Spawn : world.Doorways.Doorstep(cabin); S.Actor.Warp++; S.Mauled = false; S.Actor.DownedToward = Vector2.Zero; S.Sheltered = cabin?.Id ?? 0; world.WolfPatrols.SendHome(S.Actor.Id);
        string where = cabin == null ? "You wake in the clearing." : "You wake in the cabin.";
        world.Say(S.Actor.Blown ? where : $"{where} Recover your belongings from the box.");
        S.Actor.Blown = false;
        S.Actor.Drowned = false;
    }

    /// <summary>A recovery box for what the acting player cannot carry, on the ground they stand on: in the caves, on the cave floor there.</summary>
    internal Thing RecoveryBox(Vector2 at) {
        var box = world.Add(ThingKind.Grave, at);
        if (world.Caves.Underground) world.Caves.Rest(box);
        return box;
    }

    /// <summary>Takes away every recovery box that has been emptied.</summary>
    internal void ClearEmptyBoxes() => S.Things.RemoveAll(ThingKind.Grave, static box => box.Inventory.Count == 0);

    /// <summary>Whether the local downed player may advance this shared world to dawn.</summary>
    public bool CanSkipMorning => S.Actor.RespawnIn > 0 && !ShowingImpale && !HasCabin() && NoLivingNeighbors();

    internal bool ShowingImpale => RecentImpale is HumanCorpse body && body.ImpalePlaying(world.Time);

    internal HumanCorpse? RecentImpale {
        get {
            if (!world.Dead) return null;
            foreach (var thing in world.ThingsOf(ThingKind.HumanCorpse))
                if (thing.HumanCorpse is { ImpalingStag: > 0 } body && body.ActorId == S.Actor.Id && world.Time - body.DiedAt <= world.Data.RespawnSeconds)
                    return body;
            return null;
        }
    }

    /// <summary>Whether a cabin stands anywhere in the world, so a fallen player wakes in it rather than skipping to morning.</summary>
    internal bool HasCabin() => S.Things.Of(ThingKind.Hut).Count > 0;

    private bool NoLivingNeighbors() {
        foreach (var player in S.Players) if (player != S.Actor && player.RespawnIn <= 0) return false;
        return true;
    }

    /// <summary>Advance normal world simulation to dawn while the local player is waiting to respawn.</summary>
    public void SkipMorning() {
        if (world.Forwarded(Verb.SkipMorning) || !CanSkipMorning) return;
        world.Sleep.SkipToDawnAfterDeath();
    }
}
