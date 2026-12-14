using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace ChopChopMeow;

/// <summary>The kinds of work a worker can be given at a place, in the order the job buttons show them.</summary>
[JsonConverter(typeof(JobConverter))]
public enum JobKind { Gather, Haul, Produce, Bellows, Farm, Build, Mine, Deliveries, Fuel, Stock, Tend, Pump, BlowGlass, TunnelWork, LoadCokeOven, OperateCokeFurnace, AssembleSteamEngine, AssembleAutomaton, MaintainAutomaton, ServiceAutomaton }

/// <summary>Reads and writes a job as its id, such as "haul".</summary>
public sealed class JobConverter() : JsonStringEnumConverter<JobKind>(JsonNamingPolicy.SnakeCaseLower);

/// <summary>What a job is called, what it does and how a worker goes about it.</summary>
/// <param name="Job">The job the row is for.</param>
/// <param name="Title">The job's name on buttons and rows.</param>
/// <param name="Hint">What the job does, on its button.</param>
/// <param name="Rounds">Whether a round of it is a unit of the place's work, such as a batch, rather than a delivery.</param>
/// <param name="Hands">Whether the job carries loads in the worker's hands, so it waits while they hold a load nothing takes.</param>
/// <param name="Tools">The tool kinds the job itself takes; a gather job takes what its spot needs.</param>
/// <param name="Do">Does the job for a tick at its place, which is null only for a gather job whose spot is gone; tells whether there was anything to do.</param>
/// <param name="RequiresSkilled">Whether the job at this place needs specialist knowledge, including when the requirement depends on its current work.</param>
public sealed record JobDef(JobKind Job, string Title, string Hint, bool Rounds, bool Hands, string[] Tools, Func<World, Worker, Duty, Thing?, float, bool> Do,
    Func<Thing, bool>? RequiresSkilled = null) {
    internal const string SkilledRequired = "This job needs a Skilled worker.";

    /// <summary>Whether the worker, or the player when no worker is given, can do this job at the place.</summary>
    public bool Allows(Worker? worker, Thing place) => worker == null || worker.Tier == WorkerTier.Skilled || RequiresSkilled?.Invoke(place) != true;
}

/// <summary>One entry of a worker's job list: a job at one place, or a haul group.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "Entry")]
[JsonDerivedType(typeof(Duty), "job")]
[JsonDerivedType(typeof(HaulGroup), "group")]
public abstract class JobEntry;

/// <summary>One job a worker does at one place, such as working the bellows of a furnace or hauling for it.</summary>
public sealed class Duty : JobEntry {
    public int Thing { get; set; }
    public JobKind Job { get; set; }
    /// <summary>The command id of a resource-menu order, which does not change when the order moves to another spot.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] public int GatherOrderId { get; init; }
    /// <summary>For a gather job, the kind of resource it keeps gathering once its spot is spent or gone.</summary>
    [JsonConverter(typeof(OptionalKind))] public ThingKind? Kind { get; set; }
}

/// <summary>Hauls that count as one job: each load is picked by the haul rules across all their places.</summary>
public sealed class HaulGroup : JobEntry {
    /// <summary>Tells the worker's groups apart in commands; numbered from 1 as they are added.</summary>
    public int Id { get; set; }
    public List<Duty> Hauls { get; set; } = new();
}

/// <summary>Where an entry lies in a worker's job list: its place in the list, and for a haul in a group its place among the group's hauls.</summary>
/// <param name="Haul">The place among the hauls of the group at <paramref name="Entry"/>, or -1 for the entry itself.</param>
public readonly record struct JobSpot(int Entry, int Haul = -1) {
    public bool InGroup => Haul >= 0;
}

