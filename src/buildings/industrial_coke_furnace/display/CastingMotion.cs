using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;
using static ChopChopMeow.IndustrialCokeFurnaceProp;

namespace ChopChopMeow;

/// <summary>Follows a charge from the loading pan to the ladle, then into the mold or onto the ground.</summary>
internal sealed class CastingMotion {
    private readonly float[] barTravel = new float[Lanes * 2];
    private float cokeTravel;
    private CastingPhase? lastPhase;
    private float progress, release, spillHeat;
    private const float SettleSeconds = .4f;
    private CastingOutcome outcome;

    internal void Show(IndustrialCokeFurnaceProp prop, Thing furnace, CastingOutcome draw, float dt, bool watched) {
        var phase = furnace.Casting?.Phase;
        // If an operator walks off the job the charge stays at the preceding stage. Settle the moving parts back there.
        bool interrupted = watched && (lastPhase, phase) is (CastingPhase.Refilling, null)
            or (CastingPhase.Pouring, CastingPhase.Molten) or (CastingPhase.Remelting, CastingPhase.Defective);
        if (interrupted && release < 1) {
            release = Mathf.MoveToward(release, 1, dt / SettleSeconds);
            phase = lastPhase;
        } else {
            lastPhase = phase;
            progress = furnace.Progress;
            outcome = draw;
            release = 0;
        }
        // Ease the current pose home. Running the whole pour backward would start a second stream.
        float held = 1 - Mathf.SmoothStep(0, 1, release);
        float refill = phase == CastingPhase.Refilling ? progress : 0;
        float remelt = phase == CastingPhase.Remelting ? progress * held : 0;
        float pour = phase == CastingPhase.Pouring ? progress : 0;
        Load(prop, furnace, refill, remelt, dt, watched, held);
        bool spill = pour > 0 && outcome == CastingOutcome.Spill;
        float spread = spill ? 0 : Mathf.SmoothStep(.39f, .755f, pour) * held;
        bool defective = phase is CastingPhase.Defective or CastingPhase.Remelting || spread > 0 && outcome == CastingOutcome.Defective;
        float heat = 1 - Mathf.SmoothStep(.72f, .99f, pour);
        var landing = Cast(prop, spread, heat, defective, remelt);
        LadleFlow(prop, phase, pour, landing, held, spill);
        float pool = prop.Spill.Update(spill ? pour : 0, release * SettleSeconds, held);
        bool waste = furnace.Inventory[Waste] > 0;
        if (spill) spillHeat = held * Mathf.SmoothStep(0, .09f, pool);
        else spillHeat = watched && waste ? Mathf.MoveToward(spillHeat, 0, dt * .9f) : 0;
        prop.WasteOnGround.Visible = waste || pool > 0;
        if (prop.WasteOnGround.Visible) prop.WasteOnGround.Scale = waste ? Vector3.One : Vector3.One * Mathf.Sqrt(pool);
        prop.SpillSteel.EmissionEnergyMultiplier = spillHeat * 1.45f;
    }

    internal static Transform3D PanAt(float refill) {
        var tilt = new Basis(Vector3.Right, -.57f * Stroke(refill, .26f, .52f, .70f, .84f));
        return new Transform3D(tilt, PanHinge + tilt * (Vector3.Back * .325f));
    }

    private void Load(IndustrialCokeFurnaceProp prop, Thing furnace, float refill, float remelt, float dt, bool watched, float held) {
        var pan = PanAt(refill);
        if (held < 1) pan = PanAt(0).InterpolateWith(pan, held);
        prop.Pan.Transform = pan;
        // Only stage the next charge when the furnace is free. A remelt takes Coke and the broken casting.
        var phase = furnace.Casting?.Phase;
        bool loading = phase is null or CastingPhase.Refilling;
        int count = loading ? furnace.Inventory[SteelBar] : 0;
        bool any = false;
        for (int i = 0; i < prop.Bars.Length; i++) {
            int lane = i % Lanes;
            float start = .375f + .048f * lane;
            // Each upper bar travels with its support until both are inside the opening.
            float travel = barTravel[i] = Feed(barTravel[i], i < count, Mathf.SmoothStep(start, start + .17f, refill));
            var bar = prop.Bars[i];
            bar.Visible = travel < 1;
            if (!bar.Visible) continue;
            any = true;
            bar.Position = new Vector3((lane - 1) * .155f, (i / Lanes + .5f) * BarHeight, -.062f - .56f * travel);
        }
        prop.PanBars.Visible = any;
        bool fuel = (loading || phase is CastingPhase.Defective or CastingPhase.Remelting) && furnace.Inventory[BeehiveCokeOven.Coke] > 0;
        float slide = Mathf.SmoothStep(.53f, .70f, refill) + Mathf.SmoothStep(.28f, .46f, remelt);
        cokeTravel = Feed(cokeTravel, fuel, slide);
        prop.PanCoke.Visible = cokeTravel < 1;
        // Fresh Coke comes up from the bin under the front edge, clear of the bars already on the pan.
        var feed = slide > 0 || held < 1 ? Vector3.Forward * .67f : Vector3.Down * .11f;
        prop.PanCoke.Position = new Vector3(0, -.006f, .25f) + feed * cokeTravel;

        float Feed(float previous, bool loaded, float slide) {
            if (loaded && slide > 0 && held == 1) return slide;
            float target = loaded ? 0 : 1;
            return watched ? Mathf.MoveToward(previous, target, dt * 2.4f) : target;
        }
    }

