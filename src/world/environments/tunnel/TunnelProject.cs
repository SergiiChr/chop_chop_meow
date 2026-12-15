using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The shared project that opens and lines the passage through the valley cliff.</summary>
public sealed partial class TunnelProject(World world) {
    public static Vector2 Marker => TunnelTerrain.At(-3);
    public Vector2 FuseEnd => TunnelTerrain.At(-4, 1.6f);
    public static readonly Dictionary<string, int> Materials = new() { ["stone_brick"] = 400, [Beach.Sand] = 100, [Water.Liquid] = 300 };
    internal const string Discovery = "reached_badlands";
    private const float Spacing = 2, BlastInterval = .09f;

    public Thing? Site => world.ThingsOf(ThingKind.Tunnel) is { Count: > 0 } sites ? sites[0] : null;
    public TunnelStage Stage => Site?.TunnelStage ?? TunnelStage.Unmarked;
    public float StageSeconds => 3 * world.Data.WorkdaySeconds;
    public float ExcavationProgress => Share(TunnelStage.UtilityTunnel);
    public float ClearingProgress => Share(TunnelStage.ClearRubble);
    public float LiningProgress => Share(TunnelStage.BuildLining);
    public int BlastedSpots => Site?.TunnelBlasts ?? 0;
    /// <summary>The fractional charge index the burning tip has reached during the chain of blasts.</summary>
    internal float BlastFront => Math.Clamp(BlastedSpots - (Site?.Progress ?? 0) / BlastInterval, 0, SpotCount - 1);
    public int SpotCount => (int)(TunnelTerrain.Length / Spacing);
    public Vector2 Spot(int index) => TunnelTerrain.At((index + 1) * Spacing, TunnelTerrain.ChargeSide);
    public int SpotIndex(Vector2 at) => Mathf.RoundToInt(TunnelTerrain.Along(at) / Spacing) - 1;

    private float Share(TunnelStage stage) => Site is not Thing site || site.TunnelStage < stage ? 0
        : site.TunnelStage > stage ? 1 : Math.Clamp(site.Progress / StageSeconds, 0, 1);

    internal string? PlacementBlock(Vector2 at) {
        if (!world.Reached(Discovery)) return "Reach the Badlands through the cave first.";
        if (Site != null) return "The tunnel is already marked.";
        if (at != Marker) return "Mark the spot shown by GPS in the tunnel goal.";
        return world.Construction.TooFar(at);
    }

    /// <summary>
    /// Advances one stroke of paid work, and says whether it put new rubble on the piles behind the workface.
    /// Each whole hour of shovelling fills a pair of piles, and the last part-hour of the stage fills its share of one.
    /// </summary>
    internal bool Work(Thing site, float dt) {
        if (site != Site || site.TunnelStage is not (TunnelStage.UtilityTunnel or TunnelStage.ClearRubble or TunnelStage.BuildLining) || dt <= 0) return false;
        float before = site.Progress;
        site.Progress = Math.Min(StageSeconds, before + dt);
        if (site.TunnelStage == TunnelStage.ClearRubble) return AddRubble(site, before);
        if (site.Progress < StageSeconds) return false;
        site.Progress = 0;
        if (site.TunnelStage == TunnelStage.BuildLining) {
            site.TunnelStage = TunnelStage.Complete;
            world.DropJob(site, JobKind.TunnelWork);
            world.DropJob(site, JobKind.Haul);
            world.Say("The stone-lined tunnel is complete.");
        } else {
            site.TunnelStage = TunnelStage.RigExplosives;
            world.AutomatonExcavation.UtilityTunnelFinished(site);
            for (int i = 0; i < SpotCount; i++) world.Add(ThingKind.TunnelSpot, Spot(i));
            world.Say("The utility tunnel breaks through. Lodge one charge in each marked spot in the wall.");
        }
        return false;
    }

    internal void FinishClearing(Thing site) {
        if (site != Site || site.TunnelStage != TunnelStage.ClearRubble || site.Progress < StageSeconds) return;
        site.TunnelStage = TunnelStage.SupplyMaterials;
        site.Progress = 0;
        world.Say("The rubble is clear. Deliver stone bricks, sand and fresh water to the tunnel site.");
    }

    public bool SupplySpot(Thing spot) {
        if (Stage != TunnelStage.RigExplosives || spot.Kind != ThingKind.TunnelSpot || world.Find(spot.Id) != spot || spot.Remaining != 0) return false;
        if (!world.Near(spot, 1.8f)) { world.Say("Walk up to the explosive spot."); return false; }
        if (world.Busy() || world.Forwarded(Verb.SupplyTunnelSpot, spot.Id, item: Explosives.Item, count: 1)) return true;
        if (PlantCharge(spot, world.S.Backpack)) return true;
        world.Say("Bring one explosive charge.");
        return false;
    }

    internal bool PlantCharge(Thing spot, Inventory from) {
        if (spot.Remaining != 0 || Stage != TunnelStage.RigExplosives || from.Remove(Explosives.Item, 1) == 0) return false;
        spot.Remaining = 1;
        world.Play("place_building", spot.Pos);
        foreach (var other in world.ThingsOf(ThingKind.TunnelSpot)) if (other.Remaining == 0) return true;
        world.Add(ThingKind.TunnelFuse, FuseEnd);
        world.Say("All charges are in place. The fuse is at the valley entrance.");
        return true;
    }

