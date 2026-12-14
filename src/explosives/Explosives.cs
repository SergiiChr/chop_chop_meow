using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Explosive charges in <paramref name="world"/>: putting one down, picking it up, lighting its fuse with a torch or with flint and steel, and
/// what its blast does to everyone and everything round it.
/// </summary>
public sealed class Explosives(World world) {
    public const string Item = "explosive_charge", Powder = "black_powder";
    /// <summary>Metres from the charge its blast reaches.</summary>
    public const float BlastRadius = 5;
    /// <summary>Seconds a lit fuse burns before the charge goes off.</summary>
    public const float FuseSeconds = 10;
    /// <summary>Seconds after a blast that a charge it reached goes off in its turn.</summary>
    private const float ChainSeconds = .15f;
    /// <summary>Seconds a blast stays in the world's list for windows to show.</summary>
    private const float ShownSeconds = 8;
    /// <summary>How many loose heaps a blasted rock or deposit leaves lying about, at most. Together they hold half of what was left in it.</summary>
    private const int Leftovers = 6;
    /// <summary>Metres from a charge within which a player squats to strike flint and steel at its fuse.</summary>
    public const float FlintReach = 1.3f;
    internal const string FuseBurning = "The fuse is burning.";
    internal const string Blown = "An explosion tore you apart. Everything you carried is gone.";

    /// <summary>Whether a save's fuses and blasts are ones the game could have left: only a charge burns a fuse, for no longer than a whole one.</summary>
    internal static bool Valid(SaveState save) {
        if (save.Blasts == null) return false;
        foreach (var thing in save.Things)
            if (thing != null && (!float.IsFinite(thing.Fuse) || thing.Fuse < 0 || thing.Fuse > FuseSeconds || thing.Fuse > 0 && thing.Kind is not (ThingKind.ExplosiveCharge or ThingKind.TunnelFuse))) return false;
        foreach (var blast in save.Blasts) {
            if (blast?.Victims == null || blast.Rocks == null || !blast.Pos.IsFinite() || !float.IsFinite(blast.Time) || blast.CaveFloor is float floor && !float.IsFinite(floor)) return false;
            if (blast.FromShotgun && (blast.InTunnelWall || blast.Victims.Count != 0 || blast.Rocks.Count != 0)) return false;
            foreach (var victim in blast.Victims) if (victim == null || !victim.Pos.IsFinite() || !Enum.IsDefined(victim.Kind)) return false;
            foreach (var rock in blast.Rocks) if (rock == null || !rock.Pos.IsFinite() || rock.CaveFloor is float level && !float.IsFinite(level)) return false;
        }
        return true;
    }

    private readonly Random rolls = new(6113);
    private readonly List<Thing> reached = new();

    public static bool IsLit(Thing charge) => charge.Fuse > 0;

    /// <summary>Puts a charge from the backpack down on open ground.</summary>
    public Thing? Place(string item, Vector2 at) {
        if (item != Item) return null;
        if (world.Construction.PlacementBlock(ThingKind.ExplosiveCharge, at, item) is string blocked) { world.Say(blocked); return null; }
        if (world.Busy() || world.Forwarded(Verb.PlaceCharge, item: item, count: world.S.Backpack.PreferredSlot, at: at)) return null;
        if ((world.MarkedSource ?? world.S.Backpack).Remove(Item, 1) == 0) return null;
        var charge = world.Add(ThingKind.ExplosiveCharge, at);
        world.Settle(charge);
        world.Play("place_building", at);
        return charge;
    }

    /// <summary>Lifts a charge whose fuse is not burning back into the backpack.</summary>
    public bool PickUp(Thing charge) {
        if (charge.Kind != ThingKind.ExplosiveCharge || world.Find(charge.Id) != charge) return false;
        if (IsLit(charge)) { world.Say(FuseBurning); return false; }
        if (!world.Near(charge)) { world.Say("Walk closer to pick up the explosive charge."); return false; }
        if (world.S.Backpack.Room(Item) == 0) { world.Say("Make room in your backpack for the explosive charge."); return false; }
        if (world.Busy() || world.Forwarded(Verb.PickUpCharge, charge.Id)) return true;
        world.S.Backpack.Add(Item, 1);
        world.S.Things.Remove(charge);
        world.Play("wood_rocks_inventory", charge.Pos);
        return true;
    }

    /// <summary>Whether the acting player is striking flint and steel at a charge's fuse.</summary>
    public bool Striking(Thing charge) => world.S.Actor.FuseKindling > 0 && world.S.Actor.FuseCharge == charge.Id;

