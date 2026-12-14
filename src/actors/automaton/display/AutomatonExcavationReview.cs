using Godot;

namespace ChopChopMeow;

/// <summary>Stages identical fitted mine faces for the Automaton and ordinary worker recordings.</summary>
internal sealed partial class AutomatonExcavationReview(World world, WorldView view, SidePanel panel, string mode) : Node {
    private Thing mine = null!;
    private Thing? actor;
    private Worker? miner;
    private float? started;
    private float stagedAt;

    public override void _Ready() {
        var cliff = Cliff.Of(ThingKind.Iron);
        world.S.Things.RemoveAll(t => t.TakesGround && t.Pos.DistanceSquaredTo(cliff.MineSpot) < 36);
        world.S.Workers.Clear();
        world.S.Wolves.Clear();
        world.S.DensDestroyed = (1 << WolfPatrols.Dens.Length) - 1;
        world.S.Time = world.Data.DaySeconds * .2f;
        stagedAt = world.Time;
        mine = world.Add(ThingKind.Mine, cliff.MineSpot);
        mine.MineStage = MineStage.Open;
        var passage = new MinePassage(mine);
        world.Player = passage.At(-4.4f, 1.5f);
        var spawn = passage.At(-2.6f, -.8f);
        if (mode == "worker") {
            world.S.Backpack.Add(Inventory.Coins, 100);
            miner = new Worker { Id = world.S.NextId++, Name = "Rowan", Pos = spawn, Tool = "steel_pick" };
            world.S.Workers.Add(miner);
        } else {
            actor = world.Add(ThingKind.Automaton, spawn);
            actor.Automaton!.Supplies.Add(SteamEngineSlot.Coal, 2);
            actor.Automaton.Supplies.Add(Water.Liquid, 2);
        }
        view.CameraOn = passage.At(1.05f);
        view.Zoom = Launch.Number("--zoom", 2.2f);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", 48);
        GD.Print($"Excavation review ({mode}): fitted iron mine, one supplied actor, normal game time.");
        if (mode == "manual") { panel.Select(actor!); SetProcess(false); return; }
        panel.Select(mine);
        GetTree().CreateTimer(1).Timeout += () => {
            if (miner != null) world.SetDuty(miner, mine, JobKind.Mine, true);
            else world.AutomatonExcavation.Start(actor!, mine);
        };
    }

    public override void _Process(double delta) {
        bool working = miner?.WorkState == WorkerWorkState.Digging || actor?.Automaton?.Excavation?.Stage == ExcavationStage.Working;
        if (started == null && working) {
            started = world.Time;
            GD.Print($"Excavation review ({mode}): first work tick at {world.Time - stagedAt:0.00} s.");
        }
        if (started is not float first || mine.MineExcavated < 4) return;
        var passage = new MinePassage(mine);
        GD.Print($"Excavation review ({mode}): four layers, {passage.OpenLength - MinePassage.StarterLength:0.00} m, "
            + $"{mine.Output!["stone"]} stone, {world.Time - first:0.00} s from first work tick.");
        if (miner != null) world.SetDuty(miner, mine, JobKind.Mine, false);
        else world.AutomatonExcavation.Stop(actor!);
        SetProcess(false);
    }
}
