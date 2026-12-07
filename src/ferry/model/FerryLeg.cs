namespace ChopChopMeow;

/// <summary>What a ferry is doing.</summary>
public enum FerryLeg {
    /// <summary>Out of view, at Town or on the way there and back.</summary>
    Away,
    /// <summary>Sailing in to its landing.</summary>
    Inbound,
    /// <summary>At its landing with the ramp down.</summary>
    Landed,
    /// <summary>Sailing off out of view.</summary>
    Outbound
}