    /// <summary>
    /// Why the acting player cannot light a charge's fuse now, or null.
    /// A burning torch in hand lights it from arm's reach, and flint and steel from right beside it.
    /// </summary>
    public string? LightBlock(Thing charge) =>
        IsLit(charge) ? FuseBurning : !(world.TorchLit ? world.Near(charge) : world.Near(charge, FlintReach)) ? "Walk closer to light the fuse." : null;

    /// <summary>
    /// Lights the fuse with the acting player's burning torch, or starts them striking flint and steel at it, which
    /// lights it as long after as a torch takes to catch. Once lit nothing stops it.
    /// </summary>
    public bool Light(Thing charge) {
        if (charge.Kind is not (ThingKind.ExplosiveCharge or ThingKind.TunnelFuse) || world.Find(charge.Id) != charge) return false;
        if (LightBlock(charge) is string refused) { world.Say(refused); return false; }
        if (world.S.Actor.FuseKindling > 0 || world.Busy() || world.Forwarded(Verb.LightFuse, charge.Id)) return true;
        if (world.TorchLit) { Catch(charge); return true; }
        world.S.Actor.FuseKindling = World.KindleSeconds;
        world.S.Actor.FuseCharge = charge.Id;
        world.PlayerActed?.Invoke(ActorAction.KindleFuse, charge.Pos);
        return true;
    }

    private void Catch(Thing charge) {
        if (charge.Kind == ThingKind.TunnelFuse) world.Tunnel.Ignite(charge);
        else charge.Fuse = FuseSeconds;
        world.Play("start_fire", charge.Pos);
    }

    /// <summary>Counts down each player's striking at a fuse, which catches if they are still beside the charge and on their feet.</summary>
    private void Strike(float dt) {
        foreach (var player in world.S.Players) {
            if (player.FuseKindling <= 0 || (player.FuseKindling -= dt) > 0) continue;
            player.FuseKindling = 0;
            using (world.ActAs(player))
                if (world.Find(player.FuseCharge) is { Kind: ThingKind.ExplosiveCharge or ThingKind.TunnelFuse } charge && LightBlock(charge) == null) Catch(charge);
        }
    }

    /// <summary>Burns every lit fuse down, sets off the charges whose fuse has run out and forgets blasts already shown.</summary>
    internal void Tick(float dt) {
        Strike(dt);
        var charges = world.ThingsOf(ThingKind.ExplosiveCharge);
        for (int i = charges.Count - 1; i >= 0; i--) {
            var charge = charges[i];
            if (!IsLit(charge)) continue;
            charge.Fuse -= dt;
            if (charge.Fuse <= 0) Explode(charge);
        }
        var blasts = world.S.Blasts;
        for (int i = blasts.Count - 1; i >= 0; i--) if (world.Time - blasts[i].Time is > ShownSeconds or < 0) blasts.RemoveAt(i);
    }

    /// <summary>Whether a place on a level of the world lies within a blast's reach, on the same level.</summary>
    private static bool Reaches(Thing charge, Vector2 at, float? floor, float extra = 0) =>
        SameLevel(charge.CaveFloor, floor) && at.DistanceSquaredTo(charge.Pos) <= (BlastRadius + extra) * (BlastRadius + extra);

    /// <summary>Whether two heights are both on the surface, or both underground within a blast's reach of each other.</summary>
    private static bool SameLevel(float? a, float? b) => a is float low && b is float high ? Math.Abs(low - high) <= BlastRadius : a == null && b == null;

    /// <summary>The explosions of the last few seconds, oldest first, which every window shows once.</summary>
    public IReadOnlyList<Blast> Recent => world.S.Blasts;

    /// <summary>Records the flash and sound of a shotgun going off in the acting player's hands.</summary>
    internal void ShotgunBlast() {
        var player = world.S.Actor;
        world.S.Blasts.Add(new Blast {
            Id = world.S.NextId++,
            X = player.Pos.X,
            Y = player.Pos.Y,
            CaveFloor = player.CaveFloor,
            Time = world.Time,
            FromShotgun = true
        });
        world.Play("explosion", player.Pos);
    }

    internal void Explode(Thing charge) {
        world.S.Things.Remove(charge);
        var blast = new Blast {
            Id = world.S.NextId++,
            X = charge.X,
            Y = charge.Y,
            CaveFloor = charge.CaveFloor,
            InTunnelWall = charge.Kind == ThingKind.TunnelSpot,
            Time = world.Time
        };
        reached.Clear();
        foreach (var thing in world.S.Things) {
            // A Pier is reached anywhere along its deck, a yard to its corners and anything else to its edge.
            bool inReach = thing.Kind == ThingKind.Pier ? charge.CaveFloor == null && PierSite.DistanceTo(thing, charge.Pos) <= BlastRadius
                : Reaches(charge, thing.Pos, thing.CaveFloor, Construction.IsZone(thing.Kind) ? World.Footprint(thing.Kind) * Mathf.Sqrt2 : World.Footprint(thing.Kind));
            if (inReach) reached.Add(thing);
        }
        BlastPeople(charge, blast);
        BlastThings(charge, blast);
        if (world.WolfPatrols.Blast(charge.Pos, charge.CaveFloor)) world.Play("rock_blast", charge.Pos);
        world.S.Blasts.Add(blast);
        world.Play("explosion", charge.Pos);
    }

