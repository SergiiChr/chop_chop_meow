using Godot;

namespace ChopChopMeow;

/// <summary>A place on a tunnel's floor: which tunnel, how far along it, the floor height and the ceiling over it.</summary>
internal readonly record struct CaveSpot(int Tunnel, float Metres, float Floor, float Ceiling, Vector2 Ahead) {
    public CaveStance Stance => CaveTunnel.StanceUnder(Ceiling);
}
