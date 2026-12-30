namespace ChopChopMeow;

/// <summary>The batch quantities and nutrition needed to register both fish recipes.</summary>
internal sealed record FishPreparationBalance(int RawPerBatch, int CookedPerCookingBatch,
    int CookedPerCanningBatch, int TinCansPerBatch, int CannedPerBatch, float CookedHunger, float CannedHunger);
