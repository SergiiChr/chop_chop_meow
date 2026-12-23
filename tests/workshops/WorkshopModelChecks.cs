using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

/// <summary>The Workshop's structural model stays within the building budget with a full receiving shelf.</summary>
internal static class WorkshopModelChecks {
    internal static void Builders(GameData data) {
        using var registration = WorkshopSteps.RegisterReviewProject(data);
        var project = data.WorkshopProjects[WorkshopSteps.Project];
        foreach (var skin in new[] { ActorSkin.Player, ActorSkin.Worker }) {
            var rig = new ActorRig(skin);
            try {
                for (int slot = 0; slot <= Workshops.ShelfSlots; slot++) {
                    bool checkout = slot == Workshops.ShelfSlots;
                    var work = new WorkshopWork { Step = checkout ? 2 : 0, ComponentSlot = checkout ? null : slot };
                    var previous = WorkshopSite.WorkStand;
                    for (int frame = 0; frame <= 360; frame++) {
                        work.Progress = frame / 360f;
                        var motion = WorkshopWorkView.At(work, project);
                        motion.Apply(rig);
                        var stand = new Vector2(motion.Root.Origin.X, motion.Root.Origin.Z);
                        Require(stand.DistanceTo(previous) < .06f, $"the builder should walk without jumping at frame {frame}");
                        previous = stand;
                        float gap = Mathf.Max((motion.Root * rig.Fist(true)).DistanceTo(motion.Left), (motion.Root * rig.Fist(false)).DistanceTo(motion.Right));
                        Require(gap < .023f, $"{skin} should reach both grips at frame {frame}, slot {slot}, gap {gap:F3}");
                        if (checkout && frame == 270)
                            Require(Mathf.Abs(motion.Left.Z - Workshops.AssemblyOffset(work, project).Y + 2.4f) < .01f, "the builder should push the rear brace");
                        if (!checkout && frame == 180)
                            Require(motion.Piece.Origin.DistanceTo((motion.Left + motion.Right) * .5f) < .1f, "both hands should carry the part");
                        if (!checkout && frame == 304)
                            Require(Mathf.Abs((motion.Root * rig.Holds(ActorRig.HammerFace)).Y - .43f) < .01f, "the hammer should meet the part");
                    }
                }
            } finally { rig.Root.Free(); }
        }
    }

    internal static void Check(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        foreach (string item in new[] { "steel_sheet", "steel_parts", "planks", "iron_bar", "wood_parts" })
            WorkshopSteps.Deliver(world, workshop, item, 1);
        var prop = (WorkshopProp)WorldModels.Build(workshop);
        try {
            prop.Sync(workshop, world.Workshops, live: true);
            Require(ModelSteps.Triangles(prop.Root) <= 2500, "the stocked Workshop should stay within the building triangle ceiling");
        } finally { prop.Root.Free(); }
    }
}
