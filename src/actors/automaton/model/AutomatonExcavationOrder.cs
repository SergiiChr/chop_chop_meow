namespace ChopChopMeow;

internal enum ExcavationStage { Approach, Advance, Working, WaitingForOutput }

internal sealed record AutomatonExcavationOrder(int Mine) {
    public ExcavationStage Stage { get; set; }
}
