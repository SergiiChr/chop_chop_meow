using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the entrance and its resident separately. The rat's gait follows the distance it moves between updates.</summary>
internal sealed class RatBurrowView {
    private readonly Dictionary<int, Model> models = new();
    private readonly List<int> gone = new();
    private int revision;

    private sealed class Model(RatBurrow burrow, Vector3 at) {
        public readonly Node3D Entrance = RatBurrowModel.Build();
        public readonly RatModel Rat = new();
        public readonly Vector3 At = at;
        public int Seen;
        public Vector2 Pos = burrow.Pos;
        public float Emerged;
    }

    public void Sync(World world, Node3D scene, float dt, bool clear, Func<Vector2, bool> drawsAt) {
        if (clear) {
            foreach (var model in models.Values) { model.Entrance.QueueFree(); model.Rat.Root.QueueFree(); }
            models.Clear();
        }
        revision++;
        foreach (var burrow in world.RatBurrows.Burrows) {
            if (!models.TryGetValue(burrow.Id, out var model)) {
                if (!drawsAt(burrow.Pos) && (burrow.Rat is not { AboveGround: true } visible || !drawsAt(visible.Pos))) continue;
                model = new Model(burrow, WorldView.StandsAt(burrow.Pos));
                model.Entrance.Position = model.At;
                model.Entrance.Rotation = new Vector3(0, Thing.Variation(burrow.Id, 20) * MathF.Tau, 0);
                model.Rat.Root.Hide();
                scene.AddChild(model.Entrance);
                scene.AddChild(model.Rat.Root);
                models.Add(burrow.Id, model);
            }
            model.Seen = revision;
            model.Entrance.Visible = drawsAt(burrow.Pos);
            if (model.Entrance.Visible) model.Entrance.Scale = Vector3.One * world.RatBurrows.SizeOf(burrow);
            var root = model.Rat.Root;
            if (burrow.Rat is not { AboveGround: true } rat || !drawsAt(rat.Pos)) { root.Hide(); continue; }
            float blend = 1 - MathF.Exp(-17 * dt);
            bool appearing = !root.Visible;
            if (appearing) {
                model.Pos = rat.Pos;
                model.Emerged = rat.Pos.DistanceSquaredTo(burrow.Pos) < .4f ? 0 : 1;
                root.Rotation = new Vector3(0, MathF.PI / 2 - rat.Heading, 0);
            }
            root.Show();
            var at = model.Pos.Lerp(rat.Pos, blend);
            model.Emerged = Math.Min(1, model.Emerged + dt / .26f);
            root.Position = WorldView.To3(at, world.WalkingHeight(at) - .18f * (1 - model.Emerged));
            root.Rotation = new Vector3(0, Mathf.LerpAngle(root.Rotation.Y, MathF.PI / 2 - rat.Heading, blend), 0);
            model.Rat.Pose(at.DistanceTo(model.Pos), rat.Activity == RatActivity.Eating, dt);
            model.Pos = at;
        }

        gone.Clear();
        foreach (var (id, model) in models) if (model.Seen != revision) gone.Add(id);
        foreach (int id in gone) {
            var model = models[id];
            model.Entrance.QueueFree();
            model.Rat.Root.QueueFree();
            models.Remove(id);
        }
    }
}
