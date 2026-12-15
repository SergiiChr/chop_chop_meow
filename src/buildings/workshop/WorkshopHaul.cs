namespace ChopChopMeow;

/// <summary>Brings missing components to the receiving shelf for the next step in the bay.</summary>
internal sealed class WorkshopHaul(World world) : PlaceHaul(world) {
    public override void Carries(Worker worker, Thing workshop, ref Carry best) {
        if (workshop.WorkshopWork is not { Progress: 0 } || world.Workshops.Step(workshop) is not { } step) return;
        foreach (var (item, amount) in step.Materials) {
            int needed = world.Workshops.IntakeRoom(workshop, item);
            if (needed > 0 && world.SourceFor(item, worker.Pos, workshop.Id) is Thing source)
                Offer(ref best, Bring(workshop, source, item, needed, workshop.Inventory[item], amount));
        }
    }

    public override string Wait(Thing workshop) => workshop.WorkshopWork == null ? "Waiting for an assembly" : "Waiting for the next load";
}
