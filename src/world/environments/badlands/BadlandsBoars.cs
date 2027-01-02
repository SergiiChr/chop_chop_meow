using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Badlands boars leave their usual routes to forage, raid farm plots, charge or react to a shot.</summary>
internal sealed class BadlandsBoars(World world) {
    internal const float FullHealth = 450, FallSeconds = .35f, RootingSeconds = 4.6f;
    private const float Approach = 5.5f, ChargeSpeed = 5.4f, ChargeSeconds = 1.30f, BraceSeconds = .66f;
    private const float ChargeDamage = 34, ChargeRecovery = 1.4f, ReelSeconds = .42f;
    private const float WalkSpeed = 1.25f, ForageRadius = 13, Nose = .79f, NibbleSeconds = 2.2f, ForageCooldownDays = 3;
    private const float ContactWidth = .40f, ProbeStep = .28f;
    private const float FarmStandLimit = Farms.HalfSize - .65f;
    private readonly record struct Section(float Along, float Radius, float Top);
    private static readonly Section[] sections = [new(-.37f, .20f, .75f), new(-.10f, .22f, .86f),
        new(.17f, .23f, BackHeight), new(.43f, .18f, .78f), new(.67f, .15f, .66f)];
    private readonly BadlandsBoar?[] spare = new BadlandsBoar?[BadlandsWildlife.Count];

    internal void Reset() {
        // The first detour can start off screen, so have room ready before the world ticks.
        world.S.Boars.EnsureCapacity(BadlandsWildlife.BoarIndices.Length);
        foreach (int index in BadlandsWildlife.BoarIndices) spare[index] = new BadlandsBoar { Id = index };
    }

    /// <summary>How high a boar's back is off the ground.</summary>
    internal const float BackHeight = .91f;
    internal static int Sections => sections.Length;
    internal static (Vector2 At, float Radius, float Top) Body(BadlandsAnimal animal, int section) {
        var (along, radius, top) = sections[section];
        return (animal.Position + animal.Heading * along, radius, top);
    }

    internal BadlandsBoar? Find(int index) {
        foreach (var boar in world.S.Boars) if (boar.Id == index) return boar;
        return null;
    }

    internal BadlandsAnimal AnimalAt(int index, float time) =>
        world.TreeFalls.CrushedDeer(index) is CrushedAnimal crushed
            ? (world.TreeFalls.Find(StruckAnimalKind.BadlandsDeer, index)?.Place(crushed.At) ?? BadlandsWildlife.At(index, crushed.At)) with { Mode = BoarMode.Dead, EndsAt = crushed.At + FallSeconds }
            : world.TreeFalls.Find(StruckAnimalKind.BadlandsDeer, index) is { } struck
                ? struck.Down(time) ? struck.Place(time) with { Mode = BoarMode.Toppled, EndsAt = struck.DownAt + Shove.KnockdownSeconds } : struck.Place(time)
                : AnimalAt(index, time, Find(index));

    private static BadlandsAnimal AnimalAt(int index, float time, BadlandsBoar? boar) {
        if (boar == null) return BadlandsWildlife.At(index, time);
        if (boar.Mode == BoarMode.Roaming)
            return BadlandsWildlife.Along(index, boar.RouteDistance + BadlandsWildlife.Travel(index, Math.Max(0, time - boar.RoamSince)));
        return new(WildlifeKind.Boar, boar.Pos, boar.Heading, boar.Walked, false, boar.Mode, boar.EndsAt);
    }

    internal BadlandsBoar Remember(int index) {
        if (Find(index) is { } known) return known;
        var animal = BadlandsWildlife.At(index, world.Time);
        var boar = spare[index]!;
        boar.Pos = animal.Position;
        boar.Facing = animal.Heading.Angle();
        boar.RouteDistance = animal.Distance;
        boar.RoamSince = world.Time;
        world.S.Boars.Add(boar);
        return boar;
    }

    /// <summary>Hurts a boar, which reels, or falls over and gets up again when the blow <paramref name="topples"/> it.</summary>
    internal void Hit(BadlandsBoar boar, float damage, Vector2 from, bool topples = false) {
        if (boar.Mode == BoarMode.Dead) return;
        if (boar.Mode == BoarMode.Roaming) LeaveRoute(boar, AnimalAt(boar.Id, world.Time));
        float before = boar.Health;
        boar.Health = Math.Max(0, before - damage);
        world.ReportCombatImpact(CombatantKind.Boar, boar.Id, boar.Pos, .57f, null, from, before, boar.Health);
        if (boar.Health > 0) {
            if (boar.Mode != BoarMode.Toppled) Change(boar, topples ? BoarMode.Toppled : BoarMode.Reeling, topples ? Shove.KnockdownSeconds : ReelSeconds);
        } else { Change(boar, BoarMode.Dead, FallSeconds); world.Say("The boar falls."); }
    }