    private void LadleFlow(IndustrialCokeFurnaceProp prop, CastingPhase? phase, float pour, Vector3 landing, float held, bool spill) {
        float melt = phase == CastingPhase.Melting ? progress : 0;
        float tilt = spill ? MoldSpill.Tilt(pour) : (.168f * Mathf.SmoothStep(.23f, .33f, pour) + .722f * Mathf.SmoothStep(.33f, .68f, pour))
            * (1 - Mathf.SmoothStep(.726f, .86f, pour));
        tilt *= held;
        prop.Ladle.Rotation = Vector3.Right * tilt;
        float fill = phase switch {
            CastingPhase.Molten => 1,
            CastingPhase.Pouring => pour < (spill ? MoldSpill.Stop : .68f) ? 1 : 1 - held,
            _ => Mathf.SmoothStep(.803f, .994f, melt)
        };
        prop.Pool.Update(fill, tilt);

        // The leading edge travels down each channel before it falls. The tail follows after the supply stops.
        Channel(prop.TapFlow, new(0, 1.059f, .03f), new(0, 1.038f, .27f), melt, .77f, .79f, .96f, .98f);
        var lip = IndustrialCokeFurnaceShape.Spout + Vector3.Up * .006f;
        // When the handle is released early, drain only the steel already in motion.
        float drain = Mathf.SmoothStep(0, .26f, release);
        float start = spill ? MoldSpill.Start : .346f, stop = spill ? MoldSpill.Stop : .684f;
        Channel(prop.LipFlow, lip - Vector3.Back * .05f, lip, pour, start - .016f, start, stop - .016f, stop, drain);
        if (spill) prop.Stream.Hide();
        else if (phase == CastingPhase.Melting) {
            var pool = LadlePivot + new Vector3(0, Mathf.Lerp(IndustrialCokeFurnaceShape.FloorY, .10f, fill), -.08f);
            Stream(prop.Stream, new(0, 1.038f, .27f), pool, melt, .79f, .803f, .98f, .994f);
        } else Stream(prop.Stream, prop.Ladle.Transform * lip, landing, pour, start, .39f, stop, .726f, drain);
    }

    private static void Channel(MeshInstance3D flow, Vector3 from, Vector3 to, float time, float start, float full, float stop, float end, float drain = 0) {
        float head = Mathf.SmoothStep(start, full, time), tail = Mathf.Lerp(Mathf.SmoothStep(stop, end, time), 1, drain);
        flow.Visible = head > tail;
        if (!flow.Visible) return;
        flow.Position = from.Lerp(to, (head + tail) * .5f);
        flow.Scale = new Vector3(1, 1, head - tail);
    }

    private static void Stream(MeshInstance3D stream, Vector3 from, Vector3 to, float time, float start, float full, float stop, float end, float drain = 0) {
        stream.Visible = time > start && time < end && drain < 1;
        if (!stream.Visible) return;
        float head = Mathf.Lerp(Mathf.Clamp((time - start) / (full - start), 0, 1), 1, drain);
        float tail = Mathf.Lerp(Mathf.Clamp((time - stop) / (end - stop), 0, 1), 1, drain);
        var top = from.Lerp(to, tail * tail);
        var bottom = from.Lerp(to, head * head);
        var line = top - bottom;
        float width = Stroke(time, start, full, stop - .04f, end) * (1 - drain);
        stream.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, (from - to).Normalized()))
            .ScaledLocal(new Vector3(width, line.Length() + .016f * width, width)), (top + bottom) * .5f);
    }

    private static Vector3 Cast(IndustrialCokeFurnaceProp prop, float spread, float heat, bool defective, float remelt) {
        float back = Stroke(remelt, .23f, .39f, .71f, .85f);
        prop.ReturnTray.Position = MoldSurface + ReturnTravel * back;
        prop.ReturnLever.Rotation = Vector3.Back * (.25f * back);
        bool returning = defective && spread == 0;
        prop.FilledMold.Visible = !defective && spread > 0;
        prop.Defective.Visible = defective && remelt < .71f;
        if (returning) { spread = 1; heat = 0; }
        float depth = Mathf.SmoothStep(0, .85f, spread);
        if (spread > 0) {
            prop.CastingSteel.EmissionEnergyMultiplier = heat * 1.45f;
            var casting = defective ? prop.Defective : prop.FilledMold;
            casting.Scale = new Vector3(Mathf.Max(.001f, spread), Mathf.Lerp(.028f, 1, depth), 1);
            if (defective) {
                for (int i = 0; i < 2; i++) {
                    // Clear the rear rim and the other half before sliding sideways into the return opening.
                    float feed = remelt - .15f * i;
                    float lift = Mathf.SmoothStep(.30f, .37f, feed);
                    float center = Mathf.SmoothStep(.39f, .49f, feed);
                    float enter = .34f * Mathf.SmoothStep(.355f, .415f, feed) + .65f * Mathf.SmoothStep(.465f, .56f, feed);
                    int side = 2 * i - 1;
                    var piece = prop.Halves[i];
                    piece.Position = new Vector3(Mathf.Lerp(side * .80f, i == 0 ? -.048f : 0, center), .04f + .109f * lift, -enter);
                    piece.Rotation = new(0, side * .022f * (1 - lift), side * .036f * (1 - lift));
                }
            } else prop.FilledMold.Position = MoldSurface + Vector3.Up * (.05f * depth);
        }
        return MoldSurface + Vector3.Up * (depth * (defective ? .22f : .20f));
    }

    internal static float Stroke(float progress, float start, float lifted, float lower, float end) =>
        Mathf.SmoothStep(start, lifted, progress) * (1 - Mathf.SmoothStep(lower, end, progress));
}
