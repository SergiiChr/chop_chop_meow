using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// Putting buildings and yards up in <paramref name="world"/> and taking buildings down: where a plan snaps to, why it
/// or a crate cannot go somewhere, what building spends and what taking down gives back.
/// </summary>
public sealed class Construction(World world) {
    /// <summary>How far back from the lake's shore the middle of a building or a yard keeps, and a cabin's door.</summary>
    internal const float ShoreRoom = .8f;
    /// <summary>Ground the middle of a building or a yard, or a cabin's door, can go on: open, and <see cref="ShoreRoom"/> back from the lake's shore.</summary>
    /// <summary>For a player underground it is open cave floor on their level, where they could stand upright.</summary>
    internal bool DryOpen(Vector2 p) => world.Caves.Underground ? world.Caves.Open(p) : DryGround(p) && !world.Piers.Walkable(p) && !world.MountainStairs.Reserved(p, 0);
    private bool DryGround(Vector2 p) => world.CanStand(p) && AwayFromWater(p);
    private static bool AwayFromWater(Vector2 p) => !Terrain.Sea(p) && !Terrain.InLake(p, ShoreRoom) && !BadlandsTerrain.InWater(p);
    /// <summary>
    /// The spots each kind of building is worked from, relative to it as placed unturned, each with what refuses a placement that leaves it off dry, open ground:
    /// only walking reaches into the lake's shallows.
    /// </summary>
    private static readonly Dictionary<ThingKind, (Vector2 Spot, string Block)[]> WorkSpots = new() {
        [ThingKind.Pump] = [(World.BellowsStand, "Turn the handle toward open ground on the bank.")],
        [ThingKind.Hut] = [(BarrelHaul.LadderApproach, "Leave dry, open ground at the cabin's ladder.")],
        [ThingKind.Reinforced] = [(World.BellowsStand, "Leave dry, open ground at the furnace's bellows."), (GlassBlowing.BlowStand, "Leave dry, open ground in front of the furnace for the glass blower.")],
        [ThingKind.SteamPress] = [(SteamPresses.WorkStand, "Leave dry, open ground at the Steam press controls.")],
        [ThingKind.Packer] = [(World.PackStand, "Leave dry, open ground where the packer stands.")],
        [ThingKind.IndustrialCokeFurnace] = [(IndustrialCokeFurnace.RefillStand, "Leave dry, open ground at the loading pan."),
            (IndustrialCokeFurnace.PourStand, "Leave dry, open ground at the tap.")],
        [ThingKind.BeehiveCokeOven] = [
            (BeehiveCokeOven.LoadingStand, "Leave dry, open ground at the oven’s loading steps."),
            (CokeOvenWindow.Stand, "Leave dry, open ground at the oven’s bottom window.")
        ],
    };

    /// <summary>Square yards laid out on the ground, walkable and snapping edge to edge.</summary>
    public static bool IsZone(ThingKind kind) => kind is ThingKind.Pile or ThingKind.Farm;
    private static readonly ThingKind[] Zones = { ThingKind.Pile, ThingKind.Farm };
    public const float ZoneSize = 3;
    internal static bool IsQuarterTurn(float rotation) => rotation is 0 or Mathf.Pi / 2 or Mathf.Pi or 3 * Mathf.Pi / 2;
    internal static bool ValidRotation(ThingKind kind, float rotation) => rotation == 0 ||
        (kind == ThingKind.MountainStairs ? MountainStairSegment.ValidRotation(rotation) : kind == ThingKind.Pier ? rotation is >= -Mathf.Pi / 2 and < 0 : kind is not (ThingKind.Mine or ThingKind.Tunnel) && !MineSupports.IsPlan(kind) && IsQuarterTurn(rotation));
    /// <summary>
    /// Snaps a mine to its cliff, a yard to a neighboring yard's grid, and gravel paths and pipes to tile centers.
    /// </summary>
    public Vector2 Snap(ThingKind kind, Vector2 p) {
        if (MineSupports.IsPlan(kind)) return world.Mines.SupportAt(p)?.Position ?? p;
        if (kind == ThingKind.MountainStairs) return world.MountainStairs.Snap(p);
        if (kind == ThingKind.Tunnel) return p.DistanceSquaredTo(TunnelProject.Marker) <= 1.5f * 1.5f ? TunnelProject.Marker : p;
        if (kind == ThingKind.Mine) return Mines.Snap(p);
        if (kind == ThingKind.Pier) return PierSite.Snap(p);
        if (kind is ThingKind.GravelPath or ThingKind.SteelPiping or ThingKind.InsulatedPipe) return Terrain.TileAt(p);
        if (!IsZone(kind) || world.Nearest(Zones, p) is not Thing near) return p;
        float half = World.Footprint(kind), other = World.Footprint(near.Kind);
        float touch = half + other;
        var delta = p - near.Pos;
        if (half == other)
            return delta.LengthSquared() <= touch * touch * 1.6f * 1.6f ? near.Pos + (delta / touch).Round() * touch : p;

        float step = 2 * Math.Min(half, other), offset = Math.Abs(half - other);
        float Aligned(float axis) => Math.Clamp(Mathf.Round((axis - offset) / step) * step + offset, -touch, touch);
        var across = new Vector2(MathF.CopySign(touch, delta.X), Aligned(delta.Y));
        var along = new Vector2(Aligned(delta.X), MathF.CopySign(touch, delta.Y));
        var snapped = across.DistanceSquaredTo(delta) <= along.DistanceSquaredTo(delta) ? across : along;
        return snapped.DistanceSquaredTo(delta) <= 1.8f * 1.8f ? near.Pos + snapped : p;
    }
    /// <summary>
    /// The room a building keeps from a resource's middle beyond its own footprint, and a yard beyond its own edge.
    /// </summary>
    internal const float ResourceRoom = .65f, YardResourceRoom = .3f;

    /// <summary>Why the plan is unavailable before checking its site and materials.</summary>
    internal string? PlanUnavailable(ThingKind kind) {
        if (kind == ThingKind.SawingStation && !world.SawingStation.Preview) return "The Sawing station plan is unavailable.";
        if (PlanKnown(kind)) return null;
        if (kind == ThingKind.SteamPress && world.SteamEngines.Known) return "Finish a Steam engine at the Workshop.";
        return kind == ThingKind.SteelSupport ? "Excavate a mine to 20 m to learn the Steel support plan." : "This building needs its schematic.";
    }

