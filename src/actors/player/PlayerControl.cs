using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>What the next left click in the world does.</summary>
public abstract record ClickMode {
    /// <summary>A left click selects what is under it.</summary>
    public sealed record Normal : ClickMode;
    /// <summary>A click places a building of this kind.</summary>
    public sealed record Build(ThingKind Kind, PipeShape Shape = PipeShape.Straight) : ClickMode;
    /// <summary>A click places a crate, barrel or lantern, from a specific backpack cell when one is named.</summary>
    public sealed record Container(string Item, int BackpackSlot = -1) : ClickMode;
    /// <summary>Holding right mouse on open ground digs a hole.</summary>
    public sealed record Dig : ClickMode;
    public sealed record CarryDestination(int Load, bool WithPlayer) : ClickMode;
    /// <summary>Gives this worker a gathering job: from the resource list while it is open, else by a click on a spot.</summary>
    public sealed record Assign(int Worker, bool ResourceListOpen) : ClickMode;
    /// <summary>The remove selector takes down what the player clicks on the selected layer.</summary>
    public sealed record Remove(Layer Layer = Layer.Surface) : ClickMode;

    internal int Turns { get; init; }
    /// <summary>The turn of the plan or container awaiting placement, in radians.</summary>
    public float Rotation => Turns * (Placing == ThingKind.MountainStairs ? MountainStairSegment.Turn : Mathf.Pi / 2);

    /// <summary>The kind being placed, or null when a click places nothing.</summary>
    public ThingKind? Placing => this switch { Build build => build.Kind, Container container => Barrel.Is(container.Item) ? ThingKind.Barrel : Lanterns.IsItem(container.Item) ? ThingKind.Lantern : container.Item == Explosives.Item ? ThingKind.ExplosiveCharge : ThingKind.Crate, Dig => ThingKind.Hole, _ => null };
}

/// <summary>The player in the world: walking, gathering, lifting containers, placing buildings, taking them down and clicking things.</summary>
public sealed class PlayerControl {
    private const float LiftSeconds = .6f;
    private readonly UiKit kit;
    private readonly WorldView view;
    private readonly SidePanel panel;
    private readonly Hotbar hotbar;
    private readonly HeldCursor cursor;
    private readonly ItemMoves moves;
    private readonly World world;
    /// <summary>Whether <see cref="Mode"/> places the container or plan on the cursor, which it does only while the mouse is over open ground.</summary>
    private bool placingHeld;
    private Layer selectedLayer;
    /// <summary>The placement on the cursor, with a turn that stays set while the pointer crosses the interface.</summary>
    private ClickMode? heldPlacement;
    private Thing? gathering;
    private int lakeIceOrder;
    /// <summary>Whether the gather the button holds has gone on past the click that started it.</summary>
    private bool gatherHeld, followingTunnelFace, aligningTunnelFace;
    private const float TunnelFollowReach = 1.08f, TunnelStandTolerance = .04f;
    private int digPress, digAttempt, pourPress, pourAttempt;
    /// <summary>The farm plot or sapling this hold pours into, or null for open ground.</summary>
    private Thing? pourInto;
    private (int Furnace, Button? Craft) heldTap;
    /// <summary>The ground spot this hold pours onto, or the place of what it pours into, locked until it ends.</summary>
    private Vector2? pouringAt;
    private bool digDismissed;
    /// <summary>The spot under the mouse when this hold started, locked until it ends.</summary>
    public Vector2? DiggingAt { get; private set; }
    private readonly CabinApproach cabinApproach;
    private readonly InteractionApproach interactionApproach;
    private readonly WorkSpotPull workSpotPull;
    // Seconds the player has been the glass blower without input.
    private float blowerIdle;
    private Momentum momentum;
    private (int Boat, int Thrust, int Helm) rowing;
    /// <summary>The way the player last walked, which their body turns to and they face underground.</summary>
    private Vector2 walked;
    /// <summary>Seconds since the player last walked, and the seconds their body takes to finish turning the way they did.</summary>
    private float sinceWalked = float.PositiveInfinity;
    private const float TurnsWithin = .5f;
    /// <summary>A container held under the right mouse button; it is lifted once held for <see cref="LiftSeconds"/>.</summary>
    private Thing? lifting;
    private float liftClock;
    /// <summary>The cabin the last left press in the world opened, which the second press of a double click walks into (<see cref="WalkIntoClickedCabin"/>).</summary>
    private Thing? clickedCabin;

    /// <summary>What the next left click in the world does.</summary>
    public ClickMode Mode { get; set; } = new ClickMode.Normal();

    /// <summary>The layer the player selected, unless a world action needs a particular layer.</summary>
    public Layer Layer => Mode switch {
        ClickMode.Remove remove => remove.Layer,
        ClickMode.Build { Kind: ThingKind.SteelPiping or ThingKind.InsulatedPipe } => Layer.Underground,
        ClickMode.Normal => selectedLayer,
        _ => Layer.Surface
    };

    public PlayerControl(UiKit kit, WorldView view, SidePanel panel, Hotbar hotbar, HeldCursor cursor, ItemMoves moves) {
        this.kit = kit; this.view = view; this.panel = panel; this.hotbar = hotbar; this.cursor = cursor; this.moves = moves; world = kit.World;
        cabinApproach = new CabinApproach(world);
        interactionApproach = new InteractionApproach(world, kit);
        workSpotPull = new WorkSpotPull(world, panel, interactionApproach);
        world.Replaced += () => { Stop(); heldPlacement = null; placingHeld = false; selectedLayer = Layer.Surface; digDismissed = false; Mode = new ClickMode.Normal(); };
    }

    /// <summary>Drops actions whose targets belong to the previous world.</summary>
    private void Stop() {
        DiggingAt = null; digAttempt = 0;
        pouringAt = null; pourInto = null; pourAttempt = 0;
        gathering = null; lifting = null; clickedCabin = null; cabinApproach.Cancel(); interactionApproach.Cancel();
    }

    public bool Entering(Thing cabin) => cabinApproach.GoesTo(cabin);
    public bool CancelEntry() => cabinApproach.Cancel();

    internal void ChooseHeavyCarry(Thing load, bool withPlayer) {
        Stop();
        panel.Close();
        Mode = new ClickMode.CarryDestination(load.Id, withPlayer);
        bool hasSawingStation = load.Kind == ThingKind.Log && world.ThingsOf(ThingKind.SawingStation).Count > 0;
        kit.Notify(load.Kind == ThingKind.SteelBeam && world.Schematics.MetalworkingRevealed
            ? "Choose the mine entrance to deliver the beam to Supply, or choose open ground." : hasSawingStation ? "Choose open ground or a Sawing station for the Log." : "Choose where to set the load down.");
    }

    internal void JoinSawingStation(Thing station) {
        int end = world.SawingStation.OpenEnd(station, world.Player);
        if (end < 0) return;
        Stop();
        interactionApproach.Start(station, SawingStation.Stand(station, end), false,
            t => world.SawingStation.Join(t, end), "There is no clear way to that end of the joint saw.");
    }

    /// <summary>Starts or cancels the walk to this cabin's door from its Enter button.</summary>
    public void ToggleEntry(Thing cabin) {
        interactionApproach.Cancel();
        if (Entering(cabin)) CancelEntry(); else cabinApproach.Start(cabin);
    }

    /// <summary>Works the selected pump or bellows, walking to its handle when needed.</summary>
    internal void UsePump(Thing station) {
        if (kit.Paused) { kit.Notify("Resume before pumping."); return; }
        if (world.Occupied || world.Sheltered != 0) return;
        cabinApproach.Cancel();
        bool water = station.Kind == ThingKind.Pump;
        bool ready = !water && (world.Selected(station) == GlassBlowing.Item ? GlassBlowing.AtPump(world, station) : world.AtStation(station));
        interactionApproach.Start(station, station.ToWorld(World.BellowsStand), ready, world.Pump,
            water ? "No clear path to the pump handle on the bank." : "No clear path to the furnace bellows.");
    }

