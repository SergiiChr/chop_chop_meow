namespace ChopChopMeow;

/// <summary>Reachable water and how the player reaches it. A target with no school is open water, where a cast gets no bite.</summary>
public readonly record struct FishingTarget(FishingWater Water, FishingAccess Access, FishSchool? School);
