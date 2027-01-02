using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Marks passages at cliffs, fits their portals and works their faces.
/// </summary>
public sealed class Mines {
    /// <summary>Runs on the host after the first layer is excavated or cleared in a section.</summary>
    internal event Action<Thing, MineSection, Worker?>? SectionOpened;
    internal const string DiggingTool = "pickaxe", ClearingTool = "shovel", FittingTool = "hammer";
    /// <summary>How far from a cliff a mine plan still snaps to it.</summary>
    private const float Reach = 10;
    private const float DepositReach = 1.35f, DepositArrival = .18f;
    private const float PlayerFittingReach = .24f;
    // From the usual spot on the centreline, try the ore's side of the passage and either side of the obstruction.
    private static readonly Vector2[] DepositStances = [Vector2.Zero, new(0, .68f), new(-.62f, .68f), new(.45f, .68f), new(-.62f, 0), new(.45f, 0)];
    // Mines already reported full with nowhere to take the output, so the message shows once per stoppage.
    private readonly HashSet<int> fullReported = new();
    // The waiting status names what the site lacks; it is rebuilt only when that changes.
    private readonly Dictionary<int, (int Key, string Text)> wants = new();
    /// <summary>The materials a marked site takes before its frame goes in, as messages name them.</summary>
    private readonly string materials;
    private readonly World world;
    internal MineCaveIns CaveIns { get; }
    internal MineSteelSupports Steel { get; }

    public Mines(World world) {
        this.world = world;
        materials = world.Goods(world.Data.Mine.Materials);
        CaveIns = new MineCaveIns(world);
        Steel = new MineSteelSupports(world);
        SectionOpened += CaveIns.SectionOpened;
    }

    /// <summary>
    /// The outcrop's half width at depths behind a mine's spot, from the rock face back into the mountain, narrowing
    /// evenly between them; the rock drawn and the rock that blocks walking both follow it.
    /// </summary>
    internal static readonly (float Depth, float HalfWidth)[] OutcropWidths = { (-MinePassage.MouthOffset, 2.55f), (-4.2f, 2.8f), (-6, 3.35f), (-32, 4.6f) };

    /// <summary>Whether a point lies within a cliff's outcrop of solid rock; the tunnel approach at depth -1.4 stays open.</summary>
    public static bool InOutcrop(Vector2 p, float margin = 0) {
        foreach (var c in Cliff.All) if (OutcropCovers(p - c.MineSpot, c.Face, margin)) return true;
        return false;
    }
    /// <summary>Whether a point <paramref name="offset"/> from a mine's spot lies within its outcrop, which faces <paramref name="face"/>.</summary>
    internal static bool OutcropCovers(Vector2 offset, Vector2 face, float margin) {
        float depth = offset.Dot(face);
        // The margin reaches twice as far out in front, so scattered trees and rocks stay clear of the mine approach.
        if (depth > -MinePassage.MouthOffset + margin * 2 || depth < OutcropWidths[^1].Depth - margin) return false;
        float across = Math.Abs(offset.Dot(new Vector2(-face.Y, face.X)));
        float width = OutcropWidths[^1].HalfWidth;
        for (int i = 1; i < OutcropWidths.Length; i++) {
            if (depth < OutcropWidths[i].Depth) continue;
            var ((near, nearWidth), (far, farWidth)) = (OutcropWidths[i - 1], OutcropWidths[i]);
            width = nearWidth + (depth - near) * (farWidth - nearWidth) / (far - near);
            break;
        }
        return across < width + margin;
    }

    /// <summary>The marked passage containing a point on the valley map.</summary>
    public MinePassage? PassageAt(Vector2 point) {
        foreach (var mine in world.ThingsOf(ThingKind.Mine)) {
            if (mine.Pos.DistanceSquaredTo(point) > MinePassage.SearchRadius * MinePassage.SearchRadius) continue;
            var passage = new MinePassage(mine);
            if (passage.Contains(point)) return passage;
        }
        return null;
    }

