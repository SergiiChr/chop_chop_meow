using System;
using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>Deer and boars posed on the Badlands ground, following their routes or showing what they are doing off them.</summary>
internal sealed class BadlandsWildlifeView {
    private readonly Node3D group = new();
    private readonly AnimalModel[] models = new AnimalModel[BadlandsWildlife.Count];

    private readonly CrushedBody?[] crushed = new CrushedBody?[BadlandsWildlife.Count];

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

    /// <summary>Poses every visible animal, following the clock for those on their roaming routes.</summary>
    public void Update(World world, float dt, bool firstPerson) {
        float time = world.Time;
        for (int i = 0; i < models.Length; i++) {
            var animal = world.BadlandsBoars.AnimalAt(i, time);
            var model = models[i];
            model.Root.Visible = firstPerson || world.Sees(animal.Position);
            if (!model.Root.Visible) continue;
            float? plotHeight = animal.Mode == BoarMode.Rooting && world.BadlandsBoars.Find(i) is { } boar && world.Find(boar.FarmId) is { } farm
                ? BadlandsTerrain.Height(farm.Pos) : null;
            model.Show(i, animal, time, dt, plotHeight);
            if (animal.Mode == BoarMode.Dead && (world.TreeFalls.CrushedDeer(i) is { Whole: false } || world.BadlandsBoars.Find(i)?.Crushed == true)) {
                float ground = BadlandsTerrain.Height(animal.Position), since = time - (animal.EndsAt - BadlandsBoars.FallSeconds);
                var body = crushed[i] ??= new CrushedBody(group, 1, i);
                body.Visible = true;
                body.Position = WorldView.To3(animal.Position, ground);
                body.Show(since);
                CrushedBody.Flatten(model.Root, ground, since);
            } else if (crushed[i] is { } cleared) cleared.Visible = false;
        }
    }

    private sealed class AnimalModel {
        private const float Duty = .63f, Flank = .23f;
        private readonly record struct Leg(Vector3 Hip, float Upper, float Shin, MeshInstance3D Thigh,
            MeshInstance3D Shank, MeshInstance3D Pastern, Node3D Hoof);

        private readonly record struct RootingPose(float Weight, float Press, float Flick, int Side, float SoilAge) {
            public static RootingPose At(float remaining) {
                const float stroke = .90f, release = .38f;
                float elapsed = Mathf.Clamp(BadlandsBoars.RootingSeconds - remaining, 0, BadlandsBoars.RootingSeconds);
                float cycle = elapsed / stroke;
                int count = (int)cycle;
                float phase = cycle - count;
                float weight = Mathf.SmoothStep(0, .22f, elapsed) * (1 - Mathf.SmoothStep(BadlandsBoars.RootingSeconds - .23f, BadlandsBoars.RootingSeconds, elapsed));
                float press = weight * Mathf.SmoothStep(.08f, .29f, phase) * (1 - Mathf.SmoothStep(release, .56f, phase));
                float flick = weight * Mathf.SmoothStep(.34f, .53f, phase) * (1 - Mathf.SmoothStep(.57f, .92f, phase));
                return new(weight, press, flick, count % 2 == 0 ? 1 : -1, (phase - release) * stroke);
            }
        }

        public Node3D Root { get; } = new();
        private readonly Node3D torso, head;
        private readonly Node3D? rootingSoil;
        private readonly Leg[] legs = new Leg[4];
        private readonly MeshInstance3D[] soilClods;
        private readonly bool deer;
        private readonly float stride, sole, lift, hockHeight;
        private readonly float front, back, across;
        private float crouch, snout, recoil, rootingLean, rootingSweep;