    /// <summary>Whether the settlement has read any schematic required for the building.</summary>
    internal bool PlanKnown(ThingKind kind) => kind switch {
        ThingKind.SteelSupport => world.Schematics.MetalworkingRevealed,
        ThingKind.SteamPress => world.SteamPresses.Known,
        ThingKind.GrainMill => world.SteamEngines.Known,
        _ => world.Data.Buildings.GetValueOrDefault(kind)?.Schematic is not string book || world.Schematics.HasRead(book),
    };

    /// <summary>
    /// Why a building, a container, or a hole cannot go here.
    /// </summary>
    public string? PlacementBlock(ThingKind kind, Vector2 p, string? item = null, float rotation = 0, PipeShape pipeShape = PipeShape.Straight) {
        bool portable = kind is ThingKind.Crate or ThingKind.Barrel or ThingKind.Lantern or ThingKind.ExplosiveCharge;
        bool tent = kind == ThingKind.Tent, digging = kind == ThingKind.Hole, sand = digging && Beach.IsSand(p);
        if (!portable && !digging && !world.Data.Buildings.ContainsKey(kind)) return "Unknown building.";
        if (PlanUnavailable(kind) is string unavailable) return unavailable;
        if (!ValidRotation(kind, rotation)) return "That building cannot go up at this angle.";
        if (world.Occupied) return "You are busy.";
        if (world.S.Sheltered != 0) return "Leave the cabin first.";
        if (MineSupports.IsPlan(kind)) {
            if (world.Mines.SupportAt(p) is not MineSupports.Site site) return "Aim near a support point inside an open mine.";
            return kind == ThingKind.TimberSupport ? world.Mines.TimberPlacementBlock(site) : world.Mines.Steel.PlacementBlock(site);
        }
        bool below = world.Caves.Underground;
        if (below && !Caves.BuildsBelow(kind)) return Caves.NotBelow;
        if (!below && !portable && !digging && LandBlocks(kind, p, rotation)) return LandClaims.OutsideOwnedLand;
        if (!below && OverlapsGeologistTent(kind, p, rotation)) return "Leave the geologist's tent clear.";
        if (SteelPipes.IsPlan(kind)) {
            if (!Enum.IsDefined(pipeShape)) return "Choose a pipe shape.";
            var tile = Terrain.TileAt(p);
            if (!Terrain.OnMap(tile)) return "Choose a tile on the map.";
            if (TooFar(tile) is string pipeFar) return pipeFar;
            if (world.SteelPipes.Laid(tile)) {
                if (kind != ThingKind.InsulatedPipe) return "A steel pipe is already laid here.";
                if (world.SteelPipes.Insulated(tile)) return "This pipe is already insulated.";
                return world.S.Backpack.Has(world.Data.PipeUpgrade) ? null : "Missing pipe insulation in your backpack.";
            }
            if (world.PipesWouldMix(tile, world.SteelPipes.PreviewMask(tile, rotation, pipeShape)))
                return "Different liquids cannot share connected pipes.";
            return Unaffordable(kind);
        }
        // A charge may go by a den's mouth: its blast brings the den down.
        if (!below && kind != ThingKind.ExplosiveCharge && world.WolfPatrols.NearStandingDen(p, Den.Clearance)) return "Leave the wolf den's mouth clear.";
        if (kind == ThingKind.MountainStairs) return world.MountainStairs.PlacementBlock(p, rotation);
        if (!below && (world.MountainStairs.Reserved(p, tent ? Tent.HalfSize * Mathf.Sqrt2 : World.Footprint(kind)) || kind == ThingKind.BeehiveCokeOven
            && (world.MountainStairs.Reserved(p + BeehiveCokeOven.LoadingStand.Rotated(rotation), CaveMap.BodyRadius)
                || world.MountainStairs.Reserved(p + CokeOvenWindow.Stand.Rotated(rotation), CaveMap.BodyRadius))))
            return "Leave the mountain stairs clear.";
        if (kind == ThingKind.Tunnel) return world.Tunnel.PlacementBlock(p);
        if (kind == ThingKind.Mine) return world.Mines.Block(p);
        if (kind == ThingKind.Pier) return world.Piers.PlacementBlock(p)
            ?? (world.LandClaims.OwnsFootprint(PierSite.FootprintAt(PierSite.Snap(p))) ? null : LandClaims.OutsideOwnedLand);
        if (!below && !world.SulfurQuarry.ClearsWork(kind, p)) return "Leave the quarry crew room to work.";
        if (kind == ThingKind.SulfurQuarry && world.SulfurQuarry.PlacementBlock(p, rotation) is string quarryBlock) return quarryBlock;
        if (!below && !world.Mines.ClearsEntrance(kind, p)) return "Leave the mine entrance clear.";
        if (!below && !portable && !world.Mines.Steel.ClearsSupply(kind, p, rotation)) return "Leave the mine’s Supply approach clear.";
        if (kind == ThingKind.GravelPath) return world.GravelPaths.Block(Terrain.TileAt(p));
        if (!digging)
            foreach (var pier in world.ThingsOf(ThingKind.Pier))
                if (PierSite.OverlapsSite(pier.Pos, pier.Rotation, p, kind, rotation)) return "Leave the Pier site and its steps clear.";
        if (IsZone(kind)) return ZoneBlock(kind, p);
        if (!digging && TooFar(p) is string far) return far;
        if (!tent && (Terrain.Spawn.DistanceTo(p) < 1.2f || !digging && world.Player.DistanceTo(p) < 1.2f))
            return "Leave your feet and the arrival point clear.";
        if (kind == ThingKind.BeehiveCokeOven) {
            const float keep = BeehiveCokeOven.Footprint + CaveMap.BodyRadius;
            if (Terrain.Spawn.DistanceTo(p) < keep) return "Leave the arrival point clear.";
            foreach (var person in world.S.Players)
                if (person.CaveFloor == null && person.Pos.DistanceTo(p) < keep) return "Leave room for everyone to step clear of the oven.";
            foreach (var worker in world.Workers)
                if (worker.Passage is Passage.None or Passage.ToLanding && worker.Pos.DistanceTo(p) < keep)
                    return "Leave room for everyone to step clear of the oven.";
        }
        if (kind == ThingKind.Reinforced) {
            var bellows = p + World.BellowsFootprintOffset.Rotated(rotation);
            float keep = World.BellowsFootprintRadius + CaveMap.BodyRadius;
            if (Terrain.Spawn.DistanceTo(bellows) < keep || world.Player.DistanceTo(bellows) < keep)
                return "Leave your feet and the arrival point clear.";
        }
        if (kind == ThingKind.Workshop) {
            if (!WorkshopSite.GroundFits(world, p, rotation, WorkshopSite.Floor)
                || !WorkshopSite.GroundFits(world, p, rotation, WorkshopSite.Apron))
                return "Leave dry, level ground under the Workshop and out through its exit.";
            if (WorkshopSite.Reserves(p, rotation, Terrain.Spawn, CaveMap.BodyRadius))
                return "Leave the arrival point clear.";
            foreach (var person in world.S.Players)
                if (person.CaveFloor == null && WorkshopSite.Touches(WorkshopSite.Floor, (person.Pos - p).Rotated(-rotation), CaveMap.BodyRadius))
                    return "Leave room for everyone to step clear of the Workshop.";
            foreach (var worker in world.Workers)
                if (WorkshopSite.Touches(WorkshopSite.Floor, (worker.Pos - p).Rotated(-rotation), CaveMap.BodyRadius))
                    return "Leave room for everyone to step clear of the Workshop.";
        }
        if (digging && !sand && world.Piers.CoversTile(p)) return "Leave the Pier deck and steps clear.";
        if (tent) {
            if (TentGroundBlock(p) is string block) return block;
        } else if (kind == ThingKind.Pump) {
            if (!Terrain.InLake(p)) return "Place the intake in the freshwater lake’s shallows.";
        } else if (below ? !world.Caves.Fits(kind, p, rotation) : !(sand ? DryGround(p) || SandIsland.Dry(p) && world.CanStand(p) : DryOpen(p))) return !below ? "Choose dry, open ground." : kind == ThingKind.ExplosiveCharge ? Caves.NoFloorBelow : Caves.NoRoomBelow;
        if (kind == ThingKind.SawingStation && SawingPlacement(p, rotation) is string sawBlock) return sawBlock;
        if (kind == ThingKind.StrawBed && !StrawBed.Fits(world, p, rotation)) return "Choose dry, open ground for the whole bed.";
        if (digging && world.GravelPaths.Laid(Terrain.TileAt(p))) return "Choose ground clear of gravel.";
        foreach (var t in world.S.Things)
            // Only what stands on the same ground is in the way: the valley's for a player outside, their level of the caves for one below.
            if ((below ? world.Caves.OnMyLevel(t) : t.CaveFloor == null)
                && t.TakesGround && (!sand || t.Kind != ThingKind.Pier) && (!World.BuiltOver(t.Kind) || digging) && (t.Remaining > 0 || t.Kind == ThingKind.Tree || !t.IsResource) && TooClose(t, kind, p, rotation))
                return "Leave room around resources and buildings.";
        if (kind == ThingKind.Hut) {
            var door = p + Doorways.DoorOffset.Rotated(rotation);
            if (!DryOpen(door) || world.S.Things.Any(t => t.TakesGround && !World.BuiltOver(t.Kind) && !t.IsResource && NearApproach(t.Kind, t.Pos, t.Rotation, door)))
                return "Leave open ground in front of the door.";
        }
        if (WorkSpots.TryGetValue(kind, out var spots))
            foreach (var (spot, block) in spots) if (below ? !world.Caves.Open(p + spot.Rotated(rotation)) : !world.CanStandDry(p + spot.Rotated(rotation))) return block;
        if (kind == ThingKind.IndustrialCokeFurnace && !DryCastingGround(p, rotation)) return "Leave dry, open ground under the furnace and around the mold for the carriers.";
        if (kind == ThingKind.GrainMill && !DryFootprint(p, GrainMill.Footprint)) return "Leave dry, open ground for the Grain mill.";
        if (kind == ThingKind.BeehiveCokeOven && !DryFootprint(p, BeehiveCokeOven.Footprint)) return "Leave dry, open ground for the whole oven.";
        if (!below && kind == ThingKind.Reinforced && !DryFootprint(p + World.BellowsFootprintOffset.Rotated(rotation), World.BellowsFootprintRadius))
            return "Leave dry, open ground under the furnace's bellows.";
        foreach (var hut in world.S.Things.Of(ThingKind.Hut)) {
            if (NearApproach(kind, p, rotation, Doorways.DoorPoint(hut))) return "Leave the cabin's door clear.";
            if (NearApproach(kind, p, rotation, hut.ToWorld(BarrelHaul.LadderApproach))) return "Leave the cabin's ladder clear.";
        }
        foreach (var pump in world.ThingsOf(ThingKind.Pump))
            if (NearApproach(kind, p, rotation, pump.ToWorld(World.BellowsStand))) return "Leave the pump handle clear.";
        foreach (var station in world.ThingsOf(ThingKind.SawingStation))
            if (!below && BlocksSawingApproach(kind, p, rotation, station.Pos, station.Rotation)) return "Leave both ends, the Log delivery area and room for the Wood planks clear.";
        if (digging) return null;
        if (!portable) return Unaffordable(kind);
        if (item == null || (world.MarkedSource ?? world.S.Backpack)[item] > 0) return null;
        return kind switch {
            ThingKind.Crate => "That crate is no longer in your backpack.",
            ThingKind.Lantern => "That lantern is no longer available.",
            ThingKind.ExplosiveCharge => "That explosive charge is no longer in your backpack.",
            _ => "That barrel is no longer available."
        };
    }
    private bool LandBlocks(ThingKind kind, Vector2 at, float rotation) {
        if (kind == ThingKind.Tent) return !world.LandClaims.OwnsFootprint(Tent.RoofAt(at));
        if (kind == ThingKind.SawingStation && LandClaims.At(at) != null) {
            var site = new Vector2(SawingStation.DeliveryOffset.X + .32f, SawingStation.StandDistance + CaveMap.BodyRadius);
            var halfSize = site.Rotated(rotation).Abs();
            return !world.LandClaims.OwnsFootprint(new Rect2(at - halfSize, halfSize * 2));
        }
        if (LandClaims.At(at) is not LandClaim claim) return false;
        if (kind == ThingKind.Pier) return !world.LandClaims.Owns(claim);
        if (kind == ThingKind.Workshop)
            return !world.LandClaims.OwnsFootprint(WorkshopSite.OnMap(at, rotation, WorkshopSite.Floor))
                || !world.LandClaims.OwnsFootprint(WorkshopSite.OnMap(at, rotation, WorkshopSite.Apron));
        var half = kind switch {
            ThingKind.GravelPath or ThingKind.SteelPiping or ThingKind.InsulatedPipe => Vector2.One * .5f,
            ThingKind.StrawBed => new Vector2(StrawBed.HalfWidth, StrawBed.HalfLength).Rotated(rotation).Abs(),
            _ => Vector2.One * World.Footprint(kind),
        };
        return !world.LandClaims.OwnsFootprint(new Rect2(at - half, half * 2));
    }
    /// <summary>
    /// What refuses a building the acting player's backpack does not hold the cost of, or null when it does.
    /// </summary>
    internal string? Unaffordable(ThingKind kind) => world.S.Backpack.Has(world.Data.Buildings[kind].Cost) ? null : "Missing materials in your backpack.";
    /// <summary>
    /// What refuses a plan further from the acting player than they can place one, or null within that.
    /// </summary>
    internal string? TooFar(Vector2 p) => world.Player.DistanceTo(p) > 5.5f ? "Build within 5 tiles of yourself." : null;
    /// <summary>
    /// How far past their own footprint buildings keep away from a door, ladder or station work spot.
    /// </summary>
    private const float ApproachRoom = .45f;