/// <summary>Every job in a worker's list, the hauls of each group included, in order; a loop over it allocates nothing.</summary>
public readonly struct DutyList(List<JobEntry> jobs) {
    public Enumerator GetEnumerator() => new(jobs);

    public struct Enumerator(List<JobEntry> jobs) {
        private int entry = -1, haul = -1;
        public Duty Current { get; private set; } = null!;

        public bool MoveNext() {
            while (true) {
                if (entry >= 0 && jobs[entry] is HaulGroup group && ++haul < group.Hauls.Count) { Current = group.Hauls[haul]; return true; }
                if (++entry >= jobs.Count) return false;
                haul = -1;
                if (jobs[entry] is Duty duty) { Current = duty; return true; }
            }
        }
    }
}

/// <summary>Converts jobs to and from the ids that saves, commands and the names of controls use, such as "haul".</summary>
public static class JobKinds {
    private static readonly string[] ids;
    private static readonly Dictionary<string, JobKind> byId = new();

    static JobKinds() {
        var all = Enum.GetValues<JobKind>();
        ids = new string[all.Length];
        foreach (var job in all) {
            ids[(int)job] = JsonNamingPolicy.SnakeCaseLower.ConvertName(job.ToString());
            byId[ids[(int)job]] = job;
        }
    }

    /// <summary>The job's id, the one its converter reads and writes; cached, so asking every frame allocates nothing.</summary>
    public static string Id(this JobKind job) => ids[(int)job];

    public static bool TryParse(string id, out JobKind job) => byId.TryGetValue(id, out job);
}

/// <summary>A worker's job list: the table of jobs, and adding, moving and grouping the entries.</summary>
public sealed partial class World {
    private static readonly JobDef[] JobDefs = ByKind(
        new(JobKind.AssembleAutomaton, "Assemble Automaton", "Builds the Automaton at the Workshop and moves it out of the bay.", true, true, [],
            static (world, worker, _, place, dt) => world.Workshops.Work(worker, place!, Automatons.Project, dt), static _ => true),
        new(JobKind.MaintainAutomaton, "Assign maintainer", "Brings Coal and filled water vessels from storage while the Automaton is at its resting point.", false, true, [],
            static (world, worker, duty, _, dt) => world.hauling.Haul(worker, duty, dt)),
        new(JobKind.ServiceAutomaton, "Service Automaton", "Restores an Automaton’s condition while it is parked in the Workshop bay.", true, true, [],
            static (world, worker, _, place, dt) => world.Workshops.WorkService(worker, place!, dt), static _ => true),
        new(JobKind.AssembleSteamEngine, "Assemble Steam engine", "Fits Steam engine components and moves the finished engine out of the bay.", true, true, [],
            static (world, worker, _, place, dt) => world.Workshops.Work(worker, place!, SteamEngines.Item, dt), static _ => true),
        new(JobKind.OperateCokeFurnace, "Work", "Refills the furnace, pours the mold and remelts defective castings.", true, true, [],
            static (world, w, _, place, dt) => world.CokeFurnace.Work(w, place!, dt)),
        new(JobKind.LoadCokeOven, "Work", "Loads Coal through the hatch. The oven then runs on its own.", true, true, [],
            static (world, w, _, place, dt) => world.CokeOven.Work(w, place!, dt)),
        new(JobKind.TunnelWork, "Tunnel work", "Works at the tunnel face.", false, true, [],
            static (world, w, _, place, dt) => world.tunnelJobs.Work(w, place!, dt)),
        new(JobKind.Gather, "Gather", "Gathers and carries to storage.", false, true, [],
            static (world, w, d, place, dt) => ((place?.Kind ?? d.Kind) == ThingKind.Water ? world.waterGathering : world.gathering).Work(w, d, place, dt)),
        new(JobKind.Haul, "Haul", "Brings ingredients and fuel and carries what is made to storage.", false, true, [], static (world, w, d, _, dt) => world.hauling.Haul(w, d, dt)),
        new(JobKind.Produce, "Produce", "Works the station; it only makes progress while someone works it.", true, false, [],
            static (world, w, _, place, dt) => (place!.Kind == ThingKind.Packer ? world.packCraft : world.crafting).Work(w, place, dt)),
        new(JobKind.Bellows, "Bellows", "Keeps the fire hot. Only one worker pumps at a time.", true, false, [], static (world, w, _, place, dt) => world.Pump(w, place!, dt)),
        new(JobKind.BlowGlass, "Glass blower", "Works the glass blowing pipe at the front of the furnace while another person pumps the bellows.", true, true, [], static (world, w, _, place, dt) => world.glassBlowing.Blow(w, place!, dt)),
        new(JobKind.Pump, "Pump", "Works the handle to keep water flowing.", true, false, [], static (world, w, _, place, dt) => WaterPumps.Work(world, w, place!, dt)),
        new(JobKind.Farm, "Farm", "Harvests the ripe wheat.", true, false, [], static (world, w, _, place, dt) => world.Reap(w, place!, dt)),
        new(JobKind.Build, "Build", "Works on construction at the assigned site.", true, false, ["hammer"], static (world, w, _, place, dt) => place!.Kind == ThingKind.Pier ? world.Piers.Build(w, place, dt) : world.Mines.Build(w, place, dt)),
        new(JobKind.Mine, "Mine", "Excavates the mine face with a pickaxe and carries out stone.", true, true, ["pickaxe"], static (world, w, _, place, dt) => world.Mines.Mine(w, place!, dt)),
        new(JobKind.Deliveries, "Manage deliveries", "Fetches fresh prices on request and carries deliveries to storage.", false, true, [], static (world, w, _, place, dt) => world.ManageDeliveries(w, place!, dt)),
        new(JobKind.Fuel, "Tend fire", "Keeps the fire fed with wood from storage.", false, true, [], static (world, w, _, place, dt) => world.TendFire(w, place!, dt)),
        new(JobKind.Stock, "Stock", "Brings tools from storage to the rack.", false, true, [], static (world, w, _, place, dt) => world.StockTools(w, place!, dt)),
        new(JobKind.Tend, "Tend", "Brings what the compost takes from storage and carries fertilizer back.", false, true, [], static (world, w, _, place, dt) => world.TendCompost(w, place!, dt))
    );

