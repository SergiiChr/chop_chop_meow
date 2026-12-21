using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Runs a burrow through the ordinary simulation in woodland or beside exposed food in a clearing.</summary>
internal static class RatBurrowReview {
    public static void Show(World world, WorldView view, Control ui, string scene) {
        bool forest = scene == "forest";
        var center = forest
            ? world.ThingsOf(ThingKind.Tree).OrderBy(tree => tree.Pos.DistanceSquaredTo(Terrain.Spawn))
                .Select(tree => tree.Pos + Terrain.Seaward * 1.25f).First(world.CanStandDry)
            : Terrain.Spawn;
        var burrow = world.RatBurrows.Establish(center + (forest ? Vector2.Zero : new Vector2(0, 1.6f)));
        world.QuietNights = true;
        world.S.DensDestroyed = (1 << WolfPatrols.Dens.Length) - 1;
        world.Player = center + new Vector2(1.2f, .85f);
        var fire = world.Add(ThingKind.Campfire, center + new Vector2(-2.1f, 1.35f));
        Thing? pile = null, chest = null;
        if (!forest) {
            pile = world.Add(ThingKind.Pile, center + new Vector2(0, -1.9f));
            pile.Inventory.Add("berries", 20);
            chest = world.Add(ThingKind.Chest, center + new Vector2(2.15f, -1.45f));
            chest.Inventory.Add("berries", 20);
        }

        int nights = Math.Clamp((int)Launch.Number("--rat-nights", 0), 0, 7);
        for (int i = 0; i < nights; i++) {
            Advance(world.Day * world.Data.DaySeconds);
            GD.Print($"Rats {scene}, dawn {world.Day}: {world.RatBurrows.Burrows.Count(b => b.Rat != null)} occupied, " +
                $"{world.RatBurrows.Burrows.Count(b => b.Rat == null)} empty, berries exposed {pile?.Inventory["berries"] ?? 0}, protected {chest?.Inventory["berries"] ?? 0}.");
        }
        if (!Launch.Has("--rat-daylight")) {
            float start = (world.Day - 1 + world.Data.NightStarts) * world.Data.DaySeconds;
            Advance(start + Math.Clamp(Launch.Number("--rat-seconds", .15f), .12f, 200));
        } else Advance(world.Time + world.Data.DaySeconds * .26f);
        fire.Burn = world.Data.CampfireSeconds;
        GD.Print($"Rats {scene}, visible setup: burrow {burrow.Id}, resident {burrow.Rat?.Activity.ToString() ?? "absent"}, entrance size {world.RatBurrows.SizeOf(burrow):0.00}.");
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (Launch.Has("--camera-pitch")) view.CameraPitch = Launch.Number("--camera-pitch", 35);
        view.Zoom = Launch.Number("--zoom", forest ? 3.6f : 3.1f);
        if (Launch.Has("--hide-ui")) ui.Visible = false;

        void Advance(float until) {
            while (world.Time < until) {
                world.Me.Hunger = world.Me.Thirst = 100;
                world.Tick(Math.Min(.25f, until - world.Time), sleeping: true);
            }
        }
    }
}
