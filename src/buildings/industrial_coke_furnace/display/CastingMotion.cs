using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceProp;

namespace ChopChopMeow;

/// <summary>The pan loads the pot. The tap draws down its level as the mold fills.</summary>
internal sealed class CastingMotion {
    private readonly float[] barTravel = new float[PanSize];
    private float cokeTravel, shownBars = -1, glow;
    private static readonly Color Ingot = new("657c86"), ColdSteel = new("453e3d"), HotSteel = new("ff661f"), LiquidSteel = new("ffca69");
    private CastingPhase? lastPhase;
    private float progress, release, spillHeat;
    private const float SettleSeconds = .4f;

    internal void Show(IndustrialCokeFurnaceProp prop, Thing furnace, int full, float dt, bool watched) {
        var phase = furnace.Casting?.Phase;
        bool interrupted = watched && (lastPhase == CastingPhase.Refilling && phase != lastPhase && progress < .82f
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
        float refill = phase == CastingPhase.Refilling ? progress : 0;
        float remelt = phase == CastingPhase.Remelting ? progress * held : 0;
        float pour = phase == CastingPhase.Pouring ? progress * held : 0;
        Load(prop, furnace, refill, dt, watched, held);

        float stop = furnace.Casting?.StopAt ?? 0;
        bool spill = Outcome(stop) == CastingOutcome.Spill;
        float close = SteelFlow.Shut(full, stop) * PourSeconds;
        float time = pour * PourSeconds;
        float bars = Remaining(furnace, full);
        if (watched && shownBars >= 0) shownBars = Mathf.MoveToward(shownBars, bars, dt * 6);
        else shownBars = bars;
        Pot(prop, furnace, shownBars, watched, dt);
        Tap(prop, time, stop, close);

        bool broken = phase is CastingPhase.Defective or CastingPhase.Remelting;
        float fraction = (broken ? furnace.Casting!.Value.Bars : Poured(full, stop)) / (float)full;
        // The leading edge falls to the bed. Later steel has a shorter drop onto the rising beam.
        float arrival = Mathf.Clamp(Mathf.InverseLerp(SteelFlow.Impact, SteelFlow.Filled, time), 0, 1);
        float spread = SteelFlow.Drawn(full, stop, Mathf.Lerp(OpenTap, GreenEnd, arrival)) / full;
        float heat = 1 - Mathf.SmoothStep(spill ? .91f : .75f, 1, pour);
        // The two halves separate as the steel cools. The entire top flange stays full through the overflow.
        float split = broken ? 1 : stop != 0 && Outcome(stop) != CastingOutcome.Sound ? Mathf.SmoothStep(spill ? .92f : .7f, .997f, pour) : 0;
        float height = Cast(prop, spread, fraction, heat, split, remelt);
        float pool = prop.Flow.Update(time, close, height, spill);
        bool waste = furnace.Inventory[Waste] > 0;
        if (spill) spillHeat = Mathf.SmoothStep(0, .09f, pool);
        else spillHeat = watched && waste ? Mathf.MoveToward(spillHeat, 0, dt * .9f) : 0;
        prop.WasteOnGround.Visible = waste || pool > 0;
        if (prop.WasteOnGround.Visible) prop.WasteOnGround.Scale = waste ? Vector3.One : Vector3.One * Mathf.Sqrt(pool);
        prop.SpillSteel.EmissionEnergyMultiplier = spillHeat * 1.45f;
    }

    internal static Transform3D PanAt(float refill) {
        var tilt = new Basis(Vector3.Right, -.57f * Stroke(refill, .26f, .52f, .70f, .84f));
        return new Transform3D(tilt, PanHinge + tilt * (Vector3.Back * .325f));
    }

    private void Load(IndustrialCokeFurnaceProp prop, Thing furnace, float refill, float dt, bool watched, float held) {
        var pan = PanAt(refill);
        if (held < 1) pan = PanAt(0).InterpolateWith(pan, held);
        prop.Pan.Transform = pan;
        var phase = furnace.Casting?.Phase;
        bool loading = phase is not (CastingPhase.Pouring or CastingPhase.Defective or CastingPhase.Remelting);
        int count = loading ? Mathf.Min(furnace.Inventory[SteelBar], Capacity - furnace.PotBars) : 0;
        if (phase == CastingPhase.Refilling) count = Mathf.Min(count, furnace.Casting!.Value.Bars);
        bool any = false;
        for (int i = 0; i < prop.Bars.Length; i++) {
            int lane = i % Lanes;
            float start = .375f + .048f * lane;
            // Each upper bar travels with its support until both are inside the opening.
            float slide = Mathf.SmoothStep(start, start + .17f, refill);
            float travel = barTravel[i] = Feed(barTravel[i], i < count, slide);
            var bar = prop.Bars[i];
            bar.Visible = travel < 1;
            if (!bar.Visible) continue;
            any = true;
            // Lift the next stack out of the magazine. Only a tipped pan sends bars down the chute.
            var path = slide > 0 || held < 1 ? Vector3.Forward * .56f : Vector3.Down * (2 * BarHeight + .035f);
            bar.Position = new Vector3((lane - 1) * .155f, (i / Lanes + .5f) * BarHeight, -.062f) + path * travel;
        }
        prop.PanBars.Visible = any;
        bool fuel = loading && furnace.CokeSeconds <= 0 && furnace.Inventory[BeehiveCokeOven.Coke] > 0;
        float cokeSlide = Mathf.SmoothStep(.53f, .70f, refill);
        cokeTravel = Feed(cokeTravel, fuel, cokeSlide);
        prop.PanCoke.Visible = cokeTravel < 1;
        // Fresh Coke comes up from the bin under the front edge, clear of the bars already on the pan.
        var feed = cokeSlide > 0 || held < 1 ? Vector3.Forward * .67f : Vector3.Down * .11f;
        prop.PanCoke.Position = new Vector3(0, -.006f, .25f) + feed * cokeTravel;

        float Feed(float previous, bool loaded, float slide) {
            if (loaded && slide > 0 && held == 1) return slide;
            float target = loaded ? 0 : 1;
            return watched ? Mathf.MoveToward(previous, target, dt * 2.4f) : target;
        }
    }

    private void Pot(IndustrialCokeFurnaceProp prop, Thing furnace, float bars, bool watched, float dt) {
        const float floor = IndustrialCokeFurnaceShape.FloorY;
        var center = IndustrialCokeFurnaceShape.PotCenter;
        float heat = furnace.Heat / World.SteelHeat;
        float liquid = furnace.MeltSeconds / MeltTime;
        glow = watched ? Mathf.MoveToward(glow, liquid, dt * .65f) : liquid;
        float height = Mathf.Lerp(floor, IndustrialCokeFurnaceShape.FullY, bars / Capacity);
        float ingots = Mathf.Clamp(furnace.UnmeltedBars - (furnace.PotBars - bars), 0, PanSize);
        float solid = ingots * (1 - liquid);
        float level = height - solid * (IndustrialCokeFurnaceShape.FullY - floor) / Capacity;
        prop.Pool.Visible = level > floor + .0001f;
        prop.Pool.Position = center + Vector3.Up * level;
        prop.PotSteel.AlbedoColor = ColdSteel.Lerp(HotSteel, heat * heat).Lerp(LiquidSteel, glow);

        // The side feed pushes each fresh ingot into the pot. Steel rises around the hot bars as they sink.
        prop.IngotSteel.AlbedoColor = Ingot.Lerp(HotSteel, heat * heat).Lerp(LiquidSteel, liquid);
        for (int i = 0; i < prop.PotIngots.Length; i++) {
            var bar = prop.PotIngots[i];
            bar.Visible = i < ingots && liquid < 1;
            if (!bar.Visible) continue;
            float x = (ingots - i - 3.5f) * .144f;
            bar.Position = center + new Vector3(x, level + BarHeight * (1 - liquid), 0);
        }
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

    private static float Cast(IndustrialCokeFurnaceProp prop, float spread, float fraction, float heat, float split, float remelt) {
        float back = Stroke(remelt, .23f, .39f, .71f, .85f);
        prop.ReturnTray.Position = MoldSurface + ReturnTravel * back;
        prop.ReturnLever.Rotation = Vector3.Back * (.25f * back);
        prop.FilledMold.Visible = split == 0 && spread > 0;
        prop.Defective.Visible = split > 0 && remelt < .71f;
        float depth = Mathf.SmoothStep(0, 1, spread);
        prop.CastingSteel.EmissionEnergyMultiplier = (split == 1 ? 0 : heat) * 1.45f;
        if (prop.FilledMold.Visible) {
            float top = Mathf.Lerp(SteelFlow.Bed, SteelFlow.Top, depth);
            prop.FilledMold.Scale = new Vector3(Mathf.Max(.001f, spread), Mathf.Lerp(.028f, 1, depth), 1);
            prop.FilledMold.Position = MoldSurface + Vector3.Up * (top - MoldSurface.Y - .15f * prop.FilledMold.Scale.Y);
        }
        if (prop.Defective.Visible) {
            for (int i = 0; i < 2; i++) {
                float feed = remelt - .15f * i;
                float lift = Mathf.SmoothStep(.30f, .365f, feed);
                float center = Mathf.SmoothStep(.39f, .49f, feed);
                float enter = .34f * Mathf.SmoothStep(.355f, .415f, feed) + .65f * Mathf.SmoothStep(.465f, .56f, feed);
                float lower = Mathf.SmoothStep(.385f, .47f, feed);
                int side = 2 * i - 1;
                var piece = prop.Halves[i];
                // Start at the same steel level as the hot casting and lift clear of the mold wall on return.
                float top = Mathf.Lerp(SteelFlow.Bed, SteelFlow.Top, Mathf.SmoothStep(0, 1, fraction));
                float scale = Mathf.Lerp(Mathf.Max(.05f, (top - SteelFlow.Bed) / .19f), .95f, split);
                float y = Mathf.Lerp(top - MoldSurface.Y - .181f * scale, .013f, split);
                piece.Scale = new Vector3(fraction * Mathf.Lerp(1.14f, 1, split), scale, 1);
                piece.Position = new Vector3(Mathf.Lerp(side * .80f * fraction, i == 0 ? -.048f : 0, center), y + .224f * lift - .106f * lower, -enter);
                piece.Rotation = new(0, side * .022f * split * (1 - lift), side * .036f * split * (1 - lift));
            }
        }
        return Mathf.Lerp(SteelFlow.Bed, SteelFlow.Top, depth);
    }

    internal static float Stroke(float progress, float start, float lifted, float lower, float end) =>
        Mathf.SmoothStep(start, lifted, progress) * (1 - Mathf.SmoothStep(lower, end, progress));
}