    /// <summary>Walks to the oven’s loading steps, then tips in a batch.</summary>
    internal void LoadCokeOven(Thing oven) {
        if (kit.Paused) return;
        cabinApproach.Cancel();
        interactionApproach.Start(oven, BeehiveCokeOven.Stand(oven), world.CokeOven.PlayerAtStand(oven),
            world.CokeOven.Load, "No clear path to the oven’s loading steps.");
    }

    internal bool HoldingTap(Thing furnace) => heldTap.Furnace == furnace.Id;

    /// <summary>Only the control that started a cast can end it by releasing, even while walking to the tap.</summary>
    internal bool HoldTap(bool down, Button? craft = null) {
        if (!down) {
            if (heldTap.Furnace == 0 || heldTap.Craft != craft) return false;
            ReleaseTap();
            return true;
        }
        if (panel.Page != Page.Inspect || world.Find(panel.Selection.Thing) is not { Kind: ThingKind.IndustrialCokeFurnace } selected) return false;
        if (!kit.Paused && heldTap.Furnace == 0 && world.CokeFurnace.NextAction(selected) == CastingAction.Pour && world.CokeFurnace.Blocked(selected, CastingAction.Pour) == null) {
            heldTap = (selected.Id, craft);
            OperateCokeFurnace(selected, CastingAction.Pour);
        }
        return true;
    }

    /// <summary>Closes the tap on release, leaving the page or losing focus.</summary>
    internal void ReleaseTap() {
        int id = heldTap.Furnace;
        heldTap = default;
        if (id != 0 && world.Find(id) is Thing furnace) world.CokeFurnace.Operate(furnace, CastingAction.Stop);
    }

    /// <summary>Walks to the loading pan or tap and only starts pouring if the control is still held.</summary>
    internal void OperateCokeFurnace(Thing furnace, CastingAction action) {
        if (kit.Paused || action == CastingAction.None) return;
        cabinApproach.Cancel();
        interactionApproach.Start(furnace, world.CokeFurnace.WorkSpot(furnace, action), world.CokeFurnace.AtStand(furnace, action),
            station => {
                if (action != CastingAction.Pour || HoldingTap(station)) world.CokeFurnace.Operate(station, action);
            }, "No clear path to the furnace work spot.");
    }

    private bool ReturnCasting(bool busy) {
        foreach (var furnace in world.ThingsOf(ThingKind.IndustrialCokeFurnace)) {
            if (furnace.Casting is not { Phase: CastingPhase.Remelting, Worker: false } run || run.OperatorId != world.Me.Id
                || !busy && !CastingReturn.Walking(furnace.Progress)) continue;
            var spot = world.CokeFurnace.WorkSpot(furnace, CastingAction.Remelt);
            if (busy || interactionApproach.Unreached == spot) {
                interactionApproach.Cancel();
                interactionApproach.ForgetUnreached();
                world.CokeFurnace.Operate(furnace, CastingAction.Stop);
            } else {
                interactionApproach.Start(furnace, spot, false, static _ => { }, "No clear path to return the casting.", anySelection: true, slow: true);
            }
            return true;
        }
        return false;
    }

    /// <summary>Walks around the dome before opening the bottom window.</summary>
    internal void RakeCoke(Thing oven, int count) {
        if (kit.Paused || count == 0) return;
        cabinApproach.Cancel();
        interactionApproach.Start(oven, CokeOvenWindow.At(oven), world.CokeOven.Window.PlayerAtWindow(oven),
            t => world.Collect(t, count), "No clear path to the oven’s bottom window.");
    }

    /// <summary>Walks to the place where the Workshop builder can take up the assembly.</summary>
    internal void ApproachAssembly(Thing workshop, Vector2 stand, System.Action<Thing> use) {
        if (kit.Paused) return;
        cabinApproach.Cancel();
        interactionApproach.Start(workshop, stand, world.Player.DistanceSquaredTo(stand) <= .25f * .25f,
            use, "No clear path to the Workshop work spot.");
    }

    /// <summary>Walks to the spot for working a recipe at a station, even from within reach; a recipe that needs nobody there leaves the player where they are.</summary>
    internal void WalkToWork(Thing station, string recipe) {
        if (kit.Paused || world.Occupied || world.Sheltered != 0 || world.WorkSpot(station, recipe) is not Vector2 spot) return;
        if (station.Kind == ThingKind.SteamPress && SteamPresses.Short(station, free: false) != null) return;
        cabinApproach.Cancel();
        interactionApproach.Start(station, spot, false, _ => { }, $"No clear path to the {world.Lower(world.Data.Name(station.Kind))}.");
    }

    /// <summary>
    /// Once the player blows glass from anywhere near the glass blower's spot, walks them onto it after <see cref="WorkSpotPull.Delay"/> without input,
    /// so the pipe reaches the fire.
    /// </summary>
    private void StepOntoBlowStand(bool busy, float dt) {
        var forge = GlassBlowing.BlownBy(world, world.Me.Id);
        blowerIdle = busy || forge == null ? 0 : blowerIdle + dt;
        if (blowerIdle < WorkSpotPull.Delay || interactionApproach.Active || forge == null) return;
        interactionApproach.Start(forge, forge.ToWorld(GlassBlowing.BlowStand), false, _ => { }, "No clear path to the front of the furnace.", anySelection: true);
    }

    /// <summary>Metres from a charge at which the player stops to light its fuse after walking up to it.</summary>
    private const float FuseStand = 1;

    /// <summary>Lights the selected charge's fuse, walking up to the charge first when it is out of reach on the surface.</summary>
    internal void LightFuse(Thing charge) {
        cabinApproach.Cancel();
        if (Explosives.IsLit(charge) || world.Explosives.LightBlock(charge) == null || charge.CaveFloor != null || world.Caves.Underground) {
            interactionApproach.Cancel();
            world.Explosives.Light(charge);
            return;
        }
        var stand = charge.Pos + charge.Pos.DirectionTo(world.Player) * FuseStand;
        interactionApproach.Start(charge, stand, false, target => world.Explosives.Light(target), "No clear path to the explosive charge.");
    }

    internal void BoardBoat(Thing boat) {
        if (kit.Paused) { kit.Notify("Resume before boarding."); return; }
        if (boat.Boat is { Overturned: true }) { world.Boats.Board(boat); return; }
        if (world.Occupied || world.Sheltered != 0) return;
        cabinApproach.Cancel();
        if (panel.Selection.Thing != boat.Id) panel.Select(boat);
        if (world.Boats.FishingWorker(boat) != null) { interactionApproach.Cancel(); kit.Notify(Boats.WorkerAboard); return; }
        if (world.Boats.InReach(boat)) { interactionApproach.Cancel(); world.Boats.Board(boat); return; }
        if (world.Boats.LandingPoint(boat) is not Vector2 stand) { kit.Notify("The boat must be alongside a dock or sandy shore to board."); return; }
        interactionApproach.Start(boat, stand, false, target => world.Boats.Board(target), "No clear path to the boat.");
    }

    internal void UsePier(Thing pier) {
        if (kit.Paused) { kit.Notify("Resume before building a boat."); return; }
        if (world.Piers.BoatBlock(pier) is string refused) { kit.Notify(refused); return; }
        cabinApproach.Cancel();
        interactionApproach.Start(pier, PierSite.Door(pier), world.Player.DistanceTo(PierSite.Door(pier)) <= .3f,
            world.Piers.StartBoat, "No clear path to the Pier shed.");
    }

    /// <summary>Enters placement for a container from the backpack.</summary>
    public void PlaceContainer(string item, int backpackSlot = -1) {
        var container = new ClickMode.Container(item, backpackSlot);
        if (ContainerCount(container) == 0) { kit.Notify(Barrel.Is(item) ? "No barrel in your backpack." : Lanterns.IsItem(item) ? "No lantern in your backpack." : item == Explosives.Item ? "No explosive charge in your backpack." : "No empty crate in your backpack."); return; }
        Mode = container; panel.Close();
    }

