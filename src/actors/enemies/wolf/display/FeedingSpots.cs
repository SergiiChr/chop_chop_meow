using Godot;

namespace ChopChopMeow;

/// <summary>Where a pinning wolf's forepaws stand on the chest of the player it holds down.</summary>
public static class FeedingSpots {
    /// <summary>
    /// Where a wolf's left and right forepaws stand on a player's chest, in the wolf's model as last placed: on the front of the
    /// chest either side of the breastbone, a paw's thickness off it.
    /// </summary>
    public static (Vector3 Left, Vector3 Right)? PawsOnChest(WolfModel model, ActorRig? rig) {
        if (rig == null) return null;
        var chest = rig.Torso.GlobalTransform;
        var toModel = model.Root.GlobalTransform.AffineInverse();
        return WolfModel.Uncrossed(toModel * (chest * ChestSpot), toModel * (chest * (ChestSpot with { X = -ChestSpot.X })));
    }

    /// <summary>Where on the trunk, from the hips, a forepaw on the chest stands: beside the breastbone, inside the player's forearms pushing at the jaw, out from the shirt by a paw.</summary>
    private static readonly Vector3 ChestSpot = new(.05f, .3f, .18f);
}