    /// <summary>Where a builder fits the portal and supplies are collected.</summary>
    public static Vector2 Door(Thing mine) => new MinePassage(mine).Door;
    public static Vector2 WorkSpot(Thing mine, Vector2 from) => mine.MineStage == MineStage.Open ? new MinePassage(mine).StrikeFrom(from) : Door(mine);
    public static Vector2 Facing(Thing mine, Vector2 from) => mine.MineStage == MineStage.Open ? new MinePassage(mine).StrikeFrom(from) : new MinePassage(mine).Mouth;
    internal string Task(Thing mine) => mine.MineStage != MineStage.Open ? "fit the mine frame"
        : mine.MineRubble > 0 ? "clear mine rubble" : "excavate the mine";

    /// <summary>Whether a plan placed at <paramref name="p"/> is close enough to a cliff to go to its mine spot.</summary>
    private static bool NearSite(Cliff cliff, Vector2 p) => cliff.DistanceTo(p) <= Reach || p.DistanceTo(cliff.MineSpot) <= 2.5f;
    /// <summary>Where a plan placed at <paramref name="p"/> goes: a mine near a cliff snaps to that cliff's spot.</summary>
    internal static Vector2 Snap(Vector2 p) => Cliff.Nearest(p) is var c && NearSite(c, p) ? c.MineSpot : p;
    public static string Ore(Thing mine) => World.ResourceItem(Cliff.Nearest(mine.Pos).Ore);
    public static string Name(Thing mine) => Cliff.Nearest(mine.Pos).Ore switch { ThingKind.Iron => "iron mine", ThingKind.Coal => "coal mine", ThingKind.Tin => "tin mine", var ore => $"{ore.Id()} mine" };

    internal MinePassage? DepositPassage(Thing deposit) {
        if (world.Find(deposit.MineDepositOf) is not { Kind: ThingKind.Mine, MineStage: MineStage.Open } mine) return null;
        var passage = new MinePassage(mine);
        return passage.Contains(deposit.Pos) ? passage : null;
    }

    /// <summary>Walks a gatherer to clear ground within pickaxe reach in the deposit's own passage.</summary>
    internal bool ApproachDeposit(Thing deposit, MinePassage passage, Worker worker, float dt) {
        if (passage.Contains(worker.Pos) && worker.Pos.DistanceSquaredTo(deposit.Pos) <= DepositReach * DepositReach
            && world.CanStand(worker.Pos)) return true;
        var stand = passage.DepositStand(deposit.Pos, worker.Pos);
        if (stand == passage.Door) {
            world.Walk(worker, stand, dt, DepositArrival, exact: true);
            return false;
        }
        float side = Math.Sign(passage.Across(deposit.Pos));
        const float stanceReach = DepositReach - DepositArrival;
        foreach (var offset in DepositStances) {
            var stance = stand + passage.Inward * offset.X + passage.Right * (offset.Y * side);
            if (!passage.Contains(stance) || stance.DistanceSquaredTo(deposit.Pos) > stanceReach * stanceReach || !world.CanStand(stance)) continue;
            world.Walk(worker, stance, dt, DepositArrival, exact: true);
            return false;
        }
        worker.Status = World.BlockedPath;
        worker.WorkState = WorkerWorkState.Blocked;
        return false;
    }

    internal bool HasExposedOre(Thing mine) {
        var passage = new MinePassage(mine);
        if (HasExposedOre(mine.Id, passage, passage.Cliff.Ore)) return true;
        return passage.Cliff.DeepOre is ThingKind deepOre && HasExposedOre(mine.Id, passage, deepOre);
    }

    private bool HasExposedOre(int mineId, MinePassage passage, ThingKind ore) {
        foreach (var deposit in world.ThingsOf(ore))
            if (deposit.MineDepositOf == mineId && deposit.Remaining > 0 && passage.Contains(deposit.Pos)) return true;
        return false;
    }

