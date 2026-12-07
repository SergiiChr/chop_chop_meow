namespace ChopChopMeow;

/// <summary>A worker's errand to Town for fresh prices.</summary>
public enum PriceErrand {
    None,
    /// <summary>On the way to Town.</summary>
    Going,
    /// <summary>Coming back with the prices.</summary>
    Returning
}
