using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.WorldView;

namespace ChopChopMeow;

/// <summary>The last part of the roof comes down over the crew at the new edge of the passage.</summary>
internal sealed class MineCaveInView {
    internal static readonly StandardMaterial3D Dust = ModelKit.Flat(new Color(.61f, .55f, .46f, .33f));
    private static readonly StandardMaterial3D Chips = ModelKit.Mat("b29f8a", .94f, glow: .32f, surface: Surface.Stone);
    private readonly WorldView view;
    private readonly Node3D scene;
    private readonly List<Miner> miners = new();
    internal MinePassage Passage { get; }
    internal float Age { get; private set; }

    private sealed class Miner(int id, Vector2 at, Pose start, MeshInstance3D rock, Vector3 contact, float impact, float floor) {
        internal readonly int Id = id;
        internal readonly Vector2 At = at;
        internal readonly Pose Start = start;
        internal readonly MeshInstance3D Rock = rock;
        internal readonly Vector3 Contact = contact;
        internal float Impact = impact;
        internal readonly float Floor = floor;
        internal bool Clear;
    }

    internal MineCaveInView(WorldView view, Node3D scene, Thing mine, Vector2 face) {
        this.view = view;
        this.scene = scene;
        var before = new MinePassage(mine);
        Passage = new MinePassage(before.Cliff, before.Depth(face));
        view.Burst(To3(face, MinePassage.Ceiling), Chips, 25, 1.7f, .94f, Movement.Gravity, .063f,
            push: -To3(Passage.Inward) * .38f - Vector3.Up);
    }

    private static readonly Pose Brace = new(Lean: 6, Head: -12, Hips: .73f, RaiseL: 110, RaiseR: 104, OutL: 20, OutR: 21, ElbowL: 83, ElbowR: 87);
    private static readonly Pose Duck = new Pose(Lean: 42, Head: 16, Hips: .45f, Sway: -7, RaiseL: 116, RaiseR: 110,
        OutL: 19, OutR: 24, ElbowL: 89, ElbowR: 95) { HipShift = -.12f };
    private static readonly Pose Rise = new(Lean: 19, Head: 8, Hips: .73f, RaiseL: 32, RaiseR: 14, OutL: 22, OutR: 18, ElbowL: 45, ElbowR: 55);

    internal void Strike(int id, ActorRig rig, Vector2 at) {
        if (!Passage.Contains(at)) return;
        // Leave space between a bracing miner, the front row of rubble and anyone moved clear in the same lane.
        float room = at.DistanceTo(view.World.Player) < .46f ? .66f : .28f;
        var stand = at - Passage.Inward * room;
        if (Passage.Contains(stand) && view.World.CanStand(stand)) at = stand;
        var start = rig.ShownPose;
        rig.Root.Transform = new Transform3D(new Basis(Vector3.Up, ActorAnimation.Yaw(Passage.Inward, 0)), To3(at));
        rig.Show(Brace, null, false);
        var crown = rig.Head.GlobalTransform * (Vector3.Up * HardHatShape.RidgeHeight);
        var mesh = NatureShape.RollingStone(id % 8);
        var rock = ModelKit.Add(scene, mesh, MinePassageView.LooseRock, Vector3.Zero, scale: new Vector3(.19f, .15f, .23f));
        rock.Name = $"MineCaveInRock{id}";
        rock.Hide();
        var lowest = Vector3.Zero;
        foreach (var point in mesh.GetFaces()) if (point.Y < lowest.Y) lowest = point;
        var tip = rock.Basis * lowest;
        miners.Add(new Miner(id, at, start, rock, crown - tip, .45f + .055f * miners.Count, -tip.Y));
    }