    public float StageSeconds => world.Data.Mine.StageWorkdays * world.Data.WorkdaySeconds;
    /// <summary>Materials the site still needs before its frame can go in.</summary>
    private Dictionary<string, int> Needs(Thing mine) {
        var needs = new Dictionary<string, int>();
        foreach (var item in world.Data.Mine.Materials.Keys) if (Need(mine, item) is > 0 and int need) needs[item] = need;
        return needs;
    }
    /// <summary>How much more of one material the site needs, counted without building <see cref="Needs"/>.</summary>
    public int Need(Thing mine, string item) => mine.Kind != ThingKind.Mine ? 0 : mine.MineStage switch {
        MineStage.Marked when world.Data.Mine.Materials.TryGetValue(item, out int wanted) => Math.Max(0, wanted - mine.Inventory[item]),
        MineStage.Open when item == MineSupports.Timber && !Finished(mine) => MineSupports.StockRoom(mine),
        _ => 0
    };
    /// <summary>What a marked site waiting for its materials says it lacks.</summary>
    internal string Wants(Thing mine) {
        int key = 17;
        foreach (var item in world.Data.Mine.Materials.Keys) key = key * 31 + Need(mine, item);
        if (!wants.TryGetValue(mine.Id, out var cached) || cached.Key != key) wants[mine.Id] = cached = (key, $"Needs {world.Goods(Needs(mine))} in output-enabled storage");
        return cached.Text;
    }

    /// <summary>Mining stops when the stone output holds a full stack.</summary>
    private static bool Full(Thing mine) => mine.Output is Inventory output && output["stone"] >= output.StackSize;
    /// <summary>Whether this worker is mining at the given face.</summary>
    internal static bool AtWork(Worker worker, Thing mine) =>
        worker.Assignment == mine.Id && worker.WorkState == WorkerWorkState.Digging;

    /// <summary>Whether an open mine works an ore, as the end goal wants.</summary>
    public bool Working(ThingKind ore) {
        foreach (var t in world.S.Things.Of(ThingKind.Mine)) if (t.MineStage == MineStage.Open && Cliff.Nearest(t.Pos).Ore == ore) return true;
        return false;
    }

    /// <summary>Why a mine cannot be marked at <paramref name="p"/>: no cliff near, one there already or too far to walk.</summary>
    internal string? Block(Vector2 p) {
        var cliff = Cliff.Nearest(p);
        if (!NearSite(cliff, p)) return "Mark a mine at the foot of an ore cliff.";
        foreach (var t in world.S.Things.Of(ThingKind.Mine)) if (t.Pos.DistanceTo(cliff.MineSpot) < .1f) return "This cliff already has a mine.";
        if (world.Player.DistanceTo(cliff.MineSpot) > 8) return "Walk closer to the cliff.";
        var passage = new MinePassage(cliff, MinePassage.StarterLength);
        return world.CanStand(passage.Door) && world.CanStand(passage.At(-.04f)) ? null : "Clear the mine entrance.";
    }

    /// <summary>Whether a building's footprint leaves room to walk from the doorway through the mouth.</summary>
    internal bool ClearsEntrance(ThingKind kind, Vector2 point) {
        if (!World.WalkBlockers.Contains(kind)) return true;
        float clearance = World.Footprint(kind) + .25f;
        foreach (var mine in world.ThingsOf(ThingKind.Mine)) {
            var passage = new MinePassage(mine);
            var closest = passage.At(Math.Clamp(passage.Depth(point), MinePassage.DoorDepth, 0));
            if (point.DistanceSquaredTo(closest) < clearance * clearance) return false;
        }
        return true;
    }

    internal static bool Valid(Thing thing, int day) => Enum.IsDefined(thing.MineStage)
        && thing.MineExcavated is >= 0 and <= MinePassage.ExcavationLimit
        && (thing.MineExcavated == 0 || thing is { Kind: ThingKind.Mine, MineStage: MineStage.Open })
        && MineCaveIns.Valid(thing, day) && MineSupports.Valid(thing);

    internal static bool Finished(Thing mine) => mine.MineRubble == 0 && mine.MineExcavated >= MinePassage.ExcavationLimit;

    /// <summary>Hands the site up to <paramref name="quantity"/> of one material from the backpack, no more than it still needs.</summary>
    public int Supply(Thing mine, string item, int quantity) {
        if (!world.Reaches(mine)) { world.Say("Walk closer to the mine."); return 0; }
        int needed = Need(mine, item);
        if (needed == 0) {
            world.Say(mine.MineStage == MineStage.Open ? "Supply has no room for that."
                : Needs(mine) is { Count: > 0 } needs ? $"The mine still needs {world.Goods(needs)}." : "The mine needs nothing now.");
            return 0;
        }
        if (world.Busy() || world.Forwarded(Verb.SupplyMine, mine.Id, item: item, count: quantity)) return 0;
        return world.S.Backpack.TransferTo(mine.Inventory, item, Math.Min(quantity, needed));
    }

