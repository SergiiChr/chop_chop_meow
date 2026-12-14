namespace ChopChopMeow;

/// <summary>A mine site's part of the Haul job: it brings the timber, iron and stone its frame still lacks.</summary>
internal sealed class MineHaul : PlaceHaul {
    public MineHaul(World world) : base(world) { }

    public override void Carries(Worker w, Thing mine, ref Carry best) {
        if (mine.MineStage == MineStage.Open) {
            int room = world.Mines.Need(mine, MineSupports.Timber);
            if (room > 0 && world.SourceFor(MineSupports.Timber, w.Pos, mine.Id) is Thing stock)
                Offer(ref best, Bring(mine, stock, MineSupports.Timber, room, mine.Inventory[MineSupports.Timber], room + mine.Inventory[MineSupports.Timber]));
            return;
        }
        if (mine.MineStage != MineStage.Marked) return;
        foreach (var (item, wanted) in world.Data.Mine.Materials) {
            int need = world.Mines.Need(mine, item);
            if (need > 0 && world.SourceFor(item, w.Pos, mine.Id) is Thing source) Offer(ref best, Bring(mine, source, item, need, wanted - need, wanted));
        }
    }

    public override string Wait(Thing mine) => mine.MineStage == MineStage.Marked ? world.Mines.Wants(mine) : base.Wait(mine);
}