    /// <summary>A job's row in the table.</summary>
    public static JobDef Def(JobKind job) => JobDefs[(int)job];

    /// <summary>The table's rows by job, for <see cref="Def"/> to look up; the game does not start with a job that has no row or two.</summary>
    private static JobDef[] ByKind(params JobDef[] rows) {
        var byKind = new JobDef?[Enum.GetValues<JobKind>().Length];
        foreach (var row in rows) {
            if (byKind[(int)row.Job] != null) throw new InvalidOperationException($"The job {row.Job} has two rows in the job table.");
            byKind[(int)row.Job] = row;
        }
        for (int i = 0; i < byKind.Length; i++) if (byKind[i] == null) throw new InvalidOperationException($"The job {(JobKind)i} has no row in the job table.");
        return byKind!;
    }

    /// <summary>The jobs a place offers workers, in the order the panel shows them.</summary>
    public JobKind[] Jobs(Thing t) => t.IsResource ? (TreePlanting.IsYoung(t) || GatherRules.Of(t.Kind)?.PlayersOnly == true ? NoJobs : GatherJobs) : t.Kind switch {
        ThingKind.Reinforced => BellowsJobs,
        ThingKind.BeehiveCokeOven => CokeOvenJobs,
        ThingKind.IndustrialCokeFurnace => CokeFurnaceJobs,
        ThingKind.Pump => PumpJobs,
        ThingKind.Bench or ThingKind.Anvil or ThingKind.SteamPress or ThingKind.Cooktable or ThingKind.Packer or ThingKind.WeaponStation => ProduceJobs,
        ThingKind.Furnace or ThingKind.Cannery or ThingKind.Barrel or ThingKind.Chest or ThingKind.Crate => HaulJobs,
        ThingKind.Workshop when Automatons.Known && Workshops.Known(SteamEngines.Item) => WorkshopJobs,
        ThingKind.Workshop when Automatons.Known => AutomatonJobs,
        ThingKind.Workshop when Workshops.Known(SteamEngines.Item) => SteamEngineJobs,
        ThingKind.Workshop => HaulJobs,
        ThingKind.Hut when Barrel.In(t.Inventory) != null => HaulJobs,
        ThingKind.Signpost => DeliveryJobs,
        ThingKind.Campfire => FireJobs,
        ThingKind.Farm => FarmJobs,
        ThingKind.Mine => t.MineStage == MineStage.Open ? OpenMineJobs : MineSiteJobs,
        ThingKind.Pier => PierJobs,
        ThingKind.Tunnel => t.TunnelStage is TunnelStage.RigExplosives or TunnelStage.SupplyMaterials ? HaulJobs
            : TunnelJobs.WorkerLimit(Tunnel.Stage) > 0 ? TunnelWorkJobs : NoJobs,
        ThingKind.Toolstation => StockJobs,
        ThingKind.Automaton => MaintainAutomatonJobs,
        ThingKind.Pile when t.Compost => TendJobs,
        _ => NoJobs
    };
    private static readonly JobKind[] WorkshopJobs = [JobKind.AssembleSteamEngine, JobKind.AssembleAutomaton, JobKind.ServiceAutomaton, JobKind.Haul];
    private static readonly JobKind[] AutomatonJobs = [JobKind.AssembleAutomaton, JobKind.ServiceAutomaton, JobKind.Haul];
    private static readonly JobKind[] MaintainAutomatonJobs = [JobKind.MaintainAutomaton];
    private static readonly JobKind[] SteamEngineJobs = [JobKind.AssembleSteamEngine, JobKind.Haul];
    private static readonly JobKind[] CokeOvenJobs = [JobKind.LoadCokeOven, JobKind.Haul];
    private static readonly JobKind[] CokeFurnaceJobs = [JobKind.OperateCokeFurnace, JobKind.Haul];
    private static readonly JobKind[] GatherJobs = [JobKind.Gather], BellowsJobs = [JobKind.Bellows, JobKind.BlowGlass, JobKind.Haul], ProduceJobs = [JobKind.Produce, JobKind.Haul], HaulJobs = [JobKind.Haul],
        DeliveryJobs = [JobKind.Deliveries], FireJobs = [JobKind.Fuel], FarmJobs = [JobKind.Farm, JobKind.Haul], StockJobs = [JobKind.Stock],
        OpenMineJobs = [JobKind.Haul, JobKind.Mine], PierJobs = [JobKind.Build, JobKind.Haul],
        TendJobs = [JobKind.Tend], PumpJobs = [JobKind.Pump], TunnelWorkJobs = [JobKind.TunnelWork], NoJobs = [];
    /// <summary>The jobs at a mine before it opens, whose order also gives each mine job its colour.</summary>
    internal static readonly JobKind[] MineSiteJobs = [JobKind.Build, JobKind.Haul, JobKind.Mine];

