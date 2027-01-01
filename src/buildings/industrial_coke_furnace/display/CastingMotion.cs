using System;
using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceProp;

namespace ChopChopMeow;

/// <summary>The pan loads the pot. The tap draws down its level as the mold fills.</summary>
internal sealed class CastingMotion {
    private readonly float[] barTravel = new float[PanSize];
    private float cokeTravel;
    private static readonly Color Ingot = new("657c86"), ColdSteel = new("453e3d"), HotSteel = new("ff661f"), LiquidSteel = new("ffca69");
    private CastingPhase? lastPhase;
    private float progress, release, spillHeat;
    private const float SettleSeconds = .4f;

    internal void Show(IndustrialCokeFurnaceProp prop, Thing furnace, int full, float dt, bool watched) {
        var phase = furnace.Casting?.Phase;
        bool interrupted = watched && (lastPhase == CastingPhase.Refilling && phase is not (CastingPhase.Refilling or CastingPhase.Dropping)
            || lastPhase == CastingPhase.Remelting && phase == CastingPhase.Defective
            || lastPhase == CastingPhase.Pouring && phase != lastPhase && progress <= OpenTap);
        if (interrupted && release < 1) {
            release = Mathf.MoveToward(release, 1, dt / SettleSeconds);
            phase = lastPhase;
        } else {
            lastPhase = phase;
            progress = furnace.Progress;
            release = 0;
        }
        float held = 1 - Mathf.SmoothStep(0, 1, release);
        float refill = phase is CastingPhase.Refilling or CastingPhase.Dropping ? progress * held : 0;
        float remelt = phase == CastingPhase.Remelting ? progress * held : 0;
        float pour = phase == CastingPhase.Pouring ? progress * held : 0;
        int landed = Load(prop, furnace, refill, dt, watched);

        float stop = furnace.Casting?.StopAt ?? 0;
        bool spill = Outcome(stop) == CastingOutcome.Spill;
        float close = SteelFlow.Shut(full, stop) * PourSeconds;
        float time = pour * PourSeconds;
        Pot(prop, furnace, Remaining(furnace, full), landed, dt, watched);
        Tap(prop, time, stop, close);

        bool tipping = phase == CastingPhase.Tipping;
        bool broken = phase is CastingPhase.Defective or CastingPhase.Remelting || tipping && furnace.Casting!.Value.Bars > 0;
        float tip = tipping ? progress : broken ? 1 : 0;
        float fraction = (broken ? furnace.Casting!.Value.Bars : Poured(full, stop)) / (float)full;
        // The leading edge falls to the bed. Later steel has a shorter drop onto the rising beam.
        float arrival = Mathf.Clamp(Mathf.InverseLerp(SteelFlow.Impact, SteelFlow.Filled, time), 0, 1);
        float spread = tipping ? fraction : SteelFlow.Drawn(full, stop, Mathf.Lerp(OpenTap, GreenEnd, arrival)) / full;
        float heat = tipping ? 0 : 1 - Mathf.SmoothStep(spill ? .91f : .75f, 1, pour);
        // The two halves separate as the steel cools. The entire top flange stays full through the overflow.
        float split = broken ? 1 : stop != 0 && Outcome(stop) != CastingOutcome.Sound ? Mathf.SmoothStep(spill ? .92f : .7f, .997f, pour) : 0;
        float height = Cast(prop, spread, fraction, heat, split, tip, remelt);
        float pool = prop.Flow.Update(time, close, height, spill);
        bool waste = furnace.Inventory[Waste] > 0;
        if (spill) spillHeat = Mathf.SmoothStep(0, .09f, pool);
        else spillHeat = watched && waste ? Mathf.MoveToward(spillHeat, 0, dt * .9f) : 0;
        prop.WasteOnGround.Visible = waste || pool > 0;
        if (prop.WasteOnGround.Visible) prop.WasteOnGround.Scale = waste ? Vector3.One : Vector3.One * Mathf.Sqrt(pool);
        prop.SpillSteel.EmissionEnergyMultiplier = spillHeat * 1.45f;
    }

    private const float TipAngle = .41f, BarInterval = .052f;

