namespace ChopChopMeow;

/// <summary>The Workshop reserved for service, the parking leg and the work already done.</summary>
internal sealed class AutomatonServiceOrder {
    public int Workshop { get; init; }
    public AutomatonParking Parking { get; set; }
    public float Progress { get; set; }
}

internal enum AutomatonParking { Apron, Bay, Parked }
