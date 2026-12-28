namespace ChopChopMeow;

/// <summary>A mounted Log and its unfinished cut. Positive operator IDs name players and negative IDs name workers.</summary>
public readonly record struct SawingState(int LogWood, int Planks, float Seconds, int First, int Second, bool Cutting) {
    internal int Operator(int end) => end == 0 ? First : Second;
    internal int End(int id) => First == id ? 0 : Second == id ? 1 : -1;
    internal SawingState At(int end, int id) => end == 0 ? this with { First = id } : this with { Second = id };
}
