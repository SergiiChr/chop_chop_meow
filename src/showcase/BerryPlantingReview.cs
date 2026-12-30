using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Shows the existing hole action and the berry planting rules in a controlled scene.</summary>
internal sealed class BerryPlantingReview(World world, WorldView view, SidePanel panel) {
    private const int WaterForReview = 5;
    private readonly float day = world.Data.DaySeconds;

    public void Show(string scene) {
        Vector2 at = (Terrain.Spawn - Terrain.Sideways * 10).Round();
        world.S.Things.RemoveAll(t => t.CaveFloor == null &&
            (t.Kind == ThingKind.Berries || t.Pos.DistanceTo(at) < 8));
        bool deerScene = scene is "deer" or "hoofprints";
        float winterDawn = (SeasonCalendar.FirstDayOf(Season.Winter) - 1) * day;
        world.S.Time = scene == "winter-first-fruit" ? winterDawn - day * .8f : day * .20f;
        // Let visitors arrive when the new bush has fruit, with the player far enough away to watch quietly.
        if (deerScene) world.S.NextDeerVisit = world.Time + 2 * day + 12;
        var bag = world.S.Backpack;
        bag.Add("steel_shovel", 1);
        world.SelectInHand("steel_shovel");
        world.Player = at + Vector2.Right;
        if (!world.Holes.Begin(at, 1)) throw new InvalidOperationException("Could not start the review hole.");
        world.Tick(6);
        if (!world.Holes.Finish(1)) throw new InvalidOperationException("Could not finish the review hole.");
        var hole = world.ThingsOf(ThingKind.Hole).Single();

        panel.Close();
        view.CameraOn = at;
        view.Zoom = Launch.Number("--zoom", 4.6f);
        view.CameraPitch = Launch.Number("--camera-pitch", scene == "hoofprints" ? 61 : 44);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        if (scene == "hole") {
            GD.Print("Berry planting review: the shovel dug a hole.");
            return;
        }

        world.SelectInHand("");
        bag.Add("fertilizer", 1);
        bag.Add(Bucket.Item, 1);
        string bucket = world.SetFill(bag, Bucket.Item, Water.Liquid, WaterForReview + 2)!;
        var bush = BerryPlanting.Plant(world, hole, bucket, WaterForReview)
            ?? throw new InvalidOperationException("The review bush could not be planted.");
        GD.Print($"Berry planting review: planted, {bag["berries"]} berries and {bag["fertilizer"]} fertilizer left, {Vessels.LitersIn(bag, bucket)} L in the bucket.");
        world.Player = deerScene ? at + Terrain.Seaward * 7 : at + Terrain.Seaward * 3 + Terrain.Sideways * 2;
        if (scene == "growing") {
            world.S.Time = bush.FirstBerryFruitAt - world.Data.HourSeconds * .5f;
            world.Tick(0);
        } else {
            world.S.Time = bush.FirstBerryFruitAt - 1;
            world.Tick(1);
            if (bush.Remaining != (scene == "winter-first-fruit" ? 0 : World.BushBerries))
                throw new InvalidOperationException("The review bush did not fruit on time.");
        }

        switch (scene) {
            case "growing" or "first-fruit" or "winter-first-fruit":
                panel.Select(bush);
                break;
            case "harvest" or "regrown":
                Harvest(bush, scene == "regrown");
                break;
            case "worker" or "delivery":
                WorkerHarvest(bush, scene == "delivery");
                break;
            case "deer" or "hoofprints":
                DeerBrowse(bush, scene == "hoofprints");
                break;
            case "winter":
                WinterHarvest(bush, winterDawn);
                break;
            default:
                throw new ArgumentException($"Unknown berry planting review scene '{scene}'.");
        }
        GD.Print($"Berry planting review {scene}. Day {world.Day}, {world.Season}, {bush.Remaining} berries on the bush, {world.Deer.Hoofprints.Count} hoofprint trails.");
    }

    private void Harvest(Thing bush, bool regrown) {
        world.Player = bush.Pos + Terrain.Seaward * 1.25f;
        world.Gather(bush, world.Data.GatherSeconds * 2);
        if (world.Backpack["berries"] == 0) throw new InvalidOperationException("The player gathered no berries.");
        if (regrown) {
            world.Tick(0);
            world.S.Time += day - 1;
            world.Tick(1);
            if (bush.Remaining != World.BushBerries)
                throw new InvalidOperationException("The review bush did not regrow a day after the first pick.");
        }
        panel.Open(Page.Backpack);
        GD.Print($"Berry planting review: player picked {world.Backpack["berries"]} berries.");
    }

    private void WinterHarvest(Thing bush, float winterDawn) {
        world.S.Time = winterDawn - 1;
        world.Tick(world.Data.HourSeconds * 4);
        Harvest(bush, regrown: false);
        int leftovers = bush.Remaining;
        world.Tick(0);
        world.S.Time += day;
        world.Tick(0);
        if (world.BerriesCanRegrow || leftovers == 0 || leftovers >= World.BushBerries || bush.Remaining != leftovers)
            throw new InvalidOperationException("The review bush should keep its pickable leftovers through winter.");
        panel.Select(bush);
    }

    private void WorkerHarvest(Thing bush, bool delivery) {
        var chest = world.Add(ThingKind.Chest, bush.Pos + Terrain.Sideways * 3);
        world.SetFilter(chest, "berries", false, true);
        var post = world.Add(ThingKind.Signpost, world.Player + Terrain.Seaward * 1.5f);
        world.S.Backpack.Add(Inventory.Coins, world.Data.HireOffers[WorkerTier.Base].Upfront);
        var worker = world.Hire(post) ?? throw new InvalidOperationException("Could not hire the review worker.");
        // Start with the worker ashore so the fixture goes directly to the gathering order.
        worker.Passage = Passage.None;
        worker.Pos = bush.Pos + Terrain.Seaward * 2;
        world.GiveGatherOrder(worker, ThingKind.Berries);
        if (delivery) {
            Advance(180, () => chest.Inventory["berries"] > 0);
            panel.Select(chest);
        } else Advance(45, () => worker.Bag["berries"] > 0);
        GD.Print($"Berry planting review: worker carrying {worker.Bag["berries"]}, chest holds {chest.Inventory["berries"]}.");
    }

    private void DeerBrowse(Thing bush, bool showHoofprints) {
        Advance(180, () => world.Deer.Herd.Any(d => d.Bush == bush.Id && d.Activity == DeerActivity.Browsing));
        if (!showHoofprints) return;
        Advance(5, () => world.Deer.Hoofprints.Any(mark => mark.Bush == bush.Id));
        world.S.Time = world.Day * day + 5 * world.Data.HourSeconds;
        world.Tick(0);
        if (!world.Deer.Hoofprints.Any(mark => mark.Bush == bush.Id))
            throw new InvalidOperationException("The deer hoofprints did not last until morning.");
    }

    private void Advance(float seconds, Func<bool> reached) {
        for (float elapsed = 0; elapsed < seconds && !reached(); elapsed += .1f) world.Tick(.1f);
        if (!reached()) throw new InvalidOperationException("The berry planting review did not reach its scene.");
    }
}
