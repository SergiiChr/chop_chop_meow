using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>Tests the triangles along a solar ray in the valley or in the Badlands' metre grid.</summary>
internal sealed class TerrainShade(World world) {
    private readonly Dictionary<Vector2I, float> hollowed = new();
    private readonly List<MountainStairSegment> stairCuts = new();
    private int previousDens;

    internal bool Blocks(ShadeRay ray, bool badlands) {
        if (!badlands) {
            if (previousDens != world.S.DensDestroyed) HollowDens(world.S.DensDestroyed);
            stairCuts.Clear();
            foreach (var site in world.ThingsOf(ThingKind.MountainStairs))
                if (site.MountainStairStage != MountainStairStage.Marked) stairCuts.Add(MountainStairSegment.Of(site));
        }
        if (badlands) {
            var local = BadlandsTerrain.Local(new Vector2(ray.Origin.X, ray.Origin.Z));
            ray = new ShadeRay(new Vector3(local.X, ray.Origin.Y, local.Y), ray.Direction with { Z = -ray.Direction.Z });
        }
        var (origin, dir) = ray;
        int x = Mathf.FloorToInt(origin.X), z = Mathf.FloorToInt(origin.Z);
        int dx = dir.X >= 0 ? 1 : -1, dz = dir.Z >= 0 ? 1 : -1;
        float stepX = dir.X == 0 ? float.PositiveInfinity : 1 / Math.Abs(dir.X);
        float stepZ = dir.Z == 0 ? float.PositiveInfinity : 1 / Math.Abs(dir.Z);
        float nextX = dir.X == 0 ? stepX : (x + (dx > 0 ? 1 : 0) - origin.X) / dir.X;
        float nextZ = dir.Z == 0 ? stepZ : (z + (dz > 0 ? 1 : 0) - origin.Z) / dir.Z;
        float limit = (ValleyGround.Highest - origin.Y) / dir.Y;
        for (float enter = 0; enter < limit;) {
            if (badlands ? x < -BadlandsTerrain.HalfWidth || x >= BadlandsTerrain.HalfWidth || z < BadlandsTerrain.Back || z >= BadlandsTerrain.Length
                : x < ValleyGround.First || x >= ValleyGround.End - 1 || z < ValleyGround.First || z >= ValleyGround.End - 1) return false;

            float a = Height(x, z, badlands), b = Height(x + 1, z, badlands), c = Height(x, z + 1, badlands), d = Height(x + 1, z + 1, badlands);
            if (Math.Max(Math.Max(a, b), Math.Max(c, d)) >= origin.Y + enter * dir.Y &&
                (ray.Crosses(new Vector3(x, a, z), new Vector3(x + 1, b, z), new Vector3(x + 1, d, z + 1), out _, out _)
                || ray.Crosses(new Vector3(x, a, z), new Vector3(x, c, z + 1), new Vector3(x + 1, d, z + 1), out _, out _))) return true;
            if (nextX < nextZ) {
                enter = nextX;
                nextX += stepX;
                x += dx;
            } else {
                enter = nextZ;
                nextZ += stepZ;
                z += dz;
            }
        }
        return false;
    }

    private float Height(int x, int z, bool badlands) {
        if (badlands) return BadlandsTerrain.Sample(x, z).Height;
        float ground = hollowed.Count != 0 && hollowed.TryGetValue(new Vector2I(x, z), out float bowl) ? bowl : ValleyGround.Sample(x, z);
        var at = new Vector2(x, z);
        float rock = ValleyGround.StairCutHeight(at, ground, stairCuts);
        return world.SulfurQuarry.Center is Vector2 center ? SulfurQuarry.CutHeight(at, center, rock) : rock;
    }

    private void HollowDens(int densDestroyed) {
        previousDens = densDestroyed;
        hollowed.Clear();
        for (int den = 0; den < WolfPatrols.Dens.Length; den++) {
            if ((densDestroyed & 1 << den) == 0) continue;
            var middle = ValleyGround.HollowMiddle(WolfPatrols.Dens[den]);
            int x0 = Mathf.RoundToInt(middle.X), z0 = Mathf.RoundToInt(middle.Y);
            for (int z = z0 - ValleyGround.HollowSamples; z <= z0 + ValleyGround.HollowSamples; z++)
                for (int x = x0 - ValleyGround.HollowSamples; x <= x0 + ValleyGround.HollowSamples; x++)
                    hollowed[new Vector2I(x, z)] = ValleyGround.HollowHeightAt(middle, x, z);
        }
    }
}
