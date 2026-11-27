namespace ChopChopMeow;

/// <summary>Metres along and across a passage, with a junction when standing outside the passage's own floor strip.</summary>
public readonly record struct CaveLocation(int Passage, float Metres, float Lateral = 0, int? Junction = null);
