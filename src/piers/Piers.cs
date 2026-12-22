using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Builds the Pier and shares the dry dock's unfinished hull between players and workers.</summary>
public sealed class Piers(World world) : IWalkingSurface {
    internal const string LaunchBlockedText = "Clear the slip and the launch dock.";
    private const float PlacementReach = 8, WorkReach = 1.2f;
    /// <summary>Metres from a Pier's shore anchor within which a spot can be on or beside its decks.</summary>
    private static readonly float DeckReach = PierSite.Finger.End.Y + 2;
    private readonly Dictionary<int, (int Key, string Text)> wants = new();
    public float StageSeconds => world.Data.WorkdaySeconds;

    public bool Walkable(Vector2 at) => Height(at) != null;

    public float? Height(Vector2 at) => Height(at, out _);

    float? IWalkingSurface.HeightAt(Vector2 at, out bool nearby) => Height(at, out nearby);

    internal float? Height(Vector2 at, out bool nearDeck) {
        nearDeck = false;
        foreach (var pier in world.ThingsOf(ThingKind.Pier)) {
            // Include the actor's whole stride past the end of the finger.
            if (pier.PierStage != PierStage.Open || pier.Pos.DistanceSquaredTo(at) > DeckReach * DeckReach) continue;
            nearDeck = true;
            if (PierSite.Height(pier, at) is float y) return y;
        }
        return null;
    }

    internal bool CoversTile(Vector2 at) {
        foreach (var pier in world.ThingsOf(ThingKind.Pier))
            if (pier.PierStage >= PierStage.Supplied && PierSite.CoversTile(pier, at)) return true;
        return false;
    }

    internal static bool Valid(Thing pier) =>
        Enum.IsDefined(pier.PierStage) && (!pier.BoatMarked || pier is { Kind: ThingKind.Pier, PierStage: PierStage.Open }) &&
        Enum.IsDefined(pier.BoatStage) && pier.BoatBerth is >= 0 and <= Boats.Berths &&
        pier.BoatProgress is >= 0 and <= 1 && (pier.BoatBerth == 0
            ? pier.BoatBuilder == 0 && pier.BoatStage == BoatStage.Keel && pier.BoatProgress == 0
            : pier.Kind == ThingKind.Pier && pier.PierStage == PierStage.Open);

    internal string? DismantleBlock(Thing pier) {
        if (pier.BoatBerth != 0) return "Finish the hull in the dry dock first.";
        if (world.Ferries.Busy(pier)) return "Wait for the ferry to finish its trip.";
        for (int berth = 0; berth < Boats.Berths; berth++)
            if (world.Boats.Docked(pier, berth) != null || world.Boats.Arriving(pier, berth)) return "Move the boats out of their berths first.";
        if (pier.PierStage != PierStage.Open) return null;
        foreach (var p in world.S.Players)
            if (PierSite.Height(pier, p.Pos) != null) return "Wait for everyone to step off the Pier.";
        foreach (var w in world.Workers)
            if (PierSite.Height(pier, w.Pos) != null) return "Wait for everyone to step off the Pier.";
        return null;
    }

