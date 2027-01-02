using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The UI checks of mines: marking one at every ore, excavating a mine by hand and its page through the stages.</summary>
    private async Task RunMineUIChecks() {
        await TestClean(CheckAMineIsMarkedAtTheCliffOfEveryOreByAClick);
        await TestClean(CheckMineSwitchesToTheCutawayAtTheMouth);
        await TestClean(CheckRightMouseExcavatesTheOpenMineFace);
        await TestClean(CheckTheTimberSupportPreviewSnapsAndThePlayerCanPlaceIt);
        await TestClean(CheckFallingRocksKillAndBuryTheMiner);
        await TestClean(CheckMinePageFollowsTheMineThroughItsStages);
        await TestClean(CheckSteelSupportsRiseAndStayVisibleInTheCutaway);
    }

    private async Task CheckSteelSupportsRiseAndStayVisibleInTheCutaway() {
        var home = Hosted.Player;
        WorldSteps.RunUntilOnDutyFor(Hosted, 45);
        var mine = MineOreSteps.OpenIronMine(Hosted);
        mine.MineExcavated = 67;
        mine.MineTimberSupports = 7;
        int picks = Give(Hosted, "steel_pick");
        MineOreSteps.ExcavateLayer(Hosted, mine);
        Hosted.ResetGather();
        var passage = new MinePassage(mine);
        var helper = AddWorker(Hosted, passage.At(13));
        var beam = Hosted.Add(ThingKind.SteelBeam, passage.At(15), 1, passage.Inward.Angle());
        await WarpAndWait(passage.At(18.9f, .35f));
        await KeyStroke(Key.B);
        await DoubleClick("build_steel_support");
        var aim = view.Screen(passage.At(19.55f, .35f));
        await Hover(aim);
        await Until(() => view.PlacementGhost is { Visible: true } ghost && ghost.Position.DistanceTo(WorldView.To3(passage.At(19.57f))) < .02f,
            "the steel preview snapping to the exposed point", 3);
        await Click(aim);
        await Until(() => world.Find(beam.Id) is { HeavyCarried: true, Progress: > .4f } &&
            view.PropOf(beam.Id) is { Shown: true } load && load.Root.GlobalPosition.Y > 1.4f,
            "the window receiving the fitting progress and lifting the steel beam", 8);
        var tunnel = ((MineProp)view.PropOf(mine.Id)!).Passage;
        var left = tunnel.GetNode<Node3D>("SteelSupport20/LeftPost");
        var right = tunnel.GetNode<Node3D>("SteelSupport20/RightPost");
        await Until(() => left.IsVisibleInTree() && right.IsVisibleInTree() && left.Rotation.X > .04f,
            "the crew tipping both posts upright", 3);
        int heard = sounds.Played;
        await Until(() => view.PlayerRig.ToolShown == "steel_hammer" && view.WorkerRig(helper.Id).ToolShown == "steel_hammer" &&
            sounds.Heard("anvil_work", heard), "both carriers hammering the pins", 3);
        await Until(() => world.Find(beam.Id) == null && world.Find(mine.Id)?.MineSteelSupports == 8, "the frame seating", 3);
        Require(left.IsVisibleInTree() && right.IsVisibleInTree() && left.Rotation.IsZeroApprox() && right.Rotation.IsZeroApprox() &&
            left.GlobalPosition.DistanceTo(right.GlobalPosition) > 2.4f, "the installed frame must remain upright on both sides of the cutaway");
        Hosted.Fire(helper);
        Drop(Hosted, "steel_pick", picks);
        RemoveThings(Hosted, t => t == mine || t.MineDepositOf == mine.Id);
        await WarpAndWait(home);
    }

    private async Task CheckTheTimberSupportPreviewSnapsAndThePlayerCanPlaceIt() {
        var home = Hosted.Player;
        var mine = MineOreSteps.OpenIronMine(Hosted);
        int picks = Give(Hosted, "steel_pick");
        int woodBefore = Hosted.Backpack["wood"];
        Require(Give(Hosted, "wood") == 1, "the player needs one Wood for the manual support");
        for (int i = 0; i < 8; i++) MineOreSteps.ExcavateLayer(Hosted, mine);
        Hosted.ResetGather();
        var passage = new MinePassage(mine);
        await WarpAndWait(passage.At(4.1f));
        await KeyStroke(Key.B);
        await DoubleClick("build_timber_support");
        Require(player.Mode.Placing == ThingKind.TimberSupport, "the Timber support plan must start placement");
        await KeyStroke(Key.V);
        Require(player.Mode.Rotation == 0, "the support must stay aligned with the passage");
        var aim = view.Screen(passage.At(4.55f, .5f));
        await Hover(aim);
        var frame = WorldView.To3(passage.At(4.82f));
        await Until(() => view.PlacementGhost is { Visible: true } ghost && ghost.Position.DistanceTo(frame) < .02f,
            "the timber preview snapping from the pointer to the 5 m frame", 3);
        await Click(aim);
        await Until(() => world.Me.TimberFitting is { Depth: 5, Seconds: > .10f } && view.PlayerAnimation == ActorAction.PickUp,
            "the window receiving the progress and showing the same timber fitting action as a miner", 5);
        Require(HostedMe.TimberFitting is { Depth: 5 } && mine.MineTimberSupports == 0 && world.Backpack["wood"] == woodBefore + 1,
            "the player must be standing at the post, with the Wood unspent while fitting");
        await Until(() => world.Find(mine.Id) is { MineTimberSupports: 1 } && world.Backpack["wood"] == woodBefore,
            "the host fitting the support and the window receiving the installed frame and Wood cost", 4);
        Require(mine.MineTimberSupports == 1 && mine.Inventory["wood"] == 0,
            "manual fitting must use the player's backpack and leave Supply alone");
        if (player.Mode.Placing != null) await KeyStroke(Key.Escape);
        Drop(Hosted, "steel_pick", picks);
        RemoveThings(Hosted, t => t == mine || t.MineDepositOf == mine.Id);
        await WarpAndWait(home);
    }

    /// <summary>Follow the same miner and rock face from the strike through burial so a jump between the two is visible.</summary>
    private async Task CheckFallingRocksKillAndBuryTheMiner() {
        WorldSteps.RunUntilOnDutyFor(Hosted, 12);
        var start = Hosted.Player;
        var cliff = await StandAtIronCliff();
        var mine = Hosted.Construction.Build(ThingKind.Mine, cliff.MineSpot)!;
        OpenMine(mine);
        mine.MineExcavated = 8;
        var passage = new MinePassage(mine);
        await WarpAndWait(passage.At(1));
        var miner = AddWorker(Hosted, passage.At(4.18f, -.82f));
        miner.Tool = "steel_pick";
        Hosted.SetDuty(miner, mine, JobKind.Mine, true);
        MineCaveInSteps.SetCaveInRolls(Hosted, 0);
        await Until(() => view.PropOf(mine.Id) is { Shown: true } && world.Workers.Any(w => w.Id == miner.Id),
            "the miner and passage reaching the window", 3);
        var tunnel = ((MineProp)view.PropOf(mine.Id)!).Passage;
        var face = ModelSteps.AllMeshes(tunnel).Single(m => m.Mesh == MineShape.WorkingFace);
        var dugTo = face.GlobalPosition;
        int heard = sounds.Played;
        Hosted.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        await Until(() => miner.Health == 0 && world.Workers.All(w => w.Id != miner.Id)
            && world.Find(mine.Id)?.MineRubble > 0, "the rockfall killing the miner on the host and in the window", 8);
        await Until(() => sounds.Heard("mine_cave_in", heard), "hearing the mine cave-in", 2);
        Require(!sounds.Heard("rock_blast", heard) && !sounds.Heard("explosion", heard), "a cave-in must not play a blast");
        var rock = view.FindChild($"MineCaveInRock{miner.Id}", true, false) as MeshInstance3D;
        Require(rock != null, "a loose rock must fall toward the miner");
        var rig = view.WorkerRig(miner.Id);
        var vertices = rock.Mesh.GetFaces();
        await Until(() => rock.IsVisibleInTree() && vertices.Any(point =>
            (rock.GlobalTransform * point).DistanceTo(rig.Head.GlobalTransform * new Vector3(0, .333f, 0)) < .025f),
            "the falling rock touching the ridge of the miner's hard hat", 2);
        var at = new Vector2(rig.Root.GlobalPosition.X, rig.Root.GlobalPosition.Z);
        Require(passage.AtFace(at) && miner.Pos.DistanceTo(at) < .05f && rig.ShownPose.RaiseL > 90,
            $"the rock must hit the bracing miner at the original face. Saw {at} instead of {miner.Pos}, arm at {rig.ShownPose.RaiseL} degrees.");
        var pieces = tunnel.FindChild("MineRubble", true, false).GetChildren().OfType<MeshInstance3D>().ToArray();
        Require(pieces.All(p => !p.IsVisibleInTree() || p.GlobalPosition.Y > 1), "the floor must stay clear until the miner is struck");
        await Until(() => rig.Root.IsVisibleInTree() && rig.Head.GlobalPosition.Y < .46f, "the miner falling to the ground", 2);
        await Until(() => !GodotObject.IsInstanceValid(rig.Root) || !rig.Root.IsVisibleInTree(), "the rubble covering the fallen miner", 4);
        await Until(() => !GodotObject.IsInstanceValid(rock), "the last stones settling", 6);
        Require(face.GlobalPosition.DistanceTo(dugTo) <= .26f, "the roof must fall in place without sliding the excavated face toward the entrance");
        Require(pieces.Any(p => p.IsVisibleInTree() && p.GlobalPosition.DistanceTo(WorldView.To3(at)) < .9f)
            && pieces.Any(p => p.IsVisibleInTree() && p.GlobalPosition.Y > 1.2f), "rubble must stay on the floor at the impact and pile up above it");
        var body = world.ThingsOf(ThingKind.HumanCorpse).Single(t => t.HumanCorpse?.ActorId == miner.Id);
        var box = world.ThingsOf(ThingKind.Grave).Single(t => t.HumanCorpseId == body.Id);
        Require(view.PropOf(body.Id)?.Shown != true && view.PropOf(box.Id)?.Shown != true, "the body and recovery box must stay under the rubble");
        RemoveThings(Hosted, t => t == mine || t.MineDepositOf == mine.Id || t.Id == body.Id || t.Id == box.Id);
        await WarpAndWait(start);
        await CloseWithEsc();
    }

    /// <summary>Marks a mine on every ore through the build plan and a ground click, which snaps it to the cliff and opens its page on its two stages.</summary>
    private async Task CheckAMineIsMarkedAtTheCliffOfEveryOreByAClick() {
        var home = Hosted.Player;
        foreach (var ore in Cliff.Ores) {
            var cliff = Cliff.Of(ore);
            var spot = cliff.MineSpot;
            await WarpAndWait(spot + cliff.Face * 3);
            await KeyStroke(Key.B);
            await DoubleClick("build_mine");
            Require(player.Mode.Placing == ThingKind.Mine, "A double click on the mine plan must enter placement mode.");
            await KeyStroke(Key.C); await KeyStroke(Key.V); await KeyStroke(Key.V);
            Require(player.Mode.Placing == ThingKind.Mine && player.Mode.Rotation == 0, "C and V must leave a mine lined up with its cliff.");
            // Off the exact spot, so the click shows the plan snapping to the cliff.
            await Click(view.Screen(spot + cliff.Face * .8f + cliff.Along * .8f));
            var mine = world.Things.LastOrDefault(t => t.Kind == ThingKind.Mine);
            Require(mine != null, $"A click near the {ore} cliff must create a mine.");
            Require(mine.Pos == spot, $"A click near the {ore} cliff must mark the mine on the cliff's spot.");
            Require(panel.Visible && view.Selection.Thing == mine.Id, $"A click near the {ore} cliff must select the new mine.");
            Require(player.Mode.Placing == null, $"A click near the {ore} cliff must end placement mode.");
            Require(new[] { "Stage 1 · Deliver frame materials", "Stage 2 · Fit the frame" }.Select((title, i) => panel.FindChild($"stage_{i + 1}", true, false) is Control node && node.TooltipText.StartsWith(title)).All(found => found),
                "The mine panel must show its two stages.");
        }
        RemoveThings(Hosted, t => t.Kind == ThingKind.Mine); await CloseWithEsc(); await WarpAndWait(home);
    }

    /// <summary>Walking across the mine mouth switches between the valley and the underground cutaway.</summary>
    private async Task CheckMineSwitchesToTheCutawayAtTheMouth() {
        var start = Hosted.Player;
        var cliff = await StandAtIronCliff();
        var mine = Hosted.Construction.Build(ThingKind.Mine, cliff.MineSpot)!;
        var passage = new MinePassage(mine);
        var ore = Hosted.ThingsOf(ThingKind.Iron).OrderBy(t => t.Pos.DistanceSquaredTo(mine.Pos)).First();
        await WarpAndWait(passage.At(-.4f));
        await Until(() => view.PropOf(ore.Id) is { Shown: true } && view.PropOf(mine.Id) is { Shown: true },
            "the mine entrance and nearby iron showing from the valley", 3);
        var environment = view.GetWorld3D().Environment;
        Require(environment.BackgroundColor != Colors.Black, "the valley should stay visible right up to the mine mouth");
        await Holding(Key.D, () => Until(() => passage.Depth(world.Player) > .1f, "walking through the mine mouth", 3));
        Require(environment.BackgroundColor == Colors.Black && view.PropOf(ore.Id) is { Shown: false }
            && view.PropOf(mine.Id) is { Shown: true }, "crossing the mouth should immediately show only the underground passage");
        await Holding(Key.A, () => Until(() => passage.Depth(world.Player) < -.1f, "walking back into the valley", 3));
        Require(environment.BackgroundColor != Colors.Black && view.PropOf(ore.Id) is { Shown: true },
            "stepping out of the mine should immediately restore the valley");
        OpenMine(mine);
        mine.MineExcavated = MinePassage.ExcavationLimit;
        passage = new MinePassage(mine);
        await WarpAndWait(passage.At(passage.OpenLength - 1));
        await Until(() => environment.BackgroundColor == Colors.Black && view.PropOf(mine.Id) is { Shown: true },
            "the passage staying visible past sight of its entrance", 3);
        RemoveThings(Hosted, t => t == mine);
        await WarpAndWait(start);
        await CloseWithEsc();
    }

    /// <summary>Holding the right mouse button on the exposed rock face walks up to it and excavates stone.</summary>
    private async Task CheckRightMouseExcavatesTheOpenMineFace() {
        var start = Hosted.Player;
        var cliff = await StandAtIronCliff();
        var mine = Hosted.Construction.Build(ThingKind.Mine, cliff.MineSpot)!;
        OpenMine(mine);
        var passage = new MinePassage(mine);
        await WarpAndWait(passage.At(.2f));
        Give(Hosted, "steel_pick", 1);
        await Until(() => view.PropOf(mine.Id) is { Shown: true } && world.Backpack["steel_pick"] > 0,
            "the open mine appearing and the player carrying the steel pick", 2);
        var tunnel = ((MineProp)view.PropOf(mine.Id)!).Passage;
        var rock = ModelSteps.AllMeshes(tunnel).Single(m => m.Mesh == MineShape.WorkingFace);
        var points = rock.Mesh.GetFaces();
        Require(points.Any(p => p.Y < .4f && p.Z > .15f) && points.Any(p => p.Y > 1.5f && p.Z > .15f)
            && points.All(p => p.Z < .4f && p.Y >= 0), "the rock face must jut out near the floor and overhead without reaching the miner or crossing the floor");
        await CloseWithEsc();
        var face = passage.Face;
        await Until(() => view.PickMineFace(view.Screen(face, .95f), out _)?.Id == mine.Id, "the mine face picking from the overhead view", 3);
        await Hover(view.Screen(face, .95f));
        Require(!OverInterface, "the pointer must be over the rock face rather than the interface");
        int soundsBefore = sounds.Played;
        var point = RightPress(face, .95f);
        var (mined, result) = await TryUntil(
            () => (Stone: mine.Output!["stone"], Action: view.PlayerAnimation, Heard: sounds.Heard("mine_ore", soundsBefore)),
            seen => seen.Stone > 0 && seen.Action == ActorAction.SteelMine && seen.Heard, 8);
        Require(mined, $"the player must walk in and excavate with a visible, audible strike. Saw {result}, position {Hosted.Player}, target {HostedMe.GatherTarget}, mode {player.Mode}.");
        Require((Hosted.Player - mine.Pos).Dot(cliff.Face) < -2.28f && mine.Output!.Count == mine.Output["stone"],
            "the player must work inside the mine and excavate stone");
        await ReleaseGather(point);
        await WarpAndWait(start);
        Drop(Hosted, "steel_pick", 1);
        RemoveThings(Hosted, t => t == mine);
        await CloseWithEsc();
    }

    /// <summary>A mine's page left open follows the mine from stage to stage and on to the open mine.</summary>
    private async Task CheckMinePageFollowsTheMineThroughItsStages() {
        var start = Hosted.Player;
        var cliff = await StandAtIronCliff();
        var mine = Hosted.Construction.Build(ThingKind.Mine, cliff.MineSpot)!;
        await ClickOn(mine);
        await Until(() => HasLabel(panel, "Stage 1 · Deliver frame materials") && ShowsChild(panel, "supply_wood"),
            "opening the marked mine on its supplies", 3);
        mine.MineStage = MineStage.Supplied;
        await Until(() => HasLabel(panel, "Stage 2 · Fit the frame") && OnPage("progress") is ProgressBar { Value: 0 },
            "the open mine page moving from supplies to fitting", 3);
        await OpenWorkers();
        Require(ShowsChild(panel.Workers, "job_build"), "the mine should offer Build while the frame needs fitting");
        mine.MineStage = MineStage.Open;
        await Until(() => ShowsChild(panel, "output_stone") && !HasLabel(panel, "Stage 2 · Fit the frame"), "the open mine page showing the mine's outputs once it opens", 3);
        Require(ShowsChild(panel, "support_supply") &&
            OnPage("mine_safety") is OptionButton { Selected: 0 } safety &&
            safety.GetItemText(0) == "Work safely" && safety.GetItemText(1) == "Dig past the timber limit" &&
            safety.GetItemText(2) == "Dig without supports", "the open mine must offer Supply and the three safety settings");
        Require(!ShowsChild(panel.Workers, "job_build") && ShowsChild(panel.Workers, "job_haul") && ShowsChild(panel.Workers, "job_mine"),
            "an open mine should offer Haul and Mine without Build");
        var miner = AddWorker(Hosted, Mines.Door(mine));
        miner.Tool = "steel_pick";
        Hosted.Assign(miner, mine);
        await Until(() => panel.FindChild("miner_1", true, false) is TextureRect hat && hat.TooltipText == miner.Name,
            "the first lit hard hat naming the miner at the face", 3);
        var occupied = (TextureRect)panel.FindChild("miner_1", true, false)!;
        var free = (TextureRect)panel.FindChild("miner_2", true, false)!;
        Require(occupied.Modulate == Colors.White && free.Modulate == Style.Unready && free.TooltipText == "",
            "only the occupied mining slot should be lit and named");
        await Hover(occupied);
        Require(GetViewport().GuiGetHoveredControl() == occupied, "hovering the lit hard hat should show the miner's name");
        Hosted.Assign(miner, null);
        await Until(() => occupied.Modulate == Style.Unready && occupied.TooltipText == "",
            "the hard hat dimming and clearing the name when the miner comes out", 3);
        miner.Tool = "";
        Hosted.Fire(miner);
        RemoveThings(Hosted, t => t == mine); await CloseWithEsc(); await WarpAndWait(start);
    }
}