    internal static Transform3D PanAt(float refill) {
        var tilt = new Basis(Vector3.Back, -TipAngle * Stroke(refill, .21f, .40f, .70f, .89f));
        return new Transform3D(tilt, PanHinge + tilt * (Vector3.Left * PanHalfLength));
    }

    private int Load(IndustrialCokeFurnaceProp prop, Thing furnace, float refill, float dt, bool watched) {
        var pan = PanAt(refill);
        prop.Pan.Transform = pan;
        int count = Mathf.Min(furnace.Inventory[SteelBar], Capacity - furnace.PotBars);
        if (furnace.Casting is { Phase: CastingPhase.Refilling } run) count = Mathf.Min(count, run.Bars);
        if (furnace.Casting is { Phase: CastingPhase.Dropping } dropping) count = dropping.Bars;
        int landed = 0;
        bool any = false;
        for (int i = 0; i < prop.Bars.Length; i++) {
            var bar = prop.Bars[i];
            float feed = barTravel[i] = Feed(barTravel[i], i < count);
            bar.Visible = i < count || feed < 1;
            if (!bar.Visible) continue;
            float since = refill - FirstBar - BarInterval * i;
            if (since < 0) {
                // The lift pushes up the next layer from the bin. The tilted pan lets the bars slide broadside.
                float advance = Mathf.Max(0, (refill - FirstBar) / BarInterval + .6f);
                var at = new Vector3(PanHalfLength + (advance - i - .6f) * BarPitch, (.5f - feed) * BarHeight, 0);
                bar.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2).Scaled(Vector3.One * BarScale), at);
            } else {
                var target = Seat(furnace, furnace.UnmeltedBars + i);
                bar.Visible = Fall(bar, pan, target, since * RefillSeconds);
                if (!bar.Visible) { landed++; barTravel[i] = 1; }
            }
            any |= bar.Visible;
        }
        prop.PanBars.Visible = any;
        bool fuel = furnace.CokeSeconds <= 0 && furnace.Inventory[BeehiveCokeOven.Coke] > 0;
        float slide = Mathf.SmoothStep(.46f, .70f, refill);
        cokeTravel = slide > 0 ? 1 : Feed(cokeTravel, fuel);
        prop.PanCoke.Visible = slide > 0 ? fuel && slide < 1 : cokeTravel < 1;
        prop.PanCoke.Position = new Vector3(-.715f, .785f - .11f * (slide == 0 ? cokeTravel : slide), .404f - .51f * slide);

        float Feed(float previous, bool loaded) => watched ? Mathf.MoveToward(previous, loaded ? 0 : 1, dt * 4) : loaded ? 0 : 1;
        return landed;
    }

    // The bar leaves the lip at the pan angle. Gravity determines the time to the next supporting surface.
    private static bool Fall(MeshInstance3D bar, Transform3D pan, Vector3 target, float seconds) {
        var tilt = new Basis(Vector3.Back, -TipAngle);
        var start = PanHinge + tilt * (Vector3.Up * (.5f * BarHeight));
        float speed = BarPitch * Mathf.Sin(TipAngle) / (BarInterval * RefillSeconds);
        float drop = speed * seconds + .5f * SteelFlow.Gravity * seconds * seconds;
        float height = start.Y - target.Y;
        if (drop >= height) return false;
        float duration = (Mathf.Sqrt(speed * speed + 2 * SteelFlow.Gravity * height) - speed) / SteelFlow.Gravity;
        float flight = seconds / duration;
        var at = new Vector3(Mathf.Lerp(start.X, target.X, flight), start.Y - drop, start.Z);
        var basis = new Basis(Vector3.Back, -TipAngle * (1 - Mathf.SmoothStep(0, 1, flight))) * new Basis(Vector3.Up, Mathf.Pi / 2);
        bar.Transform = pan.AffineInverse() * new Transform3D(basis.Scaled(Vector3.One * BarScale), at);
        return true;
    }

    private static Vector3 Seat(Thing furnace, int index) {
        float baseY = Level(furnace.PotBars - furnace.UnmeltedBars);
        return IndustrialCokeFurnaceShape.PotCenter + new Vector3((2.5f - index % PanSize) * .144f,
            baseY + (index / PanSize + .5f) * BarHeight, 0);
    }

    private static float Level(float bars) => Mathf.Lerp(IndustrialCokeFurnaceShape.FloorY, IndustrialCokeFurnaceShape.FullY, bars / Capacity);

    private static void Pot(IndustrialCokeFurnaceProp prop, Thing furnace, float bars, int landed, float dt, bool watched) {
        float heat = furnace.Heat / World.SteelHeat;
        float liquid = furnace.MeltSeconds / MeltTime;
        float molten = bars - furnace.UnmeltedBars;
        Span<float> heights = stackalloc float[PanSize];
        heights.Clear();
        for (int i = 0; i < prop.PotIngots.Length; i++) {
            var bar = prop.PotIngots[i];
            bool warm = watched && bar.Visible;
            bar.Visible = i < furnace.UnmeltedBars + landed;
            if (!bar.Visible) continue;
            int column = i % PanSize;
            float delay = (column * 5 % PanSize) * .048f + i / PanSize * .038f;
            float melt = i < furnace.UnmeltedBars ? Mathf.SmoothStep(delay, .80f + .63f * delay, liquid) : 0;
            molten += melt;
            bar.Visible = melt < 1;
            if (!bar.Visible) continue;
            float hot = i < furnace.UnmeltedBars ? Mathf.SmoothStep(delay, 1, heat) : 0;
            var color = Ingot.Lerp(HotSteel, hot * hot).Lerp(LiquidSteel, melt);
            var steel = prop.IngotSteel[i];
            steel.AlbedoColor = warm ? steel.AlbedoColor.Lerp(color, 1 - Mathf.Exp(-6 * dt)) : color;
            float depth = 1 - melt;
            heights[column] += depth * BarHeight;
            bar.Scale = new Vector3(1 - .28f * melt, depth, 1 - .26f * melt);
            bar.Position = IndustrialCokeFurnaceShape.PotCenter + new Vector3((2.5f - column) * .144f, heights[column], 0);
        }
        float level = Level(molten);
        prop.Pool.Visible = molten > .0001f;
        prop.Pool.Position = IndustrialCokeFurnaceShape.PotCenter + Vector3.Up * level;
        float glow = furnace.UnmeltedBars > 0 && furnace.PotBars > furnace.UnmeltedBars ? heat : liquid;
        var pool = ColdSteel.Lerp(HotSteel, heat * heat).Lerp(LiquidSteel, glow);
        prop.PotSteel.AlbedoColor = watched ? prop.PotSteel.AlbedoColor.Lerp(pool, 1 - Mathf.Exp(-6 * dt)) : pool;
        foreach (var bar in prop.PotIngots)
            if (bar.Visible) bar.Position += Vector3.Up * level;
    }

    private static void Tap(IndustrialCokeFurnaceProp prop, float time, float stop, float close) {
        float open = OpenTap * PourSeconds;
        float release = stop == 0 ? close : Mathf.Min(stop, GreenEnd) * PourSeconds;
        float turn = Stroke(time, open - .16f, open + .18f, release, close + .14f);
        prop.Crank.Rotation = Vector3.Right * (CrankLift * turn);
        prop.Gate.Position = new Vector3(0, .981f + .164f * Mathf.Sin(CrankLift * turn), .413f);
        float head = Mathf.Clamp((time - open) / SteelFlow.ChannelTime, 0, 1);
        float tail = Mathf.Clamp((time - close) / SteelFlow.ChannelTime, 0, 1);
        prop.TapFlow.Visible = head > tail;
        if (!prop.TapFlow.Visible) return;
        prop.TapFlow.Position = IndustrialCokeFurnaceShape.Tap.Lerp(IndustrialCokeFurnaceShape.Spout, (head + tail) * .5f);
        prop.TapFlow.Scale = new Vector3(1, 1, head - tail);
    }

    // The link raises the back of the mold. Its front wall folds down before the casting slides out.
    private static Transform3D Tip(IndustrialCokeFurnaceProp prop, float tip, float remelt) {
        float angle = MoldAngle * Stroke(tip, .23f, .48f, .68f, .89f);
        var tilt = new Basis(Vector3.Right, angle);
        prop.MoldLever.Basis = tilt;
        prop.MoldLink.Position = prop.MoldLever.Transform * LinkPin;
        prop.Mold.Transform = new Transform3D(tilt, MoldHinge + tilt * (MoldSurface - MoldHinge));
        prop.FrontWall.Rotation = Vector3.Right * (Mathf.Pi / 2 * Stroke(tip, .23f, .40f, .76f, .89f));

        float back = Stroke(remelt, .18f, .35f, .81f, .95f);
        prop.ReturnLever.Rotation = Vector3.Back * (.25f * back);
        float across = Stroke(remelt, .35f, .45f, .74f, .81f);
        prop.ReturnTray.Position = Output + Vector3.Up * (.35f * back) + Vector3.Forward * (.57f * across);

        // The lower flange leaves the bed first. The casting levels out on the lowered wall.
        float slide = Mathf.SmoothStep(SlideOut, .68f, tip);
        float flat = Mathf.SmoothStep(.42f, .57f, tip);
        var foot = prop.Mold.Transform * (Vector3.Down * MoldSurface.Y);
        float lift = MoldHinge.Y * Mathf.SmoothStep(.23f, .38f, tip);
        float at = Mathf.Lerp(foot.Z, OutputCenter.Y, slide);
        float height = Mathf.Lerp(foot.Y + lift * tilt.Y.Y, MoldHinge.Y, flat)
            - MoldHinge.Y * Mathf.SmoothStep(.54f, .68f, tip);
        return new Transform3D(new Basis(Vector3.Right, angle * (1 - flat)), new Vector3(0, height, at));
    }

    private static float Cast(IndustrialCokeFurnaceProp prop, float spread, float fraction, float heat, float split, float tip, float remelt) {
        var support = Tip(prop, tip, remelt);
        prop.FilledMold.Visible = split == 0 && spread > 0;
        prop.Defective.Visible = split > 0 && remelt < .78f;
        float depth = Mathf.SmoothStep(0, 1, spread);
        prop.CastingSteel.EmissionEnergyMultiplier = (split == 1 ? 0 : heat) * 1.45f;
        if (prop.FilledMold.Visible) {
            float top = Mathf.Lerp(SteelFlow.Bed, SteelFlow.Top, depth);
            var scale = new Vector3(Mathf.Max(.001f, spread), Mathf.Lerp(.028f, 1, depth), 1);
            prop.FilledMold.Transform = support * new Transform3D(Basis.Identity.Scaled(scale), Vector3.Up * (top - .15f * scale.Y));
        }
        if (prop.Defective.Visible) {
            prop.Defective.Transform = tip == 1 ? prop.ReturnTray.Transform : support;
            // The fracture opens at the height the pour reached. A short casting cannot grow while cooling.
            float fill = Mathf.SmoothStep(0, 1, fraction);
            float top = Mathf.Lerp(SteelFlow.Bed, SteelFlow.Top, fill);
            float scale = Mathf.Lerp(.028f, 1, fill) * 1.46f;
            float y = Mathf.Lerp(top - .193f * scale, .018f, split);
            for (int i = 0; i < 2; i++) {
                float feed = remelt - .15f * i;
                float center = Mathf.SmoothStep(.44f, .55f, feed);
                float enter = .36f * Mathf.SmoothStep(.43f, .51f, feed) + 1.04f * Mathf.SmoothStep(.51f, .63f, feed);
                int side = 2 * i - 1;
                var piece = prop.Halves[i];
                piece.Scale = new Vector3(fraction * Mathf.Lerp(1.14f, 1, split), scale, 1);
                piece.Position = new Vector3(Mathf.Lerp(side * .80f * fraction, 0, center), y, -enter);
                piece.Rotation = new(0, side * .022f * split * (1 - center), side * .023f * split * (1 - center));
            }
        }
        return Mathf.Lerp(SteelFlow.Bed, SteelFlow.Top, depth);
    }

    internal static float Stroke(float progress, float start, float lifted, float lower, float end) =>
        Mathf.SmoothStep(start, lifted, progress) * (1 - Mathf.SmoothStep(lower, end, progress));
}
