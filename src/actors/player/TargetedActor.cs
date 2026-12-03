namespace ChopChopMeow;

/// <summary>The particular actor the player clicked to enter targeted mode.</summary>
internal abstract record TargetedActor {
    internal sealed record SurfaceWolf(Wolf Wolf) : TargetedActor;
    internal sealed record DenWolf(int Den) : TargetedActor;
    internal sealed record OtherPlayer(PlayerState Player) : TargetedActor;
}
