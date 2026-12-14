namespace ChopChopMeow;

public enum CastingPhase { Refilling, Melting, Molten, Pouring, Defective, Remelting }

internal enum CastingAction { None, Refill, Pour, Remelt }

internal enum CastingOutcome { Sound, Defective, Spill }

/// <summary>The stage of the charge, with a saved operator during hands-on work.</summary>
public readonly record struct CastingRun(CastingPhase Phase, int OperatorId = 0, bool Worker = false);
