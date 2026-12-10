using System;
using System.Collections.Generic;
using ChopChopMeow;
using Godot;

/// <summary>Steps that measure a swing against the wolf's own model and the tool as the player's model holds it.</summary>
internal static class WolfHitSteps {
    /// <summary>The points of a standing wolf's model, from its middle: X to its side, Y up, Z the way it faces.</summary>
    public static Vector3[] WolfPoints() {
        var model = new WolfModel();
        model.Stand(0, 1, false);
        var mesh = (MeshInstance3D)model.Root.FindChildren("*", "MeshInstance3D", true, false)[0];
        var points = (Vector3[])mesh.Mesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex];
        model.Root.Free();
        return points;
    }

    /// <summary>
    /// The axe's head and handle through its stroke as the player's model carries them, from the player's feet: X to
    /// their left, Y up, Z the way they aim, each with how far round it reaches.
    /// </summary>
    public static List<(Vector3 At, float Reach)> DrawnStroke(ActorRig rig, ActorAction action) {
        var stroke = new List<(Vector3, float)>();
        var (from, until) = Swings.BladeStroke(action);
        for (float time = from; time <= until + .0001f; time += 1 / 160f) {
            rig.Show(ActorAnimation.PoseAt(action, time, false), ActorAnimation.Tool(action), false);
            Vector3 head = rig.AxeHead, fist = rig.Fist(false);
            stroke.Add((head, Swings.BladeRadius));
            for (int i = 0; i < 4; i++) stroke.Add((fist.Lerp(head, i / 4f), Swings.HandleRadius));
        }
        return stroke;
    }

    /// <summary>
    /// How far the drawn tool stays from the wolf's model through its stroke, beyond its reach, in metres.
    /// A blow lands as near as it cannot be told from touching: a chop anywhere on the wolf, and a <paramref name="sweep"/>
    /// only from the shoulders forward, where the wolf stands at its blade's height.
    /// </summary>
    public static float DrawnGap(List<(Vector3 At, float Reach)> stroke, Vector3[] wolfPoints, Wolf wolf, bool sweep) {
        var ahead = Vector2.FromAngle(wolf.Heading);
        var side = BodySide.Out(ahead, BodySide.Left);
        float gap = float.MaxValue;
        // The swing is aimed along +X of the ground from its middle, its left toward -Y.
        var aim = Vector2.Right;
        var left = BodySide.Out(aim, BodySide.Left);
        foreach (var (at, reach) in stroke) {
            var ground = left * at.X + aim * at.Z - wolf.Pos;
            var inWolf = new Vector3(ground.Dot(side), at.Y, ground.Dot(ahead));
            float nearest = float.MaxValue, front = float.MaxValue;
            for (int i = 0; i < wolfPoints.Length; i += Thinned) {
                float away = wolfPoints[i].DistanceSquaredTo(inWolf);
                nearest = Math.Min(nearest, away);
                if (wolfPoints[i].Z >= WolfBodies.Shoulders) front = Math.Min(front, away);
            }
            gap = Math.Min(gap, sweep ? Math.Min(MathF.Sqrt(nearest), MathF.Sqrt(front) - Swings.NearMiss) - reach : MathF.Sqrt(nearest) - reach - Swings.NearMiss);
        }
        return gap;
    }

    /// <summary>Every how many of the model's points the tool is measured against, which keeps the check quick.</summary>
    private const int Thinned = 6;
}
