using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Sets the line, judges the reel on the server, and keeps each rod's line with the rod itself.</summary>
public sealed class FishingRod(World world) {
    public const string Item = "fishing_rod", Worm = "worm", NettleFishLine = "nettle_fish_line", RawFish = "raw_fish";
    private const float Reach = 8, WaitMinimum = 2.5f, WaitVariation = 1.5f, OpenSeconds = 5, FightSeconds = 1.5f;
    internal const float BiteSeconds = 1.6f;
    private const int LargeOdds = 6, WormOdds = 5;
    private readonly Random bites = new(9719), worms = new(9721);

    internal static bool Is(string item) => ChopChopMeow.Item.IsKind(item, Item);
    internal static bool Valid(Item rod) => rod.Id > 0 && rod.Contents == null;

    /// <summary>The acting player's line in the water, if any.</summary>
    public FishingCast? Cast => world.S.Actor.FishingCast;

    /// <summary>Whether a rod in the acting player's backpack needs replacement line.</summary>
    public bool LineSnapped(string rod) => world.S.Backpack.Object(rod)?.LineSnapped == true;

    public bool CastAt(Vector2 at, string bait) {
        if (bait is not (Worm or Firebugs.Item) || Cast != null) return false;
        if (world.Forwarded(Verb.CastRod, item: bait, at: at)) return true;
        if (SelectedRod() is not Item rod) return false;
        if (rod.LineSnapped) { world.Say("The line snapped. Restring the Fishing rod first."); return false; }
        if (world.FishSchools.Target(at, Reach) is not FishingTarget target) { world.Say("Cast into water within reach."); return false; }
        if (world.S.Backpack.Remove(bait, 1) == 0) {
            world.Say(bait == Worm ? "No worms for bait." : "No live firebugs for bait.");
            return false;
        }
        bool inSchool = target.School != null;
        float until = world.Time + (inSchool ? WaitMinimum + bites.NextSingle() * WaitVariation : OpenSeconds);
        world.S.Actor.FishingCast = new(rod.Key, target.Water, target.Access, world.S.Actor.BoatId,
            inSchool ? FishingStage.Waiting : FishingStage.OpenWater, at.X, at.Y, until, inSchool && bites.Next(LargeOdds) == 0);
        return true;
    }

    public bool Reel() {
        if (Cast is not FishingCast cast || cast.Stage == FishingStage.Fighting) return false;
        if (world.Forwarded(Verb.ReelRod)) return true;
        if (LiveRod(cast) is not Item rod) { world.S.Actor.FishingCast = null; return false; }
        if (cast.Stage != FishingStage.Bite || world.Time >= cast.Until) {
            world.S.Actor.FishingCast = null;
            world.Say(cast.Stage == FishingStage.OpenWater ? "No bite." : "The fish got away.");
            return false;
        }
        if (cast.Large) {
            rod.LineSnapped = true;
            world.S.Actor.FishingCast = cast with { Stage = FishingStage.Fighting, Until = world.Time + FightSeconds };
            return true;
        }
        world.S.Actor.FishingCast = null;
        if (world.S.Backpack.Add(RawFish, 1) == 0) { world.Say("Backpack full. There was no room for the fish."); return false; }
        world.Got(RawFish);
        world.Say("Caught a Raw fish.");
        return true;
    }

    public bool Restring() {
        if (world.Forwarded(Verb.RestringRod)) return true;
        if (Cast is { Stage: FishingStage.Fighting } || world.Caves.Underground || world.Occupied && world.S.Actor.BoatId == 0 || world.S.Actor.BoatStep != BoatStep.None || world.Downed
            || world.S.Actor.SurfaceCrossing.Crossing != null || SelectedRod() is not { LineSnapped: true } rod) return false;
        if (world.S.Backpack.Remove(NettleFishLine, 1) == 0) { world.Say("You need one Nettle fish line to restring the rod."); return false; }
        rod.LineSnapped = false;
        world.Say("Fishing rod restrung.");
        return true;
    }

    internal void Tick() {
        if (Cast is not FishingCast cast) return;
        if (cast.Stage != FishingStage.Fighting && LiveRod(cast) == null) { world.S.Actor.FishingCast = null; return; }
        if (world.Time < cast.Until) return;
        if (cast.Stage == FishingStage.Waiting) {
            world.S.Actor.FishingCast = cast with { Stage = FishingStage.Bite, Until = world.Time + BiteSeconds };
            return;
        }
        world.S.Actor.FishingCast = null;
        world.Say(cast.Stage switch {
            FishingStage.Fighting => "The larger fish snapped the line.",
            FishingStage.OpenWater => "No bite.",
            _ => "The fish got away."
        });
    }

    private Item? SelectedRod() => world.SelectedItem is string item && Is(item) ? world.S.Backpack.Object(item) : null;

    private Item? LiveRod(FishingCast cast) {
        var rod = SelectedRod();
        return rod is { LineSnapped: false } && rod.Key == cast.Rod && world.S.Actor.BoatId == cast.Boat
            && world.FishSchools.Target(cast.At, Reach) is FishingTarget target && target.Water == cast.Water && target.Access == cast.Access ? rod : null;
    }

    internal void FindWorm() {
        if (worms.Next(WormOdds) != 0 || world.S.Backpack.Add(Worm, 1) == 0) return;
        world.Got(Worm);
        world.Say("Found a worm.");
    }
}
