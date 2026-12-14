using Godot;

namespace ChopChopMeow;

/// <summary>The Steam engine and the cast parts that fit on its base.</summary>
internal static class SteamEngines {
    internal const string Item = "steam_engine", Cylinder = "steam_cylinder", Flywheel = "steam_flywheel";
    internal static readonly Vector3 CylinderAt = new(0, .34f, -.30f), FlywheelAt = new(.22f, .14f, .29f);
}