    /// <summary>Whether the worker has a job at a place, or the given job there, on its own or in a haul group.</summary>
    public static bool HasDuty(Worker w, int place, JobKind? job = null) {
        foreach (var d in w.Duties) if (d.Thing == place && (job == null || d.Job == job)) return true;
        return false;
    }

    private static Duty NewDuty(Thing place, JobKind job) => new() { Thing = place.Id, Job = job, Kind = job == JobKind.Gather ? place.Kind : null };

    /// <summary>
    /// Adds a job at a place to the end of a worker's list; a worker given any job meets the starter goal of assigning one.
    /// </summary>
    private void GiveDuty(Worker w, Thing place, JobKind job) {
        w.Jobs.Add(NewDuty(place, job));
        S.Milestones.Add("assigned");
    }

    /// <summary>The place of a worker's first job, or zero with none.</summary>
    private static int FirstPlace(Worker w) {
        foreach (var d in w.Duties) return d.Thing;
        return 0;
    }

    /// <summary>Puts a worker on the available jobs at one place, instead of whatever they did before, or takes all their jobs away.</summary>
    public void Assign(Worker w, Thing? target) {
        if (target != null && TreePlanting.IsYoung(target)) return;
        if (target?.CaveFloor != null) { Say(WorkersStayAbove); return; }
        if (Busy() || Forwarded(Verb.Assign, target?.Id ?? 0, w.Id)) return;
        if (target is { Kind: ThingKind.Tunnel } && NoTunnelRoom(w, target)) return;
        bool mineFull = target != null && NoMiningRoom(w, target);
        w.Jobs.Clear(); ListChanged(w);
        if (target != null) foreach (var job in Jobs(target))
            if ((job != JobKind.Mine || !mineFull) && Def(job).Allows(w, target)) GiveDuty(w, target, job);
        Started(w, target);
    }