    /// <summary>Moves the player for this frame from held keys and buttons, and carries on what a click started; <paramref name="overPanel"/> tells that the mouse is on the interface.</summary>
    public void Update(float dt, bool overPanel, bool editingText) {
        if (heldTap.Furnace != 0 && (kit.Paused || panel.Map.Visible || panel.Page != Page.Inspect || panel.Selection.Thing != heldTap.Furnace))
            ReleaseTap();
        followingTunnelFace = false;
        world.Me.Selected = hotbar.ActiveItem() ?? "";
        world.Me.CarryDirection = Vector2.Zero;
        bool rescuing = world.Rescue.PatientOf(world.Me) != null;
        if (rescuing || world.Me.HeavyCarryId != 0) {
            Stop(); momentum = default; world.Me.Sprinting = false; world.Me.Step = MoveStep.None;
            world.Me.GatherTarget = 0; view.Gathering = false; view.GatheringTarget = null;
            var carryDirection = !editingText && !kit.Paused && !panel.Map.Visible ? HeldDirection() : Vector2.Zero;
            if (rescuing) world.Rescue.Steer(carryDirection);
            else world.HeavyCarry.Steer(carryDirection);
            return;
        }
        if (world.Me.BoatId != 0) {
            var selected = hotbar.ActiveItem() ?? "";
            if (FishingRod.Is(selected) || FishingRod.Is(world.Me.Selected)) world.Me.Selected = selected;
            var keys = !editingText && !kit.Paused && !panel.Map.Visible && world.Me.BoatSeat == 0 && world.Me.BoatStep == BoatStep.None ? MovementKeys() : Vector2.Zero;
            (int Boat, int Thrust, int Helm) input = (world.Me.BoatId, -(int)keys.Y, (int)keys.X);
            if (input != rowing) world.Boats.Row(input.Thrust, input.Helm);
            rowing = input;
            Stop(); momentum = default; world.Me.Step = MoveStep.None; view.Gathering = false; view.GatheringTarget = null;
            return;
        }
        rowing = default;
        PlaceHeld(overPanel);
        UpdateDigMode();
        // The recipe map covers the world, so nothing held over it walks or gathers.
        if (kit.Paused || panel.Map.Visible) {
            StopGroundDig(); StopPour(); momentum = default; world.Me.Sprinting = false; world.Me.Step = MoveStep.None;
            if (gathering?.Kind == ThingKind.Log) {
                world.ResetGather(); gathering = null; view.Gathering = false; view.GatheringTarget = null;
            }
            return;
        }
        if (view.RisingFromStrawBed) {
            momentum = default; world.Me.Sprinting = false; world.Me.Step = MoveStep.None;
            view.Gathering = false; view.GatheringTarget = null;
            return;
        }
        if (world.Me.SurfaceCrossing.Crossing is SurfaceCrossing crossing) {
            var held = !editingText && crossing.Tier == SurfaceCrossingTier.HandLanding ? HeldDirection() : Vector2.Zero;
            if (crossing.Tier == SurfaceCrossingTier.HandLanding && held == Vector2.Zero &&
                (cabinApproach.Active || interactionApproach.Active)) held = crossing.Start.DirectionTo(crossing.End);
            Walk(held, false, dt, led: false);
            return;
        }
        bool right = Input.IsMouseButtonPressed(MouseButton.Right);
        var heldDirection = editingText ? Vector2.Zero : HeldDirection();
        bool busy = right || cabinApproach.Active || Mode is not (ClickMode.Normal or ClickMode.Dig) || !cursor.Empty || world.Door != Doorway.None || heldDirection != Vector2.Zero;
        if (!ReturnCasting(busy)) {
            StepOntoBlowStand(busy, dt);
            workSpotPull.Tick(busy, dt);
        }
        var own = world.Door == Doorway.None ? heldDirection : Vector2.Zero;
        var direction = cabinApproach.Active ? cabinApproach.Direction() : interactionApproach.Direction(own, panel.Selection.Thing);
        direction = Gather(direction, right, dt, out var sawStand);
        direction = DigGround(direction, right);
        direction = PourBucket(direction, right);
        direction = Lift(direction, right, dt);
        // Only the player's own keys have a run's weight: a walk the game makes for them goes and stops exactly.
        Walk(direction, right, dt, led: direction != own, sawStand);
    }

    /// <summary>Shows the dig outline again once a temporary action ends, unless the player put it away.</summary>
    private void UpdateDigMode() {
        bool selected = world.Holes.ShovelSelected;
        if (!selected || world.InHand == "") digDismissed = false;
        if (selected && !digDismissed && Mode is ClickMode.Normal && selectedLayer == Layer.Surface) Mode = new ClickMode.Dig();
        else if (!selected && Mode is ClickMode.Dig) Mode = new ClickMode.Normal();
    }

    internal void SelectDigging() {
        digDismissed = false;
        if (selectedLayer == Layer.Surface) Mode = new ClickMode.Dig();
    }

    internal bool CanCancelMode => world.Rescue.PatientOf(world.Me) != null || world.Me.HeavyCarryId != 0 || Mode is not ClickMode.Normal && (Mode is not ClickMode.Dig || world.InHand != "");

    internal bool TryCancelMode() {
        if (!CanCancelMode) return false;
        if (world.Rescue.PatientOf(world.Me) != null) world.Rescue.SetDown();
        if (world.Me.HeavyCarryId != 0) world.HeavyCarry.Stop(world.Me.HeavyCarryId);
        if (Mode is ClickMode.Dig) digDismissed = true;
        Mode = new ClickMode.Normal();
        return true;
    }

    /// <summary>A container or building plan on the cursor goes into placement over open ground, and back to the cursor over the interface.</summary>
    private void PlaceHeld(bool overPanel) {
        var plan = cursor.Plan is string id ? Kinds.Parse(id) : null;
        string? container = cursor.Stack is HeldStack held && (World.IsCrate(held.Item) || Barrel.Is(held.Item) || Lanterns.IsItem(held.Item) || held.Item == Explosives.Item) ? held.Item : null;
        var previous = heldPlacement;
        // Built only when it changes, as this runs every frame.
        if (plan is ThingKind kind) {
            if (heldPlacement is not ClickMode.Build build || build.Kind != kind) heldPlacement = new ClickMode.Build(kind);
        } else if (container != null) {
            if (heldPlacement is not ClickMode.Container placing || placing.Item != container) heldPlacement = new ClickMode.Container(container);
        } else heldPlacement = null;
        bool showing = heldPlacement != null && !overPanel;
        if (showing) Mode = heldPlacement!;
        else if (placingHeld && ReferenceEquals(Mode, previous)) Mode = new ClickMode.Normal();
        placingHeld = showing;
    }

    /// <summary>Turns a plan or container by one placement increment and reports whether placement took the key.</summary>
    public bool RotatePlacement(int quarters, bool overPanel) {
        PlaceHeld(overPanel);
        var placement = heldPlacement ?? Mode;
        if (placement.Placing is not ThingKind kind || kind == ThingKind.Hole) return false;
        if (kind is ThingKind.Mine or ThingKind.Pier or ThingKind.Tunnel || MineSupports.IsPlan(kind)) return true;
        int fullTurn = kind == ThingKind.MountainStairs ? MountainStairSegment.HeadingCount : 4;
        var turned = placement with { Turns = (placement.Turns + quarters + fullTurn) % fullTurn };
        if (heldPlacement != null) heldPlacement = turned;
        if (placingHeld || heldPlacement == null) Mode = turned;
        return true;
    }

