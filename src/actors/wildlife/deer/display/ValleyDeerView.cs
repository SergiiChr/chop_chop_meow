using System;
using System.Collections.Generic;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Shows the server's deer and the hoofprints left by their visits.</summary>
internal sealed class ValleyDeerView {
    private readonly Node3D group = new();
    private readonly DeerModel[] models = new DeerModel[DeerHabitat.RouteCount];
    private readonly Dictionary<int, (DeerHoofprints Mark, Node3D Prints)> hoofprints = new();
    private readonly List<int> gone = new();
    private static readonly Mesh Hoof = MakeHoof();
    private static readonly StandardMaterial3D Soil = Mat("614737");

    public ValleyDeerView(Node3D scene) {
        scene.AddChild(group);
        for (int i = 0; i < models.Length; i++) models[i] = new DeerModel(group);
    }

    internal static void Warm(Node3D stage) {
        var print = Add(stage, Hoof, Soil, Vector3.Zero);
        print.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        BuildShaders(print);
        AddDeer(false);
        AddDeer(true);

        void AddDeer(bool antlers) {
            var model = new ValleyDeerModel(antlers, ValleyGround.CliffHeight);
            BuildShaders(model.Root);
            stage.AddChild(model.Root);
        }
    }

    public void Reset() {
        foreach (var model in models) model.Reset();
        foreach (var (_, node) in hoofprints.Values) node.QueueFree();
        hoofprints.Clear();
    }

    internal ValleyDeer? Pick(World world, Vector3 origin, Vector3 direction, ref float nearest, bool livingOnly) {
        ValleyDeer? best = null;
        foreach (var deer in world.Deer.Herd) {
            if (livingOnly && deer.Activity == DeerActivity.Downed) continue;
            if (models[deer.Route].Meets(deer, origin, direction, ref nearest)) best = deer;
        }
        return best;
    }

    internal (Vector3 Current, Vector3 Release)? ImpaleTine(int stag) => group.Visible && (uint)(stag - 1) < models.Length
        ? models[stag - 1].ImpaleTine(stag) : null;

    public void Update(World world, float dt, bool visible, bool firstPerson) {
        group.Visible = visible;
        if (!visible) return;
        foreach (var model in models) model.Seen = false;
        foreach (var deer in world.Deer.Herd) models[deer.Route].Show(deer, world, dt, firstPerson);
        foreach (var model in models) if (!model.Seen) model.Reset();
        gone.Clear();
        foreach (var (id, _) in hoofprints) {
            bool present = false;
            foreach (var mark in world.Deer.Hoofprints) if (mark.Bush == id) { present = true; break; }
            if (!present) gone.Add(id);
        }
        foreach (int id in gone) {
            hoofprints[id].Prints.QueueFree();
            hoofprints.Remove(id);
        }
        foreach (var mark in world.Deer.Hoofprints) {
            bool seen = firstPerson || world.Sees(mark.Pos);
            if (!hoofprints.TryGetValue(mark.Bush, out var current) || current.Mark != mark) {
                if (current.Prints != null) { current.Prints.QueueFree(); hoofprints.Remove(mark.Bush); }
                if (!seen) continue;
                current = (mark, PrintTrail(mark));
                hoofprints.Add(mark.Bush, current);
            }
            current.Prints.Visible = seen;
        }
    }