    private static bool NearApproach(ThingKind kind, Vector2 at, float rotation, Vector2 approach) =>
        kind == ThingKind.Workshop ? WorkshopSite.Reserves(at, rotation, approach, ApproachRoom)
        : kind == ThingKind.Tent ? Tent.NearPost(approach - at, ApproachRoom)
        : at.DistanceTo(approach) < World.Footprint(kind) + ApproachRoom || kind == ThingKind.Reinforced
            && (at + World.BellowsFootprintOffset.Rotated(rotation)).DistanceTo(approach) < World.BellowsFootprintRadius + ApproachRoom;

    private string? TentGroundBlock(Vector2 center) {
        for (float x = -Tent.HalfSize; x <= Tent.HalfSize; x++)
            for (float y = -Tent.HalfSize; y <= Tent.HalfSize; y++) {
                var at = center + new Vector2(x, y);
                if (!(World.Open(at) || VolcanoCrater.FloorAt(at).HasValue) || world.Tunnel.RubbleBlocks(at) || !AwayFromWater(at))
                    return "Choose dry, open ground for the whole tent.";
            }
        if (Tent.NearPost(Terrain.Spawn - center, CaveMap.BodyRadius)) return "Leave the arrival point clear of the tent posts.";
        foreach (var player in world.Players)
            if (player.CaveFloor == null && Tent.NearPost(player.Pos - center, CaveMap.BodyRadius)) return "Leave room around players at the tent posts.";
        foreach (var worker in world.Workers)
            if (Tent.NearPost(worker.Pos - center, CaveMap.BodyRadius)) return "Leave room around workers at the tent posts.";
        return null;
    }

