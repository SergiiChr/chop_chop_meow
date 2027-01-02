using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>
/// What a shot from close by left on a body: the raw end where a limb came off, the limb itself, thrown clear and lying in its blood, or a hole torn in the torso or the head.
/// </summary>
internal static class WoundView {
    public static readonly StandardMaterial3D Flesh = Mat("8e2a26", .8f), Gore = Mat("4f1211", .9f),
        Pool = Flat(new Color(.36f, .05f, .05f, .75f), true), Puddle = Flat(new Color(.34f, .012f, .012f, .94f), true), Fur = Mat("8b7f64", .95f), PaleFur = Mat("cbc5b0", .95f);
    /// <summary>Seconds a limb is in the air.</summary>
    public const float FlightSeconds = .55f;

    /// <summary>Builds the wounds' materials in the first frames, behind the ground, so the first close kill stalls nothing.</summary>
    public static void Warm(Node3D stage) {
        foreach (var material in (ReadOnlySpan<StandardMaterial3D>)[Flesh, Gore, Pool, Puddle, Fur, PaleFur])
            Sphere(stage, .05f, Vector3.Zero, material, null, 4);
    }

    /// <summary>
    /// Shows a wound on a person's body: the limb gone from the rig with its raw end left, or a hole through the chest or in the head.
    /// Returns the limb to lay by the body, taken from <paramref name="spare"/>, or null.
    /// </summary>
    public static Node3D? Mark(ActorRig rig, ActorRig spare, Wound wound) {
        switch (wound) {
            case Wound.None: return null;
            case Wound.Torso:
                // Through the chest: torn open at the front and wider at the back.
                Sphere(rig.Chest, .075f, new Vector3(-.02f, .13f, .085f), Flesh, new Vector3(1, 1.1f, .45f), 8);
                Sphere(rig.Chest, .05f, new Vector3(-.02f, .13f, .1f), Gore, new Vector3(1, 1.1f, .4f), 8);
                Sphere(rig.Chest, .095f, new Vector3(-.02f, .14f, -.085f), Flesh, new Vector3(1, 1.1f, .45f), 8);
                Sphere(rig.Chest, .065f, new Vector3(-.02f, .14f, -.1f), Gore, new Vector3(1, 1.1f, .4f), 8);
                return null;
            case Wound.Head:
                // In the face, below the brim of a hat.
                Sphere(rig.Head, .075f, new Vector3(.035f, .11f, .075f), Flesh, new Vector3(1, 1, .6f), 8);
                Sphere(rig.Head, .05f, new Vector3(.04f, .115f, .1f), Gore, new Vector3(1, 1, .55f), 8);
                return null;
        }
        var gone = rig.Limb(wound);
        Sphere((Node3D)gone.GetParent(), .055f, gone.Position, Flesh, null, 6);
        gone.Visible = false;
        var limb = spare.Limb(wound);
        limb.GetParent().RemoveChild(limb);
        Sphere(limb, .055f, Vector3.Zero, Flesh, null, 6);
        return limb;
    }

    /// <summary>A wolf's leg as it lies apart from the carcass: tan above, pale below to the paw, with a raw end.</summary>
    public static Node3D WolfLeg() {
        var leg = new Node3D();
        Box(leg, new Vector3(.075f, .3f, .085f), new Vector3(0, -.15f, 0), Fur);
        Box(leg, new Vector3(.06f, .24f, .065f), new Vector3(0, -.4f, .02f), PaleFur, new Vector3(-12, 0, 0));
        Box(leg, new Vector3(.07f, .05f, .11f), new Vector3(0, -.53f, .05f), PaleFur);
        Sphere(leg, .055f, Vector3.Zero, Flesh, null, 6);
        return leg;
    }
}

/// <summary>
/// A limb a shot took off a body, drawn from the seconds since the kill: it leaves the joint it hung from, turns over in the air, lands a step or two away and lies there in its blood.
/// </summary>
internal sealed class SeveredLimb {
    private readonly Node3D limb;
    private readonly MeshInstance3D pool;
    private readonly Vector3 from, rest;
    private readonly Basis hanging, lying;
    private readonly float turns;
    private float shown = -1;
    /// <summary>Where the limb is now, from what it lies under.</summary>
    public Vector3 At => limb.Position;

    /// <summary>
    /// Lays <paramref name="limb"/> under <paramref name="parent"/>: thrown from <paramref name="from"/> the way
    /// <paramref name="away"/> points on the ground, at a distance and off to a side that <paramref name="id"/> picks.
    /// </summary>
    public SeveredLimb(Node3D parent, Node3D limb, Vector3 from, Vector2 away, int id) {
        this.limb = limb; this.from = from;
        parent.AddChild(limb);
        // Well to one side of the way the body is thrown, so it comes to lie beside the body and not under it.
        float side = Thing.Variation(id, 31) < .5f ? -1 : 1;
        var way = away.Rotated(side * Mathf.DegToRad(40 + 35 * Thing.Variation(id, 36)));
        float far = 1.2f + .6f * Thing.Variation(id, 32);
        rest = new Vector3(from.X + way.X * far, .055f, from.Z + way.Y * far);
        hanging = limb.Basis;
        // It lies along the ground, turned its own way.
        lying = new Basis(Vector3.Up, Thing.Variation(id, 33) * Mathf.Tau) * new Basis(Vector3.Right, MathF.PI / 2);
        turns = 1 + (int)(Thing.Variation(id, 34) * 2);
        pool = Cylinder(parent, .24f + .12f * Thing.Variation(id, 35), .22f, .004f, rest with { Y = .012f }, WoundView.Pool, null, 10);
        pool.Visible = false;
    }

    /// <summary>Shows the limb as it is so many seconds after the kill; at rest once it has landed.</summary>
    public void Show(float seconds) {
        float share = Math.Clamp(seconds / WoundView.FlightSeconds, 0, 1);
        if (share == shown) return;
        shown = share;
        var spin = new Basis(new Vector3(1, .3f, .2f).Normalized(), turns * Mathf.Tau * share);
        limb.Basis = share >= 1 ? lying : hanging.Slerp(lying, share) * spin;
        limb.Position = from.Lerp(rest, share) + Vector3.Up * Movement.Rise(share * WoundView.FlightSeconds, WoundView.FlightSeconds);
        pool.Visible = share >= 1;
    }
}
