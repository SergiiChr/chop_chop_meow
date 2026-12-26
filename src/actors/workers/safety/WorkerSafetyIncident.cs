using Godot;

namespace ChopChopMeow;

/// <summary>
/// A one-off incident for every window. The station kind and cue pick its animation, and the operator ID is zero for manual operation.
/// The incident has its own position and text so it can arrive before the next world update, even when the operator is gone.
/// </summary>
internal readonly record struct WorkerSafetyIncident(ThingKind Kind, int StationId, Vector2 At, int OperatorId,
    string Cue, string Sound, string Message);