    public void SetSafety(Thing mine, MineSafety safety) {
        if (mine is not { Kind: ThingKind.Mine, MineStage: MineStage.Open } || !Enum.IsDefined(safety)) return;
        if (!world.Reaches(mine) && !(world.Reaches(world.Player) && new MinePassage(mine).Contains(world.Player))) {
            world.Say("Walk closer to the mine.");
            return;
        }
        if (world.Busy() || world.Forwarded(Verb.SetMineSafety, mine.Id, count: (int)safety)) return;
        mine.MineSafety = safety;
        if (safety != MineSafety.WorkSafely) RecordUnsafePresence(mine);
    }

    internal void RecordUnsafePresence() {
        foreach (var mine in world.ThingsOf(ThingKind.Mine))
            if (mine.MineSafety != MineSafety.WorkSafely) RecordUnsafePresence(mine);
    }

    private void RecordUnsafePresence(Thing mine) {
        var passage = new MinePassage(mine);
        foreach (var worker in world.Workers)
            if (!worker.UnsafeMineWage && passage.Contains(worker.Pos) && !world.Ferries.Hides(worker)) worker.UnsafeMineWage = true;
    }

    internal string? SupportBlock(Thing mine) {
        int depth = MineSupports.NeededAt(mine);
        if (depth == 0) return null;
        if (MineSupports.NeedsSteelAt(mine, depth)) return Steel.Status(mine);
        if (TimberFitter(mine, depth) != null) return MineSupports.PlayerFitting;
        return mine.Inventory.Free(MineSupports.Timber) > 0 || Carrier(mine) != null ? MineSupports.Fitting : MineSupports.NeedsTimber;
    }

    /// <summary>The exposed support point under the pointer in the mine the player is in.</summary>
    internal MineSupports.Site? SupportAt(Vector2 point) {
        if (world.Caves.Underground) return null;
        foreach (var mine in world.ThingsOf(ThingKind.Mine)) {
            if (mine.MineStage != MineStage.Open || mine.Pos.DistanceSquaredTo(world.Player) > MinePassage.SearchRadius * MinePassage.SearchRadius) continue;
            var passage = new MinePassage(mine);
            if (!passage.Contains(world.Player)) continue;
            float pointedDepth = passage.Depth(point) + MineSupports.FrameSetback;
            int depth = (int)MathF.Round(pointedDepth / MineSupports.Interval) * MineSupports.Interval;
            if (depth >= MineSupports.Interval && depth <= MineSupports.LastSupport && depth <= passage.OpenLength &&
                Math.Abs(pointedDepth - depth) <= 1 && Math.Abs(passage.Across(point)) <= MinePassage.HalfWidth)
                return new(mine, passage, depth);
            return null;
        }
        return null;
    }

    internal Vector2 TimberStand(MineSupports.Site site) {
        float depth = site.Depth - .60f;
        var stand = site.Passage.At(depth, .90f);
        if (world.CanStand(stand)) return stand;
        stand = site.Passage.At(depth, -.90f);
        return world.CanStand(stand) ? stand : site.Passage.At(site.Depth - MinePassage.StandBack);
    }

    internal string? TimberPlacementBlock(MineSupports.Site site) {
        if (MineSupports.HasTimber(site.Mine, site.Depth)) return "There is already a timber support here.";
        if (MineSupports.HasSteel(site.Mine, site.Depth)) return "There is already a steel support here.";
        if (!MineSupports.TimberAllowed(site.Mine, site.Depth)) return MineSupports.NeedsSteel;
        if (world.S.Actor.TimberFitting != null || TimberFitter(site.Mine, site.Depth) != null) return MineSupports.PlayerFitting;
        if (MineSupports.NeededAt(site.Mine) == site.Depth && Carrier(site.Mine) is { WorkState: WorkerWorkState.Hammering })
            return "A worker is fitting this timber support.";
        return world.Construction.TooFar(site.Position) ?? world.Construction.Unaffordable(ThingKind.TimberSupport);
    }

