using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws each bat from the colony population and the shared world clock.</summary>
internal sealed class BatView {
    private readonly record struct Roost(BatFlightPath Flight, BatModel[] Models);
    private readonly Node3D group = new();
    private readonly Roost[] roosts;
    private readonly (int Count, string Text)[] labels;

    public BatView(Node3D scene) {
        scene.AddChild(group);
        var definitions = ValleyCaves.BatRoosts;
        roosts = new Roost[definitions.Length];
        labels = new (int, string)[definitions.Length];
        for (int i = 0; i < roosts.Length; i++) {
            var models = new BatModel[BatColonies.RoostCapacity(i)];
            roosts[i] = new Roost(new BatFlightPath(definitions[i], models.Length), models);
            for (int bat = 0; bat < models.Length; bat++) {
                models[bat] = new BatModel();
                group.AddChild(models[bat].Root);
            }
        }
    }

    public static void Warm(Node3D stage) {
        var model = new BatModel();
        ModelKit.BuildShaders(model.Root);
        model.Root.Visible = true;
        stage.AddChild(model.Root);
    }

    public void Update(World world, float time, bool below, bool tunnel) {
        float phase = world.DayPhaseAt(time);
        group.Visible = !tunnel && (below || phase >= world.Data.DuskStarts);
        if (!group.Visible) return;
        float reach = world.Data.SightRadius;
        float surfaceReach = reach + BatFlightPath.ForagingReach;
        var viewer = world.Player;
        for (int i = 0; i < roosts.Length; i++) {
            var roost = roosts[i];
            var mouth = roost.Flight.Mouth;
            int count = below || mouth.DistanceSquaredTo(viewer) < surfaceReach * surfaceReach ? world.Bats.RoostPopulation(i) : 0;
            for (int bat = 0; bat < roost.Models.Length; bat++) {
                var model = roost.Models[bat];
                if (bat >= count) { model.Root.Visible = false; continue; }
                var (activity, progress) = world.Bats.Flight(i, bat, phase);
                if (activity == BatActivity.Roosting && !below) { model.Root.Visible = false; continue; }
                var (at, heading, inCave, rest) = roost.Flight.Pose(bat, activity, progress);
                var ground = ValleyCaves.Ground(at);
                // From the valley the last stretch in the mouth remains in view until the bat clears the cliff.
                bool atMouth = ground.DistanceSquaredTo(mouth) < 16;
                model.Root.Visible = (inCave == below || atMouth) && ground.DistanceSquaredTo(viewer) < reach * reach;
                if (!model.Root.Visible) continue;
                float variation = Thing.Variation(bat + 1, 48 + i);
                float beat = (float)((time * (7.5 + variation * 2) + variation) % 1) * Mathf.Tau;
                model.Show(at, heading, rest, beat, .86f + variation * .23f);
            }
        }
    }

    public string Label(World world, int roost) {
        int count = world.Bats.RoostPopulation(roost);
        if (labels[roost].Count != count || labels[roost].Text == null) labels[roost] = (count, $"Bat roost · {count} bats");
        return labels[roost].Text;
    }
}
