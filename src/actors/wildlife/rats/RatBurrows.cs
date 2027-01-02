using System;
using Godot;

namespace ChopChopMeow;

/// <summary>One rat lives in each occupied burrow. It forages after dark and starts a nearby burrow after a successful night.</summary>
public sealed class RatBurrows(World world) {
    internal const int NewBurrowsPerNight = 2, LocalLimit = 4;
    internal const float LocalRadius = 24, BurrowSpacing = 2.5f, EmptyDays = 2;
    private const float SearchRadius = 33, Speed = 2.5f, MealSeconds = 2.4f, Reach = .25f, UpdateSeconds = .15f;
    private const float ScanSeconds = 2, WanderSeconds = 8, TravelLimitSeconds = 35;
    private const int Seed = 57341, PlacementTries = 24;
    private static readonly float[] Turns = [.65f, -.65f, 1.55f, -1.55f, 2.35f, -2.35f];

    public ListView<RatBurrow> Burrows => new(world.S.RatBurrows);

    /// <summary>The remaining size of a burrow's entrance. Soil gradually fills it in after it is abandoned.</summary>
    public float SizeOf(RatBurrow burrow) => burrow.Rat != null ? 1
        : Math.Clamp(1 - (world.Time - burrow.EmptiedAt) / (EmptyDays * world.Data.DaySeconds), 0, 1);

    /// <summary>Takes a rat where it is above ground, leaving its burrow empty. A sheltered rat is out of reach.</summary>
    internal bool TryHunt(int burrowId) {
        foreach (var burrow in Burrows) {
            if (burrow.Id != burrowId) continue;
            if (burrow.Rat is not { AboveGround: true }) return false;
            Empty(burrow, world.Time);
            return true;
        }
        return false;
    }

    internal RatBurrow Establish(Vector2 at) {
        var burrow = new RatBurrow { Id = world.S.NextId++, X = at.X, Y = at.Y, Rat = new Rat { Pos = at } };
        world.S.RatBurrows.Add(burrow);
        return burrow;
    }

    internal void Tick(float before) {
        var s = world.S;
        int day = world.Day;
        bool night = world.Night, dawn = s.RatNight != 0 && s.RatNight != day;
        // The world runs at frame rate. Rats take short steps at their own rate and the view draws between them.
        int elapsedSteps = (int)(world.Time / UpdateSeconds) - (int)(before / UpdateSeconds);
        if (elapsedSteps != 0 || dawn)
            for (int i = s.RatBurrows.Count - 1; i >= 0; i--)
                if (SizeOf(s.RatBurrows[i]) == 0) s.RatBurrows.RemoveAt(i);

        if (dawn) {
            // Only the rats that lived through last night and ate start a second burrow.
            int lastNight = s.RatNight, oldCount = s.RatBurrows.Count;
            float emptiedAt = lastNight * world.Data.DaySeconds;
            for (int i = 0; i < oldCount; i++) {
                var home = s.RatBurrows[i];
                if (home.Rat is not Rat rat) continue;
                if (!rat.Fed || rat.AboveGround && !DryGround(home.Pos)) { Empty(home, emptiedAt); continue; }
                // Keep a completed arrival through daylight so the view can finish drawing the entry.
                Spread(home, lastNight);
            }
            s.RatNight = 0;
        }

        if (night && s.RatNight == 0 && (!world.QuietNights || s.RatBurrows.Count != 0)) {
            s.RatNight = day;
            if (!world.QuietNights) {
                var random = new Random(Seed + day);
                for (int i = 0; i < NewBurrowsPerNight; i++)
                    if (world.UnseenSpot(random, Fits) is Vector2 spot) Establish(spot);
            }
            foreach (var home in Burrows) {
                if (home.Rat is not Rat rat) continue;
                if (!rat.AboveGround && !DryGround(home.Pos)) {
                    rat.Activity = RatActivity.Sheltered;
                    continue;
                }
                rat.Activity = RatActivity.Searching;
                rat.FoodSource = 0;
                rat.AvoidSource = 0;
                rat.SearchAgainAt = 0;
            }
        }

        if (elapsedSteps == 0) return;
        float step = Math.Min(elapsedSteps, 2) * UpdateSeconds;
        bool morningReturn = !night && world.DayPhase * world.Data.DaySeconds < TravelLimitSeconds;
        for (int i = s.RatBurrows.Count - 1; i >= 0; i--) {
            var home = s.RatBurrows[i];
            if (home.Rat is not { AboveGround: true } rat || world.TreeFalls.Downed(StruckAnimalKind.Rat, home.Id) != null) continue;
            if (night || morningReturn && rat.Fed && DryGround(home.Pos)) Roam(home, rat, step);
            else Empty(home, world.Time);
        }
    }

    internal static void Empty(RatBurrow home, float at) { home.Rat = null; home.EmptiedAt = at; }

    private void Spread(RatBurrow home, int night) {
        var random = new Random(unchecked(Seed * night + home.Id));
        for (int i = 0; i < PlacementTries; i++) {
            float angle = random.NextSingle() * MathF.Tau, distance = Mathf.Lerp(4, 12, random.NextSingle());
            var spot = home.Pos + Vector2.Right.Rotated(angle) * distance;
            if (!Fits(spot)) continue;
            Establish(spot);
            return;
        }
    }

    private bool Fits(Vector2 spot) {
        if (!DryGround(spot) || Terrain.Beach(spot) || WolfPatrols.NearDen(spot, Den.Clearance) || world.GravelPaths.Covers(spot)) return false;
        if (Neighbors(spot) >= LocalLimit) return false;
        foreach (var home in Burrows) {
            float distance = home.Pos.DistanceSquaredTo(spot);
            if (distance < BurrowSpacing * BurrowSpacing || distance < LocalRadius * LocalRadius && Neighbors(home.Pos) >= LocalLimit) return false;
        }
        foreach (var t in world.Things)
            if (t.CaveFloor == null && t.TakesGround && World.Within(t, spot, .4f)) return false;
        return true;
    }

