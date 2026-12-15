using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Deer and boars posed on the Badlands ground, following their routes or showing what they are doing off them.</summary>
internal sealed class BadlandsWildlifeView {
    private readonly Node3D group = new();
    private readonly AnimalModel[] models = new AnimalModel[BadlandsWildlife.Count];

    public BadlandsWildlifeView(Node3D scene) {
        scene.AddChild(group);
        for (int i = 0; i < models.Length; i++) {
            var animal = BadlandsWildlife.At(i, 0);
            models[i] = new AnimalModel(animal.Kind, animal.Antlers);
            group.AddChild(models[i].Root);
        }
    }

    public static void Warm(Node3D stage) {
        Stage(WildlifeKind.Deer, true); Stage(WildlifeKind.Deer, false); Stage(WildlifeKind.Boar, false);
        void Stage(WildlifeKind kind, bool antlers) {
            var model = new AnimalModel(kind, antlers);
            BuildShaders(model.Root);
            stage.AddChild(model.Root);
        }
    }

    /// <summary>The world's clock, run on between the server's updates so the animals walk smoothly.</summary>
    private readonly LocalClock clock = new(1);

    /// <summary>Poses every visible animal, following the clock for those on their roaming routes.</summary>
    public void Update(World world, float dt, bool firstPerson) {
        float time = clock.Follow(world.Time, world.Time, dt);
        for (int i = 0; i < models.Length; i++) {
            var animal = world.BadlandsBoars.AnimalAt(i, time);
            var model = models[i];
            model.Root.Visible = firstPerson || world.Sees(animal.Position);
            if (model.Root.Visible) model.Show(i, animal, time, world.Time, dt);
        }
    }

    private sealed class AnimalModel {
        private const float Duty = .63f;
        private readonly record struct Leg(Vector3 Hip, float Upper, float Shin, MeshInstance3D Thigh,
            MeshInstance3D Shank, MeshInstance3D Pastern, Node3D Hoof);

        public Node3D Root { get; } = new();
        private readonly Node3D torso, head;
        private readonly Leg[] legs = new Leg[4];
        private readonly bool deer;
        private readonly float stride, sole, lift, hockHeight;
        private readonly float front, back, across;
        private readonly LocalClock walkClock = new(.5f);
        private BoarMode previous;
        private float crouch, snout, recoil;

        public AnimalModel(WildlifeKind kind, bool antlers) {
            deer = kind == WildlifeKind.Deer;
            (stride, sole, lift, hockHeight) = deer ? (.93f, .048f, .115f, .127f) : (.68f, .054f, .087f, .097f);
            (front, back, across) = deer ? (.274f, -.347f, .116f) : (.265f, -.348f, .146f);
            torso = Pivot(Root, Vector3.Zero);
            head = BadlandsWildlifeShape.Build(torso, deer, antlers);
            var hide = Mat(deer ? "9a6842" : "4f3830");
            var cannon = Mat(deer ? "765338" : "423029");
            var hoof = Mat(deer ? "35271e" : "292025");
            for (int i = 0; i < legs.Length; i++) {
                bool hind = i >= 2;
                float height = deer ? .79f : hind ? .465f : .52f;
                var hip = new Vector3(i % 2 == 0 ? across : -across, height, hind ? back : front);
                var lengths = deer ? hind ? new Vector2(.371f, .344f) : new Vector2(.336f, .317f)
                    : hind ? new Vector2(.216f, .202f) : new Vector2(.236f, .201f);
                var thigh = Cylinder(Root, deer ? .025f : .035f, deer ? hind ? .069f : .051f : .072f, 1,
                    Vector3.Zero, hide, sides: 8);
                var shank = Cylinder(Root, deer ? .019f : .031f, deer ? .027f : .042f, 1,
                    Vector3.Zero, cannon, sides: 8);
                var pastern = Cylinder(Root, deer ? .018f : .027f, deer ? .021f : .034f, 1,
                    Vector3.Zero, cannon, sides: 7);
                var toe = Pivot(Root, Vector3.Zero);
                float width = deer ? .024f : .037f;
                // A narrow split runs down the middle, but each half rests on the same flat sole.
                Box(toe, new Vector3(width, sole, .072f), new Vector3((width + .004f) / 2, sole / 2, .009f), hoof);
                Box(toe, new Vector3(width, sole, .072f), new Vector3(-(width + .004f) / 2, sole / 2, .009f), hoof);
                legs[i] = new(hip, lengths.X, lengths.Y, thigh, shank, pastern, toe);
            }
        }