    internal string? PlacementBlock(Vector2 at) {
        var shore = PierSite.Snap(at);
        if (shore.DistanceSquaredTo(at) > PlacementReach * PlacementReach) return "Mark the Pier at the edge of the sea.";
        if (world.Player.DistanceSquaredTo(shore) > PlacementReach * PlacementReach) return "Walk closer to the sea shore.";
        float rotation = PierSite.RotationAt(shore);
        if (!world.CanStandDry(shore + new Vector2(PierSite.Shed.X, PierSite.ApproachDepth).Rotated(rotation))) return "Leave an open approach to the Pier.";
        for (int x = -5; x <= 2; x++) {
            var bank = shore + new Vector2(x, -1.7f).Rotated(rotation);
            if (!world.CanStandDry(bank) || Terrain.Sea(bank)) return "Leave an open stretch of sea shore for the Pier.";
            for (int z = 3; z <= PierSite.Finger.End.Y + 1; z += 2) {
                var sea = shore + new Vector2(x, z).Rotated(rotation);
                if (!Terrain.Sea(sea) || Terrain.FromMountains(sea) < 1) return "Leave open water around the Pier.";
            }
        }
        foreach (var t in world.S.Things) {
            if (t.Kind == ThingKind.Pier && (Math.Abs(Terrain.Across(t.Pos - shore)) < 9 || Boats.LaunchesOverlap(shore, rotation, t)))
                return "Leave room between piers for boats to reach their docks.";
            if (!t.TakesGround || World.BuiltOver(t.Kind) || t.IsResource && t.Kind != ThingKind.Tree && t.Remaining <= 0) continue;
            if (PierSite.OverlapsSite(shore, rotation, t.Pos, t.Kind, t.Rotation))
                return "Leave room around resources and buildings.";
        }
        return null;
    }

    internal Dictionary<string, int>? Materials(Thing pier, bool hauling = false) => pier.PierStage switch {
        < PierStage.Supplied => world.Data.PierMaterials,
        PierStage.Open when pier.BoatBerth == 0 && (!hauling || pier.BoatMarked && world.Boats.OpenBerth(pier) >= 0) => world.Data.BoatMaterials,
        _ => null
    };

    public int Need(Thing pier, string item, bool hauling = false) => Materials(pier, hauling) is { } materials && materials.TryGetValue(item, out int amount)
        ? Math.Max(0, amount - pier.Inventory[item]) : 0;

    internal string Wants(Thing pier) {
        if (Materials(pier, hauling: true) is not { } materials)
            return pier.PierStage == PierStage.Open && !pier.BoatMarked ? "Nothing set to produce" : "Waiting for the next load";
        int key = (int)pier.PierStage;
        foreach (var item in materials.Keys) key = key * 101 + Need(pier, item);
        if (!wants.TryGetValue(pier.Id, out var cached) || cached.Key != key) {
            var needs = new Dictionary<string, int>();
            foreach (var item in materials.Keys)
                if (Need(pier, item) is > 0 and int need) needs[item] = need;
            wants[pier.Id] = cached = (key, needs.Count > 0 ? $"Needs {world.Goods(needs)} in output-enabled storage" : "Materials delivered");
        }
        return cached.Text;
    }

    public int Supply(Thing pier, string item, int quantity) {
        if (pier.Kind != ThingKind.Pier || quantity <= 0 || Need(pier, item) == 0) return 0;
        if (!world.Reaches(pier)) { world.Say("Walk closer to the Pier."); return 0; }
        if (world.Busy() || world.Forwarded(Verb.SupplyPier, pier.Id, item: item, count: quantity)) return 0;
        return world.S.Backpack.TransferTo(pier.Inventory, item, Math.Min(quantity, Need(pier, item)));
    }

    internal string? ConstructionBlock(Thing pier) => pier.PierStage switch {
        < PierStage.Supplied => "Deliver the Pier materials first.",
        PierStage.Supplied => world.BestTool(Mines.FittingTool) == null ? "A hammer is required to build the Pier." : null,
        _ => "The Pier is open. Build boats in the shed."
    };

    internal void Construct(Thing pier, float dt) {
        if (pier.PierStage != PierStage.Supplied) return;
        pier.Progress += dt;
        if (pier.Progress < StageSeconds) return;
        pier.PierStage = PierStage.Open; pier.Progress = 0; pier.Rounds++;
        world.Say("The Pier is open. Bring materials to the dry dock to build a boat.");
    }

    internal void Tick(Thing pier) {
        if (pier.PierStage < PierStage.Supplied && pier.Inventory.Spend(world.Data.PierMaterials)) {
            pier.PierStage = PierStage.Supplied;
            pier.Progress = 0;
            world.Say("The Pier has its materials. Use a hammer or assign a worker to build it.");
        }
    }

