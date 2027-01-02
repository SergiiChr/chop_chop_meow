using System.Linq;
using Godot;
using static Checks;

namespace ChopChopMeow;

public static class SteelPipeModelChecks {
    public static void Run() {
        Test(CheckStraightAndTeeMeetWithAnOpenBore);
        Test(CheckClosedTeeSideHasNoPort);
        Test(CheckElbowHasOnlyTwoOpenArms);
        Test(CheckInsulationThickensThePipeAndLeavesTheEndsOpen);
        Test(CheckWrapMeetsAtStraightAndBranchJoints);
    }

    private static void CheckStraightAndTeeMeetWithAnOpenBore() {
        const int east = 1, south = 4, west = 16;
        var parent = new Node3D();
        try {
            var tee = SteelPipeShape.Build(parent, east | south | west, east);
            var straight = SteelPipeShape.Build(parent, east | west, west);
            var teeFaces = tee.Mesh.GetFaces();
            var straightFaces = straight.Mesh.GetFaces();
            var fromTee = teeFaces.Where(p => Mathf.IsEqualApprox(p.X, .5f)).Distinct().ToArray();
            var fromStraight = straightFaces.Where(p => Mathf.IsEqualApprox(p.X, -.5f))
                .Select(p => p + Vector3.Right).Distinct().ToArray();
            Require(fromTee.Length == 16 && fromStraight.Length == 16,
                "Both joined ends must have eight points on the bore and eight on the outer wall.");
            Require(fromTee.All(p => fromStraight.Any(q => q.DistanceSquaredTo(p) < 1e-10f)),
                "The straight and tee must meet at identical points, inside and out.");
            Require(!teeFaces.Chunk(3).Any(face => face.All(p => Mathf.IsEqualApprox(p.X, .5f)))
                && !straightFaces.Chunk(3).Any(face => face.All(p => Mathf.IsEqualApprox(p.X, -.5f))),
                "No face may close a joined end.");
        } finally { parent.Free(); }
    }

    private static void CheckInsulationThickensThePipeAndLeavesTheEndsOpen() {
        const int east = 1, south = 4, west = 16, north = 64;
        var parent = new Node3D();
        try {
            foreach (int ports in new[] { east | west, east | south, east | south | west, east | south | west | north }) {
                var bare = SteelPipeShape.Build(parent, ports, east);
                var wrapped = SteelPipeShape.Build(parent, ports, east, insulated: true);
                var bounds = wrapped.Mesh.GetAabb();
                Require(bounds.Size.Y > 2 * bare.Mesh.GetAabb().Size.Y, "Insulation must visibly thicken each pipe shape.");
                var pick = SteelPipeShape.ArmBounds(Vector2I.Right, east, east, insulated: true);
                Require(Mathf.IsEqualApprox(pick.End.Y, bounds.End.Y), "The top of the wrapped pipe must be selectable.");
                var rim = bare.Mesh.GetFaces().Where(p => p.X == SteelPipeShape.JoinedEnd);
                var ends = wrapped.Mesh.GetFaces().Where(p => p.X == SteelPipeShape.JoinedEnd);
                Require(rim.Distinct().Count() == 16 && rim.ToHashSet().SetEquals(ends),
                    "The wrap must stop before a bare neighbor and leave the steel wall and bore unchanged.");
                var loose = SteelPipeShape.Build(parent, ports, insulated: true);
                int count = ModelSteps.Triangles(loose);
                Require(count <= (ports == (east | west) ? 1000 : 2500), $"Wrapped pipe with ports {ports} uses {count} triangles.");
            }
        } finally { parent.Free(); }
    }

    private static void CheckWrapMeetsAtStraightAndBranchJoints() {
        const int east = 1, south = 4, west = 16, north = 64;
        var parent = new Node3D();
        try {
            var straight = SteelPipeShape.Build(parent, east | west, west, insulated: true, insulatedLinks: west);
            var rim = straight.Mesh.GetFaces().Where(p => Mathf.IsEqualApprox(p.X, -.5f) && IsCloth(p)).ToArray();
            Require(rim.Length > 0, "The wrapping should reach the neighboring section.");
            foreach (int ports in new[] { east | west, east | south, east | south | west, east | south | west | north }) {
                var wrapped = SteelPipeShape.Build(parent, ports, ports, insulated: true, insulatedLinks: ports);
                var faces = wrapped.Mesh.GetFaces();
                var joint = faces.Where(p => Mathf.IsEqualApprox(p.X, .5f) && IsCloth(p)).ToArray();
                Require(rim.All(p => joint.Any(q => q.IsEqualApprox(p + Vector3.Right)))
                    && joint.All(q => rim.Any(p => q.IsEqualApprox(p + Vector3.Right))),
                    "The padding on both sides of the joint should meet all the way around.");
                if (ports != (east | west)) Require(faces.Any(p => Mathf.IsZeroApprox(p.X) && Mathf.IsZeroApprox(p.Z)
                    && p.Y > SteelPipeShape.CenterHeight + .1f), "The wrap should cover the center of a junction.");
            }
        } finally { parent.Free(); }

        static bool IsCloth(Vector3 p) => new Vector2(p.Y - SteelPipeShape.CenterHeight, p.Z).Length() > .1f;
    }

    private static void CheckElbowHasOnlyTwoOpenArms() {
        const int east = 1, south = 4;
        var parent = new Node3D();
        try {
            var elbow = SteelPipeShape.Build(parent, east | south, east | south);
            var bounds = elbow.Mesh.GetAabb();
            Require(bounds.Position.X > -.05f && bounds.Position.Z > -.05f,
                "An east-to-south elbow must leave its west and north sides bare.");
            var faces = elbow.Mesh.GetFaces();
            foreach (var direction in new[] { Vector3.Right, Vector3.Back }) {
                Require(faces.Where(p => Mathf.IsEqualApprox(p.Dot(direction), .5f)).Distinct().Count() == 16,
                    "Each joined elbow arm must reach the tile edge with an outer wall and bore.");
                Require(!faces.Chunk(3).Any(face => face.All(p => Mathf.IsEqualApprox(p.Dot(direction), .5f))),
                    "No face may close a joined elbow arm.");
            }
        } finally { parent.Free(); }
    }

    private static void CheckClosedTeeSideHasNoPort() {
        const int east = 1, south = 4, west = 16, north = 64;
        var parent = new Node3D();
        try {
            var tee = SteelPipeShape.Build(parent, east | south | west);
            var cross = SteelPipeShape.Build(parent, east | south | west | north);
            var teeBounds = tee.Mesh.GetAabb();
            var crossBounds = cross.Mesh.GetAabb();
            Require(teeBounds.Position.Z > -.05f && teeBounds.End.Z > .44f && crossBounds.Position.Z < -.44f,
                "The cross must show all four arms and the tee must leave its closed north side bare.");
            Require(teeBounds.Size.Y < .1f && crossBounds.Size.Y < .1f
                && SteelPipeShape.Loose.GetAabb().Size.Y < .1f && SteelPipeShape.Heap.GetAabb().Size.Y < .1f,
                "The pipe walls must stay slim through junctions, ends, and stockpiles.");
        } finally { parent.Free(); }
    }
}