    /// <summary>Whether the current placement or the plan held over a panel is steel piping.</summary>
    internal bool PlacingPipe => SteelPipes.IsPlan(cursor.Plan is string plan ? Kinds.Parse(plan) : Mode.Placing);

    public void CyclePipeShape(bool overPanel) {
        PlaceHeld(overPanel);
        if ((heldPlacement ?? Mode) is not ClickMode.Build { Kind: ThingKind.SteelPiping or ThingKind.InsulatedPipe } build) return;
        var next = build with {
            Shape = build.Shape switch {
                PipeShape.Straight => PipeShape.Tee,
                PipeShape.Tee => PipeShape.Cross,
                PipeShape.Cross => PipeShape.Elbow,
                _ => PipeShape.Straight
            }
        };
        if (heldPlacement != null) heldPlacement = next;
        if (placingHeld || heldPlacement == null) Mode = next;
        kit.Refresh();
    }

    private static Vector2 MovementKeys() {
        float x = (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left) ? 1 : 0);
        float y = (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down) ? 1 : 0) - (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up) ? 1 : 0);
        return new Vector2(x, y);
    }

    private Vector2 HeldDirection() {
        if (view.ReviewMovement is Vector2 review) return review;
        var keys = MovementKeys();
        return view.FirstPerson ? view.FirstPersonMove(keys) : view.OverheadCamera.RotateGround(KeyDirection(keys.X, keys.Y));
    }

    /// <summary>The ground direction for right <paramref name="x"/> and down <paramref name="y"/> on screen, each -1, 0 or 1 as movement keys give them.</summary>
    public static Vector2 KeyDirection(float x, float y) => new Vector2(x + y * 2, y * 2 - x).Normalized();

    /// <summary>Carries on a gather; a loose piece or a page needs only one click: the player keeps walking to it after the button is released.</summary>
    private Vector2 Gather(Vector2 direction, bool right, float dt, out Vector2? sawStand) {
        sawStand = null;
        // What was being worked on can go: a tree falls and leaves its stump, and a stump or a bush comes out of the ground.
        if (gathering != null && world.Find(gathering.Id) == null) { panel.Deselect(gathering.Id); gathering = null; }
        if (gathering == null || !right && !gathering.TakenWhole || direction != Vector2.Zero || cabinApproach.Active || interactionApproach.Active) {
            world.ResetGather();
            aligningTunnelFace = false;
            if (!right || gathering?.TakenWhole == true) gathering = null;
            return direction;
        }
        // Step in close enough for the tool to reach the model; the lake edge keeps its wider reach.
        bool diggingTunnel = gathering.Kind == ThingKind.Tunnel;
        if (diggingTunnel && world.Tunnel.Stage != TunnelStage.UtilityTunnel) {
            world.ResetGather(); gathering = null;
            return direction;
        }
        followingTunnelFace = diggingTunnel;
        if (diggingTunnel) {
            // Leave room for the advancing face and for the server to receive the player's last step.
            var stand = world.Tunnel.DigStand;
            aligningTunnelFace = !world.Tunnel.AtDigFace(world.Player) || (aligningTunnelFace
                ? world.Player.DistanceTo(stand) > TunnelStandTolerance
                : world.Player.DistanceTo(world.Tunnel.DigFace) > TunnelFollowReach);
            if (aligningTunnelFace) {
                world.ResetGather();
                return world.Player.DirectionTo(stand);
            }
        } else aligningTunnelFace = false;
        if (gathering is { Kind: ThingKind.Mine, MineStage: MineStage.Open } mine) {
            var passage = new MinePassage(mine);
            if (!passage.AtFace(world.Player)) {
                world.ResetGather();
                return world.Player.DirectionTo(passage.PlayerStand(world.Player));
            }
        }
        int iceOrder = gathering.Kind == ThingKind.Water && world.LakeIce.Frozen ? lakeIceOrder : 0;
        int iceSite = LakeIce.SiteOfOrder(iceOrder);
        var iceHole = iceOrder != 0 ? LakeIce.Center(iceSite) : (Vector2?)null;
        float reach = gathering.Kind switch {
            ThingKind.Water => iceOrder < 0 ? LakeIce.PickReach : LakeIce.Reach,
            ThingKind.FallenTrunk or ThingKind.Log => FallenTrunk.WorkReach,
            _ => 1.35f
        };
        if (HandheldSaw.Selected(gathering, world.Me.Selected)) {
            string? refusal = world.GatherBlock(gathering);
            if (refusal != null || HandheldSaw.Stand(world, gathering, world.Player) is not Vector2 stand) {
                kit.Notify(refusal ?? HandheldSaw.NoDryEnd);
                world.ResetGather(); gathering = null; return direction;
            }
            if (!HandheldSaw.AtStand(world, gathering, stand, HandheldSaw.StandReach)) {
                world.ResetGather();
                sawStand = stand;
                return world.Player.DirectionTo(stand);
            }
        } else if (!world.Near(gathering, reach, iceHole) || iceOrder < 0 && iceHole is Vector2 underfoot
            && world.Player.DistanceSquaredTo(underfoot) < LakeIce.HoleRadius * LakeIce.HoleRadius) {
            if (gathering.MineDepositOf != 0 && world.Mines.DepositPassage(gathering) is MinePassage depositPassage) {
                world.ResetGather();
                return world.Player.DirectionTo(depositPassage.DepositStand(gathering.Pos, world.Player));
            }
            var destination = iceOrder != 0 ? world.LakeIce.Approach(iceSite, world.Player) : world.GatherAt(gathering, world.Player);
            return destination is Vector2 approach ? world.Player.DirectionTo(approach) : direction;
        }
        if (gathering.TakenWhole) {
            world.Gather(gathering, dt);
            if (world.Occupied) { gathering = null; return direction; }
            if (world.Find(gathering.Id) == null) panel.Deselect(gathering.Id);
            gathering = null;
            return direction;
        }
        // A hold under way stops without a word when the player turns busy, such as with a find's pop-up: only a new click is told.
        if (gatherHeld && world.Occupied) { world.ResetGather(); gathering = null; return direction; }
        // Emptying it shows on the bare bush or raked patch; a target that was already empty or out of reach still says why.
        bool had = gathering.Remaining > 0; world.Gather(gathering, dt, iceOrder); gatherHeld = true;
        // A busy player is told once per click, not every frame the button is held.
        if (world.Occupied) { gathering = null; return direction; }
        if (diggingTunnel && world.Tunnel.Stage != TunnelStage.UtilityTunnel ||
            gathering is { Kind: ThingKind.MountainStairs, MountainStairStage: MountainStairStage.Carved or MountainStairStage.Built }) {
            world.ResetGather(); gathering = null;
        } else if (world.GatherBlock(gathering, iceOrder: iceOrder) is string blocked) { if (!had || gathering.Remaining > 0) kit.Notify(blocked); gathering = null; }
        return direction;
    }

    private Vector2 DigGround(Vector2 direction, bool right) {
        if (DiggingAt is not Vector2 at) return direction;
        if (!right || Mode is not ClickMode.Dig || direction != Vector2.Zero || cabinApproach.Active || interactionApproach.Active
            || world.Occupied || !cursor.Empty) { StopGroundDig(); return direction; }
        if (world.Player.DistanceTo(at) > GroundHoles.Reach) {
            if (digAttempt == 0) return world.Player.DirectionTo(at);
            StopGroundDig();
            return direction;
        }
        if (digAttempt == 0) {
            int attempt = ++digPress;
            if (!world.Holes.Begin(at, attempt)) { DiggingAt = null; return direction; }
            digAttempt = attempt;
        }
        if (world.Holes.Ready(digAttempt)) {
            world.Holes.Finish(digAttempt);
            DiggingAt = null; digAttempt = 0;
        }
        return direction;
    }

    private void StopGroundDig() {
        if (digAttempt != 0) world.Holes.Cancel(digAttempt);
        DiggingAt = null; digAttempt = 0;
    }

    /// <summary>A held right click with a bucket walks to the spot, plot or sapling, then pours there until the bucket is empty, the plot or sapling is full, or the button is let go.</summary>
    private Vector2 PourBucket(Vector2 direction, bool right) {
        if (pouringAt is not Vector2 at) return direction;
        if (!right || Mode is not ClickMode.Normal || direction != Vector2.Zero || cabinApproach.Active || interactionApproach.Active
            || world.Occupied || !cursor.Empty || world.BucketPours.SelectedBucket == null
            || pourInto != null && (world.Find(pourInto.Id) == null || !world.BucketPours.Waters(pourInto))) { StopPour(); return direction; }
        if (!world.BucketPours.InReach(pourInto, at)) {
            if (pourAttempt != 0) { StopPour(); return direction; }
            return world.Player.DirectionTo(at);
        }
        if (pourAttempt == 0) {
            int attempt = ++pourPress;
            if (!world.BucketPours.Begin(pourInto?.Id ?? 0, at, attempt)) { pouringAt = null; pourInto = null; return direction; }
            pourAttempt = attempt;
        }
        return direction;
    }

    private void StopPour() {
        if (pourAttempt != 0) world.BucketPours.Cancel(pourAttempt);
        pouringAt = null; pourInto = null; pourAttempt = 0;
    }

    /// <summary>A held right click walks to a container and lifts it once the button has been held long enough.</summary>
    private Vector2 Lift(Vector2 direction, bool right, float dt) {
        if (lifting != null && right && direction == Vector2.Zero && !cabinApproach.Active && !interactionApproach.Active && world.Find(lifting.Id) != null) {
            if (!world.Near(lifting, 1.5f)) direction = (lifting.Pos - world.Player).Normalized();
            else if ((liftClock += dt) >= LiftSeconds) {
                var container = lifting; lifting = null;
                bool took = container.Kind == ThingKind.Barrel ? world.PickUpBarrel(container) : world.PickUpCrate(container);
                if (took && panel.Deselect(container.Id) && panel.Page == Page.Inspect) panel.Close();
            }
        } else { lifting = null; liftClock = 0; }
        view.Lifting = lifting?.Id ?? 0; view.LiftProgress = liftClock / LiftSeconds;
        return direction;
    }

    /// <summary>
    /// Whether the player sprints: Shift held while moving, where they can.
    /// A carried barrel or a low ceiling prevents it, and under 15% food or drink the player is too weak.
    /// </summary>
    private bool Sprints(bool moving) => moving && !world.Occupied && world.CanSprint && Input.IsPhysicalKeyPressed(Key.Shift)
        && world.Hunger >= GameData.LowNeed && world.Thirst >= GameData.LowNeed;

    /// <summary>Seconds a blow taken leaves the player unable to move or swing, the first of them knocked a step along it.</summary>
    public const float StaggerSeconds = .3f, KnockSeconds = .12f, KnockLength = .35f;
    /// <summary>Seconds left of the swing the player is in, and of the wait for the server's answer to one they asked for.</summary>
    private float rooted, asked;
    private float staggered;
    /// <summary>Seconds left holding still by a blow that has just landed near the player, as the view draws them.</summary>
    private float hitStopped;
    private int warp;
    private Vector2 knock;

    /// <summary>A blow that did not bring the player down knocks them a step the way it went and takes their feet for a moment.</summary>
    internal void Struck(CombatImpact hit) {
        // Any blow that lands by the player holds them still for a moment.
        if (hit.CaveFloor.HasValue == world.Caves.Underground && hit.At.DistanceSquaredTo(world.Player) < World.HitStopReach * World.HitStopReach)
            hitStopped = World.HitStopSeconds;
        if (hit.Kind != CombatantKind.Player || hit.Id != world.Me.Id || hit.Fatal) return;
        if (hit.BoarCharge) { staggered = rooted = asked = 0; return; }
        if (world.Downed || world.Occupied) return;
        staggered = StaggerSeconds; knock = hit.Direction.Normalized(); rooted = asked = 0;
    }

    /// <summary>
    /// A swing that strikes, begun by the player's own body, roots them until its blow has landed and they have
    /// recovered, whichever key or button asked for it.
    /// </summary>
    internal void Swung(int id, ActorAction action, Vector2 aim) {
        if (id != world.Me.Id || !Swings.Roots(action)) return;
        rooted = WeaponSwing.Of(action)?.Duration ?? Swings.Cooldown; asked = 0;
    }

    /// <summary>An attack asked of the server roots the player at once, without waiting for its answer.</summary>
    internal void SwingAsked(int order, Command command) {
        if (command.Verb == Verb.Attack) asked = LocalCombatWindup.WaitSeconds;
    }

    /// <summary>The server refused the swing asked for, so the player is free to walk on.</summary>
    internal void SwingRefused(int order) => asked = 0;

    private void Walk(Vector2 direction, bool right, float dt, bool led, Vector2? sawStand = null) {
        bool wasSprinting = world.Me.Sprinting;
        // A walk at a worker's pace never sprints.
        world.Me.Sprinting = world.Me.SurfaceCrossing.Crossing == null && !interactionApproach.Slow && Sprints(direction != Vector2.Zero);
        if (!wasSprinting && world.Me.Sprinting && world.Backpack[World.TorchItem] > 0) world.CancelTorchKindling();
        // A move the game made, such as a respawn or a way out of a cave, leaves no run to carry on.
        if (world.Me.Warp != warp) { warp = world.Me.Warp; momentum = default; }
        // By a blow as it lands, the player holds still for a moment, swing and stagger alike.
        if (hitStopped > 0) { hitStopped = Math.Max(0, hitStopped - dt); return; }
        rooted = Math.Max(0, rooted - dt); asked = Math.Max(0, asked - dt);
        bool swinging = rooted > 0 || asked > 0;
        // A swing roots the player until its blow has landed and they have recovered, and a blow taken until they have their feet again.
        var wanted = !world.Occupied && !swinging && staggered <= 0 ? direction : Vector2.Zero;
        Vector2 step, knocked = Vector2.Zero;
        if (staggered > 0) {
            // Knocked a short step the way the blow went, at an even pace.
            float seconds = Math.Min(dt, staggered - (StaggerSeconds - KnockSeconds));
            staggered -= dt; momentum = default; step = Vector2.Zero;
            if (seconds > 0) knocked = knock * (KnockLength / KnockSeconds * seconds);
        } else if (led || cabinApproach.Active || interactionApproach.Active || followingTunnelFace) {
            // A walk the game makes stops in reach instead of coasting past its working distance.
            momentum = default; step = swinging ? Vector2.Zero : direction;
        } else if (ArmedWith != null && !world.Me.Sprinting) {
            // Aiming at the pointer, the player steps any way at once.
            momentum = new Momentum { Heading = wanted, Pace = 1 }; step = wanted;
        } else step = momentum.Advance(wanted, dt);
        sinceWalked = step != Vector2.Zero ? 0 : sinceWalked + dt;
        if (step != Vector2.Zero) walked = step.Normalized();
        world.Me.Step = momentum.Step;
        var move = step * dt * world.PlayerSpeed;
        if (followingTunnelFace) move = move.LimitLength(world.Player.DistanceTo(world.Tunnel.DigStand));
        if (sawStand is Vector2 stand) move = move.LimitLength(world.Player.DistanceTo(stand));
        // A player on a ledge carries on over it, whatever knocks them.
        if (world.Me.SurfaceCrossing.Crossing != null) world.MovePlayer(direction * (dt * world.PlayerSpeed), dt);
        else if (knocked != Vector2.Zero) world.MovePlayer(knocked, dt);
        else if (cabinApproach.Active) cabinApproach.Move(move.Length(), dt);
        else if (interactionApproach.Active) interactionApproach.Move(interactionApproach.Slow ? step.Length() * dt * World.WorkerSpeed : move.Length(), dt);
        else world.MovePlayer(move, dt);
        // Other players underground see the same facing: the view in first person and the walk overhead.
        if (step != Vector2.Zero) world.Caves.Face(view.FirstPerson ? view.FirstPersonForward : walked);
        var iceAt = gathering?.Kind == ThingKind.Water && world.LakeIce.Frozen && lakeIceOrder != 0 ? LakeIce.Center(LakeIce.SiteOfOrder(lakeIceOrder)) : (Vector2?)null;
        view.GatheringTarget = gathering is { TakenWhole: false } && right && (HandheldSaw.Selected(gathering, world.Me.Selected)
            ? world.Me.GatherTarget == gathering.Id : world.Near(gathering, iceAt.HasValue && lakeIceOrder < 0 ? LakeIce.PickReach : LakeIce.Reach, iceAt)) ? gathering
            : digAttempt != 0 ? GroundHoles.AnimationTarget(world.Me) : null;
        view.Gathering = view.GatheringTarget != null;
        // A tool in hand that has left the backpack leaves the hand empty.
        if (world.InHand != "" && world.Backpack[world.InHand] == 0) world.SelectInHand("");
        if (ArmedWith != null) {
            var (way, pitch) = Aimed(view.Mouse);
            (world.Me.Aim, world.Me.AimPitch) = (way.Angle(), pitch);
        }
    }

    /// <summary>
    /// The shotgun the player holds ready: the one selected, while nothing is on the cursor or being placed and the
    /// surface shows.
    /// </summary>
    public string? ArmedWith => Mode is ClickMode.Normal && Layer == Layer.Surface && cursor.Empty && world.Me.BoatId == 0
        && hotbar.ActiveItem() is string gun && Shotguns.Is(gun) && world.Backpack[gun] > 0 ? gun : null;

    /// <summary>
    /// The way on the ground and the tilt from the shotgun's muzzles to the spot its aim dot is on
    /// (<see cref="WorldView.AimPoint"/>). A dot on the player's own feet keeps the way the gun already points.
    /// </summary>
    private (Vector2 Way, float Pitch) Aimed(Vector2 pointer) {
        if (view.ReviewAim is { } set) return set;
        var spot = view.AimPoint(pointer);
        var (way, pitch) = world.Shotguns.AimAt(new Vector2(spot.X, spot.Z), spot.Y);
        if (way.LengthSquared() < .2f * .2f) way = view.FirstPerson ? view.FirstPersonForward : Vector2.FromAngle(world.Me.Aim);
        return (way, pitch);
    }

    /// <summary>The Fishing rod the player is holding ready, including from either rowboat seat.</summary>
    internal string? RodInHand => Mode is ClickMode.Normal && Layer == Layer.Surface && cursor.Empty
        && hotbar.ActiveItem() is string rod && FishingRod.Is(rod) && world.Backpack[rod] > 0 ? rod : null;

    /// <summary>R reloads a shotgun or replaces a Fishing rod's snapped line.</summary>
    public void Reload() {
        if (ArmedWith is string gun) world.Shotguns.Reload(gun);
        else if (RodInHand != null) world.FishingRod.Restring();
    }

    /// <summary>Space works a pump or bellows, or swings with the current aim.</summary>
    public void Swing() {
        // In a crawl with a den's wolf on them, the player kicks.
        if (world.CaveDens.Hunt?.Stage is CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull) { world.CaveDens.Kick(); return; }
        var station = world.Find(panel.Selection.Thing);
        if (station is { Kind: ThingKind.Pump or ThingKind.Reinforced }) UsePump(station);
        else if (GlassBlowing.PumpAtPlayer(world) is Thing glass) world.Pump(glass);
        else {
            // A shotgun is aimed at the pointer, so its butt goes that way too.
            var aim = ArmedWith != null ? Aimed(view.Mouse).Way : view.FirstPerson ? view.FirstPersonForward : HeldDirection();
            // With no key held the swing goes the way the body is seen to face, so a blow lands where it is drawn: the way
            // just walked while the body is still turning to it, and after that wherever it was last turned, as by a swing
            // aimed with the pointer.
            if (aim == Vector2.Zero) aim = sinceWalked < TurnsWithin && walked != Vector2.Zero ? walked : ActorAnimation.Forward(view.PlayerRig.Root.Rotation.Y);
            Strike(aim, hotbar.ActiveWeapon());
        }
    }

    /// <summary>
    /// Swings a carried weapon along an aim, or the best axe or a bare fist with none, as Space and a right click both do.
    /// A bug net <paramref name="catching"/> sweeps for firebugs instead of striking.
    /// </summary>
    private void Strike(Vector2 aim, string? weapon, bool catching = false) {
        if (staggered > 0) return;
        if (catching && weapon != null && world.ToolKind(weapon) == "net") world.SwingNet(aim);
        else world.Attack(aim, weapon);
    }

    /// <summary>
    /// Uses the item selected on the hotbar toward a point on the ground, as a right click does: food and drink are
    /// taken, a weapon is swung at the point, and items without a use do nothing.
    /// </summary>
    private void UseSelected(Vector2 at) {
        if (!hotbar.TakeSelected() && hotbar.ActiveWeapon() is string weapon) Strike(at - world.Player, weapon, catching: true);
    }

    internal static float ZoomAfterWheel(float zoom, MouseButton wheel) => wheel switch {
        MouseButton.WheelUp => Math.Min(1.6f, zoom + .1f),
        MouseButton.WheelDown => Math.Max(.55f, zoom - .1f),
        _ => zoom,
    };

    /// <summary>A mouse button over the world; <paramref name="overPanel"/> tells that the pointer is on a panel, which passes the wheel on when it has nothing to scroll, but must not zoom the world behind.</summary>
    public void Click(InputEventMouseButton mouse, Vector2 at, bool overPanel) {
        if (mouse.Pressed && !overPanel && !view.FirstPerson) view.Zoom = ZoomAfterWheel(view.Zoom, mouse.ButtonIndex);
        if (mouse.ButtonIndex == MouseButton.Right) {
            if (!mouse.Pressed) { StopGroundDig(); StopPour(); } else if (!overPanel) RightPress(at);
        }
        if (mouse.ButtonIndex == MouseButton.Left && mouse.Pressed) LeftPress(at);
    }

    /// <summary>Switches the visible layer. The remove selector keeps its own layer while it is active.</summary>
    public void ToggleLayer() {
        StopGroundDig(); StopPour();
        var next = Layer == Layer.Surface ? Layer.Underground : Layer.Surface;
        if (Mode is ClickMode.Remove) Mode = new ClickMode.Remove(next);
        else { Mode = new ClickMode.Normal(); selectedLayer = next; }
        if (next == Layer.Surface) panel.ClosePipe();
    }

    private void RightPress(Vector2 at) {
        StopGroundDig(); StopPour();
        if (PlacingPipe) {
            world.Construction.Remove(world.Construction.RemovalAt(null, view.ToWorld(at, PipeGround.FloorY), Layer.Underground));
            return;
        }
        if (Mode is ClickMode.Remove) { ToggleLayer(); return; }
        if (Mode is ClickMode.CarryDestination || world.Me.HeavyCarryId != 0 || world.Rescue.PatientOf(world.Me) != null) return;
        // A right click in the world lets go of a held stack, as a left one does, and does nothing else.
        if (!cursor.Empty) { cursor.Release(); gathering = null; lifting = null; return; }
        if (Layer == Layer.Underground) return;
        if (RodInHand != null) {
            Stop(); lifting = null;
            if (world.Me.FishingCast != null) world.FishingRod.Reel();
            else if (view.TryFishingPoint(at, out var water)) world.FishingRod.CastAt(water);
            return;
        }
        // With a shotgun held ready, every right click in the world shoots at the spot under the pointer, whatever it is.
        if (ArmedWith is string gun) {
            gathering = null; lifting = null;
            var (way, pitch) = Aimed(at);
            world.Shotguns.Shoot(way, pitch, gun);
            return;
        }
        if (Mode is ClickMode.Normal && view.PickFishNet(at) is int fishNet and > 0) {
            Stop(); lifting = null;
            world.FishNets.Retrieve(fishNet);
            return;
        }
        if (Mode is ClickMode.Normal && hotbar.ActiveItem() == FishNets.Item && world.Backpack[FishNets.Item] > 0) {
            Stop(); lifting = null;
            if (view.TryFishingPoint(at, out var water)) world.FishNets.Set(water);
            return;
        }
        var t = view.Pick(at, out float thingDistance);
        Thing? mineFace = null;
        if (Mode is ClickMode.Normal) {
            mineFace = view.PickMineFace(at, out float faceDistance);
            if (t is not { MineDepositOf: > 0 } || faceDistance <= thingDistance) t = mineFace ?? t;
            var tunnelFace = view.PickTunnelFace(at);
            t = tunnelFace ?? t;
            float deerDistance = thingDistance;
            if (tunnelFace == null && mineFace == null && world.BucketPours.SelectedBucket == null &&
                view.PickWorkerOrDeer(at, ref deerDistance).Deer is { } deer) {
                if (deer.Activity == DeerActivity.Downed) {
                    gathering = null; lifting = null;
                    if (hotbar.ActiveWeapon() != null && view.PickWolf(at, deerDistance) is Wolf wolf) UseSelected(wolf.Pos);
                    else world.Deer.RecoverMeat(deer.Id);
                    return;
                }
                if (hotbar.ActiveWeapon() is string weapon && world.ToolKind(weapon) is not ("net" or "shovel")) {
                    gathering = null; lifting = null;
                    UseSelected(deer.Pos);
                    return;
                }
            }
        }
        lakeIceOrder = 0;
        if (t?.Kind == ThingKind.Water && world.LakeIce.Frozen && view.TryGroundPoint(at, out var iceAt, LakeIce.Level)) {
            int site = LakeIce.SiteAt(iceAt);
            if (LakeIce.ValidSite(site)) {
                if (world.LakeIce.IsOpenHole(iceAt)) lakeIceOrder = site + 1;
                else if (world.LakeIce.Covered(LakeIce.Center(site))) lakeIceOrder = -(site + 1);
            }
        }
        if (t is { Kind: ThingKind.Lantern or ThingKind.ExplosiveCharge or ThingKind.TunnelSpot or ThingKind.TunnelFuse }
            || t is { Kind: ThingKind.Tunnel, TunnelStage: not TunnelStage.UtilityTunnel }) { gathering = null; lifting = null; panel.Select(t); return; }
        // With a bug net selected a right click on a firebug swings at it, as one on open ground swings toward the pointer.
        if (t is { Kind: ThingKind.Firebug } && Mode is ClickMode.Normal && hotbar.ActiveItem() is string net && world.ToolKind(net) == "net") {
            gathering = null; lifting = null;
            UseSelected(world.Firebugs.At(t));
            return;
        }
        // The shovel targets sand even when a Pier or boat is drawn over it, and any ground under a firebug.
        if (Mode is ClickMode.Dig && (t is { Roams: true } ||
            t?.Kind is ThingKind.Pier or ThingKind.Boat && view.TryGroundPoint(at, out var beach, raisedSand: true) && Beach.IsSand(beach.Round()))) t = null;
        // A bucket holding water or jam pours out on open ground, and waters a farm plot or planted sapling that takes it; an empty one swings.
        if (Mode is ClickMode.Normal && world.BucketPours.SelectedBucket != null
            && (t != null ? world.BucketPours.Waters(t) : view.PickWorker(at) == null)) {
            gathering = null; lifting = null;
            pourInto = t;
            pouringAt = t?.Pos ?? view.ToWorld(at).Round();
            return;
        }
        if (t?.IsResource == true || t?.IsPage == true || t?.Kind == ThingKind.Farm || t is { Kind: ThingKind.Mine } mine && (mineFace == mine || mine.MineStage != MineStage.Open) || t is { Kind: ThingKind.Pier, PierStage: not PierStage.Open }
            or { Kind: ThingKind.Tunnel, TunnelStage: TunnelStage.UtilityTunnel } or { Kind: ThingKind.MountainStairs, MountainStairStage: MountainStairStage.Marked or MountainStairStage.Supplied }) {
            gathering = t; gatherHeld = false;
            // A page has no page of its own to mark.
            if (!t.IsPage) panel.Mark(t);
        } else gathering = null;
        lifting = t?.Kind is ThingKind.Crate or ThingKind.Barrel ? t : null; liftClock = 0;
        if (t != null) return;
        if (Mode is ClickMode.Dig) {
            if (!view.TryGroundPoint(at, out var ground, raisedSand: true)) return;
            var spot = ground.Round();
            if (world.Holes.Block(spot) is string blocked) { kit.Notify(blocked); return; }
            DiggingAt = spot;
        } else if (Mode is ClickMode.Normal && view.PickWorker(at) == null) {
            // A click on a wolf aims at the wolf: the ground seen through its body lies well behind it, on the far side of
            // the player when the wolf stands between them and the camera.
            UseSelected(view.PickWolf(at)?.Pos ?? view.ToWorld(at));
        }
    }

    /// <summary>
    /// The second press of a double click on a cabin walks the player to its door and in, wherever the pointer is.
    /// The first press opened the cabin's page, which can put the page's windows under the pointer.
    /// So the game hands every left press here before the interface: one that is not such a second press returns false and goes on as usual.
    /// </summary>
    public bool WalkIntoClickedCabin(InputEventMouseButton mouse) {
        if (mouse.ButtonIndex != MouseButton.Left || !mouse.Pressed) return false;
        var cabin = clickedCabin; clickedCabin = null;
        if (!mouse.DoubleClick || !cursor.Empty || Mode is not ClickMode.Normal || cabin == null || world.Find(cabin.Id) is not { Kind: ThingKind.Hut } opened) return false;
        interactionApproach.Cancel(); cabinApproach.Start(opened);
        return true;
    }

    private void LeftPress(Vector2 at) {
        if (world.Rescue.PatientOf(world.Me) != null) {
            if (view.Pick(at) is { Kind: ThingKind.Hut } cabin) world.Rescue.SetDown(cabin.Id);
            return;
        }
        if (Mode is ClickMode.CarryDestination carry) {
            if (world.Find(carry.Load) is not Thing load) { Mode = new ClickMode.Normal(); return; }
            var target = load.Kind switch {
                ThingKind.Log when view.Pick(at) is { Kind: ThingKind.SawingStation } saw => saw,
                ThingKind.SteelBeam when world.Schematics.MetalworkingRevealed => view.PickMineEntrance(at),
                _ => null
            };
            var ground = target?.Pos ?? Vector2.Zero;
            if (target == null && !view.TryGroundPoint(at, out ground, raisedSand: true)) return;
            Mode = new ClickMode.Normal();
            world.HeavyCarry.Start(load, ground, carry.WithPlayer, target);
            return;
        }
        PlaceHeld(false);
        if (Layer == Layer.Underground && Mode is ClickMode.Normal) {
            cursor.Release();
            if (view.PickPipe(at) is Vector2I pipe) panel.SelectPipe(pipe);
            else panel.Close();
            return;
        }
        var t = view.Pick(at, out float thingDistance);
        // A held stack goes into storage clicked in the world; a held container or plan places on open ground, even before a frame has seen the mouse there;
        // and a click anywhere else lets go of the stack, back to its cell.
        if (!cursor.Empty) {
            if (cursor.Stack is HeldStack held && t != null && (t.IsStorage || t.Kind == ThingKind.Hut && Barrel.Is(held.Item))) {
                kit.Run(() => moves.PutDown(t.Inventory, -1, int.MaxValue, t)); return;
            }
            if (Mode.Placing != null && Mode is not ClickMode.Dig) Place(at); else cursor.Release();
            return;
        }
        if (Mode.Placing != null && Mode is not ClickMode.Dig) { Place(at); return; }
        if (Mode is ClickMode.Remove) { world.Construction.Remove(RemovalAt(t, at)); return; }
        if (Mode is ClickMode.Assign assign) { AssignGather(assign, t); return; }
        if (view.PickCollapsedPlayer(at, thingDistance) is PlayerState patient) {
            Stop();
            panel.Close();
            world.Rescue.Lift(patient.Id);
            return;
        }
        var (worker, deer) = Mode is ClickMode.Normal ? view.PickWorkerOrDeer(at, thingDistance) : (view.PickWorker(at, thingDistance), null);
        if (worker != null) panel.Select(worker);
        else if (deer != null) kit.Notify(world.Deer.Inspect(deer));
        else if (t != null) ClickThing(t);
        else panel.Close();
    }

    /// <summary>What the remove selector points at with <paramref name="picked"/> under the mouse at a screen point, or nothing while the selector is away.</summary>
    public Removal RemovalAt(Thing? picked, Vector2 at) {
        if (Mode is not ClickMode.Remove remove) return Removal.None;
        return view.TryGroundPoint(at, out var ground, remove.Layer == Layer.Underground ? PipeGround.FloorY : null, raisedSand: remove.Layer == Layer.Surface)
            ? world.Construction.RemovalAt(picked, ground, remove.Layer)
            : picked == null ? Removal.None : world.Construction.RemovalAt(picked, picked.Pos);
    }

    private void AssignGather(ClickMode.Assign assign, Thing? t) {
        var worker = world.Workers.FirstOrDefault(w => w.Id == assign.Worker);
        if (worker == null || t?.IsResource != true) { kit.Notify("Choose a resource in the world or from the menu."); return; }
        if (t.Kind != ThingKind.Berries && world.GatherBlock(t, true) is string blocked) { kit.Notify(blocked); return; }
        world.SetDuty(worker, t, JobKind.Gather, true);
        FinishWorkOrder(worker);
        kit.Refresh();
    }

    /// <summary>Assigns gathering from the resource menu without pointing at a spot in the world.</summary>
    public void AssignGather(ThingKind kind) {
        if (Mode is not ClickMode.Assign assign || world.Workers.FirstOrDefault(w => w.Id == assign.Worker) is not Worker worker) return;
        world.GiveGatherOrder(worker, kind);
        FinishWorkOrder(worker);
    }

    private void FinishWorkOrder(Worker worker) {
        Mode = new ClickMode.Normal();
        if (!panel.ShowsCrewWorker(worker)) panel.Select(worker);
    }

    /// <summary>Opens a thing's page; a cabin's is the one the second press of a double click then walks into. A page lying in the world has none: the player walks over and picks it up.</summary>
    private void ClickThing(Thing t) {
        if (t.IsPage) { gathering = t; return; }
        if (t.Kind == ThingKind.Hut) clickedCabin = t;
        panel.Select(t);
    }

    /// <summary>
    /// Placement stays on without opening what was placed, so several go down in a row until the materials or containers run out.
    /// A mine opens its panel instead, since each cliff takes only one.
    /// The backpack still holds what a placement just sent will cost, and the mine's panel opens when the server names it.
    /// </summary>
    private void Place(Vector2 screen) {
        if (!view.TryGroundPoint(screen, out var ground, SteelPipes.IsPlan(Mode.Placing) ? PipeGround.FloorY : null, raisedSand: Mode.Placing == ThingKind.GravelPath,
                tunnelPlan: Mode.Placing == ThingKind.Tunnel, mountainStairPlan: Mode.Placing == ThingKind.MountainStairs)) return;
        var at = Mode.Placing is ThingKind kind && (kind == ThingKind.MountainStairs || MineSupports.IsPlan(kind)) ? ground : ground.Round();
        if (Mode is ClickMode.Container { BackpackSlot: >= 0 } selected && ContainerCount(selected) == 0) {
            Mode = new ClickMode.Normal();
            return;
        }
        bool fits = Fits(at);
        if (fits && Mode.Placing == ThingKind.TimberSupport && world.Mines.SupportAt(at) is MineSupports.Site site) {
            Stop();
            world.ResetGather();
            interactionApproach.Start(site.Mine, world.Mines.TimberStand(site), ready: false,
                _ => world.Construction.Build(ThingKind.TimberSupport, site.Position), "No clear path to the timber support point.", anySelection: true);
        } else if (fits && Mode.Placing == ThingKind.SteelSupport) {
            Stop();
            world.Construction.Build(ThingKind.SteelSupport, at);
            Mode = new ClickMode.Normal();
            if (placingHeld && cursor.Plan != null) cursor.Release();
            return;
        } else if (Mode is ClickMode.Container container) PlaceContainerAt(container, at);
        else if (Mode is ClickMode.Build build) world.Construction.Build(build.Kind, at, build.Rotation, build.Shape);
        // Pipe placement also takes up laid pipes, even with no materials left in the backpack.
        if (!fits || SteelPipes.IsPlan(Mode.Placing) || Mode.Placing is not (ThingKind.Mine or ThingKind.Pier or ThingKind.Tunnel or ThingKind.MountainStairs or ThingKind.SulfurQuarry) && CanPlaceAgain()) return;
        Mode = new ClickMode.Normal();
        // A plan on the cursor goes once nothing more can be paid for; a held container stack runs out by itself.
        if (placingHeld && cursor.Plan != null) cursor.Release();
    }

    /// <summary>Places the container from the cursor, its chosen backpack cell or the active hotbar stack.</summary>
    private void PlaceContainerAt(ClickMode.Container container, Vector2 at) {
        string item = container.Item;
        void Put() {
            if (Barrel.Is(item)) world.PlaceBarrel(item, at, container.Rotation);
            else if (Lanterns.IsItem(item)) world.Lanterns.Place(item, at, container.Rotation);
            else if (item == Explosives.Item) world.Explosives.Place(item, at);
            else world.PlaceCrate(item, at, container.Rotation);
        }
        if (placingHeld && cursor.Stack?.Item == item) world.FromHeldStack(Put);
        else if (container.BackpackSlot >= 0) hotbar.FromStack(container.BackpackSlot, Put);
        else if (hotbar.ActiveItem() == item) hotbar.FromStack(hotbar.ActiveStack(), Put);
        else Put();
    }

    /// <summary>Whether a placement at <paramref name="at"/> can go ahead under the rules shown by its preview.</summary>
    private bool Fits(Vector2 at) {
        var kind = Mode.Placing!.Value;
        return (Mode is ClickMode.Container container ? world.Construction.PlacementBlock(kind, at, container.Item, container.Rotation)
            : world.Construction.PlacementBlock(kind, kind == ThingKind.Pier ? at : world.Construction.Snap(kind, at), rotation: Mode.Rotation, pipeShape: ((ClickMode.Build)Mode).Shape)) == null;
    }

    /// <summary>Whether another can be paid for, on top of the one just sent.</summary>
    private bool CanPlaceAgain() => Mode switch {
        ClickMode.Container container => ContainerCount(container) > 1,
        ClickMode.Build build => world.Data.Buildings[build.Kind].Cost.All(cost => world.Backpack[cost.Key] >= cost.Value * 2),
        _ => false
    };

    /// <summary>How many matching containers can be placed from the chosen cell or the backpack as a whole.</summary>
    private int ContainerCount(ClickMode.Container container) {
        if (container.BackpackSlot < 0) return world.Backpack[container.Item];
        var layout = world.Backpack.Layout;
        if (container.BackpackSlot >= layout.Count) return 0;
        var slot = layout[container.BackpackSlot];
        return slot.Item == container.Item ? slot.Free : 0;
    }
}
