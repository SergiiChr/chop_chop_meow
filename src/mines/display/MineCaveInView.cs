using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.WorldView;

namespace ChopChopMeow;

/// <summary>Shows the roof falling over the crew and past the closest support toward the entrance.</summary>
internal sealed class MineCaveInView {
    internal static readonly StandardMaterial3D Dust = ModelKit.Flat(new Color(.53f, .47f, .39f, .16f));
    private static readonly StandardMaterial3D Chips = ModelKit.Mat("b29f8a", .94f, glow: .32f, surface: Surface.Stone);
    private static readonly Pose Brace = ActorAnimation.OnFeet(new Pose(Lean: 6, Head: -12, Hips: .73f,
        RaiseL: 110, RaiseR: 104, OutL: 20, OutR: 21, ElbowL: 83, ElbowR: 87), .105f, -.1925f);
    private const float Start = 1.26f;
    private readonly WorldView view;
    private readonly Node3D debris = new();
    private readonly List<Miner> miners = new();
    private readonly Vector2 cameraStart;
    private readonly float original, duration;
    private float age;
    internal MinePassage Passage { get; }
    internal int Supports { get; }
    internal int SteelSupports { get; }
    private float Progress => Math.Clamp((age - Start) / duration, 0, 1);
    internal float LightDepth => Mathf.Lerp(original, Passage.OpenLength, Progress);
    internal float FrameSeconds { get; private set; }

    private sealed class Miner(int id, HumanCorpseProp body, Pose start, MeshInstance3D rock, Vector3 contact, float impact, float floor) {
        internal readonly int Id = id;
        internal readonly HumanCorpseProp Body = body;
        internal readonly Pose Start = start;
        internal readonly MeshInstance3D Rock = rock;
        internal readonly Vector3 Contact = contact;
        internal float Impact = impact;
        internal readonly float Floor = floor;
    }

    internal MineCaveInView(WorldView view, Node3D scene, MinePassage before, int supports, int steelSupports, Vector2 camera, Vector2 face,
        List<(CombatImpact Hit, Pose Start)> deaths) {
        this.view = view;
        scene.AddChild(debris);
        Passage = before with { OpenLength = before.Depth(face) };
        Supports = supports;
        SteelSupports = steelSupports;
        original = Math.Max(before.OpenLength, Passage.OpenLength);
        // A late incident still has each fatal impact's original position on the closed floor.
        foreach (var (hit, _) in deaths)
            if (Caught(hit, face)) original = Math.Max(original, before.Depth(hit.At) + MinePassage.StandBack);
        duration = Math.Clamp((original - Passage.OpenLength) * .195f, .7f, 2.8f);
        cameraStart = before.Contains(camera) ? camera : face;
        foreach (var (hit, pose) in deaths) if (Caught(hit, face)) Strike(hit, pose);
        view.Burst(To3(before.At(original), MinePassage.Ceiling), Chips, 25, 1.7f, .94f, Movement.Gravity, .063f,
            push: -To3(Passage.Inward) * .38f - Vector3.Up);
        CaveMouthLight.Receive(debris);
    }

    private bool Caught(CombatImpact hit, Vector2 face) => Passage.Depth(hit.At) >= Passage.OpenLength
        && Math.Abs(Passage.Across(hit.At)) < MinePassage.HalfWidth
        && hit.Direction.IsEqualApprox(hit.At == face ? Vector2.Down : face.DirectionTo(hit.At));

    /// <summary>Seconds until the first stones land at this depth. Negative once they have landed.</summary>
    internal float TimeUntilBuried(float depth) => Start + duration * (original - depth) / Math.Max(.25f, original - Passage.OpenLength) - age;

    // A fresh cut added one layer beyond the old face. Any deeper excavation was already under rubble.
    internal bool AlreadyBuried(float dugTo, float clearAt) => dugTo > original + MinePassage.AdvancePerStone && clearAt > original;

    /// <summary>Keep the old face in view until the miners fall, then follow the roof back to the player's safe position.</summary>
    internal Vector2 Follow(Vector2 player) => Passage.Depth(cameraStart) > Passage.OpenLength && Passage.Contains(player)
        ? cameraStart.Lerp(player, Progress) : player;