    internal void Tick(float dt, float before) {
        bool seek = MathF.Floor(before) != MathF.Floor(world.Time);
        foreach (int index in BadlandsWildlife.BoarIndices) {
            var known = Find(index);
            if (known?.Mode == BoarMode.Dead) continue;
            var animal = AnimalAt(index, world.Time, known);
            if (animal.Mode is not (BoarMode.Toppled or BoarMode.Reeling) && RunSpooked(known, index, animal, dt)) continue;
            if (animal.Mode is BoarMode.Roaming or BoarMode.SeekingAcorns or BoarMode.Foraging or BoarMode.Returning or BoarMode.SeekingCrop or BoarMode.Rooting) {
                if (NearestPlayer(animal.Position) is { } player) {
                    var boar = known ?? Remember(index);
                    if (boar.Mode == BoarMode.Roaming) LeaveRoute(boar, animal);
                    Face(boar, world.BodyOf(player));
                    Change(boar, BoarMode.Bracing, BraceSeconds);
                    continue;
                }
            }
            if (animal.Mode == BoarMode.Roaming) {
                if (!seek) continue;
                if ((known == null || world.Time >= known.NextForageAt) && FindAcorns(animal.Position) is { } spot) {
                    var boar = known ?? Remember(index);
                    LeaveRoute(boar, animal);
                    Change(boar, BoarMode.SeekingAcorns);
                    boar.LeafSpotId = spot.Id;
                } else if (FindCrop(animal.Position, index) is { } crop) {
                    var boar = known ?? Remember(index);
                    LeaveRoute(boar, animal);
                    Change(boar, BoarMode.SeekingCrop);
                    boar.FarmId = crop.Farm.Id;
                    boar.FarmSpot = crop.Spot;
                }
            } else if (known != null) Advance(known, dt, before);
        }
    }

    private void Advance(BadlandsBoar boar, float dt, float before) {
        switch (boar.Mode) {
            case BoarMode.SeekingAcorns:
            case BoarMode.Foraging:
                Forage(boar, dt);
                break;
            case BoarMode.SeekingCrop:
            case BoarMode.Rooting:
                Raid(boar, dt);
                break;
            case BoarMode.Bracing:
                if (world.Time >= boar.EndsAt) Change(boar, BoarMode.Charging, ChargeSeconds);
                break;
            case BoarMode.Charging:
                Charge(boar, Math.Min(dt, boar.EndsAt - before));
                if (boar.Mode == BoarMode.Charging && world.Time >= boar.EndsAt) Change(boar, BoarMode.Recovering, ChargeRecovery);
                break;
            case BoarMode.Fleeing:
                Change(boar, BoarMode.Returning);
                break;
            case BoarMode.Recovering:
            case BoarMode.Reeling:
            case BoarMode.Toppled:
                if (world.Time >= boar.EndsAt) Change(boar, BoarMode.Returning);
                break;
            case BoarMode.Returning:
                ReturnToRoute(boar, dt);
                break;
        }
    }

    /// <summary>Runs a boar spooked by a falling tree, whatever it was doing. False for one that is calm.</summary>
    private bool RunSpooked(BadlandsBoar? known, int index, BadlandsAnimal animal, float dt) {
        bool roaming = animal.Mode == BoarMode.Roaming;
        var (at, heading) = (animal.Position, animal.Heading.Angle());
        var home = roaming ? at : BadlandsWildlife.Along(index, known!.RouteDistance).Position;
        if (!world.TreeFalls.Escape.Run(known ?? spare[index]!, index, ref at, ref heading, animal.Mode == BoarMode.Charging ? ChargeSpeed : 0, TreeEscape.BoarRun, dt, home)) return false;
        var boar = known ?? Remember(index);
        if (roaming) LeaveRoute(boar, animal);
        if (boar.Mode != BoarMode.Fleeing) Change(boar, BoarMode.Fleeing);
        boar.Facing = heading;
        Move(boar, at);
        return true;
    }