    public void SetBoatMark(Thing pier, bool marked) {
        if (pier.Kind != ThingKind.Pier || pier.PierStage != PierStage.Open || world.Busy() ||
            world.Forwarded(Verb.SetBoatMark, pier.Id, count: marked ? 1 : 0)) return;
        pier.BoatMarked = marked;
    }

    /// <summary>A builder taking up a new hull pays for it and claims its berth together.</summary>
    private bool TakeHull(Thing pier) {
        if (pier.BoatBerth != 0) return true;
        int berth = world.Boats.OpenBerth(pier);
        if (berth < 0 || !pier.Inventory.Spend(world.Data.BoatMaterials)) return false;
        pier.BoatBerth = berth + 1;
        return true;
    }

    public bool LaunchBlocked(Thing pier) => pier.BoatBerth != 0 && pier.BoatStage == BoatStage.Launch &&
        pier.BoatProgress >= 1 && (!world.Boats.SlipClear(pier) || world.Boats.LaunchBerth(pier) < 0);

    public string? BoatBlock(Thing pier) {
        if (pier.Kind != ThingKind.Pier || pier.PierStage != PierStage.Open) return "Finish the Pier first.";
        if (LaunchBlocked(pier)) return LaunchBlockedText;
        if (pier.BoatBuilder != 0) return "Someone is already working in the shed.";
        if (pier.BoatBerth != 0) return null;
        if (world.Boats.OpenBerth(pier) < 0) return "All three berths are taken.";
        return pier.Inventory.Has(world.Data.BoatMaterials) ? null : "Bring materials to the dry dock first.";
    }

    public void StartBoat(Thing pier) {
        if (world.Busy() || world.Sheltered != 0) return;
        if (BoatBlock(pier) is string reason) { world.Say(reason); return; }
        if (world.Player.DistanceTo(PierSite.Door(pier)) > WorkReach) { world.Say("Walk to the shed door."); return; }
        if (world.Forwarded(Verb.BuildBoat, pier.Id) || !TakeHull(pier)) return;
        pier.BoatBuilder = world.S.Actor.Id;
        world.S.Actor.PierShed = pier.Id;
        world.S.Actor.GatherTarget = 0;
        world.Player = PierSite.BuilderStand(pier);
        world.S.Actor.Warp++;
    }

    // Launch frees the slip for the next builder while this player walks clear of it.
    internal bool WalkingOut(PlayerState actor) => actor.PierShed != 0 &&
        world.Find(actor.PierShed) is Thing pier && pier.BoatBuilder != actor.Id;

    public void Leave() {
        var actor = world.S.Actor;
        if (actor.PierShed == 0 || WalkingOut(actor) || world.Forwarded(Verb.LeavePier)) return;
        Release(actor);
    }

    /// <summary>
    /// A blast destroys a Pier with everything delivered to it and the boats tied up at it.
    /// A player who left the game in its shed comes back at its door.
    /// </summary>
    internal void Destroy(Thing pier) {
        var boats = world.ThingsOf(ThingKind.Boat);
        for (int i = boats.Count - 1; i >= 0; i--) if (boats[i].Boat?.PierId == pier.Id) world.Boats.Destroy(boats[i]);
        foreach (var p in world.S.Absent.Values) if (p.PierShed == pier.Id) { p.PierShed = 0; p.Pos = PierSite.Door(pier); }
        world.Construction.Blast(pier);
    }

    internal void Release(PlayerState actor) {
        if (actor.PierShed == 0) return;
        if (world.Find(actor.PierShed) is Thing pier) {
            if (pier.BoatBuilder == actor.Id) {
                pier.BoatBuilder = 0;
                actor.Pos = PierSite.Door(pier);
            } else actor.Pos = pier.ToWorld(PierSite.OpenDeck);
        }
        actor.PierShed = 0; actor.Warp++;
    }