    private static bool TentOverlap(Vector2 tent, ThingKind kind, Vector2 at, float rotation, float resourceRoom = 0) {
        var offset = at - tent;
        float extent = World.Footprint(kind);
        if (kind is ThingKind.Hut or ThingKind.Mine or ThingKind.Tree or ThingKind.Tent)
            return Tent.InsideRoof(offset, extent + ApproachRoom);
        if (Tent.NearPost(offset, extent + resourceRoom + ApproachRoom, square: IsZone(kind))) return true;
        if (kind == ThingKind.Reinforced && Tent.NearPost(offset + World.BellowsFootprintOffset.Rotated(rotation), World.BellowsFootprintRadius + ApproachRoom))
            return true;
        if (WorkSpots.TryGetValue(kind, out var spots))
            foreach (var (spot, _) in spots)
                if (Tent.NearPost(offset + spot.Rotated(rotation), ApproachRoom)) return true;
        return false;
    }

    private bool OverlapsGeologistTent(ThingKind kind, Vector2 at, float rotation) {
        if (world.GeologicalSurveys.Tent is not Vector2 center) return false;
        if (NearApproach(kind, at, rotation, center + Vector2.Down * GeologistVisit.TentDoor)) return true;
        var half = new Vector2(GeologistVisit.TentHalfWidth, GeologistVisit.TentHalfLength);
        var area = new Rect2(center - half, half * 2).Grow(.1f);
        if (kind == ThingKind.Workshop) return WorkshopSite.Overlaps(at, rotation, area);
        if (kind == ThingKind.Pier) return PierSite.FootprintAt(PierSite.Snap(at)).Intersects(area);
        if (kind == ThingKind.MountainStairs)
            return world.MountainStairs.PlanAt(at, rotation).EdgeDistance(center) < area.Size.Length() / 2;
        if (kind == ThingKind.Tent) return Tent.RoofAt(at).Intersects(area);
        if (kind == ThingKind.StrawBed) {
            var bed = new Vector2(StrawBed.HalfWidth, StrawBed.HalfLength);
            return WorkshopSite.OnMap(at, rotation, new Rect2(-bed, bed * 2)).Intersects(area);
        }
        if (kind is ThingKind.GravelPath or ThingKind.SteelPiping or ThingKind.InsulatedPipe || IsZone(kind)) {
            float extent = IsZone(kind) ? World.Footprint(kind) : .5f;
            return new Rect2(at - Vector2.One * extent, Vector2.One * (extent * 2)).Intersects(area);
        }
        return WorkshopSite.Touches(area, at, World.Footprint(kind)) || kind == ThingKind.Reinforced
            && WorkshopSite.Touches(area, at + World.BellowsFootprintOffset.Rotated(rotation), World.BellowsFootprintRadius);
    }