        public void Show(int index, BadlandsAnimal animal, float time, float stamp, float dt) {
            bool roaming = animal.Mode == BoarMode.Roaming;
            bool running = animal.Mode == BoarMode.Charging;
            bool stepping = animal.Mode is BoarMode.SeekingAcorns or BoarMode.SeekingCrop or BoarMode.Returning or BoarMode.Charging;
            bool eating = animal.Mode is BoarMode.Foraging or BoarMode.Rooting;
            float along = (float)animal.Distance;
            double distance = roaming ? animal.Distance : previous == animal.Mode ? walkClock.Follow(along, stamp, dt) : walkClock.Set(along, stamp);
            previous = animal.Mode;
            var right = new Vector2(animal.Heading.Y, -animal.Heading.X);
            float ground = BadlandsTerrain.Height(animal.Position);
            Root.Transform = new Transform3D(new Basis(WorldView.To3(right), Vector3.Up, WorldView.To3(animal.Heading)),
                WorldView.To3(animal.Position, ground));
            float n = BadlandsTerrain.Height(animal.Position + animal.Heading * front);
            float s = BadlandsTerrain.Height(animal.Position + animal.Heading * back);
            float e = BadlandsTerrain.Height(animal.Position + right * across);
            float w = BadlandsTerrain.Height(animal.Position - right * across);
            float gait = running ? 1.23f : stride;
            float steps = (float)(distance % (gait * 4)) / gait;
            float bounce = roaming || stepping ? MathF.Sin(steps * MathF.Tau * 2) : 0;
            float ease = 1 - MathF.Exp(-19 * dt);
            crouch = Mathf.Lerp(crouch, eating ? .105f : animal.Mode == BoarMode.Bracing ? .075f : 0, ease);
            float bob = eating ? .05f * MathF.Sin((animal.EndsAt - time) * 12) : 0;
            snout = Mathf.Lerp(snout, eating ? .91f + bob : running || animal.Mode == BoarMode.Bracing ? .28f : 0, ease);
            recoil = Mathf.Lerp(recoil, animal.Mode == BoarMode.Reeling ? -.18f : 0, ease);
            torso.Position = Vector3.Up * ((n + s) * .5f - ground + (running ? .045f : .013f) * bounce - crouch);
            torso.Rotation = new Vector3(-MathF.Atan2(n - s, front - back) + recoil + (running ? .09f : 0),
                0, MathF.Atan2(e - w, across * 2));
            if (!deer) head.Position = new Vector3(0, .586f - crouch * .85f, .478f);
            head.Rotation = new Vector3((deer ? .042f : .065f) * bounce + snout,
                roaming ? (deer ? .1f : .064f) * MathF.Sin(steps * MathF.Tau * .25f) : 0, 0);
            var toAnimal = Root.Transform.AffineInverse();
            for (int i = 0; i < legs.Length; i++) PlaceLeg(index, i, animal, distance, toAnimal, gait, stepping, running);
            if (animal.Mode == BoarMode.Dead) {
                float fall = 1 - Mathf.Clamp((animal.EndsAt - time) / BadlandsBoars.FallSeconds, 0, 1);
                float angle = Mathf.Pi * .5f * fall * fall;
                var root = Root.Transform;
                root.Basis *= new Basis(Vector3.Back, angle);
                root.Origin += Vector3.Up * (.23f * MathF.Sin(angle));
                Root.Transform = root;
            }
        }

        private void PlaceLeg(int index, int i, BadlandsAnimal animal, double distance, Transform3D toAnimal,
            float gait, bool stepping, bool running) {
            var leg = legs[i];
            bool hind = i >= 2;
            // In a walk each hoof lands on its own. A charging boar bounds from its hind feet onto its forefeet.
            double offset = running ? (hind ? .5 : 0) + (i % 2 == 0 ? 0 : .08) : i switch { 0 => 0, 1 => .5, 2 => .75, _ => .25 };
            float duty = running ? .45f : Duty;
            double cycles = distance / gait + offset;
            double cycle = Math.Floor(cycles);
            float phase = (float)(cycles - cycle);
            double center = (cycle - offset + duty / 2) * gait + leg.Hip.Z;
            bool moving = stepping || animal.Mode == BoarMode.Roaming;
            if (!moving) center = distance + leg.Hip.Z;
            var (at, forward) = FootAt(center);
            float raised = 0;
            if (moving && phase > duty) {
                float swing = (phase - duty) / (1 - duty);
                var (next, nextForward) = FootAt(center + gait);
                float ease = Mathf.SmoothStep(0, 1, swing);
                at = at.Lerp(next, ease); forward = forward.Lerp(nextForward, ease).Normalized();
                raised = (running ? .13f : lift) * MathF.Pow(MathF.Sin(swing * MathF.PI), 1.4f);
            }
            leg.Hoof.Position = toAnimal * WorldView.To3(at, BadlandsTerrain.Height(at) + raised);
            var facing = toAnimal.Basis * WorldView.To3(forward);
            float pitch = MathF.Atan2(BadlandsTerrain.Height(at - forward * .035f) -
                BadlandsTerrain.Height(at + forward * .035f), .07f);
            leg.Hoof.Rotation = new Vector3(pitch - .20f * raised / lift, MathF.Atan2(facing.X, facing.Z), 0);
            var ankle = leg.Hoof.Transform * (Vector3.Up * sole);
            var hock = ankle + new Vector3(0, hockHeight, hind ? -.048f : -.012f);
            var hip = torso.Transform * leg.Hip;
            var down = hock - hip;
            float length = down.Length();
            var direction = down / length;
            var bend = hind ? Vector3.Back : Vector3.Forward;
            bend = (bend - direction * direction.Dot(bend)).Normalized();
            float along = (leg.Upper * leg.Upper - leg.Shin * leg.Shin + length * length) / (length * 2);
            float flex = MathF.Sqrt(MathF.Max(0, leg.Upper * leg.Upper - along * along));
            var knee = hip + direction * along + bend * flex;
            SetSegment(leg.Thigh, hip, knee);
            SetSegment(leg.Shank, knee, hock);
            SetSegment(leg.Pastern, hock, ankle);

            (Vector2 Position, Vector2 Heading) FootAt(double along) {
                if (animal.Mode == BoarMode.Roaming) return BadlandsWildlife.FootAt(index, along, leg.Hip.X);
                var right = new Vector2(animal.Heading.Y, -animal.Heading.X);
                return (animal.Position + animal.Heading * (float)(along - distance) + right * leg.Hip.X, animal.Heading);
            }
        }

        private static void SetSegment(Node3D limb, Vector3 high, Vector3 low) {
            var up = high - low;
            float length = up.Length();
            up /= length;
            var across = up.Cross(Vector3.Back).Normalized();
            if (across.LengthSquared() < .25f) across = up.Cross(Vector3.Right).Normalized();
            var basis = new Basis(across, up * (length + .011f), across.Cross(up));
            limb.Transform = new Transform3D(basis, (high + low) * .5f);
        }
    }
}
