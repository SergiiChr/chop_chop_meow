using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Compares the same local food and burrows with the valley's forest intact and with its trees cleared.</summary>
internal static class OwlReview {
    private static readonly Vector2[] Homes = [new(0, 3.4f), new(-3.2f, 1.1f)];
    private static readonly Vector2 Player = new(1.5f, .75f), Fire = new(-1.6f, -1.55f), Chest = new(2.2f, -1.2f);

    public static void Show(World world, WorldView view, Control ui, string scene) {
        var center = Plot(world);
        const float clearingRadius = 45;
        bool clearing = scene == "clearing";
        if (clearing) world.S.Things.RemoveAll(ThingKind.Tree, tree => tree.Pos.DistanceSquaredTo(center) < clearingRadius * clearingRadius);
        foreach (var offset in Homes) world.RatBurrows.Establish(center + offset);
        world.QuietNights = true;
        world.S.DensDestroyed = (1 << WolfPatrols.Dens.Length) - 1;
        world.Player = center + Player;
        var fire = world.Add(ThingKind.Campfire, center + Fire);
        var pile = world.Add(ThingKind.Pile, center);
        var chest = world.Add(ThingKind.Chest, center + Chest);
        pile.Inventory.Add("berries", 24);
        chest.Inventory.Add("berries", 24);
        int trees = world.ThingsOf(ThingKind.Tree).Count(tree => TreePlanting.IsAdult(tree) && tree.Pos.DistanceSquaredTo(center) < Owls.ForestRadius * Owls.ForestRadius);
        GD.Print($"Owls {scene}: {trees} mature trees within {Owls.ForestRadius} m of the pile, {Homes.Length} rats, {pile.Inventory["berries"]} exposed berries, {chest.Inventory["berries"]} covered berries.");
        int nights = Math.Clamp((int)Launch.Number("--owl-nights", 0), 0, 7);
        if (nights == 0) Advance(Dark() + Math.Clamp(Launch.Number("--owl-seconds", .04f), -.5f, 20));
        for (int i = 0; i < nights; i++) {
            float dark = Dark(), dawn = world.Day * world.Data.DaySeconds;
            Advance(dark + .02f);
            int starting = Residents();
            Advance(dawn - .03f);
            int hunted = world.RatBurrows.Burrows.Count(home => home.Rat == null && home.EmptiedAt >= dark);
            int beforeDawn = Residents();
            Advance(dawn + .03f);
            GD.Print($"Owls {scene}, night {i + 1}: rats at nightfall {starting}, hunted {hunted}, before dawn {beforeDawn}, after dawn {Residents()}, exposed berries {pile.Inventory["berries"]}, covered berries {chest.Inventory["berries"]}.");
        }
        if (nights > 0) Advance(world.Time + world.Data.DaySeconds * .24f);
        fire.Burn = world.Data.CampfireSeconds;
        view.CameraTurn = Launch.Number("--camera-turn", 135);
        if (Launch.Has("--camera-pitch")) view.CameraPitch = Launch.Number("--camera-pitch", 35);
        view.Zoom = Launch.Number("--zoom", 2.35f);
        if (Launch.Has("--hide-ui")) ui.Visible = false;

        float Dark() => (world.Day - 1 + world.Data.NightStarts) * world.Data.DaySeconds;
        int Residents() => world.RatBurrows.Burrows.Count(home => home.Rat != null);
        void Advance(float until) {
            while (world.Time < until) {
                world.Me.Hunger = world.Me.Thirst = 100;
                world.Tick(Math.Min(.15f, until - world.Time), sleeping: true);
            }
        }
    }

    private static Vector2 Plot(World world) {
        foreach (var tree in world.ThingsOf(ThingKind.Tree).OrderBy(tree => tree.Pos.DistanceSquaredTo(Terrain.Spawn))) {
            var center = tree.Pos + new Vector2(-2.3f, -.9f);
            if (!World.Open(center) || !world.CanStandDry(center) || !world.CanStandDry(center + Player)
                || !world.CanStandDry(center + Fire) || !world.CanStandDry(center + Chest) || world.Owls.LaunchTree(center) == null) continue;
            if (Homes.All(offset => world.CanStandDry(center + offset) && world.Owls.LaunchTree(center + offset) != null)) return center;
        }
        throw new InvalidOperationException("No fed woodland plot for the owl review.");
    }
}
