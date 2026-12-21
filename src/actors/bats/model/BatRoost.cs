namespace ChopChopMeow;

/// <summary>A cave chamber and the habitat of its bats. <paramref name="Exit"/> is the cave mouth they use.</summary>
internal readonly record struct BatRoost(int Habitat, int Chamber, int Exit);
