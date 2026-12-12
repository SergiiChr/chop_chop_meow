using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>The UI checks of the shotgun: the red dot, facing the pointer, the barrels on the spot under it, shooting, reloading, the butt, the sprint and a torch in the other hand.</summary>
    private async Task RunShotgunUIChecks() {
        await TestClean(CheckThePointerIsARedDotOverTheWorldWithTheShotgunSelected);
        await TestClean(CheckARightClickShootsWhereThePointerIsAndThePlayerFacesIt);
        await TestClean(CheckTheBarrelsPointAtTheGroundUnderTheDotAndTheShotEndsThere);
        await TestClean(CheckALitTorchLeavesTheShotgunInTheRightHand);
        await TestClean(CheckInFirstPersonTheBarrelsFollowTheLookDownAndUp);
        await TestClean(CheckAFinishedShotgunIsTakenFromTheWeaponStationsPage);
        await TestClean(CheckChoosingServiceReplacesCraftingUntilARecipeIsChosen);
        await TestClean(CheckTheWeaponStationsServiceReturnsTheSameShotgunWithItsBarrelsUnchanged);
        await TestClean(CheckTheShotgunTooltipDistinguishesTheTitleStatusAndDescription);
        await TestClean(CheckADoubleClickInTheBackpackReadiesTheShotgun);
        await TestClean(CheckRReloadsTheShotgunAndItsCasingsArePickedUpWithAnotherSlot);
        await TestClean(CheckSpaceHitsWithTheShotgunsButt);
        await TestClean(CheckASprintLowersTheShotgun);
    }

    private async Task CheckThePointerIsARedDotOverTheWorldWithTheShotgunSelected() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            await Hover(view.Screen(home + PlayerControl.KeyDirection(1, 0) * 3));
            await Until(() => aimDot.Shown, "the pointer turning into a red dot over the world", 3);
            await Hover(hotbar.Buttons[0]);
            await Until(() => !aimDot.Shown, "the pointer going back to an arrow over the hotbar", 3);
            await Hover(view.Screen(home + PlayerControl.KeyDirection(1, 0) * 3));
            await KeyStroke(Key.Key1);
            await Until(() => !aimDot.Shown, "the pointer going back to an arrow with another slot selected", 3);
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>A wolf 3 m off under the pointer: the player turns to it with the gun at the shoulder, and a right click on it kills it.</summary>
    private async Task CheckARightClickShootsWhereThePointerIsAndThePlayerFacesIt() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            var aim = PlayerControl.KeyDirection(0, 1);
            var wolf = WolfSteps.StillWolf(Hosted, aim * 3);
            await Hover(view.Screen(wolf.Pos, Shotguns.WolfMiddle));
            await Until(() => view.PlayerAnimation == ActorAction.Aim && Facing(aim) > .97f, "the player facing the pointer with the shotgun up", 4);
            Require(view.ShotgunShown(world.Me.Id), "the shotgun should show in the player's hands");
            int before = sounds.Played;
            await RightClick(wolf.Pos, Shotguns.WolfMiddle);
            await Until(() => !Hosted.Wolves.Contains(wolf), "the shot killing the wolf under the pointer", 4);
            await Until(() => LoadedShells(armed) == 1 && sounds.Heard("shotgun_shot", before), "one shell spent with a bang", 3);
            Require(world.Health == armed.Health, "the shot should not hurt its shooter");
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>
    /// The dot on bare ground 3 m off: the barrels tilt down onto that spot, and a shot at it comes down there, short of a wolf standing further along the same line.
    /// </summary>
    private async Task CheckTheBarrelsPointAtTheGroundUnderTheDotAndTheShotEndsThere() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            var aim = PlayerControl.KeyDirection(0, 1);
            var spot = home + aim * 3;
            var wolf = WolfSteps.StillWolf(Hosted, aim * 9);
            await Hover(view.Screen(spot));
            await Until(() => BarrelsMiss(WorldView.To3(spot, world.WalkingHeight(spot))) < .3f, "the barrels pointing at the ground under the dot", 4);
            Require(world.Me.AimPitch < -.2f, $"a dot on the ground 3 m off should tilt the gun well down, not {Mathf.RadToDeg(world.Me.AimPitch):0} degrees");
            await RightClick(spot);
            await Until(() => LoadedShells(armed) == 1, "the shot at the ground", 3);
            Require(wolf.Health == Hosted.Data.WolfHealth, "a shot at the ground 3 m off should not reach a wolf 9 m off along the same line");
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>
    /// With a lit torch in the left hand the shotgun stays in the right: both show, the left hand is off the gun, the player steps with them, and a right click on a wolf still kills it.
    /// </summary>
    private async Task CheckALitTorchLeavesTheShotgunInTheRightHand() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            LightCaveTorch(Hosted);
            var aim = PlayerControl.KeyDirection(0, 1);
            var wolf = WolfSteps.StillWolf(Hosted, aim * 4);
            await Hover(view.Screen(wolf.Pos, Shotguns.WolfMiddle));
            await Until(() => world.TorchLit && view.PlayerAnimation == ActorAction.Aim && view.ShotgunShown(world.Me.Id) && view.PlayerRig.TorchShown && Facing(aim) > .97f,
                "the shotgun up in the right hand with the torch lit in the left", 5);
            await Until(() => BarrelsMiss(view.PlayerRig.Root.GlobalTransform * view.PlayerRig.Fist(true)) > .12f, "the hand that holds the torch moving clear of the gun", 3);
            await Holding(Key.D, async () => {
                await Until(() => world.Player.DistanceTo(home) > .6f, "the player stepping sideways", 4);
                Require(view.PlayerAnimation == ActorAction.Aim && view.ShotgunShown(world.Me.Id) && view.PlayerRig.TorchShown, "the shotgun and the torch should both stay in the hands on the move");
            });
            await RightClick(wolf.Pos, Shotguns.WolfMiddle);
            await Until(() => !Hosted.Wolves.Contains(wolf), "the one-handed shot killing the wolf under the pointer", 4);
        } finally {
            TakeTorchAway(Hosted);
            await PutShotgunAway(armed, home);
        }
    }

    /// <summary>
    /// In first person the barrels follow the look: down onto the ground the middle of the view is on, and up along the look once it is over the horizon.
    /// </summary>
    private async Task CheckInFirstPersonTheBarrelsFollowTheLookDownAndUp() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        await ToggleFirstPersonPreviewInPauseMenu();
        try {
            var camera = GetViewport().GetCamera3D();
            await LookBy(new Vector2(0, 160));
            await Until(() => view.PlayerAnimation == ActorAction.Aim && BarrelsMiss(GroundInView(camera)) < .3f, "the barrels on the ground in the middle of the view", 4);
            Require(view.ShotgunBarrels(world.Me.Id) is var (_, down) && down.Y < -.3f, "looking down at the ground should tilt the barrels well down");
            await LookBy(new Vector2(0, -400));
            await Until(() => view.ShotgunBarrels(world.Me.Id) is var (_, up) && up.Y > .2f && up.Dot(-camera.GlobalBasis.Z) > .97f, "the barrels raised along a look over the horizon", 4);
        } finally {
            await LookBy(new Vector2(0, 240));
            await ToggleFirstPersonPreviewInPauseMenu();
            await PutShotgunAway(armed, home);
        }
    }

    /// <summary>The weapon station's page shows the shotgun it made in its output slot, and the slot gives it to the backpack.</summary>
    private async Task CheckAFinishedShotgunIsTakenFromTheWeaponStationsPage() {
        var station = Hosted.Add(ThingKind.WeaponStation, Hosted.Player + PlayerControl.KeyDirection(1, 0) * 1.5f);
        Hosted.QueueBatch(station, Shotguns.Item);
        Require(station.Recipe == Shotguns.Item, "the weapon station should be set to build a shotgun for this check");
        var made = Hosted.Shotguns.NewEmpty();
        station.Inventory.Add(made);
        try {
            await Until(() => view.PropOf(station.Id) is { Shown: true }, "the weapon station showing in the world", 2);
            await ClickOn(station); await ShowBackpack();
            await Until(() => Named("output_shotgun") != null, "the weapon station's page showing its shotgun slot", 3);
            await PickUp(Named("output_shotgun")!);
            await Click(BagCell(c => string.IsNullOrEmpty(c.TooltipText)));
            await Until(() => world.Backpack[made.Key] == 1 && cursor.Empty && station.Inventory[made.Key] == 0, "the shotgun moved from the station to the backpack", 3);
        } finally {
            await CloseWithEsc();
            Drop(Hosted, made.Key); RemoveThings(Hosted, t => t == station);
            await Until(() => world.Backpack[made.Key] == 0 && world.Find(station.Id) == null, "the crafted shotgun and station removed", 2);
        }
    }

    /// <summary>The Service a weapon card opens a work area in place of the recipe's, and does not hide the recipe cards.</summary>
    private async Task CheckChoosingServiceReplacesCraftingUntilARecipeIsChosen() {
        var station = Hosted.Add(ThingKind.WeaponStation, Hosted.Player + PlayerControl.KeyDirection(1, 0) * 1.5f);
        bool gaveAxe = Hosted.Backpack["steel_axe"] == 0 && Give(Hosted, "steel_axe") == 1;
        Give(Hosted, "wood_parts");
        try {
            await Until(() => view.PropOf(station.Id) is { Shown: true }, "the weapon station showing in the world", 2);
            await ClickOn(station);
            await Until(() => Named("group_Tools") != null && Named("service_weapon") != null && OnPage("progress") != null,
                "the Weapon station opening with its recipes, crafting area and Service a weapon card", 3);
            Require(OnPage("service_input")?.IsVisibleInTree() != true && OnPage("service_output")?.IsVisibleInTree() != true,
                "the service slots should be hidden while crafting is selected");
            Require(Named("service_weapon")!.GetGlobalRect().End.Y <= Named("group_Tools")!.GetGlobalRect().Position.Y,
                "the Service a weapon card should be above Tools");
            await ShowBackpack();
            Require((await ShownBagCellOf("steel_axe")).GetThemeColor(ItemSlot.IconNormal) == Style.Faded && (await ShownBagCellOf("wood_parts")).GetThemeColor(ItemSlot.IconNormal) != Style.Faded,
                "the crafting view should highlight its ingredients but not a weapon it cannot take");


            float left = Named("service_weapon")!.GetGlobalRect().Position.X;
            await Click(Named("service_weapon")!);

            await Until(() => OnPage("service_input")?.IsVisibleInTree() == true && OnPage("service_output")?.IsVisibleInTree() == true
                && OnPage("progress")?.IsVisibleInTree() != true && Named("group_Tools")?.IsVisibleInTree() == true,
                "the service area replacing crafting without hiding the recipe list", 3);
            await Until(() => BagCellOf("steel_axe").GetThemeColor(ItemSlot.IconNormal) != Style.Faded && BagCellOf("wood_parts").GetThemeColor(ItemSlot.IconNormal) == Style.Faded,
                "the same backpack switching its highlight from ingredients to weapons", 2);
            Require(BagCellOf("steel_axe").TooltipText.Contains("Shift: load one weapon\nCtrl: load one not on the hotbar"),
                "the Service tooltip should show that the input takes one weapon");

            // Inspect the resulting layout once the window has processed the changed controls.
            await NextFrame();
            Require(Mathf.IsEqualApprox(Named("service_weapon")!.GetGlobalRect().Position.X, left), "switching to service should not shift the panel or its recipe cards sideways");
            var recipe = Named("craft_shotgun") ?? Named("craft_shell_casing") ?? Named("craft_shotgun_shell");
            Require(recipe != null, "a crafting recipe card should remain available");
            await Click(recipe);

            await Until(() => OnPage("progress")?.IsVisibleInTree() == true && OnPage("service_input")?.IsVisibleInTree() != true,
                "the crafting area returning when a recipe is chosen", 3);
        } finally {
            if (panel.Details.Visible) await KeyStroke(Key.Escape);
            await CloseWithEsc();
            Drop(Hosted, "wood_parts", 1);
            if (gaveAxe) Drop(Hosted, "steel_axe", 1);
            RemoveThings(Hosted, thing => thing == station);
            await Until(() => world.Find(station.Id) == null, "the weapon station removed", 2);
        }
    }

    /// <summary>A Damaged shotgun goes from the backpack to the service input and back again, without changing what its barrels hold.</summary>
    private async Task CheckTheWeaponStationsServiceReturnsTheSameShotgunWithItsBarrelsUnchanged() {
        var home = Hosted.Player;
        var station = Hosted.Add(ThingKind.WeaponStation, home + PlayerControl.KeyDirection(1, 0) * 1.5f);
        string gun = GiveDamagedShotgun(Hosted, loaded: 1, spent: 1);
        try {
            await Until(() => view.PropOf(station.Id) is { Shown: true }, "the weapon station showing in the world", 2);
            await ClickOn(station);
            await Until(() => Named("service_weapon")?.FindChild("recipe_name", true, false) is Label { Text: "Service a weapon" }, "the Service a weapon card", 3);
            await Click(Named("service_weapon")!);
            await Until(() => Named("service_input")?.IsVisibleInTree() == true, "the service input opening", 3);
            await ShowBackpack();
            await Until(() => FindBagCellOf(gun)?.TooltipText.Contains("Shift: load one weapon", System.StringComparison.Ordinal) == true,
                "the Damaged shotgun tooltip showing the Service controls", 2);
            var damaged = BagCellOf(gun);
            string[] tooltip = damaged.TooltipText.Split('\n');
            Require(tooltip is ["Makeshift shotgun", "Damaged", "1/2 shells",
                "\"Crudely made weapon. Might explode unless serviced often.\"", "Shift: load one weapon",
                "Ctrl: load one not on the hotbar", "Double click: Equip", "Alt-click: Recipe map"],
                $"the Damaged shotgun should show its shell count and the Equip and Recipe map shortcuts on separate rows, got {damaged.TooltipText}");
            await Carry(damaged, Named("service_input")!);
            await Until(() => cursor.Empty && world.Backpack[gun] == 0 && OnPage("service_progress") is ProgressBar { Value: > 0 and < 1 },
                "the separate service progress bar filling as soon as the Damaged shotgun is loaded", 3);
            await Until(() => Named("service_output") is ItemSlot output && output.TooltipText.StartsWith("Makeshift shotgun\n1/2 shells\n", System.StringComparison.Ordinal),
                "the same shotgun coming out of the service slot", 6);
            await Holding(Key.Shift, () => Click(Named("service_output")!));
            await Until(() => world.Backpack[gun] == 1, "the serviced shotgun moving back to the backpack", 3);
            await Until(() => bag.FindChildren("*", "", true, false).OfType<ItemSlot>().Any(cell =>
                cell.TooltipText.StartsWith("Makeshift shotgun\n", System.StringComparison.Ordinal)
                && !cell.TooltipText.Contains("Damaged", System.StringComparison.Ordinal)), "the backpack showing the shotgun no longer Damaged", 3);
            Require(Shotguns.Loaded(world.Backpack, gun) == 1 && Shotguns.Spent(world.Backpack, gun) == 1,
                "servicing should leave the same shell and spent casing in the exact shotgun");
        } finally {
            await CloseWithEsc();
            Drop(Hosted, gun);
            RemoveThings(Hosted, thing => thing == station);
            await WarpAndWait(home);
        }
    }

    private async Task CheckTheShotgunTooltipDistinguishesTheTitleStatusAndDescription() {
        string gun = GiveDamagedShotgun(Hosted, loaded: 0);
        try {
            await ShowBackpack();
            var cell = await ShownBagCellOf(gun);
            await Hover(cell);
            // Build the hovered slot's tooltip to inspect its typography without depending on Godot's hover timer.
            var popup = cell.Popup!();
            try {
                var title = popup.FindChild("tooltip_title", true, false) as Label;
                var status = popup.FindChild("tooltip_status", true, false) as Label;
                Require(title?.Text == "Makeshift shotgun" && status?.Text == "Damaged\n0/2 shells"
                    && title.GetThemeFontSize("font_size") > status.GetThemeFontSize("font_size")
                    && title.GetThemeColor("font_color") != status.GetThemeColor("font_color"),
                    "the title should be bigger than the status and use a different color");
                Require(popup.FindChild("tooltip_description", true, false) is Label description
                    && description.Text == "\"Crudely made weapon. Might explode unless serviced often.\""
                    && description.GetThemeFont("font") is FontVariation italic && italic.VariationTransform.X.Y > 0,
                    "the quoted description should use an italic font variation");
            } finally { popup.Free(); }
        } finally {
            await CloseWithEsc();
            Drop(Hosted, gun);
        }
    }

    /// <summary>A double click on the shotgun in the backpack holds it ready, as it does any tool.</summary>
    private async Task CheckADoubleClickInTheBackpackReadiesTheShotgun() {
        int active = world.ActiveHotbar;
        string gun = GiveShotgun(Hosted, Shotguns.Barrels);
        try {
            await Until(() => world.Backpack[gun] == 1, "the shotgun arriving in the backpack", 2);
            await ShowBackpack();
            await DoubleClick(BagCell(c => c.TooltipText.StartsWith("Makeshift shotgun", System.StringComparison.Ordinal)));
            await Until(() => player.ArmedWith == gun, "the shotgun held ready after a double click in the backpack", 3);
        } finally {
            await CloseWithEsc();
            Drop(Hosted, gun);
            world.SelectHotbar(active);
            await Until(() => player.ArmedWith == null && view.PlayerAnimation != ActorAction.Aim, "the shotgun put away", 3);
            await Until(() => world.Backpack[gun] == 0, "the shotgun removed from the backpack", 2);
        }
    }

    /// <summary>R after one shot loads the empty barrel and drops its casing, which another hotbar slot's right click picks up.</summary>
    private async Task CheckRReloadsTheShotgunAndItsCasingsArePickedUpWithAnotherSlot() {
        var home = Hosted.Player;
        var armed = await SelectShotgun(spare: 2);
        try {
            await RightClick(home + PlayerControl.KeyDirection(1, 0) * 4);
            await Until(() => LoadedShells(armed) == 1, "the first shell fired", 3);
            await KeyStroke(Key.R);
            await Until(() => LoadedShells(armed) == 2 && world.Backpack[Shotguns.Shell] == 1 && !Shotguns.Reloading(world.Me), "the reload taking one shell from the backpack and closing the barrels", 8);
            await Until(() => world.ThingsOf(ThingKind.SpentCasing).Count == 1, "the spent casing lying on the ground", 3);
            var heap = world.ThingsOf(ThingKind.SpentCasing)[0];
            Require(heap.Remaining == 1 && heap.Pos.DistanceTo(home) < 1, "one casing should lie by the player's feet");
            await RightClick(heap.Pos, .05f);
            await Until(() => LoadedShells(armed) == 1, "a right click on the casings shooting, with the shotgun still selected", 3);
            Require(world.Find(heap.Id) != null, "the casings should stay on the ground while the shotgun is selected");
            await KeyStroke(Key.Key1);
            await Until(() => player.ArmedWith == null, "another slot selected", 3);
            await RightClick(heap.Pos, .05f);
            await Until(() => world.Backpack[Shotguns.Casing] == 1 && world.Find(heap.Id) == null, "the casing picked up with another slot selected", 5);
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>Space is a blow with the butt toward the pointer: it hurts a wolf an arm's length off and spends no shell.</summary>
    private async Task CheckSpaceHitsWithTheShotgunsButt() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            var aim = PlayerControl.KeyDirection(1, 0);
            var wolf = WolfSteps.StillWolf(Hosted, aim * 1.05f);
            await Hover(view.Screen(wolf.Pos, Shotguns.WolfMiddle));
            await Until(() => Facing(aim) > .97f, "the player facing the wolf", 4);
            await KeyStroke(Key.Space);
            await Until(() => view.PlayerAnimation == ActorAction.ShotgunStrike, "the butt stroke starting", 3);
            await Until(() => wolf.Health < Hosted.Data.WolfHealth, "the butt landing on the wolf", 3);
            Require(wolf.Health >= Hosted.Data.WolfHealth - 34 && LoadedShells(armed) == 2, "the butt should hurt far less than a shot and spend no shell");
            await Until(() => view.PlayerAnimation != ActorAction.ShotgunStrike, "the butt stroke finishing", 3);
        } finally { await PutShotgunAway(armed, home); }
    }

    /// <summary>Sprinting, the player faces the way they run with the gun lowered, and a right click fires nothing.</summary>
    private async Task CheckASprintLowersTheShotgun() {
        var home = Hosted.Player;
        var armed = await SelectShotgun();
        try {
            var run = PlayerControl.KeyDirection(1, 0);
            // The pointer stays behind the runner, so facing the run shows the gun no longer follows it.
            await Hover(view.Screen(home - run * 3));
            await Holding(Key.Shift, () => Holding(Key.D, async () => {
                await Until(() => view.PlayerAnimation == ActorAction.Run && Facing(run) > .9f, "the sprinting player facing the way they run", 4);
                await RightClick(world.Player - run * 3);
                var clickedAt = world.Time;
                await Until(() => world.Time > clickedAt, "the sprint continuing after the shot input", 2);
                Require(LoadedShells(armed) == 2, "a sprinting player should not fire");
            }));
            await Until(() => view.PlayerAnimation == ActorAction.Aim, "the shotgun coming back up once the sprint ends", 4);
        } finally { await PutShotgunAway(armed, home); }
    }
}
