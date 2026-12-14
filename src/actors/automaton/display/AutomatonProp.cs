using Godot;

namespace ChopChopMeow;

internal sealed class AutomatonProp : Prop {
    private readonly AutomatonShape shape;
    private float flywheel;

    internal AutomatonProp() => shape = new AutomatonShape(Body);

    internal void Sync(Thing actor, float dt, bool live) {
        if (!live) return;
        Root.Rotation = new Vector3(0, -actor.Rotation, 0);
        if (actor.Automaton is { Move: not null } or { Service.Parking: AutomatonParking.Apron or AutomatonParking.Bay }) shape.TurnFlywheel(flywheel = (flywheel + dt * 9) % Mathf.Tau);
    }
}