    private static bool TooClose(Thing t, ThingKind kind, Vector2 at, float rotation) {
        if (kind == ThingKind.SulfurQuarry && t.Pos.DistanceTo(at + SulfurQuarry.Pallet.Rotated(rotation))
            < SulfurQuarry.PalletRadius + (t.IsResource ? ResourceRoom : World.Footprint(t.Kind))) return true;
        if (t.Kind == ThingKind.SulfurQuarry && at.DistanceTo(t.ToWorld(SulfurQuarry.Pallet))
            < SulfurQuarry.PalletRadius + World.Footprint(kind)) return true;
        if (kind == ThingKind.SteamPress && !IsZone(t.Kind) && NearApproach(t.Kind, t.Pos, t.Rotation, at + SteamPresses.WorkStand.Rotated(rotation))) return true;
        if (t.Kind == ThingKind.SteamPress && !IsZone(kind) && NearApproach(kind, at, rotation, SteamPresses.Stand(t))) return true;
        if (t.Kind == ThingKind.Workshop) return WorkshopSite.Overlaps(t.Pos, t.Rotation, kind, at, rotation);
        if (kind == ThingKind.Workshop) return WorkshopSite.Overlaps(at, rotation, t)
            || t.Kind == ThingKind.Tree && WorkshopSite.Reserves(at, rotation, t.Pos, TreePlanting.TrunkRadius(t.Id, t.TreeStage));
        if (kind == ThingKind.Tent) return TentOverlap(at, t.Kind, t.Pos, t.Rotation, t.IsResource ? YardResourceRoom : 0)
            || t.Kind == ThingKind.Tree && TrunkOverlaps(at - t.Pos, kind, TreePlanting.TrunkRadius(t.Id, t.TreeStage));
        if (t.Kind == ThingKind.Tent) return TentOverlap(t.Pos, kind, at, rotation);
        if (t.Kind == ThingKind.Tree && TrunkOverlaps(at - t.Pos, kind, TreePlanting.TrunkRadius(t.Id, t.TreeStage))) return true;
        float margin = World.Footprint(kind) + (t.IsResource ? ResourceRoom : World.Footprint(t.Kind) + .45f);
        var delta = t.Pos - at;
        if (t.Kind == ThingKind.Farm ? Math.Abs(delta.X) < margin && Math.Abs(delta.Y) < margin : delta.LengthSquared() < margin * margin)
            return true;
        if (kind == ThingKind.BeehiveCokeOven && !IsZone(t.Kind))
            foreach (var (spot, _) in WorkSpots[kind])
                if (NearApproach(t.Kind, t.Pos, t.Rotation, at + spot.Rotated(rotation))) return true;
        if (t.Kind == ThingKind.BeehiveCokeOven && !IsZone(kind))
            foreach (var (spot, _) in WorkSpots[t.Kind])
                if (NearApproach(kind, at, rotation, t.ToWorld(spot))) return true;
        if (kind == ThingKind.Reinforced && t.Kind == ThingKind.StrawBed) return BellowsOverlapBed(at, rotation, t.Pos, t.Rotation);
        if (kind == ThingKind.StrawBed && t.Kind == ThingKind.Reinforced) return BellowsOverlapBed(t.Pos, t.Rotation, at, rotation);
        if (kind == ThingKind.Reinforced && FurnaceNeedsRoom(at, rotation, t.Pos,
            t.IsResource ? ResourceRoom : World.Footprint(t.Kind) + ApproachRoom, IsZone(t.Kind))) return true;
        if (t.Kind != ThingKind.Reinforced) return false;
        if (FurnaceNeedsRoom(t.Pos, t.Rotation, at, World.Footprint(kind) + ApproachRoom)) return true;
        if (kind != ThingKind.Reinforced) return false;
        float bellowsRoom = World.BellowsFootprintRadius + ApproachRoom;
        return FurnaceNeedsRoom(t.Pos, t.Rotation, at + World.BellowsFootprintOffset.Rotated(rotation), bellowsRoom)
            || FurnaceNeedsRoom(at, rotation, t.ToWorld(World.BellowsFootprintOffset), bellowsRoom);
    }

    private string? SawingPlacement(Vector2 center, float rotation) {
        const string blocked = "Leave level, dry ground at both ends and where Logs are delivered.";
        float height = world.WalkingHeight(center);
        for (int end = -1; end <= 1; end++)
            for (int side = -1; side <= 1; side++) {
                var spot = center + new Vector2(side * SawingStation.FrameHalfWidth, end * SawingStation.StandDistance).Rotated(rotation);
                if (!DryOpen(spot) || MathF.Abs(world.WalkingHeight(spot) - height) > .08f) return blocked;
            }
        var log = HeavyLoad.Of(ThingKind.Log)!.Value;
        float angle = SawingStation.LogAngle(rotation);
        var output = center + SawingStation.OutputOffset.Rotated(rotation);
        var along = Vector2.FromAngle(angle);
        if (!DryOpen(output) || !DryOpen(output + along * log.HalfLength) || !DryOpen(output - along * log.HalfLength))
            return "Leave dry, open ground beside the frame for the Wood planks.";
        var drop = center + SawingStation.DeliveryOffset.Rotated(rotation);
        if (MathF.Abs(world.WalkingHeight(log.End(drop, angle, false)) - height) > .08f ||
            MathF.Abs(world.WalkingHeight(log.End(drop, angle, true)) - height) > .08f) return blocked;
        var clearance = new CarryClearance(world, log, indexTrees: false);
        if (!clearance.Fits(new(drop, angle))) return blocked;
        foreach (var workshop in world.ThingsOf(ThingKind.Workshop))
            if (BlocksSawingApproach(workshop.Kind, workshop.Pos, workshop.Rotation, center, rotation))
                return "Leave the Workshop and its exit clear.";
        return null;
    }

    private static bool BlocksSawingApproach(ThingKind kind, Vector2 at, float rotation, Vector2 station, float stationRotation) {
        if (World.BuiltOver(kind)) return false;
        var ends = Vector2.Down.Rotated(stationRotation) * SawingStation.StandDistance;
        if (NearApproach(kind, at, rotation, station - ends) ||
            NearApproach(kind, at, rotation, station + ends) ||
            NearApproach(kind, at, rotation, station + SawingStation.OutputOffset.Rotated(stationRotation))) return true;
        var half = new Vector2(.32f, HeavyLoad.Of(ThingKind.Log)!.Value.CarrierDistance + .29f);
        var delivery = station + SawingStation.DeliveryOffset.Rotated(stationRotation);
        if (kind == ThingKind.Workshop) {
            var deliveryHalf = half.Rotated(stationRotation).Abs();
            var area = new Rect2(delivery - deliveryHalf, deliveryHalf * 2);
            return WorkshopSite.OnMap(at, rotation, WorkshopSite.Floor).Intersects(area, includeBorders: true)
                || WorkshopSite.OnMap(at, rotation, WorkshopSite.Apron).Intersects(area, includeBorders: true);
        }
        var local = (at - delivery).Rotated(-stationRotation);
        float radius = World.Footprint(kind);
        if ((local.Abs() - half).Max(Vector2.Zero).LengthSquared() < radius * radius) return true;
        if (kind != ThingKind.Reinforced) return false;
        var bellows = local + World.BellowsFootprintOffset.Rotated(rotation - stationRotation);
        return (bellows.Abs() - half).Max(Vector2.Zero).LengthSquared() < World.BellowsFootprintRadius * World.BellowsFootprintRadius;
    }

    private bool DryCastingGround(Vector2 center, float rotation) {
        if (!DryFootprint(center, IndustrialCokeFurnace.Footprint)) return false;
        var load = HeavyLoad.Of(ThingKind.SteelBeam)!.Value;
        var output = center + IndustrialCokeFurnace.OutputCenter.Rotated(rotation);
        var end = Vector2.Right.Rotated(rotation) * load.CarrierDistance;
        var outOfMold = Vector2.Down.Rotated(rotation) * IndustrialCokeFurnace.CarryOutDistance;
        return DryOpen(output - end) && DryOpen(output + end)
            && DryOpen(output - end + outOfMold) && DryOpen(output + end + outOfMold);
    }

