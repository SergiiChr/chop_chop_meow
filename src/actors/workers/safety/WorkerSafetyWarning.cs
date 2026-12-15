namespace ChopChopMeow;

/// <summary>What can go wrong at a station, and what a Skilled operator prevents, each written as a sentence.</summary>
internal readonly record struct WorkerSafetyWarning(string Risk, string SkilledPrevents);
