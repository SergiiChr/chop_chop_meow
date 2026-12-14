namespace ChopChopMeow;

internal enum WorkerSafetyReaction {
    Recoil,
    Blood,
    Lost
}

/// <summary>Damage to someone caught in an incident, with the visible reaction the machine calls for.</summary>
internal readonly record struct WorkerSafetyInjury(Worker Worker, float Damage,
    WorkerSafetyReaction Reaction = WorkerSafetyReaction.Recoil, Wound Wound = Wound.None) {
    /// <summary>A worker dies where a body and carried items cannot be recovered, such as inside a machine.</summary>
    internal static WorkerSafetyInjury Lost(Worker worker) => new(worker, Worker.FullHealth, WorkerSafetyReaction.Lost);
}
