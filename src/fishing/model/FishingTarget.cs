namespace ChopChopMeow;

/// <summary>Reachable water and how the player reaches it. An empty school means a cast here gets no bite.</summary>
public readonly record struct FishingTarget(FishingWater Water, FishingAccess Access, FishSchool? School);