    private bool DryFootprint(Vector2 center, float radius) {
        if (!DryOpen(center)) return false;
        for (int i = 0; i < 8; i++)
            if (!DryOpen(center + Vector2.FromAngle(i * Mathf.Tau / 8) * radius)) return false;
        return true;
    }

    /// <summary>The bellows and both operating spots leave room around solid objects. Walkable yards can reach the operating spots.</summary>
    private static bool FurnaceNeedsRoom(Vector2 furnace, float rotation, Vector2 at, float extent, bool yard = false) {
        var offset = at - furnace - World.BellowsFootprintOffset.Rotated(rotation);
        if (yard) return BellowsOverlapRectangle(offset, Vector2.One * extent);
        float bellowsRoom = World.BellowsFootprintRadius + extent;
        if (offset.LengthSquared() < bellowsRoom * bellowsRoom) return true;
        foreach (var (spot, _) in WorkSpots[ThingKind.Reinforced])
            if (at.DistanceSquaredTo(furnace + spot.Rotated(rotation)) < extent * extent) return true;
        return false;
    }

    /// <summary>A walkable bed can reach a work spot when its straw stays outside the bellows footprint.</summary>
    private static bool BellowsOverlapBed(Vector2 furnace, float rotation, Vector2 bed, float bedRotation) {
        var offset = furnace + World.BellowsFootprintOffset.Rotated(rotation) - bed;
        return BellowsOverlapRectangle(offset.Rotated(-bedRotation), new Vector2(StrawBed.HalfWidth, StrawBed.HalfLength));
    }

    private static bool BellowsOverlapRectangle(Vector2 offset, Vector2 halfSize) =>
        (offset.Abs() - halfSize).Max(Vector2.Zero).LengthSquared() < World.BellowsFootprintRadius * World.BellowsFootprintRadius;