    /// <summary>
    /// Gives a worker a gather job without a specific spot, to start at the nearest suitable spot they know.
    /// If they already have that gather job, their existing order stays where it is.
    /// </summary>
    public void GiveGatherOrder(Worker w, ThingKind kind) {
        if (!GatherRules.IsWorkOrderKind(kind) || Busy() || Forwarded(Verb.GatherOrder, other: w.Id, item: kind.Id()))
            return;
        string job = GatherRules.Of(kind)!.Value.JobName;
        foreach (var d in w.Duties)
            if (d is { Job: JobKind.Gather, Kind: ThingKind existing } && GatherRules.Of(existing)?.JobName == job) return;
        int id = -S.NextId++;
        w.Jobs.Add(new Duty { Thing = id, Job = JobKind.Gather, Kind = kind, GatherOrderId = id });
        S.Milestones.Add("assigned");
        ListChanged(w);
        if (w.Jobs.Count == 1) Started(w, null);
    }

    /// <summary>What a player is told who gives a worker work at a place in the caves.</summary>
    internal const string WorkersStayAbove = "Workers do not go underground.";

    /// <summary>Gives a worker one job at a place, at the end of their list, or takes it away wherever it is, keeping their other jobs.</summary>
    public void SetDuty(Worker w, Thing target, JobKind job, bool on) {
        if (on && target.CaveFloor != null) { Say(WorkersStayAbove); return; }
        if (on == HasDuty(w, target.Id, job) || on && Array.IndexOf(Jobs(target), job) < 0) return;
        if (on && !Def(job).Allows(w, target)) { Say(JobDef.SkilledRequired); return; }
        if (on && job == JobKind.TunnelWork && NoTunnelRoom(w, target)) return;
        if (on && job == JobKind.Mine && NoMiningRoom(w, target)) return;
        if (Busy() || Forwarded(Verb.Duty, target.Id, w.Id, job.Id(), on ? 1 : 0)) return;
        if (on) {
            if (job == JobKind.MaintainAutomaton) DropJob(target, job);
            GiveDuty(w, target, job);
            ListChanged(w);
            if (w.Jobs.Count == 1 && w.Jobs[0] is Duty) Started(w, Find(FirstPlace(w)));
        } else TakeDuty(w, target, job);
    }

    /// <summary>Takes a job at a place off a worker, on its own or in a haul group, and starts them on their next job if it was the one they were at.</summary>
    private void TakeDuty(Worker w, Thing target, JobKind job) {
        w.Jobs.RemoveAll(e => e is Duty d && d.Thing == target.Id && d.Job == job);
        foreach (var e in w.Jobs) if (e is HaulGroup group) group.Hauls.RemoveAll(d => d.Thing == target.Id && d.Job == job);
        ListChanged(w);
        if (w.Assignment == target.Id && !HasDuty(w, target.Id)) Started(w, Find(FirstPlace(w)));
    }

