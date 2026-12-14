using Godot;

namespace ChopChopMeow;

/// <summary>Sets up a logged or forested cave visit and runs its dawn ticks before the camera starts.</summary>
internal static class BatReview {
    public static Thing? Prepare(World world) {
        int nights = (int)Launch.Number("--bat-nights", 0);
        bool logged = Launch.Has("--bat-logged");
        if (nights <= 0 && !logged) return null;
        var habitat = BatHabitats.Regions[BatHabitats.Valley];
        if (logged) world.S.Things.RemoveAll(tree => tree.Kind == ThingKind.Tree && habitat.Contains(tree.Pos));
        string condition = logged ? "logged" : "forested";
        GD.Print($"Bat habitat {condition}, before the first night: {world.Bats.Population(BatHabitats.Valley)} bats");
        Thing? newest = null;
        for (int night = 1; night <= nights; night++) {
            int nextId = world.S.NextId;
            world.S.Time = world.Day * world.Data.DaySeconds - .25f;
            world.Tick(.5f, sleeping: true);
            int count = 0, amount = 0;
            newest = null;
            foreach (var deposit in world.ThingsOf(ThingKind.Saltpeter)) {
                if (deposit.Id < nextId) continue;
                count++;
                amount += deposit.Remaining;
                newest = deposit;
            }
            GD.Print($"Bat habitat {condition}, night {night}: {world.Bats.Population(BatHabitats.Valley)} bats, {count} new deposits, {amount} saltpeter");
        }
        return newest;
    }
}
