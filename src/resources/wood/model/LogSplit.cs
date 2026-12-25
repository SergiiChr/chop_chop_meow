namespace ChopChopMeow;

/// <summary>The axe stroke that spent a Log, with a player id or the negative of a worker id.</summary>
internal readonly record struct LogSplit(int Log, int Cutter, float At) {
    internal const float FreshFor = 1;
}
