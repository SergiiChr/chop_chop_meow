using System;
using System.Collections.Generic;
using System.Linq;
using ChopChopMeow;
using Godot;

internal static class BoatSteps {
    /// <summary>The finished boat's timber and fittings with the oars stowed inside it.</summary>
    internal static Vector3[] FinishedBoatVertices() {
        var hull = new BoatModel();
        try {
            var vertices = new HashSet<Vector3>();
            foreach (var mesh in ModelSteps.AllMeshes(hull)) {
                var toHull = Transform3D.Identity;
                for (Node3D part = mesh; part != hull; part = part.GetParentNode3D()) toHull = part.Transform * toHull;
                foreach (var vertex in mesh.Mesh.GetFaces()) vertices.Add(toHull * vertex);
            }
            return vertices.ToArray();
        } finally { hull.Free(); }
    }

    /// <summary>The closest the mesh gets to the rail when level and as the boat rocks on different parts of a wave.</summary>
    internal static float NearestHullPoint(Vector3[] hull, Thing boat, Thing pier, bool endRail) {
        var center = (boat.Pos - pier.Pos).Rotated(-pier.Rotation);
        float heading = boat.Boat!.Heading;
        var facing = new Basis(Vector3.Up, Mathf.Pi / 2 - (heading - pier.Rotation));
        float nearest = float.PositiveInfinity;
        for (int sample = 0; sample <= 64; sample++) {
            var at = boat.Pos + Vector2.One * (sample * .125f);
            var wave = sample == 0 ? Basis.Identity : BoatModel.FloatingPose(at, heading, 0, still: true).Basis;
            var pose = facing * wave;
            foreach (var vertex in hull) {
                var point = pose * vertex;
                nearest = Math.Min(nearest, endRail ? center.Y + point.Z : center.X + point.X);
            }
        }
        return nearest;
    }

    /// <summary>Steer with exactly the same forward and turn commands as WASD, stopping when the bow reaches its destination.</summary>
    internal static void RowToward(World world, Thing boat, Vector2 goal) {
        for (int frame = 0; frame < 2400; frame++) {
            var delta = goal - boat.Pos;
            if (delta.Length() < .9f) break;
            float angle = Mathf.AngleDifference(boat.Boat!.Heading, delta.Angle());
            world.Boats.Row(Math.Abs(angle) < .32f ? 1 : 0, Math.Abs(angle) < .07f ? 0 : Math.Sign(angle));
            world.Tick(1 / 30f);
            if (SandIsland.Dry(goal) && delta.Length() <= 7) break;
        }
        world.Boats.Row(0, 0);
    }
}
