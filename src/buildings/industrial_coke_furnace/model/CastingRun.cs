namespace ChopChopMeow;

public enum CastingPhase { Refilling, Melting, Molten, Pouring, Defective, Remelting, Heating, Cooling }

internal enum CastingAction { None, Refill, Pour, Remelt, Stop }

internal enum CastingOutcome { Sound, Defective, Spill }

/// <summary>Bars counts the remaining refill or the steel trapped in a defective casting.
/// StopAt is the point where the operator closes the tap. Zero means the player is still holding it open.</summary>
public readonly record struct CastingRun(CastingPhase Phase, int OperatorId = 0, bool Worker = false, int Bars = 0, float StopAt = 0);