    private void BlastPeople(Thing charge, Blast blast) {
        // Wolves first: a player's death sends away the wolves that were after them, torn apart or not.
        var wolves = world.S.Wolves;
        for (int i = wolves.Count - 1; i >= 0; i--) {
            if (!Reaches(charge, wolves[i].Pos, null)) continue;
            AddWolf(blast, wolves[i].Pos);
            wolves.RemoveAt(i);
        }
        var players = world.S.Players;
        for (int i = players.Count - 1; i >= 0; i--) {
            var player = players[i];
            if (player.RespawnIn > 0) continue;
            if (!Inside(player) && !Reaches(charge, player.Pos, player.CaveFloor)) continue;
            blast.Victims.Add(new BlastVictim { Kind = BlastVictimKind.Player, X = player.Pos.X, Y = player.Pos.Y, Player = player.Id });
            using (world.ActAs(player)) world.Die(blown: true);
        }
        // A den's wolf that is out after a player is torn apart where it stands.
        foreach (var player in players)
            if (player.CaveHunt is { WolfOut: true } hunt && Reaches(charge, hunt.Wolf, player.CaveFloor)) {
                AddWolf(blast, hunt.Wolf);
                player.CaveHunt = null;
            }
        var workers = world.S.Workers;
        for (int i = workers.Count - 1; i >= 0; i--) {
            var worker = workers[i];
            if (world.Ferries.Hides(worker) || !OnPier(worker.Pos, -worker.Id) && !Reaches(charge, worker.Pos, null)) continue;
            Lose(worker);
        }
        var visit = world.GeologicalSurveys.Visit;
        if (visit.Geologist is Worker geologist && (Reaches(charge, geologist.Pos, null)
            || world.Find(visit.Cabin) is Thing cabin && reached.Contains(cabin))) Lose(geologist);

        void Lose(Worker worker) {
            blast.Victims.Add(new BlastVictim { Kind = BlastVictimKind.Worker, X = worker.Pos.X, Y = worker.Pos.Y });
            world.Lose(worker);
        }
    }

    /// <summary>Whether a player is in a cabin, aboard a boat or on a Pier that the blast reaches, and so dies with it wherever in it they are.</summary>
    private bool Inside(PlayerState player) {
        var cabin = world.Find(player.Sheltered != 0 ? player.Sheltered : player.Door != Doorway.None ? player.DoorCabin : 0);
        if (cabin != null && reached.Contains(cabin)) return true;
        if (world.Find(player.BoatId) is Thing boat && (reached.Contains(boat) || world.Find(boat.Boat?.PierId ?? 0) is Thing home && reached.Contains(home))) return true;
        return world.Find(player.PierShed) is Thing shed && reached.Contains(shed) || OnPier(player.Pos, player.Id);
    }

    /// <summary>Whether someone stands on the deck of a Pier the blast reaches, or builds a boat in its shed.</summary>
    private bool OnPier(Vector2 at, int builder) {
        foreach (var thing in reached)
            if (thing.Kind == ThingKind.Pier && (thing.BoatBuilder == builder || PierSite.Height(thing, at) != null)) return true;
        return false;
    }

    private static void AddWolf(Blast blast, Vector2 at) => blast.Victims.Add(new BlastVictim { Kind = BlastVictimKind.Wolf, X = at.X, Y = at.Y });

