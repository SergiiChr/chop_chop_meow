namespace ChopChopMeow;

/// <summary>Someone who takes the ferry between the valley and Town: a worker, or a trade cart with its courier.</summary>
public interface ITraveller : IWalker {
    Passage Passage { get; set; }
    /// <summary>The ferry chosen, named by where it lands: a Pier's id or <see cref="Ferries.Shore"/>; zero when none is chosen.</summary>
    int Ferry { get; set; }
    /// <summary>The place taken aboard: a worker's spot on deck or seat in the cabin, a cart's place in its lane.</summary>
    int Spot { get; set; }
    /// <summary>The next point of <see cref="FerryWay"/> to reach on the way on or off the ferry.</summary>
    int PassageStep { get; set; }
    /// <summary>On the way to the landing with no way there.</summary>
    bool Stuck { get; }
    /// <summary>Whether they are headed for Town rather than for the valley, by day or from dusk on.</summary>
    bool TownBound(bool night);
    /// <summary>Their ferry has reached Town: returns whether they get off there rather than ride straight back.</summary>
    bool ArriveInTown(bool night);
}
