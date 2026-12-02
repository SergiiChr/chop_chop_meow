using System;
using System.Collections.Generic;
using ChopChopMeow;
using Godot;
using static SetupSteps;
using static WorldSteps;

/// <summary>Steps that send wolves over ledges.</summary>
internal static class WolfJumpSteps {
    /// <summary>
    /// Ticks a night with only <paramref name="wolf"/> until <paramref name="done"/> holds or the time runs out, and gives each
    /// jump the wolf starts, in order, and the furthest it went along the ledge.
    /// </summary>
    internal static (List<WolfJumpKind> Jumps, float Along) RunWolf(World world, Wolf wolf, Vector2 edge, float seconds,
        Func<bool> done) {
        var jumps = new List<WolfJumpKind>();
        WolfJump? last = null;
        float along = 0;
        for (float t = 0; t < seconds && !done(); t += .05f) {
            Nourished(world); world.Tick(.05f);
            RemoveWolves(world, w => w != wolf);
            if (wolf.Jump is WolfJump jump && jump != last) jumps.Add(jump.Kind);
            last = wolf.Jump;
            along = Math.Max(along, wolf.Pos.Y - edge.Y);
        }
        return (jumps, along);
    }
}
