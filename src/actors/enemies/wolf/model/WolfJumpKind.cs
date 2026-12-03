namespace ChopChopMeow;

/// <summary>How a wolf gets over a ledge.</summary>
public enum WolfJumpKind {
    /// <summary>Springs up and puts its forepaws on the top, the hind legs scrambling after.</summary>
    Up,
    /// <summary>A ledge above a person's pull-up: it takes a running jump and pushes up the wall with all four paws.</summary>
    WallUp,
    /// <summary>Leaps off and lands forepaws first.</summary>
    Down,
    /// <summary>Kicks off a wall too tall for it, falls back and hops away from it.</summary>
    FallsShort
}
