using Godot;

namespace ChopChopMeow;

/// <summary>While away from fieldwork the geologist is running, walking home or pinned facing a wolf.</summary>
public readonly record struct GeologistEscape(bool Running, float? PinYaw = null, float DownedFor = 0) {
    internal Vector2 Toward => Vector2.FromAngle(PinYaw.GetValueOrDefault());
}