    private void ReturnToRoute(BadlandsBoar boar, float dt) {
        if (world.Time < boar.EndsAt) return;
        var route = BadlandsWildlife.Along(boar.Id, boar.RouteDistance);
        var (at, heading) = (boar.Pos, boar.Facing);
        bool home = TreeEscape.WalkHome(ref at, ref heading, route.Position, route.Heading.Angle(), WalkSpeed, dt);
        if (!Clear(boar.Pos, at)) {
            // The direct way back can cross an obstruction when a boar charged from a leaf spot.
            for (int offset = 2; offset <= 14; offset += 2) {
                if (RejoinAt(boar.RouteDistance + offset) || RejoinAt(boar.RouteDistance - offset)) return;
            }
            boar.EndsAt = world.Time + 1;
            return;
        }
        boar.Walked += TreeEscape.TurnSteps(boar.Facing, heading, at - boar.Pos);
        boar.Facing = heading;
        Move(boar, at);
        if (!home) return;
        Change(boar, BoarMode.Roaming);
        boar.RoamSince = world.Time;

        bool RejoinAt(double distance) {
            if (distance < 0 || !Clear(boar.Pos, BadlandsWildlife.Along(boar.Id, distance).Position)) return false;
            boar.RouteDistance = distance;
            return true;
        }
    }

    private static void LeaveRoute(BadlandsBoar boar, BadlandsAnimal animal) {
        boar.Pos = animal.Position;
        boar.Facing = animal.Heading.Angle();
        boar.RouteDistance = animal.Distance;
        boar.Walked = 0;
    }

    private void Change(BadlandsBoar boar, BoarMode mode, float seconds = 0) {
        boar.Mode = mode;
        boar.EndsAt = seconds > 0 ? world.Time + seconds : 0;
        if (mode is not (BoarMode.SeekingAcorns or BoarMode.Foraging)) boar.LeafSpotId = 0;
        if (mode is not (BoarMode.SeekingCrop or BoarMode.Rooting)) { boar.FarmId = 0; boar.FarmSpot = null; }
    }

    private static void Face(BadlandsBoar boar, Vector2 at) {
        if (at != boar.Pos) boar.Facing = (at - boar.Pos).Angle();
    }

    private PlayerState? NearestPlayer(Vector2 from) {
        PlayerState? nearest = null;
        float best = Approach * Approach;
        foreach (var player in world.Players) {
            if (!Outside(player)) continue;
            var at = world.BodyOf(player);
            float range = from.DistanceSquaredTo(at);
            if (range >= best || !Clear(from, at)) continue;
            nearest = player;
            best = range;
        }
        return nearest;
    }

    private static bool Outside(PlayerState player) => player.CaveFloor == null && player.RespawnIn <= 0 &&
        player.Health > 0 && !player.Mauled && player.Sheltered == 0 && player.Door == Doorway.None &&
        player.BoatId == 0 && BadlandsTerrain.Contains(player.Pos);

    private Thing? FindAcorns(Vector2 from) {
        Thing? nearest = null;
        float best = ForageRadius * ForageRadius;
        foreach (var spot in world.ThingsOf(ThingKind.LeafSpot)) {
            float distance = from.DistanceSquaredTo(spot.Pos);
            if (distance >= best || spot.CaveFloor != null || !BadlandsTerrain.Contains(spot.Pos) || LeafSpots.Acorns(spot) <= 0 ||
                !Clear(from, FeedingStand(from, spot.Pos))) continue;
            nearest = spot;
            best = distance;
        }
        return nearest;
    }

    private static Vector2 FeedingStand(Vector2 from, Vector2 spot) =>
        from.MoveToward(spot, Math.Max(0, from.DistanceTo(spot) - Nose));

    private void Forage(BadlandsBoar boar, float dt) {
        if (world.Find(boar.LeafSpotId) is not { Kind: ThingKind.LeafSpot } spot || LeafSpots.Acorns(spot) <= 0) {
            Change(boar, BoarMode.Returning);
            return;
        }
        if (boar.Mode == BoarMode.SeekingAcorns) {
            var stand = FeedingStand(boar.Pos, spot.Pos);
            if (!WalkTo(boar, stand, dt)) Change(boar, BoarMode.Returning);
            else if (boar.Pos.DistanceSquaredTo(spot.Pos) <= (Nose + .02f) * (Nose + .02f)) {
                Face(boar, spot.Pos);
                Change(boar, BoarMode.Foraging, NibbleSeconds);
                world.Play("rustle", spot.Pos);
            }
        } else if (world.Time >= boar.EndsAt) {
            if (world.LeafSpots.TryEatAcorn(spot)) boar.NextForageAt = world.Time + ForageCooldownDays * world.Data.DaySeconds;
            Change(boar, BoarMode.Returning);
        }
    }