    /// <summary>Returns true when the last rocks and miners have settled.</summary>
    internal bool Advance(float dt) {
        float previous = Age;
        Age += dt;
        foreach (var miner in miners) DropRock(miner, previous);
        for (int i = 0; i < 5; i++) {
            float impact = .85f + .26f * i;
            if (previous >= impact || Age < impact) continue;
            var at = Passage.At(Passage.OpenLength - .38f, (i % 3 - 1) * .76f);
            view.Burst(To3(at, .19f + i * .18f), Dust, 9, 1.45f, 1.23f, .26f, .18f, 1.7f, push: -To3(Passage.Inward));
            view.Burst(To3(at, .33f), Chips, 7, 2.25f, .73f, Movement.Gravity, .083f, push: -To3(Passage.Inward));
        }
        return Age >= 2.8f;
    }

    private void DropRock(Miner miner, float previous) {
        var rock = miner.Rock;
        float time = Age - miner.Impact;
        if (time < 0) {
            float drop = MinePassage.Ceiling + .13f - miner.Contact.Y;
            float fall = MathF.Sqrt(2 * drop / Movement.Gravity) + time;
            rock.Visible = fall >= 0;
            if (!rock.Visible) return;
            rock.Position = miner.Contact + Vector3.Up * (drop - Movement.Gravity * fall * fall / 2);
            rock.Rotation = Vector3.Right * (time * 2.4f);
            return;
        }
        // Land on a drawn frame even if the exact instant falls between frames.
        if (previous < miner.Impact) {
            miner.Impact = Age;
            time = 0;
            view.Burst(miner.Contact, Chips, 8, 2.3f, .65f, Movement.Gravity, .057f);
            view.Burst(miner.Contact - Vector3.Up * .28f, ImpactBlood, 8, 1.75f, .53f, Movement.Gravity, .046f);
        }
        const float kick = .92f;
        float landing = (kick + MathF.Sqrt(kick * kick + 2 * Movement.Gravity * (miner.Contact.Y - miner.Floor))) / Movement.Gravity;
        float bounce = Math.Clamp(time - landing, 0, .23f);
        rock.Visible = time < landing + .23f;
        if (!rock.Visible) return;
        rock.Rotation = Vector3.Right * (Mathf.Tau * Math.Min(1, time / landing));
        float height = miner.Contact.Y + time * (kick - Movement.Gravity * time / 2);
        var travel = Passage.Inward + Passage.Right * (Passage.Across(miner.At) > 0 ? -.55f : .55f);
        rock.Position = miner.Contact with { Y = Math.Max(miner.Floor, height) + Movement.Rise(bounce, .23f) } + To3(travel) * time;
    }

    /// <summary>Plant the boots for the blow, then run to catch up with the server's retreat.</summary>
    internal bool DrawMiner(Worker worker, ActorRig rig, ActorState state, float dt) {
        foreach (var miner in miners) {
            if (miner.Id != worker.Id || miner.Clear) continue;
            float time = Age - miner.Impact;
            var at = miner.At;
            if (time < .54f) {
                state.Update(at, ActorAction.Idle, at + Passage.Inward, dt, backing: true);
                var pose = Pose.Lerp(miner.Start, Brace, Mathf.SmoothStep(0, .32f, Age));
                pose = Pose.Lerp(pose, Duck, Mathf.SmoothStep(0, .14f, time));
                pose = Pose.Lerp(pose, Rise, Mathf.SmoothStep(.30f, .54f, time));
                rig.Show(state.AtWork(ActorAnimation.OnFeet(pose, .105f, -.1925f)), null, false, closeEyes: time is >= 0 and < .32f);
                state.Yaw = ActorAnimation.Yaw(Passage.Inward, 0);
            } else {
                at = state.Position.MoveToward(worker.Pos, 5.6f * dt);
                if (at == worker.Pos || !Passage.Contains(at)) { miner.Clear = true; return false; }
                state.Update(at, ActorAction.Run, worker.Pos, dt);
                rig.Show(state.Pose, null, false);
            }
            rig.Root.Visible = true;
            rig.Root.Transform = new Transform3D(new Basis(Vector3.Up, state.Yaw), To3(at));
            rig.Headlamp?.Light(true);
            return true;
        }
        return false;
    }

    internal void Clear() {
        foreach (var miner in miners) miner.Rock.QueueFree();
    }
}
