using System;
using Godot;

namespace ChopChopMeow;

/// <summary>The straight bed between the valley's narrow inland cliff and the settlement tunnel's Badlands portal.</summary>
public static class TunnelTerrain {
    public static readonly Vector2 ValleyEnd = new(26, 9.8f), BadlandsEnd = BadlandsTerrain.Origin;
    public static readonly float Length = ValleyEnd.DistanceTo(BadlandsEnd);
    public static readonly Vector2 Inward = (BadlandsEnd - ValleyEnd) / Length;
    public static readonly Vector2 Side = new(-Inward.Y, Inward.X);

    /// <summary>Half the clear width between the walls before and after widening.</summary>
    public const float NarrowHalfWidth = 1.18f, WideHalfWidth = 2.04f;
    /// <summary>The right wall where charges sit, near the face of the unlined rock.</summary>
    public const float ChargeSide = 1.11f, ChargeHeight = 1.03f;
    internal const float NarrowCeiling = 2.32f, WideCeiling = 3.45f;
    internal const float ValleyApron = 4, BadlandsApron = 3.6f, WallClearance = .22f;
    internal const float Floor = 0;
    internal const float PortalInset = 1.35f;

    /// <summary>Point on the tunnel bed, in metres from the valley portal and to its right looking into it.</summary>
    public static Vector2 At(float distance, float side = 0) => ValleyEnd + Inward * distance + Side * side;

    public static float Along(Vector2 at) => (at - ValleyEnd).Dot(Inward);
    public static float Across(Vector2 at) => (at - ValleyEnd).Dot(Side);

    internal static bool OnBed(Vector2 at, float width) => width > 0 && Math.Abs(Across(at)) < width;
    /// <summary>Leaves the mouth and the space between its wing walls clear of scattered trees and boulders.</summary>
    internal static bool InApproach(Vector2 at) => Along(at) is > -6 and < 2 && Math.Abs(Across(at)) < 3.1f;
}