    internal void Ignite(Thing fuse) {
        if (Site is not { TunnelStage: TunnelStage.RigExplosives } site) return;
        site.TunnelStage = TunnelStage.Blasting;
        fuse.Fuse = Explosives.FuseSeconds;
    }

    /// <summary>Advances the fuse and blasts. A full lining order waits for any held stack to be released.</summary>
    internal void Tick(float dt) {
        var site = Site;
        if (site?.TunnelStage == TunnelStage.SupplyMaterials) CheckSupplies(site);
        if (site?.TunnelStage != TunnelStage.Blasting) return;
        var fuses = world.ThingsOf(ThingKind.TunnelFuse);
        if (fuses.Count > 0) {
            var fuse = fuses[0];
            if (dt < fuse.Fuse) { fuse.Fuse -= dt; return; }
            dt -= fuse.Fuse;
            world.S.Things.Remove(fuse);
        }
        site.Progress -= dt;
        while (site.Progress <= 0 && site.TunnelBlasts < SpotCount) {
            foreach (var spot in world.ThingsOf(ThingKind.TunnelSpot))
                if (SpotIndex(spot.Pos) == site.TunnelBlasts) { world.Explosives.Explode(spot); break; }
            site.TunnelBlasts++;
            site.Progress += BlastInterval;
        }
        if (site.TunnelBlasts < SpotCount) return;
        site.TunnelStage = TunnelStage.ClearRubble;
        site.Progress = 0;
        ClearEmbeddedActors();
        world.Say("The tunnel is full of rubble. Assign workers with shovels.");
    }

    public int Need(Thing site, string item) => site.Kind == ThingKind.Tunnel && site.TunnelStage == TunnelStage.SupplyMaterials
        && Materials.TryGetValue(item, out int cost) ? Math.Max(0, cost - site.Inventory[item]) : 0;

    internal int Deliver(Thing site, Inventory from, string item, int count) =>
        site == Site ? world.CarryTunnelSupplies(site, from, item, count) : 0;

    public int Supply(Thing site, string item, int count) {
        if (site.Kind != ThingKind.Tunnel || !world.Reaches(site) || world.Busy() || world.Forwarded(Verb.SupplyTunnel, site.Id, item: item, count: count)) return 0;
        return Deliver(site, world.S.Backpack, item, count);
    }

    /// <summary>Verifies that the site, its remaining marked spots and the single entrance fuse describe the same stage.</summary>
    internal bool Valid(SaveState save) {
        var sites = save.Things.Of(ThingKind.Tunnel);
        var spots = save.Things.Of(ThingKind.TunnelSpot);
        var fuses = save.Things.Of(ThingKind.TunnelFuse);
        if (sites.Count == 0) return spots.Count == 0 && fuses.Count == 0;
        var site = sites[0];
        var stage = site.TunnelStage;
        if (sites.Count != 1 || site.Inventory == null || !site.Pos.IsEqualApprox(Marker) || site.CaveFloor != null || !save.Milestones.Contains(Discovery)
            || !Enum.IsDefined(stage) || stage == TunnelStage.Unmarked || !float.IsFinite(site.Progress)
            || site.Progress < 0 || site.Progress > StageSeconds || site.TunnelBlasts < 0 || site.TunnelBlasts > SpotCount)
            return false;
        if (!ValidRubble(site)) return false;
        if (stage < TunnelStage.Blasting && site.TunnelBlasts != 0 || stage > TunnelStage.Blasting && site.TunnelBlasts != SpotCount)
            return false;
        foreach (var (item, count) in site.Inventory.Items)
            if (stage != TunnelStage.SupplyMaterials || !Materials.TryGetValue(item, out int wanted) || count > wanted) return false;
        if (stage is not (TunnelStage.RigExplosives or TunnelStage.Blasting)) return spots.Count == 0 && fuses.Count == 0;
        if (spots.Count != SpotCount - site.TunnelBlasts) return false;
        Span<bool> found = stackalloc bool[SpotCount];
        found.Clear();
        bool allSupplied = true;
        foreach (var spot in spots) {
            int index = SpotIndex(spot.Pos);
            if (index < site.TunnelBlasts || index >= SpotCount || found[index] || !spot.Pos.IsEqualApprox(Spot(index))
                || spot.CaveFloor != null || spot.Remaining is not (0 or 1)) return false;
            found[index] = true;
            if (spot.Remaining == 0) allSupplied = false;
        }
        if (stage == TunnelStage.Blasting && !allSupplied) return false;
        bool hasFuse = allSupplied && site.TunnelBlasts == 0;
        return fuses.Count == (hasFuse ? 1 : 0) && (!hasFuse || fuses[0].Pos.IsEqualApprox(FuseEnd)
            && fuses[0].CaveFloor == null && Explosives.IsLit(fuses[0]) == (stage == TunnelStage.Blasting));
    }

    internal void CheckSupplies(Thing site) {
        if (site.TunnelStage != TunnelStage.SupplyMaterials || !site.Inventory.Spend(Materials)) return;
        site.TunnelStage = TunnelStage.BuildLining;
        world.Say("The materials are ready. Assign workers with steel hammers to line the tunnel.");
    }
}
