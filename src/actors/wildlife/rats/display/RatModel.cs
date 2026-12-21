using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A low, long-bodied rat facing local +Z, with separate paws, head and tail for its run and meal.</summary>
internal sealed class RatModel {
    private const float Stride = .29f, Stance = .63f;
    private static readonly Material Coat = Mat("766451"), Belly = Mat("a28d70"), Skin = Mat("a98479"), Ear = Mat("bf9384"), Eye = Mat("211b17", .4f);
    public Node3D Root { get; } = new();
    private readonly Node3D body, head, tail, tailTip;
    private readonly Node3D[] paws = new Node3D[4];
    private float cycle, chew;

    public RatModel() {
        body = Pivot(Root, new Vector3(0, .13f, -.035f));
        Sphere(body, 1, Vector3.Zero, Coat, new(.096f, .099f, .167f), 12);
        Sphere(body, 1, new Vector3(0, -.036f, .018f), Belly, new(.079f, .057f, .135f), 10);

        head = Pivot(body, new Vector3(0, .005f, .132f));
        Sphere(head, 1, new Vector3(0, .007f, .011f), Coat, new(.073f, .068f, .081f), 10);
        Sphere(head, 1, new Vector3(0, -.025f, .061f), Belly, new(.050f, .039f, .067f), 10);
        Sphere(head, 1, new Vector3(0, -.020f, .123f), Skin, new(.018f, .015f, .012f), 8);
        for (int side = -1; side <= 1; side += 2) {
            var ear = Pivot(head, new Vector3(side * .057f, .064f, -.019f), new Vector3(-13, side * 15, -side * 25));
            Sphere(ear, 1, Vector3.Zero, Coat, new(.031f, .039f, .015f), 8);
            Sphere(ear, 1, new Vector3(0, .002f, .011f), Ear, new(.023f, .030f, .007f), 8);
            Sphere(head, 1, new Vector3(side * .052f, .021f, .056f), Eye, new(.014f, .014f, .014f), 8);
        }

        tail = Pivot(body, new Vector3(0, -.026f, -.139f));
        TailPart(tail, .021f, .015f, new Vector3(.009f, -.050f, -.112f));
        tailTip = Pivot(tail, new Vector3(.009f, -.050f, -.112f));
        TailPart(tailTip, .016f, .008f, new Vector3(.035f, -.020f, -.111f));
        var end = Pivot(tailTip, new Vector3(.035f, -.020f, -.111f));
        TailPart(end, .008f, .002f, new Vector3(.046f, .014f, -.074f));

        for (int i = 0; i < paws.Length; i++) {
            bool front = i < 2;
            paws[i] = Pivot(Root, new Vector3(i % 2 == 0 ? -.06f : .06f, 0, front ? .088f : -.119f));
            Sphere(paws[i], 1, new Vector3(0, .032f, -.01f), Coat, new(.026f, .033f, .029f), 8);
            Sphere(paws[i], 1, new Vector3(0, .014f, .014f), Skin, new(.016f, .014f, .033f), 8);
        }
    }

    private static void TailPart(Node3D parent, float baseRadius, float tipRadius, Vector3 to) {
        var part = Cylinder(parent, baseRadius, tipRadius, to.Length() + .008f, to / 2, Skin, sides: 8);
        var axis = Vector3.Up.Cross(to).Normalized();
        part.Quaternion = new Quaternion(axis, Vector3.Up.AngleTo(to));
    }

    public void Pose(float traveled, bool eating, float dt) {
        if (traveled > 0) cycle = (cycle + traveled / Stride) % 1;
        chew = eating ? chew + dt : 0;
        float run = Math.Clamp(traveled / Math.Max(dt, .001f) / 1.1f, 0, 1);
        body.Position = body.Position with { Y = .13f + MathF.Cos(cycle * MathF.Tau * 2) * .009f * run };
        head.Rotation = new Vector3(eating ? .33f + .12f * MathF.Sin(chew * 22) : -.04f * run, 0, 0);
        tail.Rotation = new Vector3(0, .16f * MathF.Sin(cycle * MathF.Tau) * run, 0);
        tailTip.Rotation = new Vector3(0, .23f * MathF.Sin(cycle * MathF.Tau - .7f) * run, 0);
        for (int i = 0; i < paws.Length; i++) {
            bool front = i < 2;
            float phase = (cycle + (i is 0 or 3 ? 0 : .5f) + (front ? 0 : .08f)) % 1;
            float lift = phase <= Stance ? 0 : (phase - Stance) / (1 - Stance);
            float along = phase <= Stance ? .5f - phase / Stance : Mathf.Lerp(-.5f, .5f, lift);
            float nibble = eating && front ? (.009f + .004f * MathF.Sin(chew * 22 + i)) : 0;
            paws[i].Position = paws[i].Position with {
                Y = .065f * run * MathF.Sin(lift * MathF.PI) + nibble,
                Z = (front ? .088f : -.119f) + along * Stride * Stance * run + nibble
            };
        }
    }

    /// <summary>The forepaws reach down first, the hind paws push off the soil, and the tail bends back over the rim.</summary>
    public void Enter(float progress, float pitch, float traveled, float dt) {
        Pose(traveled, false, dt);
        float reach = Mathf.SmoothStep(.02f, .27f, progress);
        float push = Mathf.SmoothStep(.22f, .46f, progress);
        float tuck = Mathf.SmoothStep(.42f, .65f, progress);
        body.Position += Vector3.Down * (.028f * reach * (1 - push));
        head.Rotation += Vector3.Right * (.30f * reach * (1 - push));
        tail.Rotation = new Vector3(-pitch * .82f * (1 - .72f * tuck), .13f * push * (1 - tuck), 0);
        tailTip.Rotation = Vector3.Right * (-.42f * push * (1 - Mathf.SmoothStep(.68f, 1, progress)));
        for (int i = 0; i < paws.Length; i++) {
            var paw = paws[i];
            float step = i % 2 == 0 ? 0 : .045f;
            if (i < 2) {
                float touch = Mathf.SmoothStep(.05f + step, .26f + step, progress);
                paw.Position = paw.Position.Lerp(new Vector3(paw.Position.X, .055f * (1 - tuck), .15f - .067f * tuck), touch);
            } else {
                float plant = Mathf.SmoothStep(.06f + step, .22f + step, progress);
                paw.Position = paw.Position.Lerp(new Vector3(paw.Position.X, .024f * tuck, -.15f + .065f * tuck), plant);
            }
        }
    }
}
