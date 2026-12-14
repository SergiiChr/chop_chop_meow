using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>Frames actual deer visits and hoofprints in the release build.</summary>
internal sealed class DeerReview(World world, WorldView view) {
    public void Show(string scene) {
        var at = Terrain.Spawn - Terrain.Sideways * 10;
        world.Player = at + Terrain.Seaward * 7;
        world.S.Things.RemoveAll(t => t.CaveFloor == null && (t.Kind == ThingKind.Berries || t.Pos.DistanceTo(at) < 6));
        // A browse takes the bush from its fullest drawn stage to the next one.
        var bush = world.Add(ThingKind.Berries, at, 19);
        if (scene is "wolves" or "fewer-wolves") {
            if (scene == "fewer-wolves")
                for (int i = 0; i < 4; i++) world.WolfPatrols.Blast(WolfPatrols.Dens[i].Mouth, null);
            world.Player = Terrain.Point(124, 0);
            world.S.Time = world.Data.DuskStarts * world.Data.DaySeconds;
            Advance(38);
        } else {
            world.S.Time = world.Data.DaySeconds * .28f;
            if (scene == "slope")
                Advance(4);
            else {
                Advance(80, () => world.Deer.Herd.Any(d => d.Bush == bush.Id && d.Activity == DeerActivity.Browsing));
                if (!world.Deer.Herd.Any(d => d.Bush == bush.Id && d.Activity == DeerActivity.Browsing))
                    throw new InvalidOperationException("No deer reached the review bush.");
                if (scene == "tracks") {
                    Advance(4);
                    world.S.Time = world.Data.DaySeconds + world.Data.HourSeconds * 1.5f;
                }
            }
        }
        var subject = world.Deer.Herd.OrderBy(d => d.Id).First();
        view.CameraOn = scene == "slope" ? subject.Pos + Terrain.Sideways * 3 : at - Terrain.Sideways * .5f;
        if (scene == "slope") {
            world.Player = Terrain.Point(Terrain.Along(subject.Pos), Terrain.Across(subject.Pos) + 14);
            view.ReviewCameraLift = 7;
        }
        if (scene is "wolves" or "fewer-wolves") world.Player = at + Terrain.Seaward * 7;
        view.Zoom = Launch.Number("--zoom", scene == "slope" ? 2.1f : 4.6f);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", scene == "tracks" ? 60 : 37);
        GD.Print($"Deer review {scene}: {world.Deer.Herd.Count} deer visiting, {world.Deer.Herd.Count(d => Terrain.FromMountains(d.Pos) > 0)} on the valley floor, {world.Wolves.Count} wolves, {bush.Remaining} berries, {world.Deer.Hoofprints.Count} hoofprint trails.");
    }

    private void Advance(float seconds, Func<bool>? until = null) {
        for (float elapsed = 0; elapsed < seconds && until?.Invoke() != true; elapsed += .1f)
            world.Tick(.1f);
    }
}
