namespace ChopChopMeow;

/// <summary>One operator drawing finished Coke through the bottom window. The output stays in the oven until the door closes.</summary>
/// <param name="OperatorId">The worker or peer at the window. Zero means the saved player is away.</param>
/// <param name="Worker">Whether a hauler is at the window.</param>
/// <param name="Progress">The fraction of the raking motion completed.</param>
/// <param name="Count">The amount requested from the finished stock.</param>
public readonly record struct CokeOvenRaking(int OperatorId, bool Worker, float Progress, int Count);
