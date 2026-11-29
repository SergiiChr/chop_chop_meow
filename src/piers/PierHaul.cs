namespace ChopChopMeow;

/// <summary>Brings materials to the Pier under construction and to its dry dock after opening.</summary>
internal sealed class PierHaul : PlaceHaul {
    public PierHaul(World world) : base(world) { }
    public override void Carries(Worker w, Thing pier, ref Carry best) {
        if (world.Piers.Materials(pier) == null) return;
        var materials = pier.PierStage == PierStage.Prepared ? world.Data.PierMaterials : world.Data.BoatMaterials;
        foreach (var (item, amount) in materials) {
            int need = world.Piers.Need(pier, item);
            if (need > 0 && world.SourceFor(item, w.Pos, pier.Id) is Thing source)
                Offer(ref best, Bring(pier, source, item, need, amount - need, amount));
        }
    }

    public override string Wait(Thing pier) => world.Piers.Wants(pier);
}
