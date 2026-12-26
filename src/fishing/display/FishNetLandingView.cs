using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Carries the cast below the sea and remembers where each part of its weighted rim strikes.</summary>
internal sealed class FishNetLandingView {
    internal const float RippleSeconds = .72f;
    private const float SinkSeconds = .58f;
    private readonly record struct RimSample(Vector3 Point, float AboveWater);
    private readonly record struct Contact(Vector2 At, float Time);
    private readonly RimSample[] rim = new RimSample[FishNetMesh.ContactPoints];
    private readonly Contact?[] contacts = new Contact?[FishNetMesh.ContactPoints];
    private readonly FishNetMesh submerged = new();
    private bool settled;
    private Vector2 at;
    private float landsAt, sampledAt, radius, yaw;
    internal int NetId { get; private set; }
    internal Vector2 Position => at;

    internal FishNetLandingView(Node3D parent) {
        submerged.Root.Hide();
        parent.AddChild(submerged.Root);
    }

    internal void Start(FishNetHandling cast) {
        NetId = cast.NetId;
        at = cast.Position;
        landsAt = cast.StartedAt + FishNetHandling.LandsAt;
        sampledAt = float.NegativeInfinity;
        settled = false;
        Array.Clear(contacts);
    }

    internal void Sample(FishNetHandlingView.CastFlight flight, float time, float seaLevel, double waveTime, Action<Vector3> splash) {
        if (time <= sampledAt) return;
        radius = flight.Radius;
        yaw = flight.LandingYaw;
        for (int i = 0; i < rim.Length; i++) {
            if (contacts[i].HasValue) continue;
            var point = flight.Mesh.RimPoint(i);
            var place = OnWater(point);
            float above = point.Y - SurfaceAt(place, seaLevel, waveTime);
            if (above <= 0 && time >= landsAt - .18f) {
                float previous = rim[i].AboveWater;
                float share = previous > 0 && float.IsFinite(sampledAt) ? previous / (previous - above) : 1;
                var contact = share < 1 ? OnWater(rim[i].Point.Lerp(point, share)) : place;
                Touch(i, contact, share < 1 ? Mathf.Lerp(sampledAt, time, share) : time, seaLevel, waveTime, splash);
            }
            rim[i] = new RimSample(point, above);
        }
        sampledAt = time;
    }

    internal void Draw(float time, float seaLevel, double waveTime, bool seen, Action<Vector3> splash) {
        float age = time - landsAt;
        if (age >= RippleSeconds || age < -.50f) { Clear(); return; }
        if (age < 0 || age >= SinkSeconds || !seen) {
            submerged.Root.Hide();
            return;
        }
        if (!settled) {
            settled = true;
            submerged.Cast(1, radius);
            submerged.Root.GlobalTransform = new Transform3D(new Basis(Vector3.Up, yaw), Center(seaLevel, waveTime));
            for (int i = 0; i < contacts.Length; i++) {
                if (contacts[i].HasValue) continue;
                var point = OnWater(submerged.RimPoint(i));
                if (age <= .16f) Touch(i, point, landsAt, seaLevel, waveTime, splash);
            }
        }
        submerged.Root.Show();
        submerged.Root.GlobalTransform = SinkPose(Center(seaLevel, waveTime), yaw, age);
    }

    /// <summary>The spread enters at its last flying pose, then recedes into the sea's depth and dye.</summary>
    internal static Transform3D SinkPose(Vector3 surface, float yaw, float age) {
        float progress = Mathf.Clamp(age / SinkSeconds, 0, 1);
        float depth = .58f * progress + 1.9f * progress * progress;
        float spread = Mathf.Lerp(1, .86f, progress);
        var turned = new Basis(Vector3.Up, yaw).ScaledLocal(new Vector3(spread, 1, spread));
        return new Transform3D(turned, surface - Vector3.Up * depth);
    }

    internal int Ripples(Span<Vector4> paths, Span<Vector2> ages, float time) {
        int count = 0;
        for (int i = 0; i < contacts.Length && count < paths.Length; i++) {
            if (contacts[i] is not Contact hit) continue;
            var next = contacts[(i + 1) % contacts.Length];
            var previous = contacts[(i + contacts.Length - 1) % contacts.Length];
            if (!next.HasValue && previous.HasValue) continue;
            var end = next ?? hit;
            if (time - Mathf.Max(hit.Time, end.Time) >= RippleSeconds) continue;
            paths[count] = new Vector4(hit.At.X, hit.At.Y, end.At.X, end.At.Y);
            ages[count++] = new Vector2(Mathf.Max(0, time - hit.Time), Mathf.Max(0, time - end.Time));
        }
        return count;
    }

    internal void Clear() {
        NetId = 0;
        submerged.Root.Hide();
    }

    private void Touch(int index, Vector2 point, float time, float seaLevel, double waveTime, Action<Vector3> splash) {
        contacts[index] = new Contact(point, time);
        splash(WorldView.To3(point, SurfaceAt(point, seaLevel, waveTime)));
    }

    private Vector3 Center(float seaLevel, double waveTime) => WorldView.To3(at, SurfaceAt(at, seaLevel, waveTime));
    private static Vector2 OnWater(Vector3 point) => new(point.X, point.Z);
    private static float SurfaceAt(Vector2 point, float seaLevel, double waveTime) => seaLevel + WaterBody.SeaRise(point, waveTime);
}