    internal ActorRig? RigOf(int id) {
        foreach (var miner in miners) if (miner.Id == id) return miner.Body.Rig;
        return null;
    }

    private void Strike(CombatImpact hit, Pose pose) {
        var body = new HumanCorpseProp(-Passage.Inward);
        debris.AddChild(body.Root);
        body.Root.Position = To3(hit.At);
        var rig = body.Rig;
        rig.Root.Transform = new Transform3D(new Basis(Vector3.Up, ActorAnimation.Yaw(Passage.Inward, 0)), Vector3.Zero);
        rig.Show(Brace, null, false);
        rig.Headlamp?.Light(true);
        body.StartFrom(new(Brace, rig.Root.GlobalTransform), body.Root.GlobalPosition);
        var crown = rig.Head.GlobalTransform * (Vector3.Up * HardHatShape.RidgeHeight);
        var mesh = NatureShape.RollingStone(hit.Id % 8);
        var rock = ModelKit.Add(debris, mesh, MinePassageView.LooseRock, Vector3.Zero, scale: new Vector3(.19f, .15f, .23f));
        rock.Name = $"MineCaveInRock{hit.Id}";
        rock.Hide();
        var lowest = Vector3.Zero;
        foreach (var point in mesh.GetFaces()) if (point.Y < lowest.Y) lowest = point;
        var tip = rock.Basis * lowest;
        float impact = TimeUntilBuried(Passage.Depth(hit.At) + MinePassage.StandBack) - Start + .45f + .055f * (miners.Count % 3);
        miners.Add(new Miner(hit.Id, body, pose, rock, crown - tip, impact, -tip.Y));
    }

    /// <summary>Returns true once the last stones have settled.</summary>
    internal bool Advance(float dt) {
        FrameSeconds = dt;
        float previous = age;
        age += dt;
        foreach (var miner in miners) DropRock(miner, previous);
        return age >= Start + duration + 1.6f;
    }

    internal void Land(Vector3 at, bool floor) {
        var outward = -To3(Passage.Inward);
        view.Burst(at + outward * .28f, Dust, floor ? 5 : 3, 1.5f, .52f, .26f, .19f, 1.4f, push: outward);
        if (floor) view.Burst(at + outward * .22f, Chips, 4, 2.15f, .55f, Movement.Gravity, .062f, push: outward * .4f);
    }

    private void DropRock(Miner miner, float previous) {
        var rock = miner.Rock;
        var body = miner.Body;
        var at = new Vector2(body.Root.Position.X, body.Root.Position.Z);
        float time = age - miner.Impact;
        if (time < 0) {
            body.Rig.Show(Pose.Lerp(miner.Start, Brace, Mathf.SmoothStep(-.45f, -.1f, time)), null, false);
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
            miner.Impact = age;
            time = 0;
            view.Burst(miner.Contact, Chips, 8, 2.3f, .65f, Movement.Gravity, .057f);
            view.Burst(miner.Contact - Vector3.Up * .28f, ImpactBlood, 8, 1.75f, .53f, Movement.Gravity, .046f);
        }
        body.ShowAge(time, 0);
        body.Rig.Headlamp?.Light(time < .51f);
        body.Root.Visible = TimeUntilBuried(Passage.Depth(at)) > -.23f;
        const float kick = .92f;
        float landing = (kick + MathF.Sqrt(kick * kick + 2 * Movement.Gravity * (miner.Contact.Y - miner.Floor))) / Movement.Gravity;
        float bounce = Math.Clamp(time - landing, 0, .23f);
        rock.Visible = time < landing + .23f;
        if (!rock.Visible) return;
        rock.Rotation = Vector3.Right * (Mathf.Tau * Math.Min(1, time / landing));
        float height = miner.Contact.Y + time * (kick - Movement.Gravity * time / 2);
        var travel = Passage.Inward + Passage.Right * (Passage.Across(at) > 0 ? -.55f : .55f);
        rock.Position = miner.Contact with { Y = Math.Max(miner.Floor, height) + Movement.Rise(bounce, .23f) } + To3(travel) * time;
    }

    internal void Clear() => debris.QueueFree();
}
