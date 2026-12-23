using System;
using System.Collections.Generic;
using Godot;

namespace ChopChopMeow;

/// <summary>The triangles of a shadow caster, indexed by bounds so a ray only tests nearby faces.</summary>
internal sealed class ShadeMesh {
    private readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Cutout? Mask = null, Vector2 UvA = default, Vector2 UvB = default, Vector2 UvC = default) {
        internal Aabb Bounds {
            get {
                var low = A.Min(B).Min(C);
                return new(low, A.Max(B).Max(C) - low);
            }
        }

        internal bool Blocks(ShadeRay ray) => ray.Crosses(A, B, C, out float u, out float v) &&
            (Mask == null || Mask.Opaque(UvA + (UvB - UvA) * u + (UvC - UvA) * v));
    }

    private sealed class Cutout(Image image) {
        private readonly int width = image.GetWidth(), height = image.GetHeight();
        private readonly byte[] pixels = image.GetData();

        internal bool Opaque(Vector2 uv) {
            float u = uv.X * width - .5f, v = uv.Y * height - .5f;
            int x = Mathf.FloorToInt(u), y = Mathf.FloorToInt(v);
            float alpha = Mathf.Lerp(Mathf.Lerp(Alpha(x, y), Alpha(x + 1, y), u - x),
                Mathf.Lerp(Alpha(x, y + 1), Alpha(x + 1, y + 1), u - x), v - y);
            return alpha >= 255 * Tree3DShape.LeafCutoff;
        }

        private byte Alpha(int x, int y) => pixels[(Mathf.PosMod(y, height) * width + Mathf.PosMod(x, width)) * 4 + 3];
    }

    private readonly record struct Branch(Aabb Bounds, int First, int Count, int Right);
    private static readonly Dictionary<Texture2D, Cutout> Cutouts = new();
    private static readonly StringName AlbedoTexture = "albedo_texture";
    private readonly Face[] faces;
    private readonly Branch[] branches;

    internal Aabb Bounds => branches.Length == 0 ? default : branches[0].Bounds;

    internal ShadeMesh(Node3D caster) {
        List<Face> collected = new();
        Collect(caster, Transform3D.Identity, collected);
        var found = collected.ToArray();
        List<Branch> indexed = new();
        var indexing = new Indexing(found);
        if (found.Length != 0) Index(indexing, 0, found.Length, indexed);
        faces = Array.ConvertAll(indexing.Order, i => found[i]);
        branches = indexed.ToArray();
    }

    private static void Collect(Node3D node, Transform3D parent, List<Face> faces) {
        if (!node.Visible) return;
        var frame = parent * node.Transform;
        if (node is MeshInstance3D { Mesh: { } mesh, CastShadow: not GeometryInstance3D.ShadowCastingSetting.Off } part) {
            if (part.MaterialOverride is ShaderMaterial leaf && leaf.Shader == Tree3DShape.Foliage &&
                leaf.GetShaderParameter(AlbedoTexture).AsGodotObject() is Texture2D texture) {
                if (!Cutouts.TryGetValue(texture, out var mask)) {
                    using var image = texture.GetImage();
                    image.Convert(Image.Format.Rgba8);
                    Cutouts.Add(texture, mask = new Cutout(image));
                }
                for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++) {
                    using var arrays = mesh.SurfaceGetArrays(surface);
                    var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var uv = arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
                    var indices = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                    for (int i = 0; i < (indices.Length == 0 ? vertices.Length : indices.Length); i += 3) {
                        int a = indices.Length == 0 ? i : indices[i], b = indices.Length == 0 ? i + 1 : indices[i + 1], c = indices.Length == 0 ? i + 2 : indices[i + 2];
                        faces.Add(new(frame * vertices[a], frame * vertices[b], frame * vertices[c], mask, uv[a], uv[b], uv[c]));
                    }
                }
            } else if (part.MaterialOverride is not BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Alpha }) {
                var points = mesh.GetFaces();
                for (int i = 0; i < points.Length; i += 3) faces.Add(new(frame * points[i], frame * points[i + 1], frame * points[i + 2]));
            }
        }
        for (int i = 0; i < node.GetChildCount(); i++)
            if (node.GetChild(i) is Node3D child) Collect(child, frame, faces);
    }

    /// <summary>What indexing reads of each face, worked out once, so the faces themselves move only at the end.</summary>
    private sealed class Indexing(Face[] faces) {
        internal readonly int[] Order = CountUp(faces.Length);
        internal readonly float[] Keys = new float[faces.Length];
        internal readonly Aabb[] Bounds = Array.ConvertAll(faces, face => face.Bounds);
        // Three times the centre orders faces the same way and skips a division.
        internal readonly Vector3[] Centres = Array.ConvertAll(faces, face => face.A + face.B + face.C);

        private static int[] CountUp(int count) {
            var order = new int[count];
            for (int i = 0; i < count; i++) order[i] = i;
            return order;
        }
    }

    /// <summary>Splits faces at the middle along the longest side, sorting plain numbers so a large tree takes milliseconds.</summary>
    private static int Index(Indexing at, int first, int count, List<Branch> indexed) {
        var order = at.Order;
        Aabb bounds = at.Bounds[order[first]];
        for (int i = first + 1; i < first + count; i++) bounds = bounds.Merge(at.Bounds[order[i]]);
        int index = indexed.Count;
        indexed.Add(new(bounds, first, count, 0));
        if (count <= 8) return index;
        var size = bounds.Size;
        int axis = size.X >= size.Y && size.X >= size.Z ? 0 : size.Y >= size.Z ? 1 : 2;
        for (int i = first; i < first + count; i++) at.Keys[i] = at.Centres[order[i]][axis];
        Array.Sort(at.Keys, order, first, count);
        int half = count / 2;
        Index(at, first, half, indexed);
        int right = Index(at, first + half, count - half, indexed);
        indexed[index] = new(bounds, 0, 0, right);
        return index;
    }

    internal bool Blocks(ShadeRay ray) => branches.Length > 0 && Blocks(ray, 0);

    private bool Blocks(ShadeRay ray, int index) {
        var branch = branches[index];
        if (!ray.Crosses(branch.Bounds)) return false;
        if (branch.Right != 0) return Blocks(ray, index + 1) || Blocks(ray, branch.Right);
        for (int i = branch.First; i < branch.First + branch.Count; i++) if (faces[i].Blocks(ray)) return true;
        return false;
    }
}
