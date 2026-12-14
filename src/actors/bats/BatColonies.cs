using System;

namespace ChopChopMeow;

/// <summary>Each habitat's bat population follows the size of its standing forest over successive nights.</summary>
public sealed class BatColonies(World world) {
    private const float Travel = .024f, Stagger = .014f;

    /// <summary>The number of bats that the habitat's roosts share, after the last dawn.</summary>
    public int Population(int habitat) => world.S.BatPopulations?[habitat] ?? BatHabitats.Regions[habitat].Minimum;

    internal int RoostPopulation(int index) => Share(index, Population(ValleyCaves.BatRoosts[index].Habitat));

    internal static int RoostCapacity(int index) => Share(index, BatHabitats.Regions[ValleyCaves.BatRoosts[index].Habitat].Maximum);

    private static int Share(int index, int population) {
        var roosts = ValleyCaves.BatRoosts;
        int habitat = roosts[index].Habitat, roostCount = 0, share = 0;
        for (int i = 0; i < roosts.Length; i++) {
            if (roosts[i].Habitat != habitat) continue;
            roostCount++;
            if (i < index) share++;
        }
        return (population + roostCount - share - 1) / roostCount;
    }

    internal BatActivity Activity(int roost, int bat, float time) => Flight(roost, bat, world.DayPhaseAt(time)).Activity;

    /// <summary>Where the bat is in its daily cycle. Travel progress runs from the roost to the outside.</summary>
    internal (BatActivity Activity, float Progress) Flight(int roost, int bat, float phase) {
        float delay = Stagger * Thing.Variation(bat + 1, 89 + roost);
        float leaves = world.Data.DuskStarts + delay, returns = 1 - Travel - delay;
        if (phase < leaves) return (BatActivity.Roosting, 0);
        if (phase < leaves + Travel) return (BatActivity.Leaving, (phase - leaves) / Travel);
        if (phase < returns) return (BatActivity.Foraging, (phase - leaves - Travel) / (returns - leaves - Travel));
        if (phase < returns + Travel) return (BatActivity.Returning, 1 - (phase - returns) / Travel);
        return (BatActivity.Roosting, 0);
    }

    internal void Initialize() {
        var habitats = BatHabitats.Regions;
        int[] saved = world.S.BatPopulations ?? [];
        if (saved.Length == habitats.Length) return;
        var populations = new int[habitats.Length];
        saved.CopyTo(populations, 0);
        for (int i = saved.Length; i < populations.Length; i++) populations[i] = Target(habitats[i]);
        world.S.BatPopulations = populations;
    }

    internal void AtDawn() {
        var habitats = BatHabitats.Regions;
        world.S.BatPopulations ??= new int[habitats.Length];
        for (int i = 0; i < habitats.Length; i++) {
            var habitat = habitats[i];
            int before = Math.Max(habitat.Minimum, world.S.BatPopulations[i]);
            world.S.BatPopulations[i] = Math.Clamp(Target(habitat), before - habitat.ChangePerNight, before + habitat.ChangePerNight);
        }
    }

    private int Target(BatHabitat habitat) {
        // A tree contributes in proportion to its age up to adulthood. Acorns and stumps contribute nothing.
        int growth = 0;
        foreach (var tree in world.ThingsOf(ThingKind.Tree))
            if (tree.CaveFloor == null && tree.Remaining > 0 && habitat.Contains(tree.Pos))
                growth += Math.Min(TreePlanting.DaysGrown(tree), TreePlanting.AdultDays);
        return Math.Min(habitat.Maximum, habitat.Minimum + growth / (habitat.TreesPerBat * TreePlanting.AdultDays));
    }

    internal static bool Valid(int[]? populations) {
        if (populations == null) return true;
        var habitats = BatHabitats.Regions;
        if (populations.Length > habitats.Length) return false;
        for (int i = 0; i < populations.Length; i++)
            if (populations[i] < habitats[i].Minimum || populations[i] > habitats[i].Maximum) return false;
        return true;
    }
}