    private string? ZoneBlock(ThingKind kind, Vector2 p) {
        if (TooFar(p) is string far) return far;
        float half = World.Footprint(kind);
        // The farm's outer edge is a full tile beyond its outermost whole-tile centers.
        float sample = kind == ThingKind.Farm ? half : ZoneSize / 2 - .5f;
        for (float x = -sample; x <= sample; x++)
            for (float y = -sample; y <= sample; y++) {
                var q = p + new Vector2(x, y);
                if (!DryOpen(q) || Terrain.Spawn.DistanceTo(q) < 1) return "Choose dry, open ground.";
            }
        // Yards may touch edge to edge; anything else keeps its usual room from the square.
        foreach (var t in world.S.Things) {
            if (!IsZone(t.Kind) && t.IsResource && t.Kind != ThingKind.Tree && t.Remaining <= 0 || World.BuiltOver(t.Kind) || !t.TakesGround) continue;
            if (t.Kind == ThingKind.Workshop) {
                if (WorkshopSite.Overlaps(t.Pos, t.Rotation, kind, p, 0)) return "Leave the Workshop and its exit clear.";
                continue;
            }
            if (t.Kind == ThingKind.Tent) {
                if (TentOverlap(t.Pos, kind, p, 0)) return "Leave the tent posts clear.";
                continue;
            }
            if (t.Kind == ThingKind.Tree && TrunkOverlaps(p - t.Pos, kind, TreePlanting.TrunkRadius(t.Id, t.TreeStage)))
                return "Leave room around resources and buildings.";
            if (t.Kind == ThingKind.Reinforced && FurnaceNeedsRoom(t.Pos, t.Rotation, p, half + .2f, yard: true))
                return "Leave room around resources and buildings.";
            float margin = IsZone(t.Kind) ? World.Footprint(t.Kind) - .05f : t.IsResource ? YardResourceRoom : World.Footprint(t.Kind) + .2f;
            if (Math.Abs(t.Pos.X - p.X) < half + margin && Math.Abs(t.Pos.Y - p.Y) < half + margin) return "Leave room around resources and buildings.";
        }
        return Unaffordable(kind);
    }
    /// <summary>
    /// Builds what <see cref="PlacementBlock"/> allows.
    /// Returns a new building, or null after laying a gravel path or steel pipe tile or refusing placement.
    /// </summary>
    public Thing? Build(ThingKind kind, Vector2 p, float rotation = 0, PipeShape pipeShape = PipeShape.Straight) {
        if (!world.Data.Buildings.ContainsKey(kind) || !p.IsFinite()) return null;
        var snapped = Snap(kind, p);
        var blocked = PlacementBlock(kind, kind == ThingKind.Pier ? p : snapped, rotation: rotation, pipeShape: pipeShape);
        bool badlands = !MineSupports.IsPlan(kind) && !world.Caves.Underground && BadlandsTerrain.Contains(p);
        if (badlands || blocked == LandClaims.OutsideOwnedLand) {
            if (!ValidRotation(kind, rotation) || world.Busy()) return null;
            // A refused build changes the settlement's goals, so even this attempt must reach its server.
            if (world.Remote && world.Forwarded(Verb.Build, item: kind.Id(), at: p, rotation: rotation, pipeShape: pipeShape)) return null;
            if (badlands) world.S.Milestones.Add(LandClaims.BadlandsBuildAttempt);
            if (blocked == LandClaims.OutsideOwnedLand) world.S.Milestones.Add(LandClaims.PrivateProperty);
        }
        p = snapped;
        if (kind == ThingKind.Pier) rotation = PierSite.RotationAt(p);
        if (blocked != null) { world.Say(blocked); return null; }
        if (world.Busy() || world.Forwarded(Verb.Build, item: kind.Id(), at: p, rotation: rotation, pipeShape: pipeShape)) return null;
        if (MineSupports.IsPlan(kind)) {
            if (world.Mines.SupportAt(p) is MineSupports.Site site) {
                if (kind == ThingKind.TimberSupport) world.Mines.BeginTimberFitting(site);
                else world.Mines.Steel.BeginPlayerFitting(site);
            }
            return null;
        }
        bool upgrade = kind == ThingKind.InsulatedPipe && world.SteelPipes.Laid(Terrain.TileAt(p));
        world.S.Backpack.Spend(upgrade ? world.Data.PipeUpgrade : world.Data.Buildings[kind].Cost);
        world.S.Milestones.Add(kind.Id());
        if (kind == ThingKind.GravelPath) { world.GravelPaths.Lay(Terrain.TileAt(p)); world.Play("place_building", p); return null; }
        if (SteelPipes.IsPlan(kind)) {
            var tile = Terrain.TileAt(p);
            if (upgrade) world.SteelPipes.Insulate(tile);
            else world.SteelPipes.Lay(tile, rotation, pipeShape, kind == ThingKind.InsulatedPipe);
            world.Play("place_building", p);
            return null;
        }
        var t = world.Add(kind, p, rotation: rotation); world.Settle(t); world.Play("place_building", p);
        if (kind == ThingKind.MountainStairs) {
            world.MountainStairs.SetStart(t);
            world.Made?.Invoke(world.S.Actor.Id, t.Id);
        }
        if (kind == ThingKind.SulfurQuarry) world.Made?.Invoke(world.S.Actor.Id, t.Id);
        if (kind == ThingKind.Campfire) { t.Burn = world.Data.CampfireSeconds; world.Play("start_fire", p); }
        if (kind == ThingKind.Mine) { world.Say($"Marked the {Mines.Name(t)} site. Deliver the materials to fit its frame."); world.Made?.Invoke(world.S.Actor.Id, t.Id); }
        if (kind == ThingKind.Tunnel) {
            world.Say("Tunnel marked. Digging the utility tunnel requires a pickaxe.");
            world.Made?.Invoke(world.S.Actor.Id, t.Id);
        }
        if (kind == ThingKind.Pier) { world.Say("Marked the Pier site. Deliver planks and stone bricks, or assign a hauler."); world.Made?.Invoke(world.S.Actor.Id, t.Id); }
        return t;
    }
    /// <summary>
    /// Why a building cannot come down now, or null: someone shelters in it, or a cart is out from it.
    /// </summary>
    private string? DismantleBlock(Thing t) {
        if (t.Kind == ThingKind.Tunnel) return "The tunnel is part of the cliff.";
        if (t.Kind == ThingKind.MountainStairs && t.MountainStairStage != MountainStairStage.Marked) return "The mountain stairs are part of the rock face.";
        if (t.Kind == ThingKind.Mine && world.Mines.DismantleBlock(t) is string mineBlock) return mineBlock;
        if (t.CokeOvenRaking is { OperatorId: > 0 }) return "Wait until the bottom window is clear.";
        if (t.CokeOvenLoading is { OperatorId: > 0 }) return "Wait until the hatch is clear.";
        if (t.Casting != null) return "Finish the casting before taking down the furnace.";
        if (t.Kind == ThingKind.GrainMill && GrainMill.DismantleBlock(t) is string millBlock) return millBlock;
        if (t.Kind == ThingKind.Pier && world.Piers.DismantleBlock(t) is string pierBlock) return pierBlock;
        if (t.SteamPress?.Engine.Installed == true) return "Remove the Steam engine before taking down the Steam press.";
        if (t.WorkshopWork != null) return "Finish the assembly in the Workshop first.";
        if (world.GeologicalSurveys.Visit.Cabin == t.Id) return "The geologist is staying here until morning.";
        foreach (var w in world.Workers) if (BarrelHaul.OnLadderOrRoof(w, t)) return "Wait for the worker to come down the ladder.";
        foreach (var p in world.S.Players) if (p.Sheltered == t.Id || p.Door != Doorway.None && p.DoorCabin == t.Id) return "Someone is inside. It can come down once they step out.";
        foreach (var order in world.S.Orders) if (order.Signpost == t.Id) return "A cart is out from this trading post. Wait for it to come back.";
        return null;
    }
    /// <summary>
    /// Takes a building down: its cost, anything delivered to build it and everything it holds go to the backpack,
    /// and what does not fit waits in a recovery box where it stood.
    /// </summary>
    public bool Dismantle(Thing t) {
        if (t.Kind == ThingKind.Hole) {
            if (!world.Reaches(t)) { world.Say("Walk closer first."); return false; }
            if (world.Busy() || world.Forwarded(Verb.Dismantle, t.Id)) return true;
            return world.S.Things.Remove(t);
        }
        if (!world.Data.Buildings.TryGetValue(t.Kind, out var def)) return false;
        if (!world.Reaches(t)) { world.Say("Walk closer first."); return false; }
        if (DismantleBlock(t) is string refused) { world.Say(refused); return false; }
        if (world.Busy() || world.Forwarded(Verb.Dismantle, t.Id)) return true;
        if (world.HeldByOthers(t)) return false;
        // Liquid fills the backpack's vessels, and the rest is spilled.
        string spilled = "";
        foreach (var box in World.Boxes(t)) if (box != null) spilled += world.PourOut(box);
        if (t.Kind == ThingKind.StrawBed) world.Sleep.WakeIn(t, "Someone took down your straw bed.");
        if (t.Kind == ThingKind.StrawBed && !StrawBed.Salvage(world, t)) {
            RemoveBuilding(t); world.Say("The straw bed is down. Nothing could be salvaged."); return true;
        }
        var back = new Dictionary<string, int>(def.Cost);
        if (t.PumpEngine is { Installed: true }) back[SteamEngines.Item] = back.GetValueOrDefault(SteamEngines.Item) + 1;
        if (t.Kind == ThingKind.Mine && t.MineStage >= MineStage.Supplied) foreach (var (item, amount) in world.Data.Mine.Materials) back[item] = back.GetValueOrDefault(item) + amount;
        if (t.Kind == ThingKind.Pier && t.PierStage >= PierStage.Supplied) foreach (var (item, amount) in world.Data.PierMaterials) back[item] = amount;
        RemoveBuilding(t);
        Inventory? rest = null;
        GiveBack(back, t.Pos, ref rest);
        foreach (var box in World.Boxes(t)) if (box != null) GiveBack(box, t.Pos, ref rest);
        world.Say((rest == null ? $"The {world.Lower(def.Name)} is down. Everything is back in your backpack." : $"The {world.Lower(def.Name)} is down. What did not fit in your backpack is in a box where it stood.") + spilled);
        return true;
    }

    /// <summary>Destroys buildings reached by a growing trunk and leaves their stored items in recovery boxes.</summary>
    internal void CrushInTrunk(Vector2 centre, float radius) {
        foreach (var kind in world.Data.Buildings.Keys) {
            var buildings = world.ThingsOf(kind);
            for (int i = buildings.Count - 1; i >= 0; i--) {
                var building = buildings[i];
                if (kind == ThingKind.MountainStairs) continue;
                if (kind == ThingKind.Workshop ? WorkshopSite.UsesFloor(building, centre, radius) : TrunkOverlaps(building.Pos - centre, kind, radius))
                    Crush(building);
            }
        }
    }