    private PlayerState? TimberFitter(Thing mine, int depth) {
        foreach (var p in world.Players)
            if (p.TimberFitting is { } fit && fit.MineId == mine.Id && fit.Depth == depth) return p;
        return null;
    }

    internal void BeginTimberFitting(MineSupports.Site site) {
        if (!AtTimberStand(site, world.Player)) { world.Say("Walk up to the timber support point."); return; }
        world.ResetGather();
        world.S.Actor.TimberFitting = new(site.Mine.Id, site.Depth, 0);
    }

    internal MineSupports.Site? FittingSite(PlayerState player) {
        if (player.TimberFitting is not { Valid: true } fit || player.CaveFloor != null ||
            world.Find(fit.MineId) is not { Kind: ThingKind.Mine, MineStage: MineStage.Open } mine ||
            (MineSupports.HasTimber(mine, fit.Depth) || MineSupports.HasSteel(mine, fit.Depth)) || !MineSupports.TimberAllowed(mine, fit.Depth)) return null;
        var passage = new MinePassage(mine);
        return fit.Depth <= passage.OpenLength && passage.Contains(player.Pos) ? new(mine, passage, fit.Depth) : null;
    }

    private bool AtTimberStand(MineSupports.Site site, Vector2 position) =>
        position.DistanceSquaredTo(TimberStand(site)) <= PlayerFittingReach * PlayerFittingReach;

    internal void TickPlayerFitting(float dt) {
        var player = world.S.Actor;
        if (player.TimberFitting is not { } fit) return;
        var cost = world.Data.Buildings[ThingKind.TimberSupport].Cost;
        if (world.Occupied || world.Sheltered != 0 || player.IceFall.HasValue || player.GatherTarget != 0 ||
            player.SurfaceCrossing.Crossing != null || FittingSite(player) is not MineSupports.Site site ||
            TimberFitter(site.Mine, fit.Depth) != player || !AtTimberStand(site, player.Pos) || !player.Backpack.Has(cost)) {
            player.TimberFitting = null;
            return;
        }
        float seconds = fit.Seconds + dt;
        if (seconds < MineSupports.FittingSeconds) {
            player.TimberFitting = fit with { Seconds = seconds };
            return;
        }
        player.TimberFitting = null;
        if (player.Backpack.Spend(cost)) FitTimber(site.Mine, fit.Depth);
    }

    private void FitTimber(Thing mine, int depth) {
        mine.MineTimberSupports |= MineSupports.Bit(depth);
        mine.Rounds++;
        world.Play("place_building", new MinePassage(mine).At(depth - MineSupports.FrameSetback));
    }

    private Worker? Carrier(Thing mine) {
        foreach (var worker in world.Workers)
            if (worker.MineSupportFor == mine.Id && worker.Passage == Passage.None && !worker.OnMedicalLeave && worker.WageDebt <= 0
                && worker.Bag.Free(MineSupports.Timber) > 0 && World.HasDuty(worker, mine.Id, JobKind.Mine)) return worker;
        return null;
    }

    private bool FetchSupport(Worker worker, Thing mine, float dt) {
        if (mine.Inventory.Free(MineSupports.Timber) == 0 || Carrier(mine) != null) return false;
        var passage = new MinePassage(mine);
        worker.Status = "Fetching a timber support from Supply";
        if (!world.Walk(worker, passage.Door, dt, .15f, exact: true)) return true;
        if (mine.Inventory.TransferTo(worker.Bag, MineSupports.Timber, 1, true) > 0) {
            worker.MineSupportFor = mine.Id;
            worker.Timer = 0;
        }
        return true;
    }