        public AnimalModel(WildlifeKind kind, bool antlers) {
            deer = kind == WildlifeKind.Deer;
            (stride, sole, lift, hockHeight) = deer ? (.93f, .048f, .115f, .127f) : (.68f, .054f, .087f, .097f);
            (front, back, across) = deer ? (.274f, -.347f, .116f) : (.265f, -.348f, .146f);
            torso = Pivot(Root, Vector3.Zero);
            head = BadlandsWildlifeShape.Build(torso, deer, antlers);
            rootingSoil = deer ? null : Pivot(Root, Vector3.Zero);
            soilClods = deer ? [] : new MeshInstance3D[6];
            for (int i = 0; i < soilClods.Length; i++) {
                var earth = Mat(i % 2 == 0 ? "b3865d" : "946444", 1);
                var clod = Sphere(rootingSoil!, .074f, Vector3.Zero, earth, segments: 6);
                clod.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                soilClods[i] = clod;
            }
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

        public void Show(int index, BadlandsAnimal animal, float time, float dt, float? plotHeight) {
            bool roaming = animal.Mode == BoarMode.Roaming;
            bool running = animal.Mode is BoarMode.Charging or BoarMode.Fleeing;
            bool stepping = animal.Mode is BoarMode.SeekingAcorns or BoarMode.SeekingCrop or BoarMode.Returning || running;
            bool foraging = animal.Mode == BoarMode.Foraging;
            bool rooting = animal.Mode == BoarMode.Rooting;
            var dig = rooting ? RootingPose.At(animal.EndsAt - time) : default;
            double distance = animal.Distance;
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
            float dip = .066f * dig.Weight + .060f * dig.Press;
            crouch = Mathf.Lerp(crouch, rooting ? dip : foraging ? .105f : animal.Mode == BoarMode.Bracing ? .075f : 0, ease);
            float pitch = .65f * dig.Weight + .31f * dig.Press - .42f * dig.Flick;
            float bob = foraging ? .05f * MathF.Sin((animal.EndsAt - time) * 12) : 0;
            snout = Mathf.Lerp(snout, rooting ? pitch : foraging ? .91f + bob : running || animal.Mode == BoarMode.Bracing ? .28f : 0, ease);
            recoil = Mathf.Lerp(recoil, animal.Mode == BoarMode.Reeling ? -.18f : 0, ease);
            rootingLean = Mathf.Lerp(rootingLean, .12f * dig.Press - .077f * dig.Flick, ease);
            rootingSweep = Mathf.Lerp(rootingSweep, dig.Side * (.18f * dig.Press + .39f * dig.Flick), ease);
            torso.Position = new Vector3(0, (n + s) * .5f - ground + (running ? .045f : .013f) * bounce - crouch, .48f * rootingLean);
            torso.Rotation = new Vector3(-MathF.Atan2(n - s, front - back) + recoil + rootingLean + (running ? .09f : 0),
                0, MathF.Atan2(e - w, across * 2));
            if (!deer) head.Position = new Vector3(0, .586f - crouch * .85f, .478f);
            head.Rotation = new Vector3((deer ? .042f : .065f) * bounce + snout,
                rootingSweep + (roaming ? (deer ? .1f : .064f) * MathF.Sin(steps * MathF.Tau * .25f) : 0), 0);
            // Let the shoulders follow the ground at the snout while the leg solver keeps the hooves planted.
            if (dig.Press > 0) {
                var muzzle = Root.Transform * torso.Transform * head.Transform * BadlandsWildlifeShape.BoarSnout;
                float soil = (plotHeight ?? BadlandsTerrain.Height(new Vector2(muzzle.X, muzzle.Z))) + .055f;
                torso.Position += Vector3.Up * (dig.Press * Mathf.Clamp(soil - muzzle.Y, -.10f, .10f));
            }
            ShowRootingSoil(rooting, dig, plotHeight);
            var toAnimal = Root.Transform.AffineInverse();
            for (int i = 0; i < legs.Length; i++) PlaceLeg(index, i, animal, distance, toAnimal, gait, stepping, running);
            if (animal.Mode == BoarMode.Dead) {
                float fall = 1 - Mathf.Clamp((animal.EndsAt - time) / BadlandsBoars.FallSeconds, 0, 1);
                KnockedOver.Tip(Root, fall * fall, Flank);
            } else if (animal.Mode == BoarMode.Toppled) KnockedOver.Tip(Root, KnockedOver.Share(Shove.KnockdownSeconds - (animal.EndsAt - time)), Flank);
        }

        private void ShowRootingSoil(bool rooting, RootingPose dig, float? plotHeight) {
            const float flight = .36f, delay = .013f;
            if (rootingSoil == null) return;
            bool airborne = rooting && dig.SoilAge >= 0 && dig.SoilAge < flight + (soilClods.Length - 1) * delay;
            if (rootingSoil.Visible != airborne) rootingSoil.Visible = airborne;
            if (!airborne) return;
            for (int i = 0; i < soilClods.Length; i++) {
                float travel = (dig.SoilAge - i * delay) / flight;
                var clod = soilClods[i];
                clod.Visible = travel is >= 0 and < 1;
                if (!clod.Visible) continue;
                float spread = i / (float)(soilClods.Length - 1);
                var at = new Vector3(dig.Side * (.07f + travel * (.36f + spread * .52f)), 0, .71f + travel * (.49f - spread * .32f));
                var onGround = Root.Transform * at;
                float ground = (plotHeight ?? BadlandsTerrain.Height(new Vector2(onGround.X, onGround.Z))) - Root.Position.Y;
                float arc = travel * (1 - travel) * (i % 2 == 0 ? 1.3f + spread * .72f : .9f + spread * .62f);
                clod.Position = at with { Y = ground + .08f + arc };
                clod.Rotation = new Vector3(travel * 5 + i, travel * 3 * dig.Side, i);
                clod.Scale = new Vector3(1.1f, .76f, .89f) * ((1 - .42f * spread) * Mathf.SmoothStep(1, .57f, travel));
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
