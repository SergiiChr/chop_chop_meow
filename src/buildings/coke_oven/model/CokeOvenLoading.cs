namespace ChopChopMeow;

/// <summary>A person on the loading steps and how far they have got through tipping Coal into the hatch.</summary>
public readonly record struct CokeOvenLoading(int OperatorId, bool Worker, float Progress);
