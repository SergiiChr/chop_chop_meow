using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene GrainMillNetScene => new("grain_mill", () => { }, HostRunsTheGuestsGrainMill, GuestLoadsAndRestartsTheGrainMill, Slow: true);

    private async Task HostRunsTheGuestsGrainMill(PlayerState guest) {
        var home = guest.Pos;
        var mill = Hosted.Add(ThingKind.GrainMill, new Vector2(29, 25));
        Warp(guest, mill.Pos + 2 * Vector2.Down);
        Give(guest, SteamEngines.Item);
        Give(guest, "wheat", 16);
        Give(guest, "coal", 4);
        string water = GiveVessel(Hosted, guest, Bucket.Item, Water.Liquid, 1);
        Signal("grain-mill-ready", $"{mill.Id}:{water}");
        await Until(() => mill.Progress > 3.99f && !GrainMill.Running(mill) && mill.Inventory[Water.Liquid] == 0,
            "the guest's load stopping when its first liter is spent", 30);
        Require(mill.GrainMillEngine is { Installed: true, CoalLeft: > .49 and < .51 }
            && mill.Inventory["wheat"] == 0 && mill.Inventory["flour"] == 0, "The host should record the incomplete load and the unused part of its first Coal.");
        await Signaled("grain-mill-stop-seen");
        water = GiveVessel(Hosted, guest, Bucket.Item, Water.Liquid, 7);
        Signal("grain-mill-refill", water);

        await Until(() => guest.Backpack[water] == 0, "the guest's bucket pouring into the mill", 10);
        await Until(() => mill.Progress > 5 || mill.Inventory["flour"] == 16, "powered progress after pouring the water", 10);
        await Until(() => !GrainMill.Running(mill), "the restarted mill's power no longer being used", 44);
        Require(mill.Inventory["flour"] == 16 && !mill.Processing,
            $"Expected one batch after the refill. Progress {mill.Progress:R}, CoalLeft {mill.GrainMillEngine!.CoalLeft:R}, WaterLeft {mill.GrainMillEngine.WaterLeft:R}, Coal {mill.Inventory["coal"]}, water {mill.Inventory[Water.Liquid]}, Flour {mill.Inventory["flour"]}.");
        await Signaled("grain-mill-flour-seen");
        Require(mill.GrainMillEngine is { Installed: false } && guest.Backpack[SteamEngines.Item] == 1, "The guest should take the fitted engine back through its tool slot.");
        Drop(guest, SteamEngines.Item);
        Drop(guest, Bucket.Item, 2);
        RemoveThings(Hosted, t => t == mill);
        Warp(guest, home);
        Signal("grain-mill-return", GD.VarToStr(home));
    }

    private async Task GuestLoadsAndRestartsTheGrainMill() {
        var start = (await Signaled("grain-mill-ready")).Split(':', 2);
        var mill = (await Until(() => world.Find(int.Parse(start[0])),
            t => t != null && world.Reaches(t) && world.Backpack[SteamEngines.Item] == 1 && world.Backpack[start[1]] == 1,
            "the Grain mill and its supplies reaching the guest", 20))!;
        world.SlotTool(mill, SteamEngines.Item);
        world.LoadInput(mill, "wheat", 16);
        world.LoadInput(mill, "coal", 4);
        world.LoadInput(mill, start[1], 1);
        await Until(() => mill.Progress > 3.99f && !GrainMill.Running(mill) && mill.GrainMillEngine is { Installed: true, CoalLeft: > .49 and < .51 }
            && mill.Inventory[Water.Liquid] == 0, "the guest seeing the dry mill's stopped progress and partial Coal", 25);
        Require(world.Backpack[SteamEngines.Item] == 0 && mill.Inventory["flour"] == 0, "The fitted engine should leave the guest's backpack and the dry mill must give no Flour.");
        Signal("grain-mill-stop-seen");
        string water = await Signaled("grain-mill-refill");
        await Until(() => world.Backpack[water] == 1, "the second water bucket reaching the guest", 12);
        world.LoadInput(mill, water, 1);
        await Until(() => mill.Inventory["flour"] == 16 && !mill.Processing && mill.Inventory["coal"] == 0 && mill.Inventory[Water.Liquid] == 0,
            "the guest seeing one full batch with the supplies used", 50);
        world.Transfer(mill.ToolInventory!, world.Backpack, SteamEngines.Item, 1);
        await Until(() => mill.GrainMillEngine is { Installed: false } && world.Backpack[SteamEngines.Item] == 1,
            "the engine returning to the guest from its tool slot", 20);
        Signal("grain-mill-flour-seen");
        var home = GD.StrToVar(await Signaled("grain-mill-return")).AsVector2();
        await Until(() => world.Find(mill.Id) == null && world.Player.DistanceTo(home) < .05f,
            "the Grain mill removed and the guest back where they started", 20);
    }
}
