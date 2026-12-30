using Godot;
using static ChopChopMeow.IndustrialCokeFurnace;

namespace ChopChopMeow;

/// <summary>Sets up deterministic attempts for reviewing the furnace's work and incidents in the real game window.</summary>
internal sealed partial class IndustrialCokeFurnaceReview(World world, WorldView view, SidePanel panel, Control ui, string mode) : Node {
    private Thing furnace = null!;
    private Worker? operatorWorker;
    private bool startedRemelt, startedCarry, addedBystander;
    private int firstAttempt;

    public override void _Ready() {
        var at = Terrain.Spawn + new Vector2(0, -3);
        world.S.Time = world.Data.DaySeconds * .14f;
        world.S.Things.RemoveAll(t => t.Kind != ThingKind.Water && !t.IsPage && t.Pos.DistanceSquaredTo(at) < 64);
        world.S.Workers.Clear();
        var outcome = mode is "spill" or "skilled" ? CastingOutcome.Spill
            : mode is "defect" or "remelt" ? CastingOutcome.Defective : CastingOutcome.Sound;
        furnace = world.Add(ThingKind.IndustrialCokeFurnace, at);
        while (PourOutcome(furnace.Id, furnace.BatchNumber) != outcome || RefillBurn(furnace.Id, furnace.BatchNumber) != (mode is "refill-burn" or "skilled")
            || mode == "remelt" && (PourOutcome(furnace.Id, furnace.BatchNumber + 1) != CastingOutcome.Sound || RefillBurn(furnace.Id, furnace.BatchNumber + 1))) furnace.BatchNumber++;
        firstAttempt = furnace.BatchNumber;
        world.Player = mode switch {
            "player" or "remelt" => Stand(furnace, CastingAction.Refill),
            "carry-player" => MoldAt(furnace) + new Vector2(-1.8f, .9f),
            "spill" or "skilled" => furnace.ToWorld(SpillCenter) + Vector2.Down * .87f,
            _ => at + new Vector2(-2.4f, 2.4f)
        };
        var pattern = world.CokeFurnace.Pattern(furnace);
        furnace.Inventory.Add(SteelBar, pattern.SteelBars);
        if (mode == "production") StageCokeProduction();
        else furnace.Inventory.Add(BeehiveCokeOven.Coke, pattern.Coke * (mode == "remelt" ? 2 : 1));
        if (mode is not ("player" or "remelt")) {
            operatorWorker = AddWorker("Rowan", Stand(furnace, CastingAction.Refill), mode == "skilled" ? WorkerTier.Skilled : WorkerTier.Base);
            world.S.Milestones.Add("assigned");
            GetTree().CreateTimer(.65).Timeout += () => world.SetDuty(operatorWorker, furnace, JobKind.OperateCokeFurnace, true);
        }
        if (mode == "carry") AddWorker("Hazel", at + new Vector2(-2.12f, 1.1f), WorkerTier.Base);
        world.Look();
        view.Zoom = Launch.Number("--zoom", mode == "production" ? 2.25f : 3.35f);
        view.CameraOn = at + (mode == "production" ? new Vector2(-1.8f, .25f) : new Vector2(0, .25f));
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        view.CameraPitch = Launch.Number("--camera-pitch", 36);
        if (Launch.Has("--panel")) panel.Select(furnace); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Hide();
        if (mode == "remelt") GetTree().CreateTimer(.65).Timeout += () => world.CokeFurnace.Operate(furnace, CastingAction.Refill);
    }

    private void StageCokeProduction() {
        var oven = world.Add(ThingKind.BeehiveCokeOven, furnace.Pos + Vector2.Left * 4.3f);
        oven.Inventory.Add(BeehiveCokeOven.Coal, BeehiveCokeOven.CoalPerBatch);
        var loader = AddWorker("Marta", BeehiveCokeOven.Stand(oven), WorkerTier.Skilled);
        var hauler = AddWorker("Hazel", furnace.Pos + new Vector2(-2.8f, 2), WorkerTier.Base);
        GetTree().CreateTimer(.65).Timeout += () => {
            world.SetDuty(loader, oven, JobKind.LoadCokeOven, true);
            world.SetDuty(hauler, furnace, JobKind.Haul, true);
        };
    }

    public override void _Process(double delta) {
        if (mode is "spill" or "skilled" && !addedBystander && furnace.Casting is { Phase: CastingPhase.Pouring } && furnace.Progress >= .84f) {
            addedBystander = true;
            AddWorker("Hazel", furnace.ToWorld(SpillCenter) + new Vector2(-.02f, -.29f), WorkerTier.Base);
        }
        if (mode == "remelt" && furnace.Casting is { Phase: CastingPhase.Molten }) {
            world.Player = Stand(furnace, CastingAction.Pour);
            world.CokeFurnace.Operate(furnace, CastingAction.Pour);
        }
        if (mode == "remelt" && !startedRemelt && furnace.Casting is { Phase: CastingPhase.Defective }) {
            startedRemelt = true;
            GetTree().CreateTimer(2).Timeout += () => {
                world.Player = Stand(furnace, CastingAction.Remelt);
                world.CokeFurnace.Operate(furnace, CastingAction.Remelt);
            };
        }
        if (mode == "carry" && !startedCarry && furnace.BatchNumber > firstAttempt && world.ThingsOf(ThingKind.SteelBeam) is { Count: > 0 } beams) {
            startedCarry = true;
            world.HeavyCarry.Start(beams[0], MoldAt(furnace) + Vector2.Down * 3, withPlayer: false);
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
