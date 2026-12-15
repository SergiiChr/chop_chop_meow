using Godot;

namespace ChopChopMeow;

/// <summary>Where a player on hands and knees has their boot or fist as they kick or punch at a den's guard.</summary>
internal static class CrawlBlows {
    /// <summary>
    /// The heel of a boot kicked back by a player on hands and knees, <paramref name="kick"/> of the way out, from their
    /// place on the floor: to their left, up and ahead, in metres.
    /// </summary>
    internal static Vector3 Boot(float kick) => new(.118f, .11f + .11f * kick, -.30f - .38f * kick);

    /// <summary>The fist a player on hands and knees drives at a wolf in front, <paramref name="punch"/> of the way out: the left one when it holds a light, else the right.</summary>
    internal static Vector3 Fist(float punch, bool left) => new(left ? .09f : -.09f, .29f, .56f + .46f * punch);
}
