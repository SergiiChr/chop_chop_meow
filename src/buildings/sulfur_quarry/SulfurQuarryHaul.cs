namespace ChopChopMeow;

/// <summary>Haulers take Sulfur from the quarry output to a station or storage that accepts it.</summary>
internal sealed class SulfurQuarryHaul(World world) : PlaceHaul(world) {
    public override void Carries(Worker worker, Thing quarry, ref Carry best) {
        int free = quarry.Output!.Free(SulfurDeposit.Item);
        if (free > 0 && Taker(quarry, SulfurDeposit.Item, free, null) is (Thing store, int count))
            Offer(ref best, TakeOut(quarry, store, CarryBox.Output, SulfurDeposit.Item, count, SulfurQuarry.Full(quarry)));
    }

    public override string Wait(Thing quarry) => quarry.Output![SulfurDeposit.Item] > 0 ? "Sulfur needs accepting storage" : base.Wait(quarry);
}
