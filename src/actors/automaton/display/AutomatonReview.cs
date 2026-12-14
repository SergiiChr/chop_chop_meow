using System;
using Godot;

namespace ChopChopMeow;

/// <summary>Runs the Automaton production path with a prepared work site and supplied raw stock and engines.</summary>
internal sealed partial class AutomatonReview(World world, WorldView view, SidePanel panel, string mode) : Node {
    private readonly Vector2 site = new(26, 26);
    private Thing workshop = null!, furnace = null!, press = null!;
    private int castings, observedStep = -1;
    private bool pressing, inWorkshop;
    private Thing? completed;
    private string water = "";

    public override void _Ready() {
        world.S.Things.RemoveAll(t => t.TakesGround && t.Pos.DistanceSquaredTo(site) < 16 * 16);
        world.S.Workers.Clear();
        world.S.Wolves.Clear();
        world.S.DensDestroyed = (1 << WolfPatrols.Dens.Length) - 1;
        world.S.Time = world.Data.DaySeconds * (mode == "skilled" ? .31f : .13f);
        workshop = world.Add(ThingKind.Workshop, site);
        furnace = world.Add(ThingKind.IndustrialCokeFurnace, site + new Vector2(6.4f, -.5f));
        press = world.Add(ThingKind.SteamPress, site + new Vector2(5.4f, 5.4f));
        while (IndustrialCokeFurnace.RefillBurn(furnace.Id, furnace.BatchNumber) ||
            IndustrialCokeFurnace.RefillBurn(furnace.Id, furnace.BatchNumber + 1) ||
            IndustrialCokeFurnace.PourOutcome(furnace.Id, furnace.BatchNumber) != CastingOutcome.Sound ||
            IndustrialCokeFurnace.PourOutcome(furnace.Id, furnace.BatchNumber + 1) != CastingOutcome.Sound) furnace.BatchNumber++;

        world.Schematics.RevealForbiddenSteamDiscoveries();
        world.S.Backpack.Add(Schematics.ForbiddenSteamDiscoveries, 1);
        world.Got(Schematics.ForbiddenSteamDiscoveries);
        world.Schematics.Read(Schematics.ForbiddenSteamDiscoveries);
        world.S.Backpack.Add(SteamEngines.Item, 2);
        world.S.Backpack.Add("steel_sheet", 2);
        world.S.Backpack.Add("steel_bar", 6);
        world.S.Backpack.Add(BeehiveCokeOven.Coke, 2);
        world.S.Backpack.Add(SteamEngineSlot.Coal, 2);
        var bottle = world.FullVessel(world.Data.VesselFor(Water.Liquid)!);
        world.S.Backpack.Add(bottle);
        water = bottle.Key;

        view.Zoom = Launch.Number("--zoom", 2.35f);
        view.CameraPitch = Launch.Number("--camera-pitch", 37);
        world.Player = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
        Show(furnace);
        world.CokeFurnace.SelectMold(furnace, Automatons.FrameCasting);
        GD.Print("Automaton review supplies: stations, delivered book, Steel bars, Steel sheets, Coke, Coal, water, two Steam engines and sound casting draws.");
    }

    private void Show(Thing place) {
        view.CameraOn = place.Pos;
        panel.Select(place);
    }

    public override void _Process(double delta) {
        if (!pressing) {
            Cast();
            return;
        }
        if (!inWorkshop) {
            if (press.Inventory[Automatons.Fittings] < 2) return;
            world.Collect(press);
            GD.Print("Steam press produced and player collected two Automaton fittings.");
            EnterWorkshop();
            return;
        }
        if (workshop.WorkshopWork is { } work && work.Step != observedStep) {
            observedStep = work.Step;
            GD.Print($"Automaton Workshop stage {work.Step + 1}, parts still on shelf {workshop.Inventory.Count}.");
            if (mode == "run") world.Workshops.Operate(workshop, Automatons.Project, work.Step);
        }
        if (completed != null || world.ThingsOf(ThingKind.Automaton).Count == 0) return;
        completed = world.ThingsOf(ThingKind.Automaton)[0];
        GD.Print($"Automaton checked out with fitted engine at {completed.Pos}.");
        Show(completed);
        if (mode == "run") world.Automatons.OrderMove(completed, completed.Pos + new Vector2(1, 3));
    }

    private void Cast() {
        if (furnace.Inventory[Automatons.FrameCasting] > 0) {
            world.Collect(furnace);
            castings++;
            GD.Print($"Industrial coke furnace produced Automaton frame casting {castings} of 2.");
            if (castings == 2) {
                pressing = true;
                world.Player = SteamPresses.Stand(press);
                world.SteamPresses.SetEngine(press, install: true);
                world.Transfer(world.Backpack, press.SteamPress!.Supplies, SteamEngineSlot.Coal, 2);
                world.Transfer(world.Backpack, press.SteamPress.Supplies, water, 1);
                world.QueueBatch(press, Automatons.Fittings, 2);
                Show(press);
                return;
            }
        }
        switch (furnace.Casting?.Phase) {
            case null:
                world.Player = IndustrialCokeFurnace.Stand(furnace, CastingAction.Refill);
                world.LoadInput(furnace, "steel_bar", 3);
                world.LoadInput(furnace, BeehiveCokeOven.Coke, 1);
                world.CokeFurnace.Operate(furnace, CastingAction.Refill);
                break;
            case CastingPhase.Molten:
                world.Player = IndustrialCokeFurnace.Stand(furnace, CastingAction.Pour);
                world.CokeFurnace.Operate(furnace, CastingAction.Pour);
                break;
        }
    }

    private void EnterWorkshop() {
        inWorkshop = true;
        world.Player = Workshops.Stand(workshop, Automatons.Project);
        world.Workshops.StartOrder(workshop, Automatons.Project);
        if (world.Transfer(world.Backpack, workshop.Inventory, Automatons.FrameCasting, 2) != 2
            || world.Transfer(world.Backpack, workshop.Inventory, Automatons.Fittings, 2) != 2
            || world.Transfer(world.Backpack, workshop.Inventory, SteamEngines.Item, 1) != 1)
            throw new InvalidOperationException("The Automaton review needs the actual castings, fittings and engine on its receiving shelf.");
        view.Zoom = Launch.Number("--zoom", 1.9f);
        Show(workshop);
        if (mode != "skilled") return;
        var worker = new Worker {
            Id = world.S.NextId++,
            Pos = workshop.ToWorld(new Vector2(-1.5f, 2.2f)),
            Name = "Rowan",
            Tier = WorkerTier.Skilled
        };
        world.S.Workers.Add(worker);
        world.Player = workshop.ToWorld(new Vector2(.1f, -1.9f));
        world.SetDuty(worker, workshop, JobKind.AssembleAutomaton, true);
    }
}