    private static bool TrunkOverlaps(Vector2 offset, ThingKind kind, float radius) {
        float footprint = World.Footprint(kind);
        if (IsZone(kind) || kind == ThingKind.Tent) offset = (offset.Abs() - Vector2.One * footprint).Max(Vector2.Zero);
        else radius += footprint;
        return offset.LengthSquared() < radius * radius;
    }

    private void Crush(Thing t) {
        if (t.Kind == ThingKind.Hut) world.Doorways.Evacuate(t);
        world.Sleep.WakeIn(t, "Your sleeping place was crushed.");
        Inventory? recovery = null;
        if ((t.PumpEngine ?? t.SteamPress?.Engine) is { Installed: true } engine)
            engine.Remove(RecoveryRoom(ref recovery, t.Pos, SteamEngines.Item, 1));
        foreach (var box in World.Boxes(t)) {
            if (box == null) continue;
            world.ReleaseIn(box);
            foreach (string item in box.Items.Keys.ToArray())
                if (world.Data.VesselFor(item) == null) Recover(ref recovery, t.Pos, box, item);
        }
        RemoveBuilding(t);
        world.Say($"A growing tree crushed the {world.Lower(world.Data.Name(t.Kind))}.");
    }

    /// <summary>A blast destroys a building or a container with everything it holds, and a cart that is out from it. Nothing comes back.</summary>
    internal void Blast(Thing t) {
        if (t.Kind == ThingKind.Hut) world.Doorways.Evacuate(t);
        world.Sleep.WakeIn(t, "Your sleeping place was blown up.");
        foreach (var box in World.Boxes(t)) if (box != null) world.ReleaseIn(box);
        world.S.Orders.RemoveAll(order => order.Signpost == t.Id);
        world.CokeOven.CancelLoad(t);
        world.CokeOven.Window.Cancel(t);
        world.S.Things.Remove(t);
        if (t.Kind == ThingKind.Hut) world.GeologicalSurveys.CabinRemoved(t.Id);
        if (t.Kind == ThingKind.Toolstation) world.ToolsChanged();
    }

    private void RemoveBuilding(Thing t) {
        if (t.Kind == ThingKind.SawingStation) world.SawingStation.Salvage(t);
        world.CokeOven.CancelLoad(t);
        world.CokeOven.Window.Cancel(t);
        world.S.Things.Remove(t);
        if (t.Kind == ThingKind.Hut) world.GeologicalSurveys.CabinRemoved(t.Id);
        world.Play("take_down_building", t.Pos);
        if (t.Kind == ThingKind.Toolstation) world.ToolsChanged();
    }
    /// <summary>
    /// What the remove selector points at: a visible pipe in the underground view, or a building or gravel path on
    /// the surface.
    /// </summary>
    public Removal RemovalAt(Thing? picked, Vector2 at, Layer layer = Layer.Surface) {
        if (layer == Layer.Underground) {
            var pipe = Terrain.TileAt(at);
            return world.Sees(pipe) && world.SteelPipes.Laid(pipe) ? Removal.OfPipe(pipe) : Removal.None;
        }
        if (picked is { } building && (building.Kind == ThingKind.Hole || world.Data.Buildings.ContainsKey(building.Kind))) return Removal.Of(building);
        return world.GravelPaths.TileUnder(at) is Vector2I tile ? Removal.Of(tile) : Removal.None;
    }
    /// <summary>Whether what the remove selector points at is within the acting player's reach.</summary>
    public bool InReach(Removal removal) {
        if (removal.Pipe is Vector2I pipe) return PipeRemovalBlock(pipe) == null;
        if (world.Find(removal.Building) is Thing building) return world.Reaches(building);
        return removal.Tile is Vector2I tile && world.GravelPaths.TakeUpBlock(tile) == null;
    }
    /// <summary>Takes down the building, gravel path or steel pipe the remove selector points at.</summary>
    public bool Remove(Removal removal) {
        if (removal.Pipe is Vector2I pipe) return TakeUpPipe(pipe);
        if (world.Find(removal.Building) is Thing building) return Dismantle(building);
        return removal.Tile is Vector2I tile && world.GravelPaths.TakeUp(tile);
    }

    private string? PipeRemovalBlock(Vector2I tile) {
        if (!world.SteelPipes.Laid(tile)) return "No steel pipe here.";
        return world.Reaches(tile) ? null : "Walk closer first.";
    }

    /// <summary>Takes up a steel pipe in reach and returns its materials to the player or a recovery box.</summary>
    internal bool TakeUpPipe(Vector2I tile) {
        if (PipeRemovalBlock(tile) is string refused) { world.Say(refused); return false; }
        if (!world.Data.Buildings.TryGetValue(ThingKind.SteelPiping, out var plan)) return false;
        if (world.Busy() || world.Forwarded(Verb.TakeUpPipe, at: tile)) return true;
        world.SteelPipes.Remove(tile);
        world.Play("take_down_building", tile);
        if (!GiveBack(plan.Cost, tile)) world.Say("The steel pipe did not fit in your backpack. It is in a box where it lay.");
        return true;
    }
    /// <summary>
    /// Puts items into the acting player's backpack and what does not fit into a recovery box at <paramref name="at"/>;
    /// true when all of it fitted.
    /// </summary>
    internal bool GiveBack(Dictionary<string, int> items, Vector2 at) {
        Inventory? rest = null;
        GiveBack(items, at, ref rest);
        return rest == null;
    }

    private void GiveBack(Dictionary<string, int> items, Vector2 at, ref Inventory? rest) {
        foreach (var (item, amount) in items) {
            int left = amount - world.S.Backpack.Add(item, amount);
            if (left > 0) RecoveryRoom(ref rest, at, item, left).Add(item, left);
        }
    }

    /// <summary>Moves everything a box holds into the backpack and what does not fit into the recovery box, each firebug keeping its life.</summary>
    private void GiveBack(Inventory box, Vector2 at, ref Inventory? rest) {
        foreach (string item in box.Items.Keys.ToArray()) {
            box.TransferTo(world.S.Backpack, item, box[item]);
            Recover(ref rest, at, box, item);
        }
    }

    /// <summary>Moves what a box still holds of an item into the recovery box, each firebug keeping its life.</summary>
    private void Recover(ref Inventory? rest, Vector2 at, Inventory box, string item) {
        int count = box[item];
        if (count > 0) box.TransferTo(RecoveryRoom(ref rest, at, item, count), item, count);
    }

    private Inventory RecoveryRoom(ref Inventory? box, Vector2 at, string item, int count) {
        if (box == null) { box = world.Deaths.RecoveryBox(at).Inventory; box.Slots = 0; }
        int stack = box.StackOf(item);
        box.Slots += (count + stack - 1) / stack;
        return box;
    }
}