    private Node3D PrintTrail(DeerHoofprints mark) {
        var root = new Node3D();
        group.AddChild(root);
        var forward = Vector2.Right.Rotated(mark.Heading);
        var side = new Vector2(forward.Y, -forward.X);
        for (int i = 0; i < 6; i++) {
            var at = mark.Pos - forward * (i * .29f - .09f) + side * (i % 2 == 0 ? .15f : -.15f);
            if (!World.Open(at) || Terrain.InLake(at)) continue;
            var print = Add(root, Hoof, Soil, WorldView.To3(at, ValleyGround.CliffHeight(at) + .013f));
            print.Rotation = Vector3.Up * (Mathf.Atan2(forward.X, forward.Y) + (i % 2 == 0 ? .065f : -.065f));
            print.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        return root;
    }

    private static Mesh MakeHoof() {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        AddHalf(-1); AddHalf(1);
        return tool.Commit();

        void AddHalf(float side) {
            ReadOnlySpan<Vector2> outline = [
                new(.006f, .052f), new(.024f, .045f), new(.047f, .015f),
                new(.047f, -.041f), new(.018f, -.065f), new(.005f, -.041f),
            ];
            for (int i = 0; i < outline.Length; i++) {
                var a = outline[i];
                var b = outline[(i + 1) % outline.Length];
                AddVertex(new(.022f, -.007f));
                AddVertex(side > 0 ? b : a);
                AddVertex(side > 0 ? a : b);
            }
            void AddVertex(Vector2 at) {
                tool.SetNormal(Vector3.Up);
                tool.AddVertex(new Vector3(at.X * side, 0, at.Y));
            }
        }
    }

    private sealed class DeerModel {
        private readonly ValleyDeerModel hind, stag;
        private int id;
        private Vector2 pos;
        private double distance, strideDistance;
        private float ground, heading, walking;
        private float left, run, pitch, neck, head;
        private DeerActivity activity;
        private CrushedBody? crushed;
        public bool Seen { get; set; }

        public DeerModel(Node3D scene) {
            hind = new ValleyDeerModel(false, ValleyGround.CliffHeight);
            stag = new ValleyDeerModel(true, ValleyGround.CliffHeight);
            scene.AddChild(hind.Root);
            scene.AddChild(stag.Root);
            Reset();
        }

        public void Reset() {
            id = 0;
            if (crushed != null) crushed.Visible = false;
            hind.Root.Visible = stag.Root.Visible = false;
        }

        internal bool Meets(ValleyDeer deer, Vector3 origin, Vector3 direction, ref float nearest) =>
            id == deer.Id && (hind.Root.Visible || stag.Root.Visible) &&
            DeerBody.Meets(origin, direction, pos, ground, heading, deer, ref nearest);

        internal (Vector3 Current, Vector3 Release)? ImpaleTine(int stagId) => id == stagId && activity == DeerActivity.Impaling && stag.Root.Visible
            ? stag.ImpaleTine : null;

        public void Show(ValleyDeer deer, World world, float dt, bool firstPerson) {
            Seen = true;
            bool browse = deer.Activity == DeerActivity.Browsing;
            bool moving = id == deer.Id && deer.Distance - distance > .002;
            if (id != deer.Id || pos.DistanceSquaredTo(deer.Pos) > 9) {
                (id, pos, distance, heading) = (deer.Id, deer.Pos, deer.Distance, deer.Heading);
                strideDistance = deer.Distance;
                ground = ValleyGround.CliffHeight(pos);
                walking = 0;
                activity = deer.Activity;
                left = deer.Until - world.Time;
                var initial = DeerPose.At(activity, left);
                (run, pitch, neck, head) = (initial.Run, initial.Pitch, initial.Neck, initial.Head);
            } else {
                // A window with a server gets steps in groups. Ease its display between those positions.
                float blend = world.Remote ? 1 - MathF.Exp(-16 * dt) : 1;
                var next = pos.Lerp(deer.Pos, blend);
                if (next != pos) {
                    float height = ValleyGround.CliffHeight(next), rise = height - ground;
                    strideDistance += MathF.Sqrt(next.DistanceSquaredTo(pos) + rise * rise) / StrideScale(next);
                    (pos, ground) = (next, height);
                }
                distance += (deer.Distance - distance) * blend;
                heading = Mathf.RotateToward(heading, deer.Heading, dt * 8);
                walking = Mathf.MoveToward(walking, moving && !browse ? 1 : 0, dt * 4);
                float serverLeft = deer.Until - world.Time;
                left = activity == deer.Activity && world.Remote ? Mathf.Lerp(left - dt, serverLeft, blend) : serverLeft;
                activity = deer.Activity;
            }
            var model = deer.Antlers ? stag : hind;
            (deer.Antlers ? hind : stag).Root.Visible = false;
            model.Root.Visible = firstPerson || world.Sees(pos);
            if (crushed != null) crushed.Visible = model.Root.Visible && deer.Crushed;
            if (!model.Root.Visible) return;
            float progress = browse ? Math.Clamp(1 - (deer.Until - world.Time) / DeerHabitat.BrowseSeconds, 0, 1) : -1;
            var pose = DeerPose.At(activity, left);
            run = Mathf.MoveToward(run, pose.Run, dt * 7);
            pitch = Mathf.MoveToward(pitch, pose.Pitch, dt * 2.4f);
            neck = Mathf.MoveToward(neck, pose.Neck, dt * 3.6f);
            head = Mathf.MoveToward(head, pose.Head, dt * 3.6f);
            model.Show(pos, Vector2.Right.Rotated(heading), strideDistance, walking, progress, StrideScale(pos),
                pose with { Run = run, Pitch = pitch, Neck = neck, Head = head });
            if (!deer.Crushed) return;
            float since = DeerDefense.FallSeconds - left;
            crushed ??= new CrushedBody(model.Root.GetParentNode3D(), 1.1f, deer.Id);
            crushed.Position = WorldView.To3(pos, ground);
            crushed.Show(since);
            CrushedBody.Flatten(model.Root, ground, since);
        }

        private static float StrideScale(Vector2 at) => 1 - .29f * DeerHabitat.LedgeBlend(at);
    }
}
