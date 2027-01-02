using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// A felled tree going over as a stiff pole hinged where its trunk was cut, on the side it falls to, so no part of the
/// trunk goes into the ground: slow at first, then faster, a taller tree taking longer and landing faster
/// (θ'' = 3g/2L · sin θ, the falling chimney: https://demoweb.physics.ucla.edu/content/40-falling-chimney ,
/// https://arxiv.org/abs/physics/0210033).
/// It comes to rest where its trunk or a branch first touches the ground; the leaf cards bear no weight, and the foliage
/// shader lays those that reach the ground flat on it (<see cref="Tree3DShape.Foliage"/>).
/// One that comes down on a building stops on its edge, rolls aside along it and drops beside it.
/// The game crushes what is under it by this motion and the view draws it by the same one.
/// Angles are from upright, in radians, and points are in the tree's model sized as drawn, from its spot.
/// </summary>
public sealed class TreeFall {
    /// <summary>
    /// The lean the fall is timed from: the tree starts upright at the speed it would have from falling from rest at this
    /// lean, which takes it down in the time a pole released there takes.
    /// </summary>
    public static readonly float StartLean = Mathf.DegToRad(5);
    /// <summary>The longest step the fall is worked out in, so it lands the same at every frame rate.</summary>
    private const float Step = 1 / 240f;

    /// <summary>Seconds a tree takes to roll off a building and drop beside it.</summary>
    internal const float RollSeconds = 1.3f;
    /// <summary>The share of the roll after which the tree is past the building's side and drops.</summary>
    private const float ClearsAt = .6f;
    /// <summary>How many times further the trunk turns about its own length than it swings aside.</summary>
    private const float TrunkTurns = 2.5f;

    /// <summary>Where the tree turns about: the edge of its cut on the side it falls to.</summary>
    public readonly Vector3 Hinge;
    /// <summary>The way it falls across the ground, and the level axis it turns about.</summary>
    public readonly Vector3 Toward, Axis;
    /// <summary>Metres from the hinge to the top of the tree.</summary>
    public readonly float Length;
    /// <summary>The angle at which its lowest part touches the ground, where it lands.</summary>
    public readonly float Lands;
    public float Angle { get; private set; }
    /// <summary>How fast it turns, in radians a second.</summary>
    public float Speed { get; private set; }
    public bool Landed { get; private set; }
    /// <summary>How far it has swung aside from the way it fell, in radians from the ground's x axis toward y.</summary>
    public float Swung { get; private set; }
    /// <summary>Whether it has come down on a building.</summary>
    public bool OnBuilding => rolling >= 0;
    private readonly Vector3 foot;
    private readonly float rests, swing;
    private float rolling = -1;

    /// <param name="wood">The corners of the tree's trunk and branches in its model, unsized (<see cref="Tree3DShape.Outline"/>).</param>
    /// <param name="top">The height of the top of its model.</param>
    /// <param name="foot">The middle and radius of the trunk where it was cut (<see cref="Tree3DShape.Foot"/>).</param>
    /// <param name="scale">How much bigger than its model the tree is drawn.</param>
    /// <param name="toward">The way it falls across the model's ground, a level unit vector.</param>
    /// <param name="cutInModel">The height where the moving trunk begins in the mesh.</param>
    /// <param name="cutAboveGround">The cut's height above the ground after sizing the tree.</param>
    /// <param name="rests">The angle at which it meets a building, or nothing in its way.</param>
    /// <param name="swing">How far it swings aside as it rolls off that building.</param>
    public TreeFall(Vector3[] wood, float top, (Vector2 Center, float Radius) foot, float scale, Vector3 toward, float cutInModel = 0, float cutAboveGround = 0,
        float rests = float.PositiveInfinity, float swing = 0) {
        (this.rests, this.swing) = (rests, swing);
        Toward = toward;
        Axis = Vector3.Up.Cross(Toward);
        this.foot = new Vector3(foot.Center.X * scale, cutAboveGround, foot.Center.Y * scale);
        Hinge = this.foot + Toward * foot.Radius * scale;
        float lands = cutAboveGround > 0 ? MathF.PI : MathF.PI / 2;
        foreach (var corner in wood) {
            float aboveCut = (corner.Y - cutInModel) * scale;
            float ahead = (corner * scale - Hinge).Dot(Toward);
            if (aboveCut <= 0 || cutAboveGround == 0 && ahead <= 0) continue;
            float angle = MathF.Atan2(aboveCut, ahead);
            if (cutAboveGround > 0) {
                // The wood can turn farther before touching the ground below a raised cut.
                float radius = new Vector2(ahead, aboveCut).Length();
                if (radius <= cutAboveGround) continue;
                angle += MathF.Asin(cutAboveGround / radius);
            }
            lands = Math.Min(lands, angle);
        }
        (Length, Lands) = ((top - cutInModel) * scale, lands);
        // A sprout has no height to fall from, so it is down at once.
        if (Length <= 0) Angle = Lands;
        else Speed = MathF.Sqrt(3 * Movement.Gravity / Length * (1 - MathF.Cos(StartLean)));
    }

    /// <summary>The tree turned by the fall, about its hinge, before anything else turns it: a point of the model as drawn goes to <c>Turn * point</c>.</summary>
    public Transform3D Turn {
        get {
            var fallen = Movement.About(new Basis(Axis, Angle), Hinge);
            return Swung == 0 ? fallen : Movement.About(new Basis(Vector3.Up, -Swung), foot) * fallen
                * Movement.About(new Basis(Vector3.Up, Swung * TrunkTurns), foot);
        }
    }

    /// <summary>Moves the fall on by <paramref name="dt"/> seconds; true on the step that lands it on the ground.</summary>
    public bool Advance(float dt) {
        if (Landed) return false;
        for (float left = dt; left > 0; left -= Step) {
            float h = Math.Min(Step, left);
            if (OnBuilding) Roll(h);
            else if (Angle >= Lands) Landed = true;
            else {
                Speed += 1.5f * Movement.Gravity / Length * MathF.Sin(Angle) * h;
                Angle += Speed * h;
                if (Angle >= Lands) Landed = true;
                else if (Angle >= rests) (Angle, Speed, rolling) = (rests, 0, 0);
            }
            if (!Landed) continue;
            (Angle, Speed) = (Lands, 0);
            return true;
        }
        return false;
    }

    private void Roll(float h) {
        rolling += h;
        float share = rolling / RollSeconds, dropped = Math.Max(0, (share - ClearsAt) / (1 - ClearsAt));
        Swung = swing * Mathf.SmoothStep(0, ClearsAt, share);
        Angle = Mathf.Lerp(rests, Lands, dropped * dropped);
        Landed = share >= 1;
    }
}