    /// <summary>Takes a job a place no longer offers off every worker who has it, such as Build once a mine opens.</summary>
    internal void DropJob(Thing place, JobKind job) {
        foreach (var w in S.Workers) if (HasDuty(w, place.Id, job)) TakeDuty(w, place, job);
    }

    /// <summary>Takes a job away by its order id if it has one, or its place otherwise.</summary>
    internal void RemoveDuty(Worker w, Duty duty) {
        if (duty.GatherOrderId != 0 && (Busy() || Forwarded(Verb.Duty, duty.GatherOrderId, w.Id, duty.Job.Id()))) return;
        if (DutyPlace(w, duty.Thing) is Thing place) SetDuty(w, place, duty.Job, false);
    }

    /// <summary>Takes away the order the guest named, even if it has reached a different spot in the meantime.</summary>
    private void RemoveGatherOrder(Worker w, int id) {
        foreach (var duty in w.Duties) {
            if (duty.GatherOrderId != id) continue;
            RemoveDuty(w, duty);
            return;
        }
    }

    /// <summary>Whether all tunnel jobs in this stage are taken and this worker does not have one.</summary>
    private bool NoTunnelRoom(Worker w, Thing site) {
        int limit = TunnelJobs.WorkerLimit(Tunnel.Stage);
        if (limit == 0 || HasDuty(w, site.Id, JobKind.TunnelWork) || Crew(site, JobKind.TunnelWork) < limit) return false;
        Say($"This tunnel stage has room for {limit} workers.");
        return true;
    }

    /// <summary>Whether all mining jobs at this place are taken and this worker does not have one.</summary>
    private bool NoMiningRoom(Worker w, Thing place) {
        if (place.Kind != ThingKind.Mine || HasDuty(w, place.Id, JobKind.Mine) || Crew(place, JobKind.Mine) < Data.Mine.Workers) return false;
        Say($"This mine already has {Data.Mine.Workers} miners.");
        return true;
    }

    /// <summary>Has a worker read their changed list on the next tick, even one waiting with nothing to do.</summary>
    private static void ListChanged(Worker w) => w.ReadAgain = 0;

    /// <summary>Adds an empty haul group to the end of a worker's jobs.</summary>
    public void AddHaulGroup(Worker w) {
        if (Busy() || Forwarded(Verb.HaulGroup, other: w.Id, count: 1)) return;
        int last = 0;
        foreach (var e in w.Jobs) if (e is HaulGroup group) last = Math.Max(last, group.Id);
        w.Jobs.Add(new HaulGroup { Id = last + 1 }); ListChanged(w);
    }

    /// <summary>Takes a worker's haul group apart: its hauls take its place in the list, as jobs of their own.</summary>
    public void RemoveHaulGroup(Worker w, int id) {
        if (Busy() || Forwarded(Verb.HaulGroup, other: w.Id, at: new Vector2(id, 0))) return;
        int at = w.Jobs.FindIndex(e => e is HaulGroup group && group.Id == id);
        if (at < 0) return;
        var hauls = ((HaulGroup)w.Jobs[at]).Hauls;
        w.Jobs.RemoveAt(at); w.Jobs.InsertRange(at, hauls); ListChanged(w);
    }

    /// <summary>The entry at a spot of a worker's list, or null when there is none there.</summary>
    public static JobEntry? JobAt(Worker w, JobSpot spot) {
        if ((uint)spot.Entry >= (uint)w.Jobs.Count) return null;
        if (!spot.InGroup) return w.Jobs[spot.Entry];
        return w.Jobs[spot.Entry] is HaulGroup group && spot.Haul < group.Hauls.Count ? group.Hauls[spot.Haul] : null;
    }

    /// <summary>What tells an entry from the others in a command, such as "haul@12" or "group#1".</summary>
    public static string JobKey(JobEntry entry) {
        if (entry is HaulGroup group) return $"group#{group.Id}";
        var duty = (Duty)entry;
        return $"{duty.Job.Id()}@{(duty.GatherOrderId != 0 ? duty.GatherOrderId : duty.Thing)}";
    }

