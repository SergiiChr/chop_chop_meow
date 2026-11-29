namespace ChopChopMeow;

/// <summary>How far work on the Pier has reached.</summary>
// Previously saved sites can have either 0 or 1 while receiving materials.
public enum PierStage { Marked = 0, Prepared = 1, Supplied = 2, Open = 3 }
