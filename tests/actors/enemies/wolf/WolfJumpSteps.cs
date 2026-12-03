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

    /// <summary>
    /// How far above the ground under it the lowest sole gets during <paramref name="jump"/>, counting the ledge's top as
    /// reaching <paramref name="face"/> metres out from its face, which paw that is and when, as a share of the jump.
    /// </summary>
    internal static (float Gap, int Leg, float At) ClosestPaw(WolfJump jump, float face) {
        var model = new WolfModel();
        (float Gap, int Leg, float At) closest = (float.MaxValue, 0, 0);
        for (float t = 0; t <= 1; t += .002f) {
            WolfJumpPoses.Show(model, jump, t, 1);
            float ground = jump.HeightAt(t), wall = (jump.Edge - jump.At(t)).Dot(jump.Forward);
            for (int leg = 0; leg < 4; leg++)
                for (int point = 0; point < WolfModel.SolePoints; point++) {
                    var paw = model.SolePoint(leg, point);
                    float under = paw.Z > wall - face == jump.ToHeight > jump.FromHeight ? Math.Max(jump.FromHeight, jump.ToHeight)
                        : Math.Min(jump.FromHeight, jump.ToHeight);
                    float gap = ground + paw.Y - under;
                    if (gap < closest.Gap) closest = (gap, leg, t);
                }
        }
        model.Root.Free();
        return closest;
    }
}
