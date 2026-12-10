namespace ChopChopMeow;

/// <summary>The step a player's run is in when the keys change what it does.</summary>
public enum MoveStep : byte {
    /// <summary>Standing, or running at full pace.</summary>
    None,
    /// <summary>Building up pace from a stand or after turning round.</summary>
    Start,
    /// <summary>Braking to a stand with the keys let go.</summary>
    Halt,
    /// <summary>Braking to turn round where they stand, for a key about the opposite way.</summary>
    Brake
}