    private int Neighbors(Vector2 spot) {
        int count = 0;
        foreach (var home in Burrows) if (home.Pos.DistanceSquaredTo(spot) < LocalRadius * LocalRadius) count++;
        return count;
    }

    private void Roam(RatBurrow home, Rat rat, float dt) {
        var (at, heading) = (rat.Pos, rat.Heading);
        if (world.TreeFalls.Escape.Run(rat, home.Id, ref at, ref heading, 0, TreeEscape.RatRun, dt)) {
            // A meal it has started counts as eaten, so it goes home with it afterwards.
            if (rat.Activity == RatActivity.Eating) rat.Activity = RatActivity.Returning;
            (rat.Pos, rat.Heading) = (at, heading);
            return;
        }
        if (rat.Activity == RatActivity.Eating) {
            if (world.Time < rat.EatUntil) return;
            rat.Activity = RatActivity.Returning;
        }
        if (rat.Activity == RatActivity.Returning) {
            if (rat.Pos.DistanceSquaredTo(home.Pos) > Reach * Reach) { Move(rat, home.Pos, dt, (home.Id & 1) == 0); return; }
            rat.Pos = home.Pos;
            rat.Activity = RatActivity.FedAtHome;
            return;
        }

        if (rat.FoodSource != 0 && world.Time >= rat.GiveUpAt) {
            rat.AvoidSource = rat.FoodSource;
            rat.FoodSource = 0;
            rat.SearchAgainAt = 0;
        }
        if (world.Time >= rat.SearchAgainAt) {
            var food = FindFood(home, rat);
            int found = food?.Id ?? 0;
            if (found != rat.FoodSource) rat.GiveUpAt = world.Time + TravelLimitSeconds;
            rat.FoodSource = found;
            rat.SearchAgainAt = world.Time + ScanSeconds;
        }
        if (world.Find(rat.FoodSource) is Thing source) {
            if (World.Within(source, rat.Pos, Reach)) {
                if (MealAt(source).Eat(world.Farms, source)) {
                    var toward = source.Pos - rat.Pos;
                    if (toward != Vector2.Zero) rat.Heading = toward.Angle();
                    rat.Activity = RatActivity.Eating;
                    rat.EatUntil = world.Time + MealSeconds;
                } else rat.SearchAgainAt = 0;
                return;
            }
            Move(rat, source.Pos, dt, (home.Id & 1) == 0);
            return;
        }

        int wander = (int)(world.Time / WanderSeconds);
        float angle = Thing.Variation(home.Id, wander) * MathF.Tau;
        Move(rat, home.Pos + Vector2.Right.Rotated(angle) * (6 + 12 * Thing.Variation(home.Id, wander + 1)), dt, (home.Id & 1) == 0);
    }

    internal bool DryGround(Vector2 p) => !BadlandsTerrain.Contains(p) && World.Open(p) && world.CanStandDry(p);

    private void Move(Rat rat, Vector2 to, float dt, bool leftFirst) {
        var step = rat.Pos.MoveToward(to, Speed * dt) - rat.Pos;
        if (step == Vector2.Zero) return;
        if (!Advance(step))
            foreach (float turn in Turns)
                if (Advance(step.Rotated(leftFirst ? turn : -turn))) break;

        bool Advance(Vector2 direction) {
            var next = rat.Pos + direction;
            if (!DryGround(next)) return false;
            rat.Pos = next;
            rat.Heading = direction.Angle();
            return true;
        }
    }

    private Thing? FindFood(RatBurrow home, Rat rat) {
        Thing? nearest = null;
        float best = SearchRadius * SearchRadius;
        LookAt(ThingKind.Pile);
        LookAt(ThingKind.Farm);
        LookAt(ThingKind.Packer);
        LookAt(ThingKind.Signpost);
        foreach (var kind in world.StationKinds) LookAt(kind);
        return nearest;

        void LookAt(ThingKind kind) {
            foreach (var t in world.ThingsOf(kind)) {
                if (t.CaveFloor != null || t.Id == rat.AvoidSource || home.Pos.DistanceSquaredTo(t.Pos) > SearchRadius * SearchRadius) continue;
                float distance = rat.Pos.DistanceSquaredTo(t.Pos);
                if (distance >= best || !MealAt(t).Found) continue;
                nearest = t;
                best = distance;
            }
        }
    }

    private Meal MealAt(Thing source) {
        if (source.Kind == ThingKind.Farm && source.FarmStage == FarmStage.Ripe && world.Data.IsFood(world.Farms.Crop(source).Item)) return new Meal(null, null, true);
        if (LooseFood(source.Inventory) is string input) return new Meal(source.Inventory, input, false);
        if (source.Output is { } output && LooseFood(output) is string ready) return new Meal(output, ready, false);
        return default;
    }

    private string? LooseFood(Inventory box) {
        foreach (var entry in box.Items) {
            string item = entry.Key;
            if ((world.Data.IsFood(item) && !world.Data.IsCanned(item) || world.Data.VesselFor(item)?.Hunger > 0) && box.Free(item) > 0)
                return item;
        }
        return null;
    }

    private readonly record struct Meal(Inventory? Box, string? Item, bool StandingCrop) {
        public bool Found => Box != null || StandingCrop;
        public bool Eat(Farms farms, Thing source) => StandingCrop ? farms.EatRipeCrop(source) : Box?.Remove(Item!, 1) == 1;
    }
}