    /// <summary>
    /// Moves an entry of a worker's list to another spot, which is the order the jobs come first in.
    /// Only a haul goes into a haul group; a group moves with its hauls.
    /// </summary>
    /// <param name="to">The spot it goes in front of, counted as the list stands before the move: an entry, or a haul of a group; past the end puts it last.</param>
    public void MoveJob(Worker w, JobSpot from, JobSpot to) {
        if (JobAt(w, from) is not JobEntry entry) return;
        if (to.InGroup && ((uint)to.Entry >= (uint)w.Jobs.Count || w.Jobs[to.Entry] is not HaulGroup || entry is not Duty { Job: JobKind.Haul })) return;
        if (Busy() || Forwarded(Verb.MoveJob, from.Entry, w.Id, JobKey(entry), from.Haul, new Vector2(to.Entry, to.Haul))) return;
        // Taking the entry out moves what came after it in the same list up by one.
        if (from.InGroup) {
            ((HaulGroup)w.Jobs[from.Entry]).Hauls.RemoveAt(from.Haul);
            if (to.InGroup && to.Entry == from.Entry && to.Haul > from.Haul) to = to with { Haul = to.Haul - 1 };
        } else {
            w.Jobs.RemoveAt(from.Entry);
            if (to.Entry > from.Entry) to = to with { Entry = to.Entry - 1 };
        }
        if (to.InGroup) {
            var hauls = ((HaulGroup)w.Jobs[to.Entry]).Hauls;
            hauls.Insert(Math.Clamp(to.Haul, 0, hauls.Count), (Duty)entry);
        } else w.Jobs.Insert(Math.Clamp(to.Entry, 0, w.Jobs.Count), entry);
        ListChanged(w);
    }

    /// <summary>Drops jobs at places that are gone, other than gather jobs, saying so when that leaves the worker without a job; haul groups stay, emptied or not.</summary>
    private void TidyDuties(Worker w) {
        int had = 0, left = 0;
        for (int i = w.Jobs.Count - 1; i >= 0; i--) {
            if (w.Jobs[i] is Duty duty) { had++; if (Gone(duty)) w.Jobs.RemoveAt(i); else left++; continue; }
            var hauls = ((HaulGroup)w.Jobs[i]).Hauls;
            for (int h = hauls.Count - 1; h >= 0; h--) { had++; if (Gone(hauls[h])) hauls.RemoveAt(h); else left++; }
        }
        if (left > 0) return;
        if (had > 0) Say($"{w.Name} without a job.");
        w.Assignment = 0; w.Doing = null;

        bool Gone(Duty d) => d.Kind == null && Find(d.Thing) == null;
    }

    /// <summary>Whether a worker's job list from a save holds only known jobs, and haul groups of hauls with numbers of their own.</summary>
    private static bool ValidJobs(List<JobEntry>? jobs) {
        if (jobs == null) return false;
        var groups = new HashSet<int>();
        HashSet<int>? orders = null;
        foreach (var entry in jobs) {
            // The job converter also reads a number, which may name no job.
            if (entry is Duty duty) {
                if (!Enum.IsDefined(duty.Job)) return false;
                if (duty.Thing < 0 && duty.Thing != duty.GatherOrderId) return false;
                if (duty.GatherOrderId != 0 && (duty.GatherOrderId > 0 || duty.Thing == 0 || duty.Job != JobKind.Gather
                    || duty.Kind is not ThingKind kind || !GatherRules.IsWorkOrderKind(kind)
                    || !(orders ??= new()).Add(duty.GatherOrderId))) return false;
                continue;
            }
            if (entry is not HaulGroup { Hauls: not null } group || group.Id <= 0 || !groups.Add(group.Id)) return false;
            foreach (var haul in group.Hauls) if (haul?.Job != JobKind.Haul) return false;
        }
        return true;
    }
}
