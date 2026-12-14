using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;
using static PlayerSteps;

/// <summary>Steps for checks of the ferry to Town.</summary>
internal static class FerrySteps {
    /// <summary>A funded world on its first morning with a trading post by the sea, or further up the valley, and the player at it.</summary>
    public static (World World, Thing Post) PostByTheSea(GameData data, float inland = 0, float across = 0) {
        var world = FundedWorld(data);
        var post = world.Add(ThingKind.Signpost, Terrain.Point(Terrain.Along(ByTheSea) - inland, across));
        world.Player = post.Pos + new Vector2(-1, 1);
        return (world, post);
    }

    /// <summary>The player hires workers at a trading post for no downpayment; each starts in Town.</summary>
    public static List<Worker> HireCrew(World world, Thing post, int count) {
        var crew = new List<Worker>();
        world.Player = post.Pos + new Vector2(-1, 1);
        for (int i = 0; i < count; i++) {
            var hired = world.Hire(post, world.Data.HireOffers.First(offer => offer.Upfront == 0));
            Require(hired is { Passage: Passage.Town }, "a new hire should start in Town");
            crew.Add(hired!);
        }
        return crew;
    }

    /// <summary>The one ferry of a world with no Pier, or with one.</summary>
    public static FerryState TheFerry(World world) {
        world.Tick(.05f);
        Require(world.Ferries.Fleet.Count == 1, $"the world should have one ferry, not {world.Ferries.Fleet.Count}");
        return world.Ferries.Fleet[0];
    }

    /// <summary>Runs the world until a ferry lies at its landing.</summary>
    public static void UntilLanded(World world, FerryState ferry) {
        Work(world, 90, () => ferry.Leg == FerryLeg.Landed);
        Require(ferry.Leg == FerryLeg.Landed, $"the ferry should land within 90 seconds, not be {ferry.Leg} {ferry.Out:0.0} m out");
    }

    /// <summary>Checks the entire approach including the stern as the ferry turns around the sand island.</summary>
    public static void RequireLaneInsideCalmWater(World world, FerryState ferry) {
        var landing = Ferries.LandingOf(ferry);
        float length = new FerryLane(landing.Dock, landing.Seaward).End;
        int samples = (int)MathF.Ceiling(length * 2);
        for (int sample = 0; sample <= samples; sample++) {
            float outward = length * sample / samples;
            var (at, bow) = world.Ferries.PoseAt(ferry, outward);
            Require(!OffshoreWater.WarnsAt(at - bow * FerryPlan.Reach), $"the ferry's lane should stay inside calm water, including {Terrain.Along(at):0.0} m offshore");
        }
    }

    /// <summary>
    /// Runs the world until a crew that came on the ferry is ashore, and returns the seconds between one worker and the
    /// next starting off the ferry.
    /// </summary>
    public static List<float> ComeAshore(World world, List<Worker> crew) {
        var started = new Dictionary<Worker, float>();
        for (float waited = 0; waited < 300 && crew.Any(w => w.Passage != Passage.None); waited += .05f) {
            Nourished(world);
            world.Tick(.05f, true);
            foreach (var worker in crew) if (worker.Passage is Passage.GettingOff or Passage.None && !started.ContainsKey(worker)) started[worker] = world.Time;
        }
        Require(crew.All(w => w.Passage == Passage.None), "the whole crew should come ashore within 300 seconds");
        var order = started.Values.OrderBy(time => time).ToList();
        return order.Skip(1).Select((time, i) => time - order[i]).ToList();
    }

    /// <summary>What a world tells one of its guests from now on, in order.</summary>
    public static List<string> ToldTo(World world, PlayerState guest) {
        var said = new List<string>();
        world.Relay = (to, message) => { if (to == null || to == guest) said.Add(message); };
        return said;
    }

    /// <summary>The player walks to a trading post and sells a crate of berries there, and its cart sets out.</summary>
    public static TradeOrder SellBerries(World world, Thing post) {
        world.Player = post.Pos + new Vector2(-1, 1);
        int before = world.Orders.Count;
        world.Transfer(world.Backpack, post.Inventory, PackCrate(world, ("berries", 12)), 1);
        Require(world.Sell(post) && world.Orders.Count == before + 1, "a crate of berries should go off on a cart");
        return world.Orders[^1];
    }
}
