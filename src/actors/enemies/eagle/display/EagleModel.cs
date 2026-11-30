using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>A broad-winged eagle, with a pale hooked head, fingered flight feathers and reaching talons.</summary>
public sealed class EagleModel {
    public Node3D Root { get; } = new();
    private readonly Node3D left, right, feet;
    public EagleModel() {
        var brown = Mat("493427");
        var feather = Mat("30271f");
        var pale = Mat("e1d9be");
        var gold = Mat("ca9c37");
        Sphere(Root, .43f, Vector3.Zero, brown, new Vector3(.85f, .75f, 1.65f));
        Sphere(Root, .27f, new Vector3(0, .14f, .65f), pale, new Vector3(.9f, 1, 1.25f));
        Cylinder(Root, .13f, .015f, .33f, new Vector3(0, .1f, .98f), gold, new Vector3(90, 0, 0), sides: 6);
        Cylinder(Root, .07f, .005f, .17f, new Vector3(0, -.01f, 1.09f), gold, sides: 6);
        foreach (int side in new[] { -1, 1 }) {
            Sphere(Root, .037f, new Vector3(side * .232f, .22f, .8f), Mat("100e0b"), segments: 6);
            Box(Root, new Vector3(.11f, .045f, .17f), new Vector3(side * .22f, .28f, .78f), brown, new Vector3(0, 0, side * 14));
            for (int i = 0; i < 5; i++)
                Box(Root, new Vector3(.14f, .045f, .7f), new Vector3(side * (.07f + i * .1f), -.03f, -.85f), pale, new Vector3(0, side * (i - 1) * 9, 0));
        }
        left = Wing(-1, brown, feather);
        right = Wing(1, brown, feather);
        feet = Pivot(Root, new Vector3(0, -.19f, .18f));
        foreach (int side in new[] { -1, 1 }) {
            Cylinder(feet, .045f, .065f, .58f, new Vector3(side * .23f, -.275f, 0), gold, sides: 6);
            for (int i = 0; i < 3; i++) {
                float x = side * .23f + (i - 1) * .07f;
                Box(feet, new Vector3(.045f, .05f, .28f), new Vector3(x, -.58f, .09f), gold);
                Cylinder(feet, .022f, .004f, .12f, new Vector3(x, -.62f, .21f), feather, new Vector3(20, 0, 0), sides: 5);
            }
        }
    }
    private Node3D Wing(int side, Material brown, Material feather) {
        var wing = Pivot(Root, new Vector3(side * .23f, .1f, -.08f));
        Sphere(wing, .45f, new Vector3(side * .65f, 0, -.05f), brown, new Vector3(2.2f, .15f, .85f));
        for (int i = 0; i < 9; i++) {
            float x = .3f + i * .19f;
            Box(wing, new Vector3(.22f, .05f, .82f - i * .035f), new Vector3(side * x, -.025f, -.32f - i * .04f), i < 4 ? brown : feather, new Vector3(0, side * (10 + i * 4), 0));
        }
        return wing;
    }
    /// <summary>The gripping toes' centre when the legs are extended, leaving room above the carried player's head.</summary>
    public static readonly Vector3 ExtendedGrip = new(0, -.77f, .27f);
    /// <summary>The gripping toes' centre after the feet reach or retract.</summary>
    public Vector3 Grip => feet.Transform * new Vector3(0, -.58f, .09f);
    public Vector3 Ankle(bool leftSide) => feet.Transform * new Vector3(leftSide ? .23f : -.23f, -.35f, 0);
    public void Fly(float time, float gripping, float effort, float bank) {
        float flap = MathF.Sin(time * 14) * 45 * effort;
        left.RotationDegrees = new Vector3(0, 0, flap - bank * .22f);
        right.RotationDegrees = new Vector3(0, 0, -flap - bank * .22f);
        feet.RotationDegrees = new Vector3(Mathf.Lerp(-55, 0, gripping), 0, 0);
    }
}