    internal bool CarrySupport(Worker worker, float dt) {
        if (world.Find(worker.MineSupportFor) is not Thing mine || !World.HasDuty(worker, mine.Id, JobKind.Mine) ||
            MineSupports.NeededAt(mine) is not (> 0 and int depth) || MineSupports.NeedsSteelAt(mine, depth) || worker.Bag[MineSupports.Timber] == 0) {
            worker.MineSupportFor = 0;
            worker.Timer = 0;
            return false;
        }
        worker.Status = "Carrying a timber support to the mine face";
        if (TimberFitter(mine, depth) != null) {
            worker.Status = MineSupports.PlayerFitting;
            worker.Timer = 0;
            return true;
        }
        var passage = new MinePassage(mine);
        if (passage.Depth(worker.Pos) < 0 && Math.Abs(passage.Across(worker.Pos)) > .35f &&
            !world.Walk(worker, passage.Door, dt, .15f, exact: true)) return true;
        var stand = TimberStand(new(mine, passage, depth));
        if (!world.Walk(worker, stand, dt, .14f, exact: true)) { worker.Timer = 0; return true; }
        worker.WorkState = WorkerWorkState.Hammering;
        worker.Status = "Fitting a timber support";
        worker.Timer = Math.Min(MineSupports.FittingSeconds, worker.Timer + dt);
        if (worker.Timer < MineSupports.FittingSeconds) return true;
        if (worker.Bag.Remove(MineSupports.Timber, 1) == 0) return true;
        worker.MineSupportFor = 0;
        worker.Timer = 0;
        worker.WorkState = WorkerWorkState.Idle;
        FitTimber(mine, depth);
        return true;
    }

    /// <summary>Why the player cannot work on a mine now.</summary>
    internal string? WorkBlock(Thing mine) => mine.MineStage switch {
        MineStage.Marked => world.Phrase("Deliver ", materials, " first."),
        MineStage.Supplied => world.BestTool(FittingTool) == null ? "A hammer is required to fit the frame." : null,
        MineStage.Open when mine.MineRubble > 0 => FaceBlock(mine) ?? (world.BestTool(ClearingTool) == null ? "A shovel is required to clear the mine rubble." : null),
        _ => FaceBlock(mine) ?? (world.BestTool(DiggingTool) == null ? "A pickaxe is required to excavate the mine." : null)
    };

    /// <summary>Why the shared rock face cannot advance.</summary>
    private string? FaceBlock(Thing mine) => Finished(mine) ? "The passage is fully excavated."
        : mine.MineRubble == 0 && Full(mine) ? "Empty the stone output to keep excavating." : SupportBlock(mine);

    /// <summary>Player and worker strikes spend the same progress at the face.</summary>
    internal void Work(Thing mine, float dt) {
        if (mine.MineStage == MineStage.Open) {
            var passage = new MinePassage(mine);
            if (passage.AtFace(world.Player)) AdvanceFace(mine, dt);
        } else FitFrame(mine, dt);
    }

    private void AdvanceFace(Thing mine, float dt, Worker? miner = null) {
        if (FaceBlock(mine) != null) return;
        mine.Progress += dt;
        if (mine.Progress < world.Data.Mine.Seconds) return;
        mine.Progress = 0;
        float previousLength = MinePassage.Length(mine);
        if (mine.MineRubble > 0) mine.MineRubble--;
        else {
            mine.MineExcavated++;
            mine.Output!.Add("stone", 1);
            MineOre.Expose(world, mine);
            world.Got("stone");
        }
        mine.Rounds++;
        if (MinePassage.Length(mine) == MineSupports.TimberLimit && !world.Schematics.MetalworkingRevealed)
            world.Schematics.ReachTimberLimit();
        int section = (int)previousLength;
        if (section >= MineSupports.Interval && previousLength == section && section % MineSupports.Interval == 0)
            SectionOpened?.Invoke(mine, new(section, MineSupports.CollapseChance(mine, section)), miner);
    }

    private void FitFrame(Thing mine, float dt) {
        mine.Progress += dt;
        if (mine.Progress < StageSeconds) return;
        mine.MineStage = MineStage.Open; mine.Progress = 0; mine.Rounds++;
        world.DropJob(mine, JobKind.Build);
        world.Say($"The {Name(mine)} is open. Excavate the rock face to expose ore deposits.");
    }

    /// <summary>Reveals the goal from the depth already reached in a loaded settlement.</summary>
    internal void RestoreTimberLimit() {
        if (world.Schematics.MetalworkingRevealed) return;
        foreach (var mine in world.ThingsOf(ThingKind.Mine)) {
            if (mine.MineStage != MineStage.Open || MinePassage.ExcavatedLength(mine) < MineSupports.TimberLimit) continue;
            world.Schematics.ReachTimberLimit();
            return;
        }
    }

