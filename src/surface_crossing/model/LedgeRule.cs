namespace ChopChopMeow;

/// <summary>Which ledges a walker's route may cross.</summary>
internal enum LedgeRule {
    /// <summary>Ledges a wolf can jump up or leap down, with room to land.</summary>
    Wolf,
    /// <summary>Ledges a person can step, climb or drop across.</summary>
    Person,
    /// <summary>Only ledges a person can cross without a hand, for one carrying a barrel in both arms.</summary>
    HandsFull
}
