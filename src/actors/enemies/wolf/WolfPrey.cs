using Godot;

namespace ChopChopMeow;

/// <summary>The person a pack is chasing this tick. Only a player can be on a doorstep or send movement reports.</summary>
internal readonly struct WolfPrey(World world, Worker? geologist = null) {
    internal bool Player => geologist == null;
    internal Vector2 Pos => geologist?.Pos ?? world.Player;
    internal Doorway Door => Player ? world.S.Actor.Door : Doorway.None;
    internal bool Tugged => Player && world.DoorTug.Tugged;
    internal Vector2 BitePosition => geologist?.Pos ?? world.BodyOf(world.S.Actor);
    internal Vector2 Approach => Tugged ? world.DoorTug.TuggedTo : BitePosition;
    internal float Speed => Player ? world.PlayerSpeed : world.GeologicalSurveys.RunSpeed;
    internal bool Mauled => Player ? world.S.Mauled : world.GeologicalSurveys.Visit.Escape?.PinYaw != null;
    internal bool Downed => Player ? world.Downed : Mauled || geologist!.Health <= 0;
    internal bool Vulnerable => Player ? world.S.Health <= World.TakedownHealth : geologist!.Health < World.TakedownHealth;

    internal void Place() {
        if (Player) world.PlaceBiteTarget?.Invoke(world.S.Actor);
    }

    internal bool WithinReach(Wolf wolf) => geologist == null ? world.Footing.WolfReaches(wolf, world.S.Actor)
        : world.Footing.WolfReaches(wolf, world.Footing.Of(geologist), Swings.TopOf(geologist));

    internal void Hurt(Vector2 from, Vector2 contact, float damage, float height, bool show = true) {
        if (geologist == null) world.HurtByWolf(from, contact, damage, height, show: show);
        else world.DamageWorker(geologist, damage, from, true, Wound.None, height, show);
    }
}