    internal void Tick(Thing mine) {
        if (mine.MineStage != MineStage.Marked || !mine.Inventory.Spend(world.Data.Mine.Materials)) return;
        mine.MineStage = MineStage.Supplied;
        world.Say($"The {Name(mine)} has its {materials}. You or a worker with a hammer can fit the frame.");
    }

    internal bool Build(Worker w, Thing mine, float dt) {
        if (mine.MineStage != MineStage.Supplied) { w.Status = mine.MineStage == MineStage.Marked ? Wants(mine) : "The mine is open"; return false; }
        switch (world.Equip(w, FittingTool, mine, dt)) {
            case World.Kit.Busy: return true;
            case World.Kit.Lacking: return false;
        }
        w.Status = "Fitting the mine frame";
        if (!world.Walk(w, Door(mine), dt, .5f)) return true;
        w.WorkState = WorkerWorkState.Hammering;
        FitFrame(mine, dt * w.WorkRate);
        return true;
    }

    /// <summary>A miner walks to the active face, and brings a full load back out to storage.</summary>
    internal bool Mine(Worker w, Thing mine, float dt) {
        if (mine.MineStage != MineStage.Open) { w.Status = "Waiting for the frame to be fitted"; return false; }
        var passage = new MinePassage(mine);
        var output = mine.Output!;
        bool clearing = mine.MineRubble > 0;
        bool hauling = !clearing && (Full(mine) || Finished(mine) && output["stone"] > 0);
        var dest = hauling ? world.DepositFor("stone", passage.Door, mine.Id) : null;
        if (hauling && dest == null) {
            w.Status = "Mine stone needs accepting storage";
            if (fullReported.Add(mine.Id)) world.Say($"The {Name(mine)} has stone and nowhere to carry it.");
            return false;
        }
        if (!hauling && FaceBlock(mine) is string blocked) {
            w.Status = blocked;
            int depth = MineSupports.NeededAt(mine);
            if (depth > 0 && MineSupports.NeedsSteelAt(mine, depth)) return Steel.Fetch(w, mine, depth);
            return blocked == MineSupports.Fitting && FetchSupport(w, mine, dt);
        }
        fullReported.Remove(mine.Id);
        switch (world.Equip(w, clearing ? ClearingTool : DiggingTool, mine, dt)) {
            case World.Kit.Busy: return true;
            case World.Kit.Lacking: return false;
        }
        int lane = 0;
        foreach (var other in world.Workers) {
            if (other == w) break;
            if (World.HasDuty(other, mine.Id, JobKind.Mine)) lane++;
        }
        var stand = passage.At(passage.OpenLength - MinePassage.StandBack, lane switch { 0 => -.82f, 1 => .82f, _ => 0 });
        w.Status = hauling ? "Picking up stone at the mine face" : "Walking to the mine face";
        if (passage.Depth(w.Pos) < 0 && Math.Abs(passage.Across(w.Pos)) > .35f
            && !world.Walk(w, passage.Door, dt, .15f, exact: true)) return true;
        bool canKeepWorking = w.Pos.DistanceSquaredTo(stand) < .4f * .4f && passage.AtFace(w.Pos);
        if (!canKeepWorking && !world.Walk(w, stand, dt, .18f, exact: true)) return true;
        if (dest != null) {
            output.TransferTo(w.Bag, "stone", Worker.BagStack);
            w.Destination = dest.Id;
        } else if (passage.AtFace(w.Pos)) {
            w.Status = clearing ? "Clearing mine rubble" : "Excavating the mine face";
            w.WorkState = WorkerWorkState.Digging;
            AdvanceFace(mine, dt * w.WorkRate, w);
        }
        return true;
    }

    internal string? DismantleBlock(Thing mine) {
        if (mine.MineExcavated > 0) return "The excavated passage is part of the cliff.";
        var passage = new MinePassage(mine);
        foreach (var player in world.S.Players) if (player.CaveFloor == null && passage.Contains(player.Pos)) return "Wait for everyone to leave the mine.";
        foreach (var player in world.S.Absent.Values) if (player.CaveFloor == null && passage.Contains(player.Pos)) return "Someone signed out inside this mine.";
        foreach (var worker in world.Workers) if (passage.Contains(worker.Pos)) return "Wait for everyone to leave the mine.";
        return null;
    }
}
