namespace ChopChopMeow;

/// <summary>A straight passage joined to other passages only where they share one of its ends.</summary>
public readonly record struct CavePassage(int Start, int End, CaveHeight Height);
