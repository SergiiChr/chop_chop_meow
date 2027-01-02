using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Draws the entrance and its resident, including the last steps into the burrow after the rat reaches home.</summary>
internal sealed class RatBurrowView {
    private readonly Dictionary<int, Model> models = new();
    private readonly List<int> gone = new();
    private int revision;
    private const float RatFlank = .05f;

    private sealed class Model(RatBurrow burrow) {
        public readonly Node3D Entrance = RatBurrowModel.Build();
        public readonly RatModel Rat = new();
        public int Seen;
        public Vector2 Pos = burrow.Pos;
        public float Emerged;
        public RatActivity Activity;
        public RatBurrowEntry? Entry;
        public float EnteredFor;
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
                model = new Model(burrow);
                model.Entrance.Position = WorldView.StandsAt(burrow.Pos);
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
            var mouth = model.Entrance.Position + model.Entrance.Basis * RatBurrowModel.Mouth;
            var mouthAt = new Vector2(mouth.X, mouth.Z);
            if (burrow.Rat is { Activity: RatActivity.FedAtHome } && model.Entrance.Visible) {
                if (model.Activity == RatActivity.Returning && root.Visible && model.Pos.DistanceTo(mouthAt) <= RatBurrowEntry.NearMouth) {
                    model.Entry = new RatBurrowEntry(root.Position, mouth, root.Rotation.Y);
                    model.EnteredFor = 0;
                }
                model.Activity = RatActivity.FedAtHome;
                if (model.Entry is RatBurrowEntry entry) {
                    model.EnteredFor += dt;
                    if (model.EnteredFor < RatBurrowEntry.Seconds) { entry.Pose(model.Rat, model.EnteredFor, dt); continue; }
                }
            }
            model.Entry = null;
            if (burrow.Rat is not { AboveGround: true } rat || !drawsAt(rat.Pos)) { root.Hide(); continue; }
            model.Activity = rat.Activity;
            float blend = 1 - MathF.Exp(-17 * dt);
            bool appearing = !root.Visible;
            if (appearing) {
                model.Pos = rat.Pos;
                model.Emerged = rat.Pos.DistanceSquaredTo(burrow.Pos) < .4f ? 0 : 1;
                root.Rotation = new Vector3(0, MathF.PI / 2 - rat.Heading, 0);
            }
            root.Show();
            var target = rat.Pos;
            float yaw = MathF.PI / 2 - rat.Heading;
            if (rat.Activity == RatActivity.Returning && target.DistanceTo(mouthAt) < RatBurrowEntry.NearMouth) {
                // Leave room for the nose to reach the rim before the rat tilts into the hole.
                var outOfBurrow = (model.Pos - mouthAt).Normalized();
                float distance = Math.Max(RatBurrowEntry.CrouchFrom, (target - mouthAt).Dot(outOfBurrow));
                target = mouthAt + outOfBurrow * distance;
                yaw = ActorAnimation.Yaw(-outOfBurrow, yaw);
            }
            var at = model.Pos.Lerp(target, blend);
            model.Emerged = Math.Min(1, model.Emerged + dt / .26f);
            root.Position = WorldView.To3(at, world.WalkingHeight(at) - .18f * (1 - model.Emerged));
            root.Rotation = new Vector3(0, Mathf.LerpAngle(root.Rotation.Y, yaw, blend), 0);
            model.Rat.Pose(at.DistanceTo(model.Pos), rat.Activity == RatActivity.Eating, dt);
            if (world.TreeFalls.Downed(StruckAnimalKind.Rat, burrow.Id) is { } struck) KnockedOver.Tip(root, KnockedOver.Share(world.Time - struck.DownAt), RatFlank);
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
