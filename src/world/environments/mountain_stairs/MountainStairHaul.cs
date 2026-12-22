namespace ChopChopMeow;

/// <summary>Brings the materials the trimmed stair segment still needs from output-enabled storage.</summary>
internal sealed class MountainStairHaul(World simulation) : PlaceHaul(simulation) {
    public override void Carries(Worker worker, Thing site, ref Carry best) {
        if (site.MountainStairStage != MountainStairStage.Carved) return;
        foreach (var (item, amount) in world.Data.MountainStairMaterials) {
            int need = world.MountainStairs.Need(site, item);
            if (need > 0 && world.SourceFor(item, worker.Pos, site.Id) is Thing source)
                Offer(ref best, Bring(site, source, item, need, amount - need, amount));
        }
    }

    public override string Wait(Thing site) => site.MountainStairStage switch {
        MountainStairStage.Marked => "Waiting for the rock to be trimmed",
        MountainStairStage.Carved => "Waiting for stair materials in output-enabled storage",
        _ => "The stairs need no more deliveries"
    };
}
