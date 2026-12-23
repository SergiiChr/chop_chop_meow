using System.Linq;
using ChopChopMeow;
using Godot;
using static Checks;
using static WorldSteps;

/// <summary>The Workshop's structural model stays within the building budget with a full receiving shelf.</summary>
internal static class WorkshopModelChecks {
    internal static void Builders(GameData data) {
        using var registration = WorkshopSteps.RegisterReviewProject(data);
        CheckGrips(data.WorkshopProjects[WorkshopSteps.Project], WorkshopSite.WorkStand, 2.4f);
        CheckGrips(WorkshopReview.Cart, new(-.71f, 0), .48f);
    }

    private static void CheckGrips(WorkshopProject project, Vector2 start, float rear) {
        foreach (var skin in new[] { ActorSkin.Player, ActorSkin.Worker }) {
            var rig = new ActorRig(skin);
            try {
                for (int slot = 0; slot <= Workshops.ShelfSlots; slot++) {
                    bool checkout = slot == Workshops.ShelfSlots;
                    var work = new WorkshopWork { Step = checkout ? 2 : 0, ComponentSlot = checkout ? null : slot };
                    var previous = start;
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
                            Require(Mathf.Abs(motion.Left.Z - Workshops.AssemblyOffset(work, project).Y + rear) < .01f, "the builder should push the rear brace");
                        if (!checkout && frame == 180)
                            Require(motion.Piece.Origin.DistanceTo((motion.Left + motion.Right) * .5f) < .1f, "both hands should carry the part");
                    }
                }
                for (int step = 0; step < project.Steps.Length; step++) CheckBlows(rig, project, step);
            } finally { rig.Root.Free(); }
        }
    }

    private static void CheckBlows(ActorRig rig, WorkshopProject project, int step) {
        var work = new WorkshopWork { Step = step, ComponentSlot = 0 };
        using var piece = ItemShape.Piece(project.Steps[step].Component!);
        using var steel = piece.GenerateTriangleMesh();
        int blows = 0;
        bool raised = false;
        float lastHeight = 0, priorHeight = 0;
        for (int frame = 262; frame < 350; frame++) {
            work.Progress = frame / 360f;
            var motion = WorkshopWorkView.At(work, project);
            if (motion.Hammer is not Basis aim) continue;
            motion.Apply(rig);
            var face = motion.Root * rig.Holds(ActorRig.HammerFace);
            var fist = motion.Root * rig.Fist(false);
            Require(fist.DistanceTo(motion.Right) < .023f, $"the hammer grip should stay in reach on step {step} at frame {frame}");
            Require(face.DistanceTo(motion.Left) > .15f, "the hammer should clear the bracing hand");
            if (face.Y > fist.Y + .15f) raised = true;
            var local = motion.Piece.AffineInverse() * face;
            using var hit = steel.IntersectSegment(local + Vector3.Up, local + Vector3.Down);
            if (hit.TryGetValue("position", out var surface)) {
                float gap = local.Y - surface.AsVector3().Y;
                Require(gap >= -.01f, "the hammer should stop on the top surface of the steel");
                if (raised && gap < .012f) {
                    Require(aim.Z.Y > .99f, "the flat face should point down at impact");
                    // Contact can fall between samples, so include the last full frame of the downswing.
                    Require(priorHeight - face.Y > .1f, $"the hammer should strike at speed on frame {frame}, last two frames fell {priorHeight - face.Y:F3} m");
                    blows++;
                    raised = false;
                }
            }
            priorHeight = lastHeight;
            lastHeight = face.Y;
        }
        Require(blows == 2, $"the builder should lift the head above the fist and strike twice on step {step}, saw {blows} blows");
    }

    internal static void Check(GameData data) {
        var world = EmptyWorld(data);
        var workshop = WorkshopSteps.BuildWorkshop(world);
        foreach (string item in new[] { "steel_sheet", "steel_parts", "planks", "iron_bar", "wood_parts" })
            WorkshopSteps.Deliver(world, workshop, item, 1);
        var prop = (WorkshopProp)WorldModels.Build(workshop);
        try {
            // Measure both ends of the track at the height where the mine cart's wheels touch.
            var tops = ModelSteps.AllMeshes(prop.Body).Where(m => m.Mesh != null)
                .SelectMany(m => m.Mesh.GetFaces().Select(v => m.Transform * v))
                .Where(v => Mathf.IsEqualApprox(v.Y, .052f) && Mathf.Abs(v.X) < 1.5f).ToArray();
            foreach (float end in new[] { -3.96f, 4.25f }) {
                var edges = tops.Where(v => Mathf.IsEqualApprox(v.Z, end)).Select(v => Mathf.RoundToInt(v.X * 1000)).Distinct().Order();
                Require(edges.SequenceEqual([-305, -255, 255, 305]), "the mine cart needs 5 cm rails centered 56 cm apart through the whole bay");
            }
            prop.Sync(workshop, world.Workshops, live: true);
            Require(ModelSteps.Triangles(prop.Root) <= 2500, "the stocked Workshop should stay within the building triangle ceiling");
            var cart = new MineCartShape(prop.AssemblyMount);
            var mount = WorkshopWorkView.Mount(new WorkshopWork(), WorkshopReview.Cart);
            var feet = ModelSteps.AllMeshes(cart.Chassis).Select(mesh => {
                var pose = mesh.Transform;
                for (var node = mesh.GetParent<Node3D>(); node != cart.Root; node = node.GetParent<Node3D>()) pose = node.Transform * pose;
                return pose * mesh.Mesh.GetAabb();
            }).ToArray();
            foreach (float x in new[] { -.28f, .28f })
                foreach (float z in new[] { -.28f, .28f })
                    Require(feet.Any(box => Mathf.IsEqualApprox(box.Position.Y + mount.Y, .052f)
                        && box.Position.X < x && box.End.X > x && Mathf.IsEqualApprox(box.GetCenter().Z, z)), "each mine cart wheel should sit on its rail");
        } finally { prop.Root.Free(); }
    }
}
