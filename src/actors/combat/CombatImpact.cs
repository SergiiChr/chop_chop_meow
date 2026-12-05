using Godot;

namespace ChopChopMeow;

internal enum CombatantKind : byte { Player, Worker, Wolf, DenWolf }

/// <summary>The contact of a damaging blow, at its world height and pointing away from the attacker.</summary>
internal readonly record struct CombatImpact(CombatantKind Kind, int Id, Vector2 At, float Height, float? CaveFloor,
    Vector2 Direction, float Damage, bool Fatal);
