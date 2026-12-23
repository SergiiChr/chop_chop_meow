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
            if (scene == "slope") {
                Advance(4);
            } else if (scene == "climb") {
                // Low wolf pressure brings out the stag on the sunlit eastern approach.
                for (int i = 0; i < 4; i++) world.WolfPatrols.Blast(WolfPatrols.Dens[i].Mouth, null);
                Advance(230, () => world.Deer.Find(4) is { Activity: DeerActivity.Leaving } deer &&
                    Terrain.FromMountains(deer.Pos) < -5.75f);
            } else {
                bool NearBush(ValleyDeer d) => d.Bush == bush.Id && (d.Activity == DeerActivity.Browsing ||
                    scene == "browse" && d.Pos.DistanceSquaredTo(at) < 1.4f * 1.4f);
                Advance(80, () => world.Deer.Herd.Any(NearBush));
                if (!world.Deer.Herd.Any(NearBush))
                    throw new InvalidOperationException("No deer reached the review bush.");
                if (scene == "hoofprints") {
                    Advance(4);
                    world.S.Time = world.Data.DaySeconds + world.Data.HourSeconds * 1.5f;
                }
            }
        }
        var subject = scene == "climb" ? world.Deer.Find(4) ?? throw new InvalidOperationException("No stag climbed the eastern approach.")
            : world.Deer.Herd.OrderBy(d => d.Id).First();
        bool mountain = scene is "slope" or "climb";
        view.CameraOn = mountain ? subject.Pos + Terrain.Sideways * 1.7f : at - Terrain.Sideways * .5f;
        if (mountain) {
            float across = Terrain.Across(subject.Pos);
            world.Player = Terrain.Point(Terrain.Along(subject.Pos), across - MathF.Sign(across) * 14);
            view.ReviewCameraLift = ValleyGround.CliffHeight(subject.Pos) + .55f;
        }
        if (scene == "climb") {
            view.CameraOn = subject.Pos - Terrain.Seaward * 4.4f + Terrain.Sideways;
            view.ReviewCameraLift += 1.85f;
            view.LitAt = world.Data.DaySeconds * .35f;
        }
        if (scene is "wolves" or "fewer-wolves") world.Player = at + Terrain.Seaward * 7;
        if (scene == "browse") view.ReviewCameraLift = .42f;
        view.Zoom = Launch.Number("--zoom", scene == "climb" ? 1.62f : mountain ? 1.8f : 4.2f);
        view.CameraTurn = Launch.Number("--camera-turn", scene == "climb" ? -88 : 0);
        view.CameraPitch = Launch.Number("--camera-pitch", scene == "hoofprints" ? 60 : scene == "climb" ? 28 : 37);
        GD.Print($"Deer review {scene}: {world.Deer.Herd.Count} deer visiting, {world.Deer.Herd.Count(d => Terrain.FromMountains(d.Pos) > 0)} on the valley floor, {world.Wolves.Count} wolves, {bush.Remaining} berries, {world.Deer.Hoofprints.Count} hoofprint trails.");
    }

    private void Advance(float seconds, Func<bool>? until = null) {
        for (float elapsed = 0; elapsed < seconds && until?.Invoke() != true; elapsed += .1f)
            world.Tick(.1f);
    }
}