    internal void PlayerTick(float dt) {
        var actor = world.S.Actor;
        if (actor.PierShed == 0) return;
        if (world.Downed || world.Find(actor.PierShed) is not { Kind: ThingKind.Pier } pier) { Release(actor); return; }
        if (pier.BoatBuilder != actor.Id) {
            var deck = pier.ToWorld(PierSite.OpenDeck);
            actor.Pos = actor.Pos.MoveToward(deck, World.WorkerSpeed * dt);
            if (actor.Pos == deck) Release(actor);
            return;
        }
        actor.Pos = WorkBoat(pier, dt) ? pier.ToWorld(PierSite.PushStand(1)) : PierSite.BuilderStand(pier);
    }

    internal bool Build(Worker worker, Thing pier, float dt) {
        if (pier.PierStage == PierStage.Open) return BuildBoat(worker, pier, dt);
        if (pier.PierStage < PierStage.Supplied) { worker.Status = Wants(pier); return false; }
        switch (world.Equip(worker, Mines.FittingTool, pier, dt)) {
            case World.Kit.Busy: return true;
            case World.Kit.Lacking: return false;
        }
        worker.Status = "Building the Pier";
        if (world.Walk(worker, PierSite.Approach(pier), dt, .3f)) {
            worker.WorkState = WorkerWorkState.Hammering;
            Construct(pier, dt * worker.WorkRate);
        }
        return true;
    }

    private bool BuildBoat(Worker worker, Thing pier, float dt) {
        if (LaunchBlocked(pier) && pier.BoatBuilder == -worker.Id) {
            pier.BoatBuilder = 0;
            worker.Pos = PierSite.Door(pier);
            worker.Status = LaunchBlockedText;
            return false;
        }
        if (pier.BoatBuilder != -worker.Id) {
            if (pier.BoatBerth == 0 && !pier.BoatMarked) { worker.Status = "Nothing set to produce"; return false; }
            if (BoatBlock(pier) is string reason) { worker.Status = reason; return false; }
            worker.Status = "Walking to the Pier shed";
            if (!world.Walk(worker, PierSite.Door(pier), dt, .2f)) return true;
            if (!TakeHull(pier)) return false;
            pier.BoatBuilder = -worker.Id;
        }
        worker.Status = pier.BoatStage switch {
            BoatStage.Keel => "Fitting the keel and ribs",
            BoatStage.Planking => "Attaching the hull planks",
            _ => "Launching the boat"
        };
        worker.WorkState = WorkerWorkState.Boatbuilding;
        worker.Pos = WorkBoat(pier, dt * worker.WorkRate) ? PierSite.Door(pier) : PierSite.BuilderStand(pier);
        return true;
    }

    internal void ReleaseIdleWorkers() {
        foreach (var pier in world.ThingsOf(ThingKind.Pier)) {
            if (pier.BoatBuilder >= 0) continue;
            bool working = false;
            foreach (var w in world.Workers)
                if (w.Id == -pier.BoatBuilder && w.Assignment == pier.Id && w.WorkState == WorkerWorkState.Boatbuilding) { working = true; break; }
            if (!working) pier.BoatBuilder = 0;
        }
    }

    public static int BoatSeconds(BoatStage stage) => stage switch { BoatStage.Keel => 6, BoatStage.Planking => 8, _ => 4 };

    private bool WorkBoat(Thing pier, float dt) {
        pier.BoatProgress = Math.Min(1, pier.BoatProgress + dt / BoatSeconds(pier.BoatStage));
        if (pier.BoatProgress < 1) return false;
        if (pier.BoatStage != BoatStage.Launch) { pier.BoatStage++; pier.BoatProgress = 0; return false; }
        int berth = world.Boats.LaunchBerth(pier);
        if (berth < 0 || !world.Boats.SlipClear(pier)) return false;
        world.Boats.Launch(pier, berth);
        pier.BoatStage = BoatStage.Keel; pier.BoatProgress = 0; pier.BoatBuilder = pier.BoatBerth = 0; pier.Rounds++;
        world.Say("The boat is afloat and gliding to its dock.");
        return true;
    }
}
