namespace ChopChopMeow;

/// <summary>A person on the loading steps and how far they have got through tipping Coal into the hatch.</summary>
/// <param name="OperatorId">The current worker or peer ID. Zero means the saved player is away.</param>
/// <param name="Worker">Whether a worker is loading.</param>
/// <param name="Progress">The fraction of the loading motion completed.</param>
public readonly record struct CokeOvenLoading(int OperatorId, bool Worker, float Progress);
