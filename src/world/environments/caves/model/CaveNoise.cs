using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Repeatable noise for the cave's shape, the same on the server and in every window.</summary>
internal static class CaveNoise {
    /// <summary>A number from 0 to 1 for a whole-number point.</summary>
    public static float Hash(int x, int y, int z, int seed) {
        uint h = (uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ (uint)z * 0xcb1ab31fu ^ (uint)seed * 0x165667b1u;
        h ^= h >> 15; h *= 0x2c1b3c6du; h ^= h >> 12; h *= 0x297a2d39u; h ^= h >> 15;
        return (h >> 8) * (1f / 16777216f);
    }

    /// <summary>Smooth noise from -1 to 1 along a line.</summary>
    public static float Line(float x, int seed) {
        int cell = Mathf.FloorToInt(x);
        float t = x - cell; t = t * t * (3 - 2 * t);
        return Mathf.Lerp(Hash(cell, 0, 0, seed), Hash(cell + 1, 0, 0, seed), t) * 2 - 1;
    }

    /// <summary>Smooth noise from -1 to 1 over the ground.</summary>
    public static float Ground(float x, float y, int seed) {
        int cx = Mathf.FloorToInt(x), cy = Mathf.FloorToInt(y);
        float tx = x - cx, ty = y - cy; tx = tx * tx * (3 - 2 * tx); ty = ty * ty * (3 - 2 * ty);
        float low = Mathf.Lerp(Hash(cx, cy, 0, seed), Hash(cx + 1, cy, 0, seed), tx);
        float high = Mathf.Lerp(Hash(cx, cy + 1, 0, seed), Hash(cx + 1, cy + 1, 0, seed), tx);
        return Mathf.Lerp(low, high, ty) * 2 - 1;
    }
}
