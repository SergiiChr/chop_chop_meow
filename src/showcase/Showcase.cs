using System;
using System.Linq;
using Godot;

namespace ChopChopMeow;

/// <summary>The review fixtures behind <c>--showcase</c> and its flags: settled scenes for screenshots, separate from a playable game.</summary>
public sealed class Showcase(World world, WorldView view, SidePanel panel, Control ui, BlackHole blackHole, PauseMenu menu, UiKit kit, GoalPopup goalPopup) {
    /// <summary>
    /// Diary review: the player on the lake's shore by its floating page, with a page lying on the ground beside them and three finds in their diary, two of whose days are unread.
    /// <c>--diary-fall</c> drops that page off the oak beside them a second in instead, since a player has one fallen page at a time.
    /// <c>--panel</c> opens the diary, <c>--diary-day N</c> opens day N large and <c>--diary-find</c> shows the pop-up of a page found in leaves.
    /// <c>--diary-first</c> leaves the diary empty and no page on the ground, so the lake's page is the player's first find.
    /// </summary>
    private void DiaryReview() {
        var me = world.Me;
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", .2f);
        var page = world.ThingsOf(ThingKind.FloatingPage)[0];
        var floating = Diary.FloatAt(page, world.Time);
        var shore = Terrain.WaterPoint(floating);
        var inland = (shore - Terrain.Lake).Normalized();
        world.S.Things.RemoveAll(t => !t.IsPage && t.Pos.DistanceTo(shore) < 8 && t.Kind != ThingKind.Water);
        world.S.Workers.Clear(); world.S.Orders.Clear(); world.S.Remembered.Clear(); world.S.Wolves.Clear();
        world.Player = shore + inland * .6f;
        var tree = world.Add(ThingKind.Tree, shore + inland * 4.5f + inland.Orthogonal() * 2, World.TreeWood);
        if (!Launch.Has("--diary-first")) {
            me.DiaryFinds.AddRange([DiaryFind.Sand, DiaryFind.Berries, DiaryFind.Tree]);
            me.DiaryRead.AddRange([6, 36]);
            if (Launch.Has("--diary-fall")) view.GetTree().CreateTimer(1).Timeout += () => world.Diary.Drop(me, tree.Pos - inland * 1.2f);
            else world.Diary.Drop(me, world.Player + inland.Orthogonal() * 1.4f + inland * .8f);
        }
        if (Launch.Has("--diary-find")) me.DiaryFinding = DiaryFind.Leaves;
        world.Tick(0); view.Zoom = Launch.Number("--zoom", 1.8f);
        if (Launch.Has("--panel")) panel.Open(Page.Diary); else panel.Close();
        if (Launch.Value("--diary-day") is string day) panel.ReadingSheet.Open(int.Parse(day), quiet: true);
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>Review a mine with a real crew excavating and carrying stone to accepting storage.</summary>
    private void MineReview() {
        bool caveIn = Launch.Has("--mine-cave-in");
        string? scene = Launch.Value("--mine-cave-in");
        string? steel = Launch.Value("--mine-steel-support");
        var stage = int.TryParse(Launch.Value("--mine-stage"), out int n) && Enum.IsDefined((MineStage)n) ? (MineStage)n : MineStage.Open;
        var cliff = Cliff.Of(Kinds.Parse(Launch.Value("--mine-ore")) ?? ThingKind.Iron);
        world.Player = cliff.MineSpot + cliff.Face * 3;
        var mine = world.Construction.Build(ThingKind.Mine, cliff.MineSpot)!;
        mine.MineStage = stage;
        if (stage == MineStage.Supplied) mine.Progress = world.Mines.StageSeconds / 2;
        int supply = steel != null ? 3 : caveIn ? 2 : (int)Math.Clamp(Launch.Number("--mine-supply", 0), 0, MineSupports.LastSupport / MineSupports.Interval);
        if (stage == MineStage.Open && supply > 0) {
            world.S.Backpack.Add(MineSupports.Timber, supply);
            world.Mines.Supply(mine, MineSupports.Timber, supply);
        }
        world.SetFilter(world.Add(ThingKind.Chest, mine.Pos + cliff.Face * 3 + cliff.Along * 2), Inventory.Everything, false, true);
        if (caveIn) {
            // Seed only this review. Its first two unsupported sections both collapse if the player opens them.
            world.Mines.CaveIns.Rolls = new Random(1);
            var rack = world.Add(ThingKind.Toolstation, mine.Pos + cliff.Face * 4 - cliff.Along * 2);
            world.SetFilter(rack, Inventory.Everything, false, true);
            rack.Inventory.Add("steel_shovel", 3);
            world.S.Backpack.Add(MineSupports.Timber, 3);
            world.S.Backpack.Add("steel_shovel", 1);
        }
        var entrance = new MinePassage(mine);
        if (Launch.Has("--mine-trade")) {
            world.Add(ThingKind.Signpost, entrance.At(-7.7f, -1.2f));
            world.S.Backpack.Add(Inventory.Coins, 500);
        }
        foreach (var w in world.Workers) world.Assign(w, null);
        if (!Launch.Has("--idle")) foreach (var w in world.Workers.Take(3)) {
            w.Passage = Passage.None;
            w.Ferry = 0;
            w.Pos = stage == MineStage.Open ? entrance.At(.6f, (w.Id % 3 - 1) * .38f) : entrance.Door;
            if (stage == MineStage.Open) {
                w.Tool = "steel_pick";
                world.SetDuty(w, mine, JobKind.Mine, true);
            } else world.Assign(w, mine);
        }
        world.S.Time = world.Data.DaySeconds * (steel != null ? .06f : caveIn ? .12f : Launch.Has("--night") ? .55f : .2f);
        int steps = (int)(4 * Math.Clamp(Launch.Number("--mine-seconds", steel != null ? 340 : caveIn ? 180 : 20), 0, steel != null ? 340 : 180));
        float stop = steel != null ? MineSupports.TimberLimit : caveIn ? 15 : float.PositiveInfinity;
        for (int i = 0; i < steps && MinePassage.Length(mine) < stop; i++) world.Tick(.25f, steel != null);
        if (scene is "waiting" or "resupply" or "repeat") {
            // Hire the relief crew before the fall so they have different names from the miners killed inside.
            var post = world.ThingsOf(ThingKind.Signpost).First();
            world.S.Backpack.Add(Inventory.Coins, 3 * world.Data.HireOffers[WorkerTier.Base].Upfront);
            world.Player = post.Pos + Vector2.One;
            var relief = new[] { world.Hire(post)!, world.Hire(post)!, world.Hire(post)! };
            world.Player = entrance.Door;
            world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
            for (int i = 0; i < 80 && mine.MineLastIncidentDay == 0; i++) world.Tick(.25f);
            foreach (var worker in relief) {
                worker.Passage = Passage.None;
                worker.Ferry = 0;
                worker.Pos = entrance.Door;
                world.SetDuty(worker, mine, JobKind.Mine, true);
            }
            for (int i = 0; i < 320 && world.Mines.SupportBlock(mine) != MineSupports.NeedsTimber; i++) world.Tick(.25f);
        }
        var passage = new MinePassage(mine);
        world.Player = Launch.Has("--mine-exterior") ? passage.At(-5.3f) : passage.At(passage.OpenLength - 2.2f);
        if (Launch.Has("--panel")) panel.Select(mine); else panel.Close();
        if (scene is "impact" or "repeat") view.GetTree().CreateTimer(.8).Timeout += () => world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
        if (scene == "resupply") view.GetTree().CreateTimer(.8).Timeout += () => world.Mines.Supply(mine, MineSupports.Timber, 3);
        if (steel != null) MineSteelReview(mine, steel);
        view.Zoom = Launch.Number("--zoom", 1.25f);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (Launch.Value("--camera-pitch") != null) view.CameraPitch = Launch.Number("--camera-pitch", 30);
    }
    private void MineSteelReview(Thing mine, string stage) {
        if (MinePassage.Length(mine) != MineSupports.TimberLimit)
            throw new InvalidOperationException($"The steel support review stopped at {MinePassage.Length(mine):0.##} m. {world.Mines.SupportBlock(mine)} {string.Join(" / ", world.Workers.Select(worker => worker.Status))}");
        var passage = new MinePassage(mine);
        var crew = world.Workers.Take(2).ToArray();
        var apron = passage.At(-4.5f);
        world.S.Things.RemoveAll(ThingKind.Tree, tree => tree.Pos.DistanceSquaredTo(apron) < 25);
        world.S.Health = world.S.Hunger = world.S.Thirst = 100;
        world.S.Time = world.Data.DaySeconds * .11f;
        crew[0].Pos = passage.At(-5.3f, -.4f);
        crew[1].Pos = passage.At(-5.3f, .4f);
        if (stage is "supply-placement" or "legacy-supply") {
            MineSupplyReview(mine, passage, crew, stage);
            return;
        }
        var beam = world.Add(ThingKind.SteelBeam, passage.At(-6.35f), 1, passage.Inward.Angle());
        world.Player = passage.At(-5.5f, -2.4f);
        if (stage == "delivery") {
            world.Add(ThingKind.Signpost, passage.At(-7.8f, -3.5f));
            foreach (var w in world.Workers) world.SetDuty(w, mine, JobKind.Mine, false);
            view.CameraOn = passage.At(-4.5f);
            panel.Select(beam);
            view.GetTree().CreateTimer(1.3).Timeout += () => world.HeavyCarry.Start(beam, default, false, mine);
            return;
        }
        if (stage == "recipe-map") {
            panel.Map.OpenAt(ThingKind.SteelSupport.Id());
            return;
        }
        if (stage is "goal" or "metalworking" or "schematics") {
            var post = world.Add(ThingKind.Signpost, passage.At(-7.8f, -3.5f));
            world.Player = post.Pos + passage.Inward;
            if (stage == "schematics") panel.ShowSchematics(Schematics.MetalworkingBook);
            else {
                var wanted = stage == "goal" ? GoalId.SteelSupports : GoalId.Metalworking;
                foreach (var goal in Goals.Entries) if (goal.Id == wanted) menu.OpenGoal(goal);
            }
            return;
        }
        bool manual = stage is "manual" or "manual-fitting";
        if (stage == "supply" || manual) foreach (var w in world.Workers) world.SetDuty(w, mine, JobKind.Mine, false);
        if (!world.HeavyCarry.Start(beam, default, false, mine))
            throw new InvalidOperationException("The review crew could not start its delivery.");
        for (int i = 0; i < 360; i++) {
            world.Tick(.25f, true);
            if (manual && world.Mines.Steel.Supplied(mine) == 1 && world.Me.HeavyCarryId == 0 && beam.HeavyOrderBy == 0) {
                world.Player = passage.At(18.9f, .35f);
                view.CameraOn = passage.At(19.6f);
                if (stage == "manual") { panel.Open(Page.Build); return; }
                world.Construction.Build(ThingKind.SteelSupport, passage.At(19.8f));
                if (world.Me.HeavyCarryId != beam.Id) throw new InvalidOperationException("The review player could not start fitting the beam.");
                manual = false;
            }
            if (stage == "supply" && world.Mines.Steel.Supplied(mine) == 1) {
                view.CameraOn = passage.At(-3.4f);
                panel.Select(mine);
                return;
            }
            if (stage is "fitting" or "manual-fitting" && beam.HeavyCarried && passage.Depth(beam.Pos) > 14) {
                if (stage == "fitting") world.Player = passage.At(passage.Depth(beam.Pos) - 2);
                view.CameraOn = beam.Pos + passage.Inward * 2.2f;
                panel.Select(mine);
                return;
            }
            if (stage == "recovery" && MinePassage.Length(mine) == 25) {
                world.Player = passage.At(23.8f);
                view.CameraOn = passage.At(19.5f);
                panel.Select(mine);
                world.Mines.CaveIns.Rolls = new Random(1);
                view.GetTree().CreateTimer(.8).Timeout += () => world.Mines.SetSafety(mine, MineSafety.DigWithoutSupports);
                return;
            }
            if (stage == "fitted" && MinePassage.Length(mine) > MineSupports.TimberLimit + 1) {
                world.Player = passage.At(MineSupports.TimberLimit - 3.75f);
                view.CameraOn = passage.At(MineSupports.TimberLimit - .8f);
                panel.Select(mine);
                return;
            }
        }
        throw new InvalidOperationException($"The steel support review did not reach {stage}.");
    }

    /// <summary>Shows the clear approach or a delivery past a building already occupying the usual Supply spot.</summary>
    private void MineSupplyReview(Thing mine, MinePassage passage, Worker[] crew, string stage) {
        foreach (var worker in world.Workers) world.SetDuty(worker, mine, JobKind.Mine, false);
        view.CameraOn = passage.At(-3.7f, .5f);
        world.Player = passage.At(-5.7f, 1.8f);
        if (stage == "supply-placement") {
            foreach (var (item, count) in world.Data.Buildings[ThingKind.Furnace].Cost) world.S.Backpack.Add(item, count);
            panel.Open(Page.Build);
            return;
        }

        world.Add(ThingKind.Furnace, passage.At(-3.7f).Round());
        var beam = world.Add(ThingKind.SteelBeam, passage.At(-6.6f, 1), 1, passage.Inward.Angle());
        crew[0].Pos = passage.At(-6f, -.4f);
        crew[1].Pos = passage.At(-6f, .4f);
        panel.Select(mine);
        view.GetTree().CreateTimer(1).Timeout += () => {
            if (!world.HeavyCarry.Start(beam, default, false, mine))
                throw new InvalidOperationException("The review crew could not deliver the beam past the existing building.");
        };
    }

    private void Press(string button) => panel.FindChild(button, true, false).EmitSignal(BaseButton.SignalName.Pressed);

    /// <summary>Sets up the scene the flags ask for, which pops up no goals it sets by hand.</summary>
    public void Run() {
        Stage();
        // A scene's goals are set by hand, not reached in play, so they pop up nothing.
        // With --goal-popup the bench is reached after that: "A start" pops up as completed, then "Road to riches" as new.
        // The default scene has sold goods already, which would complete Road to riches as it appears.
        bool popup = Launch.Has("--goal-popup") && world.S.Milestones.Remove("bench");
        if (popup) world.S.Milestones.Remove("sold");
        goalPopup.SkipKnownGoals();
        if (popup) world.S.Milestones.Add("bench");
    }

    /// <summary>
    /// Builds the scene; --zoom then overrides its camera zoom, for looking closely at a model.
    /// <c>--den-down</c> with a den's number has a blast already have brought that den down.
    /// </summary>
    private void Stage() {
        if (Launch.Value("--geological-survey") is string survey) {
            GeologicalSurveyReview.Stage(world, view, survey);
            if (Launch.Has("--hide-ui")) ui.Visible = false;
            return;
        }
        if (Launch.Value("--coke-oven") is string oven) { CokeOvenReview.Stage(world, view, panel, ui, oven); return; }
        if (Launch.Value("--industrial-coke-furnace") is string furnace) { view.AddChild(new IndustrialCokeFurnaceReview(world, view, panel, ui, furnace)); return; }
        if (Launch.Has("--worker-safety")) { new WorkerSafetyReview().Stage(world, view, panel); return; }
        if (Launch.Value("--den-down") is string down) world.S.DensDestroyed |= 1 << int.Parse(down) - 1;
        if (Launch.Value("--berry-planting") is string berries) {
            new BerryPlantingReview(world, view, panel).Show(berries);
            if (Launch.Has("--hide-ui")) ui.Visible = false;
            return;
        }
        if (Launch.Value("--valley-deer") is string deer) {
            new DeerReview(world, view).Show(deer);
            panel.Close();
            if (Launch.Has("--hide-ui")) ui.Visible = false;
            return;
        }
        if (Launch.Value("--falling-tree") is string felled) {
            new FallingTreeReview().Stage(world, view, felled);
            panel.Close();
            if (Launch.Has("--hide-ui")) ui.Visible = false;
            return;
        }
        if (Launch.Value("--sawing-station") is string sawing) { SawingStationReview.Show(world, view, panel, sawing); return; }
        if (Launch.Has("--heavy-carry")) {
            HeavyCarryReview.Show(world, view, panel, Launch.Has("--carry-as-player"), Launch.Has("--steel-beam"), Launch.Has("--carry-grounded"));
            return;
        }
        if (Launch.Value("--rain-review") is string rain) { RainReview(rain); return; }
        if (Launch.Value("--tent-review") is string tent) { new TentReview(world, view, panel, ui).Show(tent); return; }
        if (Launch.Has("--cotton")) { CottonReview(); return; }
        if (Launch.Value("--winter-pipes-review") is string pipes) { new WinterPipeReview(world, view, panel).Show(pipes); return; }
        if (Launch.Has("--cave-blockage")) { CaveBlockageReview(); return; }
        if (Launch.Has("--badlands-entrance")) { BadlandsEntrance(); return; }
        if (Launch.Value("--tunnel") is string tunnel) { new TunnelReview(world, view, panel, ui).Show(tunnel); return; }
        if (Launch.Value("--mountain-stairs") is string stairs) { MountainStairsReview.Show(world, view, panel, ui, stairs); return; }
        if (Launch.Value("--volcano-crater") is string crater) { VolcanoCraterReview.Show(world, view, panel, ui, crater); return; }
        if (Launch.Value("--blast") is string blast) { BlastReview(blast); return; }
        if (Launch.Value("--lake-ice") is string ice) { LakeIceReview(ice); return; }
        if (Launch.Value("--fish-school-scatter") is string water) { FishSchoolReview(water == "sea"); return; }
        if (Launch.Value("--world-map") is string half) { WorldMap(half); return; }
        if (Launch.Has("--brickwork")) { BrickworkReview(); return; }
        if (Launch.Value("--ferry") is string ferry) { FerryReview(ferry); return; }
        if (Launch.Value("--pier") is string pier) { PierReview(pier); return; }
        if (Launch.Value("--workshop") is string workshop) { WorkshopReview.Show(world, view, panel, ui, workshop); return; }
        if (Launch.Has("--surface-crossing")) { SurfaceCrossingScene(); return; }
        if (Launch.Value("--straw-bed") is string bedPose) { StrawBedScene(bedPose); return; }
        if (Launch.Value("--cave-play") is string caveStart) { CavePlay(caveStart); return; }
        if (Launch.Has("--cave-remains")) { CaveRemainsReview(); return; }
        if (Launch.Value("--campfire-music") is string music) { CampfireMusicScene(music); return; }
        if (Launch.Value("--rats") is string rats) { RatBurrowReview.Show(world, view, ui, rats); return; }
        if (Launch.Value("--owls") is string owls) { OwlReview.Show(world, view, ui, owls); return; }
        Place();
        if (Launch.Has("--food-effects")) {
            world.S.Backpack.Add("meat_stew", 1); world.Consume("meat_stew");
            world.S.Backpack.Add("canned_jam", 1); world.Consume("canned_jam");
        }
        view.Zoom = Launch.Number("--zoom", view.Zoom);
        if (Launch.Value("--doorway") is string scene) {
            var cabin = world.Things.First(t => t.Kind == ThingKind.Hut);
            view.AddChild(new DoorwayReview { World = world, View = view, Cabin = cabin, Scene = scene });
            // With --panel the cabin's page shows beside the scene, for a look at its key.
            if (Launch.Has("--panel")) panel.Select(cabin);
        }
        if (Launch.Value("--wolf-scene") is string wolves) view.AddChild(new WolfReview { World = world, View = view, Cabin = world.Things.First(t => t.Kind == ThingKind.Hut), Scene = wolves });
        if (Launch.Value("--shotgun-scene") is string shotgun) view.AddChild(new ShotgunReview { World = world, View = view, Panel = panel, Scene = shotgun });
    }

    /// <summary>Holds the camera over the lake, a closing hole, or the player on thin ice.</summary>
    private void LakeIceReview(string scene) {
        var at = Terrain.Lake.Round();
        float winter = (SeasonCalendar.FirstDayOf(Season.Winter) - 1) * world.Data.DaySeconds;
        world.Player = at;
        world.S.Time = winter + world.Data.DaySeconds * 1.22f;
        if (scene == "hole") {
            world.S.Time = winter + 5 * world.Data.DaySeconds - 2;
            world.Player = at + Vector2.Right;
            world.LakeIce.Break(LakeIce.SiteAt(at));
        } else if (scene == "freeze") {
            world.Player = Terrain.WaterPoint(Terrain.Spawn);
            world.S.Time = winter - 1;
            // Advance the calendar by two seconds per frame for a time-lapse of both days.
            view.GetTree().ProcessFrame += () => {
                if (world.Time < winter + 2 * world.Data.DaySeconds) world.S.Time += 2;
            };
        }
        world.Look();
        view.EnvironmentReview = true;
        view.EnvironmentCenter = scene == "freeze" ? Terrain.Lake : at;
        view.LitAt = world.Data.DaySeconds * .24f;
        view.CameraPitch = Launch.Number("--camera-pitch", 46);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.Zoom = Launch.Number("--zoom", scene == "freeze" ? .56f : 4);
        panel.Close();
        ui.Visible = false;
    }

    /// <summary>Walks a player in from a bank or flooded beach while the camera holds the water in view.</summary>
    private void FishSchoolReview(bool sea) {
        var shore = sea ? Terrain.Point(Terrain.Waterline(-12), -12) : Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward);
        var direction = sea ? Terrain.Seaward : -Terrain.Seaward;
        world.Player = shore - direction * (sea ? 8 : 1);
        world.S.Time = world.Data.DaySeconds * .24f;
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(world.Player) < 4);
        view.EnvironmentReview = true;
        view.EnvironmentCenter = sea ? shore + direction * 6 : Terrain.Lake;
        view.CameraPitch = Launch.Number("--camera-pitch", 48);
        view.Zoom = Launch.Number("--zoom", sea ? .88f : .59f);
        panel.Close(); ui.Visible = false;
        view.GetTree().CreateTimer(.8).Timeout += () => view.ReviewMovement = direction;
        view.GetTree().CreateTimer(sea ? 4.2 : 1.6).Timeout += () => view.ReviewMovement = null;
    }

    /// <summary>Shows the same outdoor campfire under clear skies, in light rain or at the start of heavy rain.</summary>
    private void RainReview(string rain) {
        world.S.WeatherSeed = 17;
        float start = world.Weather.RainWindow(1).Start;
        world.S.Time = start - 1;
        world.S.WeatherSeed = rain switch { "clear" => 0, "light" => 253, "heavy" => 17, _ => throw new ArgumentException("Use clear, light or heavy for --rain-review.") };
        var at = Terrain.Spawn;
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Pos.DistanceTo(at) < 7);
        var fire = world.Add(ThingKind.Campfire, at + new Vector2(-1, -1.7f));
        fire.Burn = world.Data.CampfireSeconds;
        fire.Inventory.Add("wood", 2);
        world.Add(ThingKind.Hut, at + new Vector2(-3.4f, -3.8f));
        world.Player = at;
        world.Tick(0);
        view.Zoom = Launch.Number("--zoom", 1.25f);
        if (Launch.Has("--panel")) panel.Select(fire); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Hide();
    }

    /// <summary>Playable mining at the blocked exit, with optional automatic mining for a recording.</summary>
    private void CaveBlockageReview() {
        CavePlay("far");
        world.S.TorchLit = false;
        world.S.Backpack.Add("steel_pick", 1);
        var lantern = world.Lanterns.NewEmpty();
        world.Lanterns.FillForReview(lantern, Lanterns.Capacity);
        world.S.Backpack.Add(lantern);
        if (!Launch.Has("--unlit")) world.Lanterns.ToggleInHand(Lanterns.Id(lantern.Key));
        var stone = world.Things.Single(CaveBlockage.Is);
        stone.Remaining = (int)Launch.Number("--blockage-remaining", 100);
        if (stone.Remaining == 0) stone.Progress = world.Time - CaveBlockage.CollapseSeconds;
        world.Player = ValleyCaves.Ground(ValleyCaves.FarSide) + ValleyCaves.FarSideBack * (CaveBlockage.SkeletonAlong + 1.4f)
            - ValleyCaves.FarSideBack.Orthogonal() * .6f;
        world.Me.CaveFloor = CaveBlockage.At.Y;
        world.Me.Selected = "steel_pick";
        world.SetHotbar(0, "steel_pick");
        world.Look();
        if (Launch.Has("--blockage-mine"))
            view.GetTree().CreateTimer(1).Timeout += () => Input.ParseInputEvent(new InputEventMouseButton {
                ButtonIndex = MouseButton.Right,
                Pressed = true,
                Position = view.Screen(stone.Pos, 1.1f),
            });
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>
    /// A charge with a burning fuse at a camp, by a campfire with a worker on every seat, or at the mouth of the den
    /// <c>--den</c> numbers, for looking at the blast.
    /// <c>--fuse</c> sets the seconds left, <c>--strike</c> has the player light it with flint and steel, <c>--panel</c>
    /// opens the charge's panel and <c>--blast-near</c> stands the player in reach.
    /// </summary>
    private void BlastReview(string scene) {
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", .31f);
        Vector2 at, stand;
        if (scene == "den") {
            var den = WolfPatrols.Dens[(int)Launch.Number("--den", 1) - 1];
            at = den.Door;
            world.S.Things.RemoveAll(thing => thing.Pos.DistanceTo(den.Door) < 7);
            stand = den.Door + den.Face * (Launch.Has("--blast-near") ? 2.5f : 8);
            view.CameraOn = den.Mouth;
        } else if (scene == "campfire") {
            // Every seat round a campfire taken by a worker on a break, and wolves closing in once it is dusk.
            var fire = world.Add(ThingKind.Campfire, Terrain.Spawn + new Vector2(1, -3));
            world.S.Things.RemoveAll(thing => thing != fire && thing.Pos.DistanceTo(fire.Pos) < 12);
            world.ClearGround(fire);
            var post = world.Add(ThingKind.Signpost, fire.Pos + Vector2.Left * 7);
            world.S.Backpack.Add(Inventory.Coins, 2000);
            world.Player = post.Pos + Vector2.One;
            for (int seat = 0; seat < BreakSeats.FireSeats; seat++)
                if (world.Hire(post) is Worker worker)
                    worker.Pos = fire.Pos + Vector2.FromAngle(seat * Mathf.Tau / BreakSeats.FireSeats) * BreakSeats.FireRadius;
            stand = fire.Pos + (Launch.Has("--blast-near") ? new Vector2(2.5f, 2) : new Vector2(7, 5));
            world.Player = stand;
            for (int frame = 0; frame < 600 && world.CampfireMusic.SongAt(fire.Id).Track == 0; frame++) world.Tick(1f / 60);
            if (world.Dusk)
                foreach (var from in (ReadOnlySpan<Vector2>)[new(-3.2f, 1.5f), new(.5f, -3.6f), new(3.4f, -1.2f)])
                    world.S.Wolves.Add(new Wolf { Pos = fire.Pos + from });
            at = fire.Pos + new Vector2(.9f, .9f);
            view.CameraOn = fire.Pos;
        } else {
            at = Terrain.Spawn + new Vector2(9, 2);
            world.S.Things.RemoveAll(thing => thing.Pos.DistanceTo(at) < 12);
            world.Add(ThingKind.Chest, at + new Vector2(-3, -1)).Inventory.Add("planks", 12);
            world.Add(ThingKind.Bench, at + new Vector2(2, -3));
            world.Add(ThingKind.Crate, at + new Vector2(-1, 3));
            world.Add(ThingKind.Tree, at + new Vector2(3, 2), World.TreeWood);
            world.Add(ThingKind.Tree, at + new Vector2(-4, 2), World.TreeWood);
            world.Add(ThingKind.Stone, at + new Vector2(0, -4), World.StonePile);
            world.Add(ThingKind.Berries, at + new Vector2(4, -1), World.BushBerries);
            world.S.Workers.Add(new Worker { Id = world.S.NextId++, Name = "Worker", Pos = at + new Vector2(-2, 1) });
            if (world.Dusk) world.S.Wolves.Add(new Wolf { Pos = at + new Vector2(1.5f, 2.5f) });
            stand = at + (Launch.Has("--blast-near") ? new Vector2(2.5f, 2) : new Vector2(7, 5));
            view.CameraOn = at;
        }
        world.Player = stand;
        var charge = world.Add(ThingKind.ExplosiveCharge, at);
        charge.Fuse = Launch.Number("--fuse", 3);
        if (Launch.Has("--strike")) {
            // The player squats right by an unlit charge and strikes flint and steel at its fuse a second in.
            charge.Fuse = 0;
            world.Player = at + new Vector2(-.7f, .7f);
            view.GetTree().CreateTimer(1).Timeout += () => world.Explosives.Light(charge);
        }
        view.Zoom = Launch.Number("--zoom", view.Zoom);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (Launch.Value("--camera-pitch") is string pitch) view.CameraPitch = float.Parse(pitch);
        if (Launch.Has("--hide-ui")) ui.Visible = false;
        if (Launch.Has("--panel")) panel.Select(charge); else panel.Close();
        world.Look();
    }

    /// <summary>
    /// Half of the whole world from straight above, the "valley" or the "badlands", each drawn on its own ground at the
    /// same scale and under the same line across.
    /// </summary>
    private void WorldMap(string half) {
        const float span = 400;
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", .31f);
        bool badlands = half == "badlands";
        world.Player = badlands ? BadlandsTerrain.Point(0, span / 2) : Terrain.Spawn;
        view.EnvironmentReview = true;
        view.EnvironmentCenter = new Vector2(BadlandsTerrain.Origin.X, badlands ? BadlandsTerrain.Origin.Y - span * .4f : BadlandsTerrain.Origin.Y + span * .4f);
        view.EnvironmentCameraDistance = 370;
        view.CameraTurn = -45;
        view.CameraPitch = 89.9f;
        view.Zoom = WorldView.OverheadSize / span;
        kit.HoldWhile(() => true);
        ui.Visible = false;
        panel.Close();
        world.Look();
    }

    /// <summary>Starts outside the cleared far cave mouth for reviewing the steppe from a normal walking camera.</summary>
    private void BadlandsEntrance() {
        world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", .31f);
        foreach (var stone in world.ThingsOf(ThingKind.Stone))
            if (CaveBlockage.Is(stone)) { stone.Remaining = 0; stone.Progress = world.Time - CaveBlockage.CollapseSeconds; }
        Caves.Leave(world.Me);
        if (Launch.Has("--badlands-first-person")) { view.FirstPersonPreview = true; view.Face(-BadlandsTerrain.Inward); }
        world.Player = BadlandsTerrain.OutsideCave(Launch.Number("--badlands-entrance", 1))
            + Vector2.Right * Launch.Number("--badlands-across", 0);
        view.Zoom = Launch.Number("--zoom", view.Zoom);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (Launch.Value("--camera-pitch") is string pitch) view.CameraPitch = float.Parse(pitch);
        if (Launch.Has("--badlands-overview")) {
            // The whole region from high above, with the interface out of the picture.
            view.EnvironmentReview = true;
            view.EnvironmentCameraDistance = 370;
            kit.HoldWhile(() => true);
            ui.Visible = false;
        }
        if (Launch.Has("--hide-ui")) ui.Visible = false;
        panel.Close();
        world.Look();
    }

    /// <summary>A step from a saltpeter deposit, looking at it.</summary>
    private static (Vector3 At, Vector3 Toward) BySaltpeter(Thing deposit) {
        float floor = deposit.CaveFloor!.Value;
        var lies = new Vector3(deposit.Pos.X, floor, deposit.Pos.Y);
        // Out from the wall and a little along it, so the vein shows against the rock.
        var into = Vector2.FromAngle(deposit.Rotation);
        foreach (float along in (ReadOnlySpan<float>)[.6f, -.6f, 0])
            for (float off = 1.2f; off >= Saltpeter.StandOff; off -= .25f) {
                var at = deposit.Pos - into * off + into.Orthogonal() * along;
                if (ValleyCaves.Map.Stand(at, floor, out var spot)) return (new Vector3(at.X, spot.Floor, at.Y), lies);
            }
        return (lies, lies + Vector3.Right);
    }

    /// <summary>Puts the player by X1 or at a named spot in the caves, with a lit torch unless <c>--unlit</c> is given, or with a full lantern in hand for <c>--cave-lantern</c>.</summary>
    private void CavePlay(string start) {
        var newest = BatReview.Prepare(world);
        world.S.Time = world.Data.DaySeconds * (world.Day - 1 + Launch.Number("--day-phase", .31f));
        if (Launch.Has("--cave-lantern")) {
            var lantern = world.Lanterns.NewEmpty();
            world.Lanterns.FillForReview(lantern, Lanterns.Capacity);
            world.S.Backpack.Add(lantern);
            world.Lanterns.ToggleInHand(Lanterns.Id(lantern.Key));
        } else {
            world.S.Backpack.Add(World.TorchItem, 1);
            world.S.Torch = world.Data.CampfireSeconds;
            world.S.TorchLit = !Launch.Has("--unlit");
            world.Me.Selected = World.TorchItem;
            world.SetHotbar(0, World.TorchItem);
        }
        if (start == "entrance") world.Player = ValleyCaves.Entrance - ValleyCaves.Inward * 2.5f;
        else {
            // Where the player stands, and what they look toward.
            var (at, toward) = start switch {
                "room" => (ValleyCaves.Campfire + new Vector3(2.4f, 0, 1.2f), ValleyCaves.Campfire),
                "diary" => Before(ValleyCaves.Diary, ValleyCaves.DiaryBack),
                "far" => Before(ValleyCaves.FarSide, ValleyCaves.FarSideBack),
                "dead1" => Before(ValleyCaves.DeadEnds[0], ValleyCaves.DeadEndBacks[0]),
                "dead2" => Before(ValleyCaves.DeadEnds[1], ValleyCaves.DeadEndBacks[1]),
                "roost1" => ByBatRoost(0),
                "roost2" => ByBatRoost(1),
                "salt-new" => BySaltpeter(newest ?? throw new ArgumentException("Use --bat-nights to reach a dawn with a new saltpeter deposit.")),
                ['s', 'a', 'l', 't', .. var deposit] => BySaltpeter(world.ThingsOf(ThingKind.Saltpeter)
                    .OrderByDescending(thing => thing.Remaining).ElementAt(deposit.Length > 0 ? int.Parse(deposit) : 0)),
                ['d', 'e', 'n', var den] => BeforeDen(den - '1'),
                ['c', 'r', 'a', 'w', 'l', var den] => InCrawl(den - '1'),
                ['t', .. var passage] => Along(passage),
                _ => (ValleyCaves.Map.Places[int.Parse(start)], ValleyCaves.Map.Places[int.Parse(start)] + Vector3.Right),
            };
            world.Me.CaveFloor = at.Y;
            world.Player = ValleyCaves.Ground(at);
            world.Me.CaveYaw = Launch.Value("--cave-facing") is string degrees ? Mathf.DegToRad(float.Parse(degrees))
                : ValleyCaves.Ground(toward - at).Angle();
        }
        if (start == "salt-new") {
            world.S.Backpack.Add("steel_pick", 1);
            world.SetHotbar(1, "steel_pick");
        }
        // What a chest, a campfire and a bench cost, for trying out building underground.
        if (Launch.Has("--cave-build")) { world.S.Backpack.Add("wood", 40); world.S.Backpack.Add("stone", 20); world.S.Backpack.Add("planks", 20); }
        view.CaveReviewLight = Launch.Has("--cave-lit");
        panel.Close();
        world.Look();
        if (Launch.Value("--cave-survey") is string folder) view.AddChild(new CaveSurvey { World = world, View = view, Folder = folder });
        if (Launch.Has("--cave-walk")) view.AddChild(new CaveWalk { World = world });
        if (Launch.Value("--cave-tour") is string tour) view.AddChild(new CaveTour { World = world, Folder = tour, Only = Launch.Value("--cave-tour-only") ?? "", Hitch = (int)Launch.Number("--cave-tour-hitch", 0) });
        // A closer or turned view of the player, with the valley's camera.
        view.Zoom = Launch.Number("--zoom", view.Zoom);
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        if (Launch.Value("--camera-pitch") != null) view.CameraPitch = Launch.Number("--camera-pitch", 30);
        if (Launch.Has("--cave-first-person")) {
            view.FirstPersonPreview = true;
            view.Face(start == "entrance" ? ValleyCaves.Inward : world.Caves.Heading);
            float lookUp = Mathf.DegToRad(Launch.Number("--cave-look-up", 0));
            view.Look(new Vector2(0, -lookUp / FirstPersonCamera.Sensitivity));
        }
    }

    private static (Vector3 At, Vector3 Toward) ByBatRoost(int index) {
        var chamber = ValleyCaves.Map.Places[ValleyCaves.BatRoosts[index].Chamber];
        return (chamber + new Vector3(1.15f, 0, 1.25f), chamber);
    }

    /// <summary>A spot some metres along a passage, written as the passage's number, a colon and the metres, looking on along it.</summary>
    private static (Vector3 At, Vector3 Toward) Along(string passage) {
        string[] parts = passage.Split(':');
        var tunnel = ValleyCaves.Map.Tunnels[int.Parse(parts[0])];
        float metres = float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
        return (tunnel.At(metres), tunnel.At(metres + 1));
    }

    /// <summary>A spot a few steps back along the passage from one of its ends, and that end to look at.</summary>
    private static (Vector3 At, Vector3 Toward) Before(Vector3 end, Vector2 back) => (end + new Vector3(back.X, 0, back.Y) * 2.6f, end);

    /// <summary>A spot in a den's crawl, two and a half metres before the den, and the crawl's end to look at.</summary>
    private static (Vector3 At, Vector3 Toward) InCrawl(int den) {
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
        return (crawl.At(crawl.Length - 2.5f), crawl.At(crawl.Length));
    }

    /// <summary>A spot in the low passage that leads up to a den's crawl, three metres before the crawl, and the crawl to look into.</summary>
    private static (Vector3 At, Vector3 Toward) BeforeDen(int den) {
        var crawl = ValleyCaves.Map.Tunnels[ValleyCaves.DenCrawls[den]];
        foreach (var tunnel in ValleyCaves.Map.Tunnels)
            if (tunnel.To == crawl.From) return (tunnel.At(tunnel.Length - 3), crawl.At(1.5f));
        throw new ArgumentException($"Den {den + 1} has no passage leading up to its crawl.");
    }

    private void CaveRemainsReview() {
        var at = Terrain.Spawn;
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 8);
        world.S.Time = world.Data.DaySeconds * .27f;
        world.Player = at + new Vector2(4, 4);
        foreach (var remains in Enum.GetValues<CaveRemains>()) {
            var model = CaveRemainsModel.Build(remains);
            var spot = at + Terrain.Sideways * ((int)remains - 1) * 1.15f;
            model.Position = new Vector3(spot.X, 0, spot.Y);
            view.AddChild(model);
        }
        world.Tick(0);
        AimAt(at);
        view.Zoom = Launch.Number("--zoom", 3.4f);
        panel.Close();
        ui.Visible = false;
    }

    /// <summary>Shows a crossing with a signed height in metres and an optional angle to the lip.</summary>
    private void SurfaceCrossingScene() {
        float change = Launch.Number("--surface-crossing", .67f);
        var at = Terrain.Spawn + new Vector2(5, 3);
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 18);
        world.S.Workers.Clear(); world.S.Wolves.Clear();
        world.S.Time = world.Data.DaySeconds * .2f;
        var review = new SurfaceCrossingReview();
        float wolfStart = change is > SurfaceCrossing.MuscleUpFrom and <= SurfaceCrossing.TallestClimb ? 6 : 2.5f;
        review.SetUp(world, view, at, change, Launch.Number("--surface-angle", 0), !Launch.Has("--surface-manual"),
            Launch.Has("--surface-stop"), Launch.Has("--surface-wolf") ? Launch.Number("--surface-wolf-start", wolfStart) : null);
        view.AddChild(review);
        view.Zoom = Launch.Number("--zoom", 3.4f);
        view.ReviewCameraLift = Mathf.Abs(change) * .45f;
        AimAt(at);
        panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>
    /// Stages the ferry for review, off the open shore or at a Pier's end.
    /// <c>shore</c> and <c>pier</c> bring a crew in from Town, <c>shore-dusk</c> and <c>pier-dusk</c> send one home,
    /// <c>shore-cart</c> and <c>pier-cart</c> send a trade cart, and <c>wade</c> walks the player along the flooded beach.
    /// <c>--ferry-crew</c> sets how many workers there are, and <c>--ferry-low-tide</c> uncovers the beach.
    /// </summary>
    private void FerryReview(string scene) {
        var edge = PierSite.Snap(Terrain.Point(Terrain.CoastLine, -8));
        var seaward = new Vector2(0, 1).Rotated(PierSite.RotationAt(edge));
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(edge) < 26);
        bool atPier = scene.StartsWith("pier", StringComparison.Ordinal), dusk = scene.EndsWith("dusk", StringComparison.Ordinal);
        Thing? pier = null;
        if (atPier) {
            pier = world.Add(ThingKind.Pier, edge, rotation: PierSite.RotationAt(edge));
            pier.PierStage = PierStage.Open;
        }
        float tideDay = Launch.Has("--ferry-low-tide") ? world.Data.MoonCycleDays / 2 : 0;
        world.S.Time = world.Data.DaySeconds * (tideDay + (dusk ? world.Data.DuskStarts - .004f : .2f));
        var post = world.Add(ThingKind.Signpost, edge - seaward * 9 + seaward.Orthogonal() * 3);
        world.S.Backpack.Add(Inventory.Coins, 2000);
        world.Player = post.Pos + new Vector2(-1, 1);
        if (scene == "wade") {
            world.Player = edge - seaward * 3.5f - Terrain.Sideways * 6;
            // The view's review walk moves the player as a held key would, whether or not the window has the keyboard.
            view.ReviewMovement = Terrain.Sideways;
        } else if (scene.EndsWith("cart", StringComparison.Ordinal)) world.Buy(post, "steel_axe", 1);
        else {
            int crew = (int)Launch.Number("--ferry-crew", 5);
            world.S.Backpack.Add(Inventory.Coins, crew * world.Data.HireOffers[WorkerTier.Base].Upfront);
            for (int i = 0; i < crew; i++) {
                var worker = world.Hire(post) ?? throw new InvalidOperationException("No ferry crew.");
                if (!dusk) continue;
                worker.Passage = Passage.None;
                worker.Pos = post.Pos + new Vector2(1 + i % 3, 1 + i / 3) * 1.1f;
            }
        }
        // The watcher stands where the whole ferry is in sight: out on the Pier's finger, or at the water's edge.
        if (scene != "wade") world.Player = pier?.ToWorld(new Vector2(.6f, PierSite.Finger.End.Y - 3.5f)) ?? edge - seaward * 4 + seaward.Orthogonal() * 4;
        world.Tick(0);
        var landing = pier != null ? FerryLanding.At(pier) : FerryLanding.OffShore(edge, PierSite.RotationAt(edge));
        if (scene != "wade") AimAt(landing.Gate.Lerp(landing.Dock, atPier ? .25f : .45f));
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        view.CameraPitch = Launch.Number("--camera-pitch", view.CameraPitch ?? 30);
        view.Zoom = Launch.Number("--zoom", scene == "wade" ? 2.2f : 1.15f);
        panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>Stages the pier, its active dry dock or a rower off the shore for close review.</summary>
    private void PierReview(string scene) {
        if (scene == "island-sand") { IslandSandReview(); return; }
        bool walking = scene is "edge-up" or "edge-down" or "stairs-up" or "stairs-down";
        var anchor = PierSite.Snap(Terrain.Point(Terrain.CoastLine, walking && scene != "stairs-up" ? 0 : -8));
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(anchor) < 15);
        var pier = world.Add(ThingKind.Pier, anchor, rotation: PierSite.RotationAt(anchor));
        pier.PierStage = scene switch {
            "marked" or "delivering" or "prepared" => PierStage.Marked,
            "supplied" => PierStage.Supplied,
            _ => PierStage.Open
        };
        world.Player = PierSite.ToWorld(pier, new Vector2(.38f, 2.15f));
        float tideDay = Launch.Has("--pier-low-tide") ? world.Data.MoonCycleDays / 2 : 0;
        world.S.Time = world.Data.DaySeconds * (tideDay + .2f);
        if (scene is "delivering" or "prepared") {
            pier.Inventory.Add("planks", 50);
            pier.Inventory.Add("stone_brick", 50);
        }
        if (scene == "supplied") pier.Progress = .47f * world.Piers.StageSeconds;
        if (walking) {
            bool up = scene.EndsWith("-up", StringComparison.Ordinal);
            bool stairs = scene.StartsWith("stairs", StringComparison.Ordinal);
            var edge = pier.ToWorld(new Vector2(stairs ? PierSite.Shed.X : .38f, stairs ? -1.69f : PierSite.MainDeck.Position.Y));
            bool diagonal = scene != "stairs-up";
            var direction = PlayerControl.KeyDirection(diagonal ? up ? -1 : 1 : 0, up ? 1 : -1);
            world.Player = edge - direction * 1.5f;
            AimAt(edge);
            bool firstPerson = Launch.Has("--pier-first-person");
            if (firstPerson) { view.FirstPersonPreview = true; view.Face(direction); }
            if (!stairs) {
                if (!Launch.Has("--surface-manual"))
                    view.AddChild(new SurfaceCrossingWalk { World = world, View = view, Edge = edge, Direction = direction });
            } else {
                Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = firstPerson || !up ? Key.W : Key.S, Pressed = true });
                if (diagonal && !firstPerson)
                    Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = up ? Key.A : Key.D, Pressed = true });
            }
        } else if (scene is "keel" or "planking" or "launch") {
            pier.BoatBerth = 1;
            pier.BoatStage = scene switch { "keel" => BoatStage.Keel, "planking" => BoatStage.Planking, _ => BoatStage.Launch };
            pier.BoatProgress = Launch.Number("--pier-progress", 0);
            if (Launch.Has("--pier-worker")) {
                var post = world.Add(ThingKind.Signpost, PierSite.Approach(pier) - Terrain.Seaward * 7);
                world.S.Backpack.Add(Inventory.Coins, 500);
                var observer = world.Player;
                world.Player = post.Pos + Vector2.Right;
                var builder = world.Hire(post) ?? throw new InvalidOperationException("No Pier builder.");
                world.Player = observer;
                builder.Passage = Passage.None;
                builder.Pos = PierSite.Door(pier);
                world.Assign(builder, pier);
            } else {
                world.Player = PierSite.Door(pier);
                world.Piers.StartBoat(pier);
            }
            AimAt(PierSite.ToWorld(pier, PierSite.Shed));
        } else if (pier.PierStage == PierStage.Open) {
            var boat = world.Boats.PlaceDocked(pier, 0);
            if (scene is "board" or "leave" or "handoff") {
                if (Launch.Has("--pier-shore")) {
                    boat.Boat!.PierId = 0;
                    boat.Pos = SandIsland.Centre + Vector2.Down * 6.5f;
                    boat.Boat.Heading = Mathf.Pi / 2;
                }
                if (scene == "handoff") {
                    boat.Pos = pier.ToWorld(new Vector2(2.85f, 7.25f));
                    boat.Boat!.Heading = pier.Rotation + 1.11f;
                    boat.Boat.PierId = 0;
                }
                world.Player = world.Boats.LandingPoint(boat) ?? throw new System.InvalidOperationException("The boat review needs a landing.");
                if (Launch.Has("--pier-passenger")) {
                    var rower = world.Arrive("Boat rower", 2);
                    rower.Pos = world.Player;
                    using (world.ActAs(rower)) world.Boats.Board(boat);
                    world.Tick(Boats.StepSeconds + .01f);
                }
                world.Boats.Board(boat);
                if (scene == "handoff") {
                    var passenger = world.Arrive("Boat passenger", 2);
                    passenger.Pos = world.Player;
                    using (world.ActAs(passenger)) world.Boats.Board(boat);
                }
                if (scene is "leave" or "handoff") { world.Tick(Boats.StepSeconds + .01f); world.Boats.Leave(); }
                AimAt(boat.Pos.Lerp(world.Me.BoatShore, .45f));
            } else if (scene == "open") {
                world.Boats.PlaceDocked(pier, 1);
                world.Boats.PlaceDocked(pier, 2);
            } else if (scene is "row" or "reverse" or "turn" or "passenger" or "deck-contact") {
                world.Boats.Board(boat);
                world.Tick(Boats.StepSeconds + .01f);
                boat.Pos = PierSite.ToWorld(pier, new Vector2(7, 7));
                if (scene == "deck-contact") {
                    boat.Pos = pier.ToWorld(new Vector2(4.1f, 5.85f));
                    boat.Boat!.Heading = pier.Rotation + Mathf.Pi - .35f;
                    AimAt(pier.ToWorld(new Vector2(2.1f, 6.55f)));
                }
                if (scene == "passenger") {
                    var passenger = world.Arrive("Boat passenger", 2);
                    passenger.BoatId = boat.Id; passenger.BoatSeat = 1;
                }
                if (scene == "deck-contact") {
                    // Once the player controller has sent its first neutral input, hold the same rowing command as W.
                    // The fixed-rate replay then keeps rowing even when its window does not own keyboard focus.
                    view.GetTree().CreateTimer(.15).Timeout += () => world.Boats.Row(1, 0);
                } else {
                    var key = scene == "reverse" ? Key.S : scene == "turn" ? Key.D : Key.W;
                    Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = key, Pressed = true });
                }
                world.Tick(0);
            }
            if (scene == "open") AimAt(PierSite.ToWorld(pier, new Vector2(-.7f, 4.0f)));
        } else {
            world.Player = PierSite.Approach(pier);
            AimAt(PierSite.ToWorld(pier, new Vector2(-1.1f, .6f)));
        }
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        view.CameraPitch = Launch.Number("--camera-pitch", view.CameraPitch ?? 30);
        view.Zoom = Launch.Number("--zoom", scene is "row" or "reverse" or "turn" or "passenger" ? 2.7f : 1.45f);
        world.Tick(0);
        if (Launch.Has("--panel")) panel.Select(pier); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>Digs an island square at low tide or shows it after the next high tide refills it.</summary>
    private void IslandSandReview() {
        var square = new Vector2(201, 198);
        world.Player = square + Vector2.Down;
        world.S.Time = world.Data.DaySeconds * (world.Data.MoonCycleDays / 2 + .2f);
        world.S.Backpack.Add("steel_shovel", 1);
        world.SelectInHand("steel_shovel");
        if (world.Holes.Begin(square, 1)) {
            world.Tick(6);
            world.Holes.Finish(1);
        }
        if (Launch.Has("--pier-refill")) {
            float before = world.Time;
            world.S.Time += world.Data.DaySeconds * world.Data.MoonCycleDays / 2;
            world.Beach.Tick(before);
        }
        world.Tick(0);
        AimAt(square + Vector2.Up * 1.1f);
        view.Zoom = Launch.Number("--zoom", 2.5f);
        panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>Seats the trio and a listener, or one instrumentalist for a solo with or without its ordinary wait.</summary>
    private void CampfireMusicScene(string music) {
        var at = Terrain.Spawn + new Vector2(1, -3);
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 12);
        var fire = world.Add(ThingKind.Campfire, at);
        world.ClearGround(fire);
        var post = world.Add(ThingKind.Signpost, at + Vector2.Left * 7);
        world.S.Backpack.Add(Inventory.Coins, 500);
        world.Player = post.Pos + Vector2.One;
        // The solo seeds pick a held harmonica chord, a guitar strum and a four-kick drum loop.
        world.CampfireMusic.Seed(music switch { "harmonica" => 37, "guitar" or "guitar-perch" => 16, "drum" => 1, _ => 374 });
        // An even-numbered worker perches so both guitar holds can be seen in close-up.
        if (music == "guitar-perch" && world.S.NextId % 2 != 0) world.S.NextId++;
        bool trio = music == "trio";
        int count = trio ? 4 : 1;
        for (int i = 0; i < count; i++)
            if (world.Hire(post) is Worker worker)
                worker.Pos = at + Vector2.FromAngle(i * Mathf.Tau / BreakSeats.FireSeats) * BreakSeats.FireRadius;
        world.Player = at + new Vector2(3.2f, 3.2f);
        bool wholeVisit = Launch.Has("--campfire-visit");
        for (int i = 0; i < 600; i++) {
            world.Tick(1f / 60);
            if (trio) {
                if (world.CampfireMusic.SongAt(fire.Id).Track != 0) break;
            } else {
                var seat = world.CampfireMusic.SeatOf(world.Workers[0]);
                if (wholeVisit ? seat.Fire != 0 : seat.Solo != 0) break;
            }
        }
        if (trio) { view.CameraTurn = 135; view.CameraPitch = 35; }
        AimAt(trio ? at : world.Workers[0].Pos);
        view.Zoom = Launch.Number("--zoom", trio ? 2.8f : 4.6f);
        panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>A straw bed at the game camera, with a model or sleep pose to inspect.</summary>
    private void StrawBedScene(string pose) {
        var at = Terrain.Spawn + new Vector2(-1, 2);
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 4f ||
            t.Kind is ThingKind.Tree or ThingKind.Bush or ThingKind.Berries && t.Pos.DistanceTo(at) < 14f);
        world.S.Time = world.Data.DaySeconds * (Launch.Has("--night") ? world.Data.NightStarts + .02f : .28f);
        world.S.Backpack.Remove("steel_axe", world.S.Backpack["steel_axe"]);
        var bed = world.Add(ThingKind.StrawBed, at, rotation: pose == "walk" ? Mathf.Pi / 2 : 0);
        world.ClearGround(bed);
        world.Player = at + Vector2.Left * 1.6f;
        world.S.Health = 60;
        world.S.Hunger = world.S.Thirst = 100;
        if (Launch.Has("--torch")) {
            world.S.Backpack.Add("torch", 1);
            world.UseTorch(Vector2.Zero);
            world.Tick(World.KindleSeconds);
        }
        if (pose == "walk") {
            var direction = PlayerControl.KeyDirection(1, 1);
            world.Player = at - direction * 2f;
            view.CameraOn = at;
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.S, Pressed = true });
            Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Pressed = true });
        }
        if (pose is "sleep" or "wake" or "wake-walk") {
            // The other awake player keeps the clock from skipping to dawn.
            world.Arrive("Straw bed review", 2).Pos = at + Vector2.Right * 35;
            world.Sleep.Start(bed);
            if (pose is "wake" or "wake-walk") {
                var timer = new Timer { WaitTime = StrawBed.LieDownSeconds + .60, OneShot = true, Autostart = true };
                timer.Timeout += () => {
                    world.Sleep.Wake();
                    if (pose != "wake-walk") return;
                    Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Pressed = true });
                    var release = new Timer { WaitTime = StrawBed.LieDownSeconds + .45, OneShot = true, Autostart = true };
                    release.Timeout += () => Input.ParseInputEvent(new InputEventKey { PhysicalKeycode = Key.D, Pressed = false });
                    view.AddChild(release);
                };
                view.AddChild(timer);
            }
        }
        view.Zoom = Launch.Number("--zoom", 3.2f);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", 30);
        if (Launch.Has("--hide-ui")) ui.Visible = false;
        world.Tick(0);
        if (Launch.Has("--panel")) panel.Select(bed); else panel.Close();
    }

    private void VesselReview() {
        var at = Terrain.Spawn;
        foreach (var t in world.Things.Where(t => t.Pos.DistanceTo(at) < 9).ToArray()) world.S.Things.Remove(t);
        var cabin = world.Add(ThingKind.Hut, at);
        cabin.Inventory.Add(Vessels.Holding(Barrel.Item, world.S.NextId++, Barrel.Capacity, Water.Liquid, 20));
        var rack = world.Add(ThingKind.Toolstation, at + new Vector2(3.1f, -.8f));
        rack.Inventory.Add(Bucket.Item, 2);
        rack.Inventory.Add("steel_axe", 1);
        rack.Inventory.Add(Vessels.Holding(Water.Empty, world.S.NextId++, Water.Capacity, Water.Liquid, Water.Capacity));
        var barrel = world.Add(ThingKind.Barrel, at + new Vector2(.8f, 2.35f));
        barrel.Inventory.Add(Water.Liquid, 25);
        var pile = world.Add(ThingKind.Pile, at + new Vector2(-2.7f, 1.8f));
        pile.Inventory.Add(Barrel.Item, pile.Inventory.Slots * pile.Inventory.StackOf(Barrel.Item));
        world.Player = at + new Vector2(-2f, -2f);
        world.S.Time = world.Data.DaySeconds * .2f;
        world.Tick(0);
        view.CameraOn = at + new Vector2(-.48f, -.86f);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraPitch = Launch.Number("--camera-pitch", 30);
        view.Zoom = 2.15f;
        panel.Close();
        ui.Visible = false;
    }

    private void FarmWateringReview() {
        var at = Terrain.Spawn + new Vector2(2, -4);
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 13);
        world.S.Time = world.Data.DaySeconds * .16f;
        var farm = world.Add(ThingKind.Farm, at);
        farm.FarmStage = FarmStage.Growing;
        farm.Progress = world.Farms.GrowSeconds * .5f;
        var barrel = world.Add(ThingKind.Barrel, at + new Vector2(-3.8f, -2));
        barrel.Inventory.Add(Water.Liquid, 50);
        var sign = world.Add(ThingKind.Signpost, at + new Vector2(-4, 1.5f));
        world.Player = sign.Pos;
        world.S.Backpack.Add(Inventory.Coins, 100);
        if (world.Hire(sign) is Worker worker) {
            worker.Pos = barrel.Pos + BarrelHaul.SpoutApproach;
            worker.Tool = Bucket.Item;
            world.SetDuty(worker, farm, JobKind.Haul, true);
        }
        world.Player = at + new Vector2(4.8f, 3);
        world.Tick(0);
        AimAt(at);
        view.Zoom = 1.3f;
        if (Launch.Has("--panel")) panel.Select(farm); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>
    /// A stone-cutting bench and a pile of its bricks, with the player or a worker using the chisel.
    /// <c>--bench-recipe</c> has the worker make that recipe instead, with a mortar slotted and the inputs stocked.
    /// </summary>
    private void BrickworkReview() {
        var at = Terrain.Spawn + new Vector2(0, 10);
        world.S.Things.RemoveAll(t => t.Pos.DistanceSquaredTo(at) < 81);
        world.S.Time = world.Data.DaySeconds * .2f;
        world.Player = at + new Vector2(0, .96f);
        var bench = world.Add(ThingKind.Bench, at);
        bench.Tools!.Add("steel_chisel", 1);
        string recipe = Launch.Value("--bench-recipe") ?? "stone_brick";
        if (recipe != "stone_brick") bench.Tools.Add("mortar", 1);
        if (Launch.Has("--brickwork-worker") || recipe != "stone_brick") {
            var sign = world.Add(ThingKind.Signpost, at + new Vector2(0, 2.5f));
            world.S.Backpack.Add(Inventory.Coins, 140);
            if (world.Hire(sign) is Worker cutter) {
                cutter.Pos = world.Player;
                world.SetRecipe(bench, recipe);
                foreach (var (item, count) in world.Data.Recipes[recipe].Inputs) bench.Inventory.Add(item, count * 8);
                world.Assign(cutter, bench);
                world.Player = at + new Vector2(-3.5f, 1.6f);
            }
        } else {
            world.S.Backpack.Add("stone", 8);
            world.QueueBatch(bench, "stone_brick", 8);
        }
        var pile = world.Add(ThingKind.Pile, at + new Vector2(2.65f, 0));
        pile.Inventory.Add("stone_brick", 5 * pile.Inventory.StackSize);
        world.Tick(.02f);
        view.Zoom = Launch.Number("--zoom", 2.5f);
        AimAt(at);
        if (Launch.Has("--hide-ui")) ui.Visible = false;
        if (Launch.Has("--panel")) panel.Select(bench); else panel.Close();
    }

    /// <summary>Keeps the camera on a spot, turned and tilted as --camera-turn and --camera-pitch say.</summary>
    private void AimAt(Vector2 at) {
        view.CameraOn = at;
        view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
        view.CameraPitch = Launch.Number("--camera-pitch", view.CameraPitch ?? 30);
    }

    /// <summary>Stages a real glass batch just before the part of the motion to record.</summary>
    private void GlassReview(string scene) {
        bool manual = scene == "pump";
        var at = Terrain.Spawn + new Vector2(5, 3);
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 28);
        world.S.Time = world.Data.DaySeconds * .2f;
        var forge = world.Add(ThingKind.Reinforced, at);
        var post = world.Add(ThingKind.Signpost, at + new Vector2(-9, 0));
        world.Player = post.Pos;
        world.S.Backpack.Add(Inventory.Coins, 100);
        if (world.Hire(post) is Worker worker) {
            worker.Pos = forge.ToWorld(manual ? GlassBlowing.BlowStand : World.BellowsStand);
            world.SetDuty(worker, forge, manual ? JobKind.BlowGlass : JobKind.Bellows, true);
        }
        world.Player = forge.ToWorld(manual ? World.BellowsStand : GlassBlowing.BlowStand);
        world.SetRecipe(forge, GlassBlowing.Item);
        forge.Tools!.Add("steel_pipe", 1);
        forge.Inventory.Add(Beach.Sand, 5);
        if (Launch.Has("--full-output")) forge.Inventory.Add(GlassBlowing.Item, forge.Inventory.SlotRoom(GlassBlowing.Item));
        forge.Burner!.Add("coal", 1);
        forge.Heat = manual ? GlassBlowing.MinHeat : World.SteelHeat;
        float start = scene switch { "success" => 9.35f, "failure" => 8, "work" => 3, _ => 0 };
        for (int i = 0; i < 660 && forge.Progress < start; i++) world.Tick(1f / 60);
        if (scene == "failure") forge.Heat = GlassBlowing.MaxHeat + 4;
        AimAt(at);
        view.Zoom = 3.5f;
        if (Launch.Has("--panel")) panel.Select(forge); else panel.Close();
        if (Launch.Has("--hide-ui")) ui.Visible = false;
    }

    /// <summary>Reviews the same lantern models drawn on the ground, in the hand or on the belt during play.</summary>
    private void LanternReview() {
        var at = Terrain.Spawn + new Vector2(5, 3);
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 12);
        bool night = Launch.Has("--night");
        world.S.Time = world.Data.DaySeconds * (night ? .76f : .2f);
        world.WolfPatrols.KeepDensShut(); world.Firebugs.KeepIn();
        world.SelectHotbar(1);
        string GiveLantern(int count) {
            var lantern = world.Lanterns.NewEmpty();
            world.Lanterns.FillForReview(lantern, count);
            world.S.Backpack.Add(lantern);
            return lantern.Key;
        }
        string? scene = Launch.Value("--lantern");
        bool carried = scene is "held" or "belt" or "full-wear" or "backpack" or "torch";
        world.Player = carried ? at : at + new Vector2(-2.2f, -2.2f);
        if (scene is "belt" or "full-wear") {
            for (int i = 0; i < (scene == "belt" ? 2 : 9); i++) world.SetHotbar(i, GiveLantern(i == 0 ? 10 : 4));
            if (Launch.Has("--lantern-motion")) world.Lanterns.ToggleInHand(Lanterns.Id(GiveLantern(10)));
        } else if (scene == "held") world.Lanterns.ToggleInHand(Lanterns.Id(GiveLantern(10)));
        else if (scene == "backpack") {
            GiveLantern(0);
            world.SetHotbar(0, GiveLantern(4));
            world.Firebugs.Catch(world.S.Backpack, Lanterns.Capacity);
        } else if (scene == "torch") { world.S.Backpack.Add("torch", 1); world.UseTorch(Vector2.Zero); } else _ = world.Lanterns.Place(GiveLantern(scene == "partial" ? 4 : Launch.Has("--dark") ? 0 : 10), at) ?? throw new InvalidOperationException("The lantern review needs open ground.");
        world.Tick(scene == "torch" ? World.KindleSeconds : 0);
        AimAt(at);
        if (carried && Launch.Has("--lantern-motion")) ReviewLanternMotion();
        view.Zoom = carried ? 3.25f : night ? 1.6f : 4;
        if (scene == "backpack") panel.Open(Page.Backpack); else panel.Close();
        ui.Visible = scene == "backpack" && !Launch.Has("--hide-ui");
    }

    /// <summary>Records the held and worn lanterns from standing through a jog, a sprint and a stop.</summary>
    private void ReviewLanternMotion() {
        view.CameraOn = null;
        var motion = view.CreateTween();
        motion.TweenInterval(.30);
        motion.TweenCallback(Callable.From(() => KeyPress(Key.D, true)));
        motion.TweenInterval(.85);
        motion.TweenCallback(Callable.From(() => KeyPress(Key.Shift, true)));
        motion.TweenInterval(.85);
        motion.TweenCallback(Callable.From(() => { KeyPress(Key.D, false); KeyPress(Key.Shift, false); }));

        static void KeyPress(Key key, bool down) => Input.ParseInputEvent(
            new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = down });
    }

    /// <summary>Autumn at a cotton plot with a harvest to finish, a bench and two unprotected pipe tiles.</summary>
    private void CottonReview() {
        var at = Terrain.TileAt(Terrain.Spawn) + Vector2I.Down * 9;
        world.S.Things.RemoveAll(t => t.CaveFloor == null && t.Pos.DistanceTo(at) < 20);
        world.S.Remembered.Clear();
        world.S.Time = (SeasonCalendar.FirstDayOf(Season.Autumn) - 1 + .22f) * world.Data.DaySeconds;
        world.Player = at;
        var farm = world.Add(ThingKind.Farm, at + Vector2I.Left * 4);
        world.Farms.SetCrop(farm, FarmCrop.Cotton);
        farm.FarmStage = FarmStage.Ripe;
        farm.Progress = world.Farms.HarvestSeconds - 2;
        var bench = world.Add(ThingKind.Bench, at + Vector2I.Right * 2);
        var post = world.Add(ThingKind.Signpost, at + Vector2I.Up * 3);
        world.S.Backpack.Add(Inventory.Coins, 100);
        world.S.Backpack.Add("nettle_rope", 1);
        world.S.Backpack.Add("steel_pipe", 4);
        var line = at + Vector2I.Down * 2;
        for (int i = 0; i < 2; i++) world.Construction.Build(ThingKind.SteelPiping, line + Vector2I.Right * i);
        bool underground = Launch.Has("--cave-map");
        if (underground) {
            world.S.Backpack.Add("steel_pipe", 6);
            world.S.Backpack.Add("pipe_insulation", 9);
            for (int i = 0; i < 3; i++) world.Construction.Build(ThingKind.InsulatedPipe, line + Vector2I.Right * i);
            world.Construction.Build(ThingKind.SteelPiping, line + Vector2I.Right * 3);
            world.Construction.Build(ThingKind.InsulatedPipe, line + Vector2I.Left, pipeShape: PipeShape.Tee);
            world.Construction.Build(ThingKind.InsulatedPipe, line + Vector2I.Left * 2, pipeShape: PipeShape.Elbow);
            for (int i = 1; i <= 3; i++) world.Construction.Build(ThingKind.InsulatedPipe, line + Vector2I.Left + Vector2I.Down * i, Mathf.Pi / 2);
            world.Construction.Build(ThingKind.InsulatedPipe, line + Vector2I.Left * 2 + Vector2I.Down, Mathf.Pi / 2);
        }
        world.Tick(.02f);
        view.Zoom = Launch.Number("--zoom", underground ? 3 : 1.35f);
        view.CameraPitch = Launch.Number("--camera-pitch", 43);
        view.CameraTurn = Launch.Number("--camera-turn", 0);
        view.CameraOn = underground ? (Vector2)line + new Vector2(.35f, 1.65f) : view.Zoom > 1.5f ? farm.Pos : at;
        if (Launch.Has("--panel")) panel.Select(farm);
        else if (Launch.Has("--bench")) panel.Select(bench);
        else if (Launch.Has("--trade")) panel.Select(post);
        else panel.Close();
    }

    private void Place() {
        if (Launch.Has("--lantern")) { LanternReview(); return; }
        if (Launch.Value("--glassblowing") is string glass) { GlassReview(glass); return; }
        if (Launch.Has("--farm-watering")) { FarmWateringReview(); return; }
        if (Launch.Has("--steel-vessels")) { VesselReview(); return; }
        if (Launch.Has("--environment-review")) {
            string location = Launch.Value("--environment-review") ?? "forest";
            float coastAcross = Terrain.Across(Terrain.Spawn);
            var coastCenter = Terrain.Point(Terrain.Coast(coastAcross) - 2, coastAcross);
            var reviewCliff = Cliff.Of(Kinds.Parse(Launch.Value("--mine-ore")) ?? ThingKind.Coal);
            var mineCenter = reviewCliff.MineSpot - reviewCliff.Face * 1.4f;
            world.Player = location switch {
                "lake" => Terrain.WaterPoint(Terrain.Lake + Terrain.Seaward) + Terrain.Seaward,
                "coast" => coastCenter - Terrain.Seaward * 3,
                "mine" => reviewCliff.MineSpot + reviewCliff.Face,
                "terrain" => Terrain.Point(125, -18),
                "map" => Terrain.Point(125, 0),
                "den" => WolfPatrols.Dens[3].Door + WolfPatrols.Dens[3].Face * 2.5f,
                "cave" => ValleyCaves.Entrance - ValleyCaves.Inward * 3,
                _ => Terrain.Spawn,
            };
            world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", .2f);
            world.S.Workers.Clear(); world.S.Orders.Clear();
            world.Tick(0);
            view.EnvironmentReviewFog = Launch.Has("--review-fog");
            view.EnvironmentCenter = location switch { "lake" => Terrain.Lake + Terrain.Seaward * 3, "terrain" => Terrain.Point(125, -18), "coast" => coastCenter, "mine" => mineCenter, "cave" => ValleyCaves.Entrance, _ => null };
            // The cave's mouth with nothing grown or left in front of it, so the opening and the ground before it show.
            if (location == "cave") world.S.Things.RemoveAll(t => t.Pos.DistanceTo(ValleyCaves.Entrance) < 7);
            if (location == "map") {
                view.EnvironmentCenter = Vector2.One * ((Terrain.Size - 1) / 2f);
                view.EnvironmentCameraDistance = 140;
                view.CameraPitch = 89.9f;
                view.MapReview = true;
            } else if (location == "mine") {
                var mine = world.Construction.Build(ThingKind.Mine, reviewCliff.MineSpot)!;
                mine.MineStage = MineStage.Open;
            }
            // The wide terrain camera must sit above the peaks rather than inside a near mountain face.
            if (location is "terrain" or "coast" or "mine") view.EnvironmentCameraDistance = 140;
            view.Zoom = location switch { "den" => 1.6f, "cave" => 2.4f, "lake" => .44f, "terrain" => .24f, "map" => .044f, "coast" => .36f, "mine" => .85f, _ => .75f };
            view.Zoom = Launch.Number("--zoom", view.Zoom);
            view.CameraTurn = Launch.Number("--camera-turn", view.CameraTurn);
            if (Launch.Value("--camera-pitch") != null) view.CameraPitch = Launch.Number("--camera-pitch", 30);
            panel.Close(); ui.Visible = false; kit.HoldWhile(() => true);
            return;
        }
        if (Launch.Has("--diary")) { DiaryReview(); return; }
        if (Launch.Has("--firebugs")) {
            // A night meadow: three nettles in a row, one of each look, a tool station holding a bug net, and firebugs hovering at several distances from a player who carries a net.
            // The last firebug starts near enough to the player to dart off as the scene opens.
            var at = Terrain.Spawn + new Vector2(9, 9);
            world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 15);
            world.S.NextId += (3 - world.S.NextId % 3) % 3;
            for (int i = 0; i < 3; i++) world.Add(ThingKind.Nettle, at + new Vector2(-2.6f + i * 1.3f, 2.6f - i * 1.3f) + new Vector2(1, 1) * 1.6f, 1);
            // By day, with --day-phase, only the nettles stand.
            world.S.Time = world.Data.DaySeconds * Launch.Number("--day-phase", world.Data.NightStarts + .1f);
            // No wolves and no more firebugs than these come out.
            world.WolfPatrols.KeepDensShut(); world.Firebugs.KeepIn();
            foreach (var off in new Vector2[] { new(-4.5f, -1), new(-2.5f, -4.5f), new(1, -5.5f), new(4.6f, -2), new(5, 2.5f), new(-5.5f, 3), new(-1, 5.5f), new(2.4f, 1.6f) })
                world.Add(ThingKind.Firebug, at + off, 1);
            world.S.Backpack.Add("bug_net", 1);
            world.S.HotbarSlots[0] = "bug_net";
            // A tool station with a bug net on its first peg.
            world.Add(ThingKind.Toolstation, at + new Vector2(-3.2f, -3.2f)).Inventory.Add("bug_net", 1);
            world.S.Workers.Clear(); world.S.Orders.Clear(); world.S.Remembered.Clear(); world.S.Wolves.Clear();
            world.Player = at;
            world.Tick(0); view.Zoom = Launch.Number("--zoom", 1.8f);
            if (Launch.Has("--hide-ui")) ui.Visible = false;
            if (Launch.Has("--chase")) view.AddChild(new FirebugChase { World = world, View = view });
            panel.Close(); return;
        }
        if (Launch.Has("--bushes")) {
            // A row of berry bushes in their five stages, from full to picked clean, with all three variants.
            var at = Terrain.Spawn + new Vector2(9, 9);
            world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 15);
            // Bush variants are selected from the id; start the row at variant zero and include all three.
            world.S.NextId += (3 - world.S.NextId % 3) % 3;
            for (int stage = WorldModels.BerryStages; stage >= 0; stage--)
                world.Add(ThingKind.Berries, at + new Vector2(-1.5f, 1.5f) * (stage - 2), stage * World.BushBerries / WorldModels.BerryStages);
            // In front of them, three plain bushes, the last half dug out, and a stump beside one half dug out.
            for (int i = 0; i < 3; i++) world.Add(ThingKind.Bush, at + new Vector2(-.5f + i * 1.6f, 3.4f - i * 1.6f), World.BushLeaves).Progress = i == 2 ? GatherRules.DigSeconds * .7f : 0;
            for (int i = 0; i < 2; i++) world.Add(ThingKind.Stump, at + new Vector2(3.4f + i * 1.2f, -.4f - i * 1.2f), World.StumpWood).Progress = i * GatherRules.DigSeconds * .7f;
            // A tree two strokes from falling and a shovel to dig with, to see a tree leave its stump and a stump or bush come out.
            world.Add(ThingKind.Tree, at + new Vector2(-4, -1), 8);
            world.S.Backpack.Add("steel_shovel", 1);
            world.S.Time = world.Data.DaySeconds * .2f;
            world.S.Workers.Clear(); world.S.Orders.Clear(); world.S.Remembered.Clear();
            world.Player = at + new Vector2(-1.5f, -1.2f);
            world.Tick(0); view.Zoom = 1.8f;
            panel.Close(); return;
        }
        if (Launch.Has("--trees")) {
            // A clean three-tree comparison row, placed beyond the settlement showcase.
            var at = Terrain.Spawn + new Vector2(9, 9);
            world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 15);
            // Tree variants are selected from the id: align the first id to oak, then add spruce and birch.
            world.S.NextId += (3 - world.S.NextId % 3) % 3;
            world.Add(ThingKind.Tree, at + new Vector2(-3, 3), 42);
            world.Add(ThingKind.Tree, at, 42);
            world.Add(ThingKind.Tree, at + new Vector2(3, -3), 42);
            world.S.Time = world.Data.DaySeconds * .2f;
            world.S.Workers.Clear(); world.S.Orders.Clear(); world.S.Remembered.Clear();
            world.Player = at + new Vector2(1, -1);
            if (Launch.Has("--tree-shadow")) world.Player = at - Vector2.One * 2;
            world.Tick(0); view.Zoom = 1;
            panel.Close(); return;
        }
        foreach (var t in world.Things.Where(t => t.Pos.DistanceTo(Terrain.Spawn) < 8).ToArray()) world.S.Things.Remove(t);
        var hut = world.Add(ThingKind.Hut, Terrain.Spawn + new Vector2(-2, -2)); var fire = world.Add(ThingKind.Campfire, Terrain.Spawn + new Vector2(1, -3)); fire.Burn = 200;
        var f = world.Add(ThingKind.Furnace, Terrain.Spawn + new Vector2(4, -2)); f.Inventory.Add("iron_ore", 12); f.Burner!.Add("charcoal", 6); world.SetRecipe(f, "iron_bar");
        var bellows = world.Add(ThingKind.Reinforced, Terrain.Spawn + new Vector2(6, 1)); bellows.Inventory.Add("iron_bar", 12); bellows.Inventory.Add("coal", 20); bellows.Burner!.Add("coal", 10); bellows.Heat = 100; world.SetRecipe(bellows, "steel_bar");
        var chest = world.Add(ThingKind.Chest, Terrain.Spawn + new Vector2(2, 3)); world.SetFilter(chest, Inventory.Everything, false, true); chest.Inventory.Add("wood", 35); chest.Inventory.Add("coal", 30); chest.Inventory.Add("iron_bar", 15);
        var anvil = world.Add(ThingKind.Anvil, Terrain.Spawn + new Vector2(4, 4)); anvil.Tools!.Add("steel_hammer", 1); world.SetRecipe(anvil, "steel_parts"); var sign = world.Add(ThingKind.Signpost, Terrain.Spawn + new Vector2(-1, 4));
        world.S.Backpack.Add(Inventory.Coins, 50 + 3 * world.Data.HireOffers[WorkerTier.Base].Upfront); world.S.Hunger = 55; world.S.Thirst = 30; for (int i = 0; i < 4; i++) world.S.Backpack.Add(Vessels.Holding(Water.Empty, world.S.NextId++, Water.Capacity, Water.Liquid, Water.Capacity)); world.S.Backpack.Add("steel_pick", 1);
        var bench = world.Add(ThingKind.Bench, Terrain.Spawn + new Vector2(-4, 1.5f)); world.SetRecipe(bench, "crate"); bench.Inventory.Add("wood", 12); bench.Tools!.Add("stone_chisel", 1); bench.Tools.Add("steel_hammer", 1);
        var rack = world.Add(ThingKind.Toolstation, Terrain.Spawn + new Vector2(-5, -1.5f)); world.SetFilter(rack, Inventory.Everything, false, true); rack.Inventory.Add("steel_axe", 1); rack.Inventory.Add("rake", 1); rack.Inventory.Add("steel_shovel", 1);
        world.Add(ThingKind.LeafSpot, Terrain.Spawn + new Vector2(-3.5f, 5), World.LeavesPerSpot);
        var crate = world.Add(ThingKind.Crate, Terrain.Spawn + new Vector2(1.5f, 1.5f)); world.SetFilter(crate, Inventory.Everything, false, true); crate.Inventory.Add("berries", 6); crate.Inventory.Add("steel_axe", 1); crate.Inventory.Add("steel_pick", 1);
        foreach (var (item, count) in new[] { ("steel_axe", 1), ("steel_pick", 1), ("stone_chisel", 1), ("wood", 9), ("planks", 8), ("wood_parts", 3), ("crate", 1), ("torch", 2) }) world.S.Backpack.Add(item, count);
        world.S.Milestones.UnionWith(new[] { "bench", "crate", "sold", "furnace", "iron_bar", "reinforced", "steel_bar", "anvil" });
        // The review fixture is deliberately separate from a fresh playable game.
        world.Player = sign.Pos + Vector2.One;
        var w1 = world.Hire(sign); var w2 = world.Hire(sign); var w3 = world.Hire(sign);
        if (w1 != null) world.Assign(w1, bellows); if (w2 != null) world.Assign(w2, bellows); if (w3 != null) world.Assign(w3, sign);
        // Three packed crates leave on the cart, so it should show three crates.
        foreach (var goods in new[] { "steel_axe", "berries", "raw_meat" }) {
            var box = world.Add(ThingKind.Crate, world.Player); box.Inventory.Add(goods, goods == "steel_axe" ? 2 : 12); world.PickUpCrate(box);
            world.S.Backpack.TransferTo(sign.Inventory, world.Backpack.Items.Keys.First(World.IsPacked), 1);
        }
        world.Sell(sign); world.Orders[0].Elapsed = 4;
        world.S.Making = "torch"; world.S.Crafting.Add(new Queued { Recipe = "wood_parts", Count = 3 }); world.S.CraftTime = 6;
        var meat = world.Add(ThingKind.Crate, world.Player); meat.Inventory.Add("burnt_steak", 12); world.PickUpCrate(meat);
        world.S.Backpack.TransferTo(sign.Inventory, world.Backpack.Items.Keys.First(World.IsPacked), 1); sign.Output!.Add(Inventory.Coins, 36);
        if (Launch.Has("--night")) world.S.Time = world.Data.DaySeconds * .78f;
        // --day-phase sets the time of day from 0 at dawn, for comparing the light across the day.
        if (Launch.Value("--day-phase") is string phase) world.S.Time = world.Data.DaySeconds * float.Parse(phase, System.Globalization.CultureInfo.InvariantCulture);
        // A past walk toward the iron cliff leaves explored ground beyond the live sight circle.
        for (float d = 0; d <= 14; d += 2) { world.Player = Terrain.Spawn + new Vector2(d * .5f, -d); world.Tick(0); }
        world.Player = Terrain.Spawn; world.Tick(0); panel.Select(bellows);
        // --hide-ui leaves only the world in review screenshots.
        if (Launch.Has("--hide-ui")) ui.Visible = false;
        if (Launch.Has("--market")) { world.Player = sign.Pos + Vector2.One; panel.Select(sign); }
        if (Launch.Has("--bench")) { world.Player = bench.Pos + Vector2.One; panel.Select(bench); }
        if (Launch.Has("--anvil")) {
            // The anvil's page with the anvil in the open: the trees and bushes beside it are cleared.
            // The camera turns and tilts by the flags.
            world.S.Things.RemoveAll(t => t.Kind is ThingKind.Tree or ThingKind.Bush or ThingKind.Berries && t.Pos.DistanceTo(anvil.Pos) < 10);
            world.Player = anvil.Pos + new Vector2(-1, 1.2f); panel.Select(anvil);
            // --anvil-work loads it with steel bars and stands the player within reach with nothing crafting by hand, so
            // they hammer with its slotted hammer.
            if (Launch.Has("--anvil-work")) {
                anvil.Inventory.Add("steel_bar", 20); world.Player = anvil.Pos + new Vector2(-.6f, .9f);
                world.S.Making = ""; world.S.Crafting.Clear(); world.S.CraftTime = 0;
            }
            AimAt(anvil.Pos);
        }
        if (Launch.Has("--neighbor")) { world.As(world.Arrive("neighbor", 2), () => world.Player = bench.Pos + Vector2.One); world.Player = bench.Pos + new Vector2(-2, 4); panel.Close(); view.Zoom = 1.6f; }
        if (Launch.Has("--craft")) panel.Open(Page.Craft);
        // --map-item also clicks an item's slot, to show its details.
        if (Launch.Has("--map")) { panel.Map.Open(); if (Launch.Value("--map-item") is string item) panel.Map.NodeOf(item)?.GetNode<Button>("slot").EmitSignal(BaseButton.SignalName.Pressed); }
        if (Launch.Has("--crew")) panel.Open(Page.Crew);
        if (Launch.Has("--worker")) {
            // Worker review: jobs at three stations in order, their hauls in one group, a load in hand and a tool.
            var hand = world.Workers[0];
            world.Assign(hand, anvil); world.SetDuty(hand, bench, JobKind.Produce, true); world.SetDuty(hand, bench, JobKind.Haul, true); world.SetDuty(hand, bellows, JobKind.Haul, true);
            world.AddHaulGroup(hand);
            foreach (var place in new[] { bellows, anvil, bench }) {
                int from = hand.Jobs.FindIndex(e => e is Duty { Job: JobKind.Haul } d && d.Thing == place.Id);
                world.MoveJob(hand, new JobSpot(from), new JobSpot(hand.Jobs.Count - 1, int.MaxValue));
            }
            hand.Bag.Add("steel_parts", 6); hand.Tool = "steel_pick";
            world.Player = hand.Pos + Vector2.One;
            if (Launch.Has("--crew")) panel.Open(Page.Crew); else panel.Select(hand);
        }
        if (Launch.Has("--menu")) { panel.Close(); menu.Open(); }
        if (Launch.Has("--furnace")) { world.Player = bellows.Pos + Vector2.One; panel.Select(bellows); }
        if (Launch.Has("--piles")) {
            var at = Terrain.Spawn + new Vector2(-3, 9);
            foreach (var (item, stacks, dx) in new[] { ("stone", 14, 0), ("wood", 6, 3), ("leaves", 3, 6) }) {
                var pile = world.Add(ThingKind.Pile, at + new Vector2(dx, 0)); pile.Inventory.Add(item, stacks * pile.Inventory.StackSize);
                if (item == "leaves") { pile.Compost = true; pile.Inventory.Add("fertilizer", 20); }
            }
            world.Player = at + new Vector2(3, -2.5f); world.Tick(0); view.Zoom = 1.4f;
            if (Launch.Has("--panel")) panel.Select(world.Things.Last(t => t.Kind == ThingKind.Pile)); else panel.Close();
        }
        if (Launch.Has("--goods")) {
            // A pile of every good, eight to a row and --goods-share full (six tenths unless given), then a compost pile.
            // --goods-pile N looks at the Nth pile, counting from 0, and --goods-item looks at the pile of the item it names.
            const int perRow = 8;
            var at = Terrain.Spawn + new Vector2(-3, 9);
            string[] goods = world.Data.Items.Keys.Where(item => item != Inventory.Coins
                && ChopChopMeow.Item.KindOf(item) == item).ToArray();
            float share = Launch.Number("--goods-share", .6f);
            int look = Launch.Value("--goods-item") is string named ? Math.Max(0, Array.IndexOf(goods, named)) : (int)Launch.Number("--goods-pile", 0);
            Vector2 Spot(int pile) => at + new Vector2(pile % perRow * 3.2f, pile / perRow * 3.2f);
            world.S.Things.RemoveAll(t => t.Pos.X > at.X - 4 && t.Pos.X < at.X + perRow * 3.2f + 4 && t.Pos.Y > at.Y - 4 && t.Pos.Y < at.Y + (goods.Length / perRow + 1) * 3.2f + 4);
            world.S.Workers.Clear(); world.S.Orders.Clear();
            for (int i = 0; i < goods.Length; i++) {
                var pile = world.Add(ThingKind.Pile, Spot(i));
                int amount = Math.Max(1, (int)(pile.Inventory.Slots * pile.Inventory.StackOf(goods[i]) * share));
                if (goods[i] == Firebugs.Item) world.Firebugs.Catch(pile.Inventory, amount);
                else if (Item.IsObject(goods[i])) for (int n = 0; n < amount; n++) pile.Inventory.Add(Item.Empty(goods[i], world.S.NextId++));
                else pile.Inventory.Add(goods[i], amount);
            }
            var compost = world.Add(ThingKind.Pile, Spot(goods.Length)); compost.Compost = true;
            compost.Inventory.Add("leaves", (int)(300 * share)); compost.Inventory.Add("grass", (int)(300 * share)); compost.Inventory.Add("fertilizer", (int)(200 * share));
            // The player crouches in front of the pile looked at, clear of it.
            world.Player = Spot(look) + new Vector2(1.9f, 1.9f); world.Tick(0); view.Zoom = 2.2f; panel.Close();
        }
        if (Launch.Has("--paths")) {
            // Gravel paths in each shape tiles join into: one tile, two and three in a row, two corner to corner, a turn and a
            // square of four; then a path that runs under a chest, past a pile and off at a slant, and two staircases, one a
            // tile wide and one two.
            // --top looks straight down with the tiles square on screen, as on squared paper.
            var at = Terrain.TileAt(Terrain.Spawn) + new Vector2I(-4, 12);
            world.S.Things.RemoveAll(t => t.Pos.X > at.X - 6 && t.Pos.X < at.X + 20 && t.Pos.Y > at.Y - 6 && t.Pos.Y < at.Y + 16);
            (int X, int Y)[] tiles = {
                (0, 0), (0, 2), (1, 2), (6, 0), (6, 1), (6, 2), (3, 4), (4, 3), (3, 7), (4, 7), (4, 6), (3, 9), (4, 9), (3, 10), (4, 10),
                (9, 0), (10, 0), (11, 0), (12, 0), (12, 1), (12, 2), (12, 3), (13, 4), (14, 5), (15, 6), (15, 7), (14, 8), (13, 9), (12, 9), (11, 9), (10, 9),
                (6, 11), (7, 11), (7, 12), (8, 12), (8, 13), (9, 13),
                (11, 11), (12, 11), (11, 12), (12, 12), (13, 12), (12, 13), (13, 13), (14, 13),
            };
            foreach (var (x, y) in tiles) world.GravelPaths.Lay(at + new Vector2I(x, y));
            world.SetFilter(world.Add(ThingKind.Chest, at + new Vector2(12, 2)), Inventory.Everything, false, true);
            var pile = world.Add(ThingKind.Pile, at + new Vector2(9.5f, 5)); pile.Inventory.Add("gravel", 5 * pile.Inventory.StackSize);
            world.Player = at + new Vector2(7.5f, 6.5f); world.Tick(0); view.Zoom = .7f; panel.Close();
            if (Launch.Has("--top")) { view.CameraTurn = -45; view.CameraPitch = 89; }
        }
        if (Launch.Has("--farm")) {
            // A row of plots, one per look: bare, sown soil, straws, green plants and ripe wheat half harvested, beside a pile of wheat.
            var at = Terrain.Spawn + new Vector2(-6, 9);
            for (int i = 0; i < 5; i++) {
                var plot = world.Add(ThingKind.Farm, at + new Vector2(i * Farms.HalfSize * 2, 0));
                plot.FarmStage = i switch { 0 => FarmStage.Fallow, 4 => FarmStage.Ripe, _ => FarmStage.Growing };
                plot.Progress = i == 4 ? world.Farms.HarvestSeconds / 2 : (i - 1) * world.Farms.GrowSeconds / 3 + 1;
            }
            var wheat = world.Add(ThingKind.Pile, at + new Vector2(0, Farms.HalfSize + Construction.ZoneSize / 2)); wheat.Inventory.Add("wheat", 300);
            world.Player = at + new Vector2(12, 2.5f); world.Tick(0); view.Zoom = .7f;
            if (Launch.Has("--panel")) panel.Select(world.Things.Last(t => t.Kind == ThingKind.Farm)); else panel.Close();
        }
        if (Launch.Has("--cabin")) {
            // The cabin's page at bedtime, wounded but fed: what a night's sleep would leave.
            world.S.Time = world.Data.DaySeconds * .69f; world.S.Health = 40; world.S.Hunger = 80; world.S.Thirst = 70;
            world.Player = hut.Pos + new Vector2(1, 2); world.Tick(0); view.Zoom = 1.7f; panel.Select(hut);
        }
        if (Launch.Has("--kitchen")) {
            // The cooking table mid-stew beside a canning station sealing cans, with the mortar slotted.
            // --grind has the player at the table instead, grinding wheat with its mortar.
            bool grind = Launch.Has("--grind");
            var at = Terrain.Spawn + new Vector2(-3, 8);
            world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 4 && !t.IsResource);
            var table = world.Add(ThingKind.Cooktable, at); table.Tools!.Add("mortar", 1); world.SetRecipe(table, grind ? "flour" : "meat_stew");
            if (grind) {
                table.Inventory.Add("wheat", 20); world.S.Making = ""; world.S.Crafting.Clear();
            } else {
                table.Inventory.Add(Water.Liquid, 2); table.Inventory.Add("raw_meat", 2); table.Burner!.Add("wood", 2);
            }
            var cannery = world.Add(ThingKind.Cannery, at + new Vector2(2.2f, 0)); world.SetRecipe(cannery, "canned_meat_stew");
            cannery.Inventory.Add("meat_stew", 2); cannery.Inventory.Add("tin_can", 2); cannery.Burner!.Add("wood", 2);
            world.Player = at + (grind ? new Vector2(.4f, -1.1f) : new Vector2(1, 2.5f)); world.Tick(.5f); view.Zoom = grind ? 3.4f : 1.7f;
            if (Launch.Has("--panel")) panel.Select(table); else panel.Close();
        }
        if (Launch.Has("--packing")) {
            // A packing station part way through a crate of bread, with bread and empty crates waiting, beside the trading post asking for crates of bread and berries.
            var at = Terrain.Spawn + new Vector2(3, 8);
            world.S.Things.RemoveAll(t => t.Pos.DistanceTo(at) < 4 && !t.IsResource);
            var packer = world.Add(ThingKind.Packer, at); world.SetPacking(packer, "bread");
            packer.Inventory.Add("bread", 20); packer.Inventory.Add("crate", 3);
            world.Player = at + new Vector2(1, 1.5f); view.Zoom = 1.7f;
            for (int i = 0; i < 7; i++) world.Tick(world.Data.PackSeconds);
            // --crates N leaves that many empty crates at the station, and --unpacked takes its bread so packing stops.
            if (Launch.Value("--crates") is string crates) { packer.Inventory.Remove("crate", 99); packer.Inventory.Add("crate", int.Parse(crates, System.Globalization.CultureInfo.InvariantCulture)); }
            if (Launch.Has("--unpacked")) { packer.Inventory.Remove("bread", 99); world.Tick(.1f); }
            if (Launch.Has("--crates") || Launch.Has("--unpacked")) { world.Player = at + new Vector2(-1.4f, -1.4f); view.Zoom = 2.6f; }
            // --packer puts a worker at the table packing, with the player stepped back.
            if (Launch.Has("--packer")) { world.S.Backpack.Add(Inventory.Coins, 500); world.Player = sign.Pos + Vector2.One; }
            if (Launch.Has("--packer") && world.Hire(sign) is Worker packing) {
                world.SetDuty(packing, packer, JobKind.Produce, true); packing.Pos = at + World.PackStand;
                world.Player = at + new Vector2(.4f, -2.6f); view.Zoom = 3.4f; world.Tick(.1f);
            }
            world.SetFilter(sign, World.CrateOf("bread"), false, true); world.SetFilter(sign, World.CrateOf("berries"), false, true); world.SetAutoSell(sign, true);
            if (Launch.Has("--post")) { world.Player = sign.Pos + Vector2.One; panel.Select(sign); Press("filters"); } else if (Launch.Has("--panel")) { panel.Select(packer); if (Launch.Has("--pick")) Press("pack_good"); } else panel.Close();
        }
        if (Launch.Has("--tools")) { world.Player = rack.Pos + new Vector2(2.5f, 2.5f); view.Zoom = 1.6f; if (Launch.Has("--panel")) panel.Select(rack); else panel.Close(); if (Launch.Has("--filters")) { panel.Select(rack); Press("filters"); } }
        if (Launch.Has("--tin")) { var cliff = Cliff.Of(ThingKind.Tin); world.Player = cliff.Center + cliff.Face * 5.5f; world.Tick(0); panel.Close(); }
        if (Launch.Has("--pantry")) {
            foreach (var id in new[] { "tin_ore", "tin_bar", "tin_can", "steel_chisel", "rake", "mortar", "leaves", "grass", "fertilizer", "wheat_seeds", "wheat", "flour", "dough", "bread", "crushed_berries", "meat_stew", "burnt_steak", "canned_jam", "canned_meat_stew" }) world.S.Backpack.Add(id, 3);
            for (int i = 0; i < 3; i++) world.S.Backpack.Add(Vessels.Holding(Water.Empty, world.S.NextId++, Water.Capacity, BerryJam.Liquid, Water.Capacity));
            panel.Open(Page.Backpack);
        }
        // Hovering a recipe shows its description below the grids and as a tooltip at the pointer.
        if (Launch.Has("--hover")) panel.GetTree().CreateTimer(.5).Timeout += () => {
            if (panel.FindChild("craft_torch", true, false) is not Button cell) return;
            cell.EmitSignal(Control.SignalName.MouseEntered);
            var at = Game.WindowPoint(cell);
            Input.WarpMouse(at); Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
        };
        if (Launch.Has("--torch")) { world.Player = Terrain.Spawn + new Vector2(-5, 6); world.S.Backpack.Add("torch", 1); world.UseTorch(Vector2.Zero); if (!Launch.Has("--kindle")) world.Tick(World.KindleSeconds); panel.Close(); view.Zoom = 1.6f; }
        if (Launch.Has("--crate")) { world.Player = crate.Pos + Vector2.One; panel.Select(crate); }
        if (Launch.Has("--anomaly")) { world.Player = crate.Pos + Vector2.One; blackHole.CrateIntoCrate(crate, crate.Inventory, "crate"); }
        if (Launch.Has("--collapse")) { world.Player = crate.Pos + Vector2.One; panel.Close(); blackHole.CrateIntoCrate(crate, crate.Inventory, "crate"); blackHole.Collapse(crate); }
        if (Launch.Has("--lunch")) {
            // Lunch review: the crew has walked over and sat down around the campfire, with the pay overview open.
            world.S.Time = (world.Data.LunchHour - 6) / 24 * world.Data.DaySeconds;
            for (int i = 0; i < 60; i++) world.Tick(.25f);
            panel.Open(Page.Crew);
        }
        if (Launch.Has("--idle")) {
            // Idle review: the crew's jobs are taken off and they sit at the campfire, which has no wood and burns while they do.
            foreach (var w in world.Workers) world.Assign(w, null);
            fire.Burn = 0;
            for (int i = 0; i < 60; i++) world.Tick(.25f);
            world.Player = fire.Pos + new Vector2(3, 3); panel.Close(); view.Zoom = 1.6f;
        }
        if (Launch.Has("--strike")) {
            // Strike review: the whole crew owes wages and stands holding protest signs.
            foreach (var w in world.Workers) w.WageDebt = w.Wage;
            world.Player = sign.Pos + new Vector2(2.5f, 1.5f); world.Tick(.25f); panel.Close(); view.Zoom = 2.2f;
        }
        if (Launch.Has("--mine")) MineReview();
        if (!Launch.Has("--wolves")) return;
        // Night ambush review: a wounded player, one wolf in leaping range, the pack further out and a fresh carcass.
        var spot = Terrain.Spawn + new Vector2(11, 8);
        world.S.Things.RemoveAll(t => t.Pos.DistanceTo(spot) < 6);
        world.S.Time = world.Data.DaySeconds * .78f; world.Player = spot; world.S.Health = 45;
        foreach (var offset in new[] { new Vector2(2.5f, -1), new Vector2(-6, 3), new Vector2(5, 5) }) world.S.Wolves.Add(new Wolf { Pos = spot + offset, Target = world.Me.Id });
        world.Add(ThingKind.WolfCorpse, spot + new Vector2(-2, -2), 4);
        panel.Close(); view.Zoom = 1.6f;
    }
}
