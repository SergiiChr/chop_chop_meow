using System;
using ChopChopMeow;
using static Checks;

public static class CaveRemainsModelChecks {
    public static void Run() {
        Test(CheckCaveRemainsHaveDistinctFloorLevelSilhouettes);
        Test(CheckTheThinLooseBonesStillCrossInLayers);
    }

    private static void CheckCaveRemainsHaveDistinctFloorLevelSilhouettes() {
        foreach (var remains in Enum.GetValues<CaveRemains>()) {
            var prop = WorldModels.BuildCaveRemains(remains);
            try {
                Require(ModelSteps.Triangles(prop) is > 0 and <= 3000, $"the {remains} should show within the prop triangle budget");
                var mesh = ModelSteps.AllMeshes(prop)[0].Mesh;
                var bounds = mesh.GetAabb();
                Require(bounds.Position.Y is >= -.005f and <= .015f, $"the {remains} should rest on the floor without sinking");
                Require(remains switch {
                    CaveRemains.Skeleton => bounds.Size.Z is > 1.35f and < 1.9f,
                    CaveRemains.Bones => bounds.Size.X is > .4f and < .9f && bounds.Size.Y is > .075f and < .14f,
                    CaveRemains.CurledSkeleton => bounds.Size.Z is > .65f and < 1.05f
                        && bounds.Size.X is > .45f and < .85f && bounds.Size.Y is > .16f and < .35f,
                    _ => bounds.Size.X is > .13f and < .23f && bounds.Size.Y is > .12f and < .22f,
                }, $"the {remains} should have the proportions of the remains it shows, at world scale, got {bounds.Size}");
            } finally { prop.Free(); }
        }
    }
    private static void CheckTheThinLooseBonesStillCrossInLayers() {
        var prop = WorldModels.BuildCaveRemains(CaveRemains.Bones);
        try {
            var faces = ModelSteps.AllMeshes(prop)[0].Mesh.GetFaces();
            Require(CaveModelSteps.SurfacesAt(faces, new Godot.Vector2(.035f, .036f), down: true) >= 4,
                "the two bone shafts should occupy different heights where they overlap");
        } finally { prop.Free(); }
    }
}