    /// <summary>
    /// Destroys what is placed within reach with everything it holds, fells trees to stumps, breaks rocks and deposits
    /// into a few loose pieces, clears the other plants and loose things, and sets off other charges.
    /// What the diary's story needs, water, stumps and holes stay.
    /// </summary>
    private void BlastThings(Thing charge, Blast blast) {
        foreach (var thing in reached) {
            if (world.Find(thing.Id) != thing) continue;
            switch (thing.Kind) {
                case ThingKind.ExplosiveCharge:
                    thing.Fuse = IsLit(thing) ? Math.Min(thing.Fuse, ChainSeconds) : ChainSeconds;
                    break;
                case ThingKind.Water or ThingKind.Stump or ThingKind.Hole or ThingKind.LeafSpot:
                case ThingKind.Tunnel or ThingKind.TunnelSpot or ThingKind.TunnelFuse:
                case ThingKind.Mine when thing.MineExcavated > 0:
                case ThingKind.CaveDiary or ThingKind.CaveAshes or ThingKind.LostPickaxe or ThingKind.LostTorch:
                case ThingKind.HumanCorpse:
                    break;
                case ThingKind.Tree:
                    if (TreePlanting.IsYoung(thing)) { world.LeafSpots.TreeFelled(thing); world.S.Things.Remove(thing); } else world.Fell(thing, charge.Pos);
                    break;
                case ThingKind.Stone or ThingKind.Iron or ThingKind.Coal or ThingKind.Tin or ThingKind.Saltpeter:
                    Shatter(thing, blast);
                    break;
                case ThingKind.Boat:
                    world.Boats.Destroy(thing);
                    break;
                case ThingKind.Pier:
                    world.Piers.Destroy(thing);
                    break;
                default:
                    if (Diary.IsPage(thing.Kind)) break;
                    if (thing.IsResource || thing.Kind is ThingKind.Grave or ThingKind.WolfCorpse) world.S.Things.Remove(thing);
                    else world.Construction.Blast(thing);
                    break;
            }
        }
        if (charge.CaveFloor != null) return;
        // Paths and pipes lie on tiles, not among the things.
        var middle = Terrain.TileAt(charge.Pos);
        int span = Mathf.CeilToInt(BlastRadius);
        for (int y = middle.Y - span; y <= middle.Y + span; y++)
            for (int x = middle.X - span; x <= middle.X + span; x++) {
                var tile = new Vector2I(x, y);
                if (!Terrain.OnMap(tile) || !Reaches(charge, tile, null)) continue;
                world.GravelPaths.Destroy(tile);
                world.SteelPipes.Remove(tile);
            }
    }

    /// <summary>A spot within two metres of a rock where a loose heap can lie and be reached, or the rock's own spot when eight tries find none.</summary>
    private Vector2 LooseSpot(Thing rock, out float? floor) {
        floor = rock.CaveFloor;
        for (int tries = 0; tries < 8; tries++) {
            var at = rock.Pos + Vector2.FromAngle((float)rolls.NextDouble() * Mathf.Tau) * (.6f + (float)rolls.NextDouble() * 1.6f);
            if (rock.CaveFloor is not float level) { if (world.CanStand(at)) return at; } else if (ValleyCaves.Map.Stand(at, level, out var spot)) { floor = spot.Floor; return at; }
        }
        // A saltpeter deposit sits in its wall, where nothing loose can lie: its leftovers fall to the floor in front of it.
        return rock.Kind == ThingKind.Saltpeter ? InFront(rock) : rock.Pos;
    }

    /// <summary>The cave floor in front of a saltpeter deposit's wall.</summary>
    private static Vector2 InFront(Thing saltpeter) => saltpeter.Pos - Vector2.FromAngle(saltpeter.Rotation) * Saltpeter.StandOff;

    /// <summary>
    /// Breaks a rock or a deposit: nothing is left to mine, and half of what it held lies about in loose heaps to pick up.
    /// Every window rolls rubble from it, but for the far exit's deposit, whose own stones fall.
    /// </summary>
    private void Shatter(Thing rock, Blast blast) {
        if (rock.Remaining <= 0) return;
        if (!CaveBlockage.Is(rock)) {
            // A saltpeter deposit sits in its wall: its rubble rolls from the floor in front of it.
            var from = rock.Kind == ThingKind.Saltpeter ? InFront(rock) : rock.Pos;
            blast.Rocks.Add(new BlastRock { X = from.X, Y = from.Y, CaveFloor = rock.CaveFloor });
        }
        int left = (rock.Remaining + 1) / 2, heaps = Math.Min(Leftovers, left);
        rock.Remaining = 0;
        if (CaveBlockage.Is(rock)) rock.Progress = world.Time;
        var loose = rock.Kind switch {
            ThingKind.Iron => ThingKind.IronChip,
            ThingKind.Coal => ThingKind.LooseCoal,
            ThingKind.Tin => ThingKind.TinChip,
            ThingKind.Saltpeter => ThingKind.LooseSaltpeter,
            _ => ThingKind.LooseStone,
        };
        for (int i = 0; i < heaps; i++) {
            // Each heap takes an even share of what is left to lay, so the last takes the rest.
            int share = left / (heaps - i);
            var at = LooseSpot(rock, out float? floor);
            var heap = world.Add(loose, at, share);
            heap.CaveFloor = floor;
            left -= share;
        }
    }
}
