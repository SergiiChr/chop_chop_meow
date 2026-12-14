using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

internal static class CliffShape {
    /// <summary>A jagged wall of faceted columns with ore seams on the face and scree at its foot.</summary>
    internal static Node3D Build(Node3D parent, Cliff cliff) {
        // Host rock follows the mountain; distinctive ore colors remain in the seams.
        (string[] rock, var seam, int seed) = cliff.Ore switch {
            ThingKind.Iron => (new[] { "686650", "716b56", "5b5e4c" }, Stone("b4622a", .5f), 11),
            ThingKind.Tin => (new[] { "656d5d", "717665", "586252" }, Stone("e9ebe4", .35f), 37),
            _ => (new[] { "535d4b", "606753", "495440" }, Stone("15161a", .5f, .3f), 23),
        };
        // Local +Z is the face, so everything toward the camera and the deposits is built on the positive side.
        var wall = Pivot(parent, new Vector3(cliff.Center.X, 0, cliff.Center.Y)); wall.Rotation = MineModel.Yaw(cliff.Face);
        var outcrop = MineModel.Outcrop(parent, cliff, rock);
        var rng = new Random(seed);
        float R() => (float)rng.NextDouble();
        for (float x = -cliff.HalfLength - .4f; x <= cliff.HalfLength + .4f; x += .8f) {
            // The mine's outcrop replaces the middle of the wall and keeps the tunnel clear.
            if (Math.Abs(x) < 2.6f) continue;
            // The ends taper down so the wall reads as a rock outcrop rather than a cut block.
            float edge = 1 - Math.Clamp((Math.Abs(x) - cliff.HalfLength + 1.5f) / 2.5f, 0, 1) * .6f;
            float height = (2.8f + R() * 1.8f) * edge, z = -.4f + R() * .5f;
            Cylinder(wall, .95f + R() * .2f, .55f + R() * .25f, height, new Vector3(x, height / 2, z), Stone(rock[rng.Next(rock.Length)]), new Vector3((R() - .5f) * 8, R() * 360, (R() - .5f) * 8), 5);
            Sphere(wall, .55f + R() * .3f, new Vector3(x + (R() - .5f) * .4f, height + .05f, z - .1f), Stone(rock[rng.Next(rock.Length)]), new Vector3(1.2f, .6f, 1), 5);
            for (int i = 0; i < 2; i++)
                Box(wall, new Vector3(.35f + R() * .3f, .08f + R() * .06f, .12f), new Vector3(x + (R() - .5f) * .5f, .5f + R() * (height - .9f), z + .95f), seam, new Vector3(0, 0, (R() - .5f) * 40));
            for (int i = 0; i < 2; i++)
                Sphere(wall, .14f + R() * .16f, new Vector3(x + (R() - .5f) * .8f, .06f, 1.1f + R() * .6f), Stone(rock[rng.Next(rock.Length)]), new Vector3(1.2f, .6f, 1), 5);
        }
        return outcrop;
    }
}