    private static bool RaidTarget(Thing farm) => farm.Kind == ThingKind.Farm && farm.CaveFloor == null
        && BadlandsTerrain.Contains(farm.Pos) && Farms.HasStandingCrop(farm.FarmStage);

    private (Thing Farm, int Spot)? FindCrop(Vector2 from, int boarIndex) {
        (Thing Farm, int Spot)? nearest = null;
        float best = ForageRadius * ForageRadius;
        int first = boarIndex + (int)world.Time;
        foreach (var farm in world.ThingsOf(ThingKind.Farm)) {
            float distance = from.DistanceSquaredTo(farm.Pos);
            if (distance >= best || !RaidTarget(farm)) continue;
            for (int i = 0; i < Farms.CropSpotCount; i++) {
                int spot = Farms.CropSpotInOrder(farm, first + i);
                var at = farm.ToWorld(Farms.CropSpotOffset(farm, spot));
                var stand = (FeedingStand(from, at) - farm.Pos).Rotated(-farm.Rotation).Abs();
                if (stand.X > FarmStandLimit || stand.Y > FarmStandLimit || !Clear(from, at)) continue;
                nearest = (farm, spot);
                best = distance;
                break;
            }
        }
        return nearest;
    }

    private void Raid(BadlandsBoar boar, float dt) {
        if (world.Find(boar.FarmId) is not { } farm || !RaidTarget(farm)) {
            Change(boar, BoarMode.Returning);
            return;
        }
        if (boar.Mode == BoarMode.SeekingCrop) {
            var at = boar.FarmSpot is int spot ? farm.ToWorld(Farms.CropSpotOffset(farm, spot)) : farm.Pos;
            if (!WalkTo(boar, FeedingStand(boar.Pos, at), dt)) Change(boar, BoarMode.Returning);
            else if (boar.Pos.DistanceSquaredTo(at) <= (Nose + .02f) * (Nose + .02f)) {
                Face(boar, at);
                Change(boar, BoarMode.Rooting, RootingSeconds);
                world.Play("rustle", at);
            }
        } else if (world.Time >= boar.EndsAt) {
            if (world.Farms.Damage(farm, FarmStage.Uprooted)) {
                farm.BoarHoofprintsUntil = world.Day * world.Data.DaySeconds + 6 * world.Data.HourSeconds;
                farm.BoarHoofprintsFacing = boar.Facing;
                farm.BoarHoofprintsSpot = boar.FarmSpot;
            }
            Change(boar, BoarMode.Returning);
        }
    }

    private bool WalkTo(BadlandsBoar boar, Vector2 to, float dt) {
        var next = boar.Pos.MoveToward(to, dt * WalkSpeed);
        if (!Clear(boar.Pos, next)) return false;
        Face(boar, next);
        Move(boar, next);
        return true;
    }

    private void Charge(BadlandsBoar boar, float dt) {
        float travel = Math.Max(0, dt) * ChargeSpeed;
        var heading = boar.Heading;
        while (travel > 0) {
            float step = Math.Min(travel, ProbeStep);
            var from = boar.Pos;
            var next = from + heading * step;
            if (!Dry(next)) { Change(boar, BoarMode.Recovering, ChargeRecovery); return; }
            Move(boar, next);
            foreach (var player in world.Players) {
                if (!Outside(player)) continue;
                var at = world.BodyOf(player);
                var offset = at - from;
                if (offset.Dot(heading) < 0 || offset.Dot(heading) > step + Nose + ContactWidth ||
                    Math.Abs(offset.Cross(heading)) > ContactWidth || !Clear(from, at)) continue;
                Change(boar, BoarMode.Recovering, ChargeRecovery);
                world.HurtInCombat(player, from, ChargeDamage, boarHeading: heading);
                return;
            }
            travel -= step;
        }
    }

    private static void Move(BadlandsBoar boar, Vector2 next) {
        boar.Walked += boar.Pos.DistanceTo(next);
        boar.Pos = next;
    }

    private bool Clear(Vector2 from, Vector2 to) {
        float length = from.DistanceTo(to);
        var way = from.DirectionTo(to);
        for (float at = ProbeStep; at < length; at += ProbeStep)
            if (!Dry(from + way * at)) return false;
        return Dry(to);
    }

    private bool Dry(Vector2 at) => BadlandsTerrain.Contains(at) && world.CanStandDry(at);
}
