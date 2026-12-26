using Godot;

namespace ChopChopMeow;

internal enum CombatantKind : byte { Player, Worker, Wolf, Boar, Deer }

/// <summary>
/// The contact of a damaging blow, at its world height and pointing away from the attacker, with the wound a fatal
/// shot from close by left.
/// </summary>
internal readonly record struct CombatImpact(CombatantKind Kind, int Id, Vector2 At, float Height, float? CaveFloor,
    Vector2 Direction, float Damage, bool Fatal, Wound Wound = Wound.None, bool BoarCharge = false, bool Blood = true);
