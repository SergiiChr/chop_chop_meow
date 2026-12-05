namespace ChopChopMeow;

/// <summary>Where someone is on a trip between the valley and Town.</summary>
public enum Passage {
    /// <summary>In the valley, on no trip.</summary>
    None,
    /// <summary>On the way to the ferry's landing, or waiting there for it.</summary>
    ToLanding,
    /// <summary>Going from the landing onto the ferry.</summary>
    Boarding,
    /// <summary>Aboard the ferry.</summary>
    Aboard,
    /// <summary>In Town, out of the valley.</summary>
    Town,
    /// <summary>Getting off the ferry onto the landing.</summary>
    GettingOff
}
