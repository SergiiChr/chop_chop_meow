namespace ChopChopMeow;

/// <summary>Boarding, rowing controls and landing at a pier or a beach.</summary>
public partial class BoatPanel(PageTools tools, Thing subject) : ThingPage(tools, subject) {
    protected override void Body() {
        JobButtons();
        RedrawOnChange(() => (world.Me.BoatId, world.Me.BoatSeat, world.Me.BoatStep, thing.Boat?.LaunchLeft > 0,
            thing.Boat!.Overturned, Boats.Drifting(thing), thing.Boat.RoughSeconds > 0, OffshoreWater.WarnsAt(thing.Pos),
            world.Boats.FishingWorker(thing)?.Status));
        if (thing.Boat?.LaunchLeft > 0) {
            AddLabel("Coming into dock");
            return;
        }
        if (thing.Boat!.Overturned) {
            if (Boats.Drifting(thing)) AddLabel("Overturned boat drifting out of dangerous water");
            else {
                AddLabel("Bring a second boat alongside. Its passenger can right this boat and step aboard.");
                var recover = kit.Button("Recover boat", () => panel.Player.BoardBoat(thing));
                recover.Name = "recover_boat";
                AddChild(recover);
            }
            return;
        }
        if (world.Boats.FishingWorker(thing) is Worker worker) {
            AddLabel(world.Phrase(worker.Name, " · ", worker.Status));
            return;
        }
        if (world.Me.BoatId != thing.Id) {
            AddButton("Board boat", () => panel.Player.BoardBoat(thing));
            return;
        }
        if (world.Me.BoatStep != BoatStep.None) {
            AddLabel(world.Me.BoatStep switch {
                BoatStep.Boarding => "Boarding",
                BoatStep.Recovering => "Crossing to the recovered boat",
                _ => "Stepping ashore"
            });
            return;
        }
        if (thing.Boat.RoughSeconds > 0) AddLabel(Boats.DangerousWaterWarning);
        else if (OffshoreWater.WarnsAt(thing.Pos)) AddLabel(Boats.RoughWaterWarning);
        AddLabel(world.Me.BoatSeat == 0 ? "W/S to row forward or backward · A/D to turn" : "Passenger");
        AddButton("Get off", () => world.Boats.Leave());
    }
}
