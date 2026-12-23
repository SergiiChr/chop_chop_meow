namespace ChopChopMeow;

/// <summary>Schedules paid recovery in Town using the health missing at the end of a worker's day.</summary>
internal sealed class MedicalLeave(World world) {
    private const int HealthPerDay = 10;
    private const int MaxDays = (int)Worker.FullHealth / HealthPerDay - 1;

    /// <summary>Schedules leave after the evening trip to Town. The following day is the first full day off.</summary>
    internal void AtDusk(int day) {
        foreach (var worker in world.Workers) {
            if (worker.OnMedicalLeave) continue;
            int days = (int)(worker.HealthLost / HealthPerDay);
            if (days > 0) worker.MedicalLeaveReturnDay = day + days + 1;
        }
    }

    /// <summary>Starts or ends recovery before the ferry brings the crew back for the day.</summary>
    internal void AtDawn(int day) {
        foreach (var worker in world.Workers) {
            if (worker.OnMedicalLeave) {
                // A late or cut-off ferry trip leaves one fewer full day in Town before the expected return.
                if (worker.Passage != Passage.Town) worker.MedicalLeaveReturnDay++;
                else if (worker.MedicalLeaveReturnDay <= day) Finish(worker);
                continue;
            }
            // An injury after the shift still counts. If they are still travelling, today cannot be a full day in Town.
            int days = (int)(worker.HealthLost / HealthPerDay);
            if (days > 0) worker.MedicalLeaveReturnDay = day + days + (worker.Passage == Passage.Town ? 0 : 1);
            else worker.HealthLost = 0;
        }
    }

    private static void Finish(Worker worker) {
        worker.MedicalLeaveReturnDay = 0;
        worker.HealthLost = 0;
    }

    internal static bool Valid(Worker worker, int day) => worker.MedicalLeaveReturnDay == 0 ||
        worker.HealthLost >= HealthPerDay && worker.MedicalLeaveReturnDay > day && worker.MedicalLeaveReturnDay - day <= MaxDays + 1;
}
