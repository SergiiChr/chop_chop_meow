using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;

namespace ChopChopMeow;

/// <summary>Sets up deterministic attempts for reviewing the furnace's work and incidents in the real game window.</summary>
internal sealed partial class IndustrialCokeFurnaceReview(World world, WorldView view, SidePanel panel, Control ui, string mode) : Node {
    private Thing furnace = null!;
    private Worker? operatorWorker;
    private bool startedRemelt, startedCarry;
    private int lastPour = -1;
    private int firstAttempt;

    public override void _Ready() {
        // The waiting worker is already beside the mold when a spill reaches the ground.
        var at = mode is "spill" or "skilled" ? Terrain.Spawn - SpillCenter - new Vector2(.78f, -.35f) : Terrain.Spawn + new Vector2(0, -3);
        world.S.Time = world.Data.DaySeconds * .14f;
        world.S.Things.RemoveAll(t => t.Kind != ThingKind.Water && !t.IsPage && t.Pos.DistanceSquaredTo(at) < 64);
        world.S.Workers.Clear();
        var outcome = mode is "spill" or "skilled" ? CastingOutcome.Spill
            : mode is "defect" or "remelt" ? CastingOutcome.Defective : CastingOutcome.Sound;
        furnace = world.Add(ThingKind.IndustrialCokeFurnace, at);
        if (Launch.Value("--mold") is string mold && world.Data.Castings.ContainsKey(mold)) furnace.CastingMold = mold;
        while (PourOutcome(furnace.Id, furnace.BatchNumber) != outcome || RefillBurn(furnace.Id, furnace.BatchNumber) != (mode is "refill-burn" or "skilled")
            || mode == "remelt" && (PourOutcome(furnace.Id, furnace.BatchNumber + 1) != CastingOutcome.Sound || RefillBurn(furnace.Id, furnace.BatchNumber + 1))) furnace.BatchNumber++;
        firstAttempt = furnace.BatchNumber;
        world.Player = mode switch {
            "player" or "remelt" => Stand(furnace, CastingAction.Refill),
            "carry-player" => OutputAt(furnace) + new Vector2(-1.8f, .9f),
            "spill" or "skilled" => furnace.ToWorld(SpillCenter + new Vector2(.99f, .38f)),
            _ => at + new Vector2(-2.4f, 2.4f)
        };
        var pattern = world.CokeFurnace.Pattern(furnace);
        int bars = mode is "spill" or "skilled" or "player" ? 13 : pattern.SteelBars;
        if (Launch.Has("--molten")) {
            furnace.PotBars = bars;
            furnace.Heat = World.SteelHeat;
            furnace.MeltSeconds = MeltTime;
            furnace.CokeSeconds = CokeTime;
            furnace.Casting = new(CastingPhase.Molten);
        } else furnace.Inventory.Add(SteelBar, bars);
        if (mode == "production") StageCokeProduction();
        else furnace.Inventory.Add(BeehiveCokeOven.Coke, 1);
        if (mode is not ("player" or "remelt")) {
            operatorWorker = AddWorker("Rowan", Stand(furnace, CastingAction.Refill), mode == "skilled" ? WorkerTier.Skilled : WorkerTier.Base);
            world.S.Milestones.Add("assigned");
            GetTree().CreateTimer(.65).Timeout += () => world.SetDuty(operatorWorker, furnace, JobKind.OperateCokeFurnace, true);
        }
        if (mode is "spill" or "skilled") AddWorker("Hazel", Terrain.Spawn, WorkerTier.Base);
        if (mode == "carry") AddWorker("Hazel", at + new Vector2(-2.12f, 1.1f), WorkerTier.Base);
        world.Look();
        view.Zoom = Launch.Number("--zoom", mode == "production" ? 1.95f : 2.57f);
        view.CameraOn = at + (mode == "production" ? new Vector2(-2.5f, .25f) : Launch.Has("--molten") ? MoldCenter : new Vector2(0, .25f));
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        view.CameraPitch = Launch.Number("--camera-pitch", 36);
        if (Launch.Has("--panel") || mode == "remelt") panel.Select(furnace); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Hide();
        if (mode == "remelt") GetTree().CreateTimer(.65).Timeout += () => world.CokeFurnace.Operate(furnace, CastingAction.Refill);
    }

    private void StageCokeProduction() {
        var oven = world.Add(ThingKind.BeehiveCokeOven, furnace.Pos + Vector2.Left * 5);
        oven.Inventory.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
        var loader = AddWorker("Marta", BeehiveCokeOven.Stand(oven), WorkerTier.Skilled);
        var hauler = AddWorker("Hazel", furnace.Pos + new Vector2(-2.8f, 2), WorkerTier.Base);
        GetTree().CreateTimer(.65).Timeout += () => {
            world.SetDuty(loader, oven, JobKind.LoadCokeOven, true);
            world.SetDuty(hauler, furnace, JobKind.Haul, true);
        };
    }

    public override void _Process(double delta) {
        if (mode == "remelt" && furnace.Casting is { Phase: CastingPhase.Molten } && lastPour != furnace.BatchNumber) {
            lastPour = furnace.BatchNumber;
            panel.Player.HoldTap(true);
        }
        if (mode == "remelt" && furnace.Casting is { Phase: CastingPhase.Pouring, StopAt: 0 }
            && furnace.Progress >= (startedRemelt ? (GreenStart + GreenEnd) / 2 : .34f)) {
            panel.Player.HoldTap(false);
        }
        if (mode == "remelt" && !startedRemelt && furnace.Casting is { Phase: CastingPhase.Defective }) {
            startedRemelt = true;
            GetTree().CreateTimer(2).Timeout += () => panel.Player.OperateCokeFurnace(furnace, CastingAction.Remelt);
        }
        if (mode == "carry" && !startedCarry && furnace.BatchNumber > firstAttempt && world.ThingsOf(ThingKind.SteelBeam) is { Count: > 0 } beams) {
            startedCarry = true;
            world.HeavyCarry.Start(beams[0], OutputAt(furnace) + Vector2.Down * 3, withPlayer: false);
        }
        if (mode == "carry-player" && !startedCarry && world.ThingsOf(ThingKind.SteelBeam) is { Count: > 0 } cast) {
            startedCarry = true;
            panel.Select(cast[0]);
        }
    }

    private Worker AddWorker(string name, Vector2 at, WorkerTier tier) {
        var worker = new Worker { Id = world.S.NextId++, Name = name, Pos = at, Tier = tier };
        world.S.Workers.Add(worker);
        return worker;
    }
}
