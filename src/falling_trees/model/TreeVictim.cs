namespace ChopChopMeow;

/// <summary>Everyone a falling tree can strike. The last four are in the order of <see cref="StruckAnimalKind"/>.</summary>
public enum TreeVictimKind { Player, Worker, Courier, Wolf, ValleyDeer, Boar, Rat, Owl, Firebug, BadlandsDeer }

/// <summary>Someone a falling tree has struck.</summary>
/// <param name="Id">Their id, the burrow of a rat, or the place of a Badlands animal in <see cref="BadlandsWildlife"/>.</param>
public readonly record struct TreeVictim(TreeVictimKind Kind, int Id) {
    internal static TreeVictim Of(StruckAnimalKind kind, int animal) => new(TreeVictimKind.Rat + (int)kind, animal);
}
