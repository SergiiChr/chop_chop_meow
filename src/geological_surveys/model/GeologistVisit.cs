namespace ChopChopMeow;

/// <summary>The cabin offered for the next visit, the geologist and their lodging during the visit, and the most recent loss.</summary>
public readonly record struct GeologistVisit(int OfferedCabin, int Cabin, Worker? Geologist, int LastFailureDay, GeologistCamp? Camp = null, GeologistEscape? Escape = null) {
    internal const float TentHalfWidth = .9f, TentHalfLength = 1.15f, TentDoor = 1.65f;
}
