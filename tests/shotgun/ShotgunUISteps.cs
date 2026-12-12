using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

public partial class Game {
    /// <summary>What a shotgun check puts back when it ends: the hotbar slot it used, the slot that was selected and the player's health.</summary>
    private readonly record struct ArmedWith(string Gun, string Slot, int Active, float Health);

    /// <summary>
    /// Gives the player a shotgun with shells in its barrels and more in the backpack, puts it on hotbar slot 9 and selects it with its key, at night, when wolves stay where a check puts them.
    /// </summary>
    private async Task<ArmedWith> SelectShotgun(int loaded = Shotguns.Barrels, int spare = 0) {
        await CloseWithEsc();
        var armed = new ArmedWith(GiveShotgun(Hosted, loaded), world.HotbarItem(8), world.ActiveHotbar, world.Health);
        if (spare > 0) Give(Hosted, Shotguns.Shell, spare);
        SetHotbarSlot(Hosted, 8, armed.Gun);
        RunUntilNight(Hosted);
        await Until(() => world.HotbarItem(8) == armed.Gun, "the shotgun on hotbar slot 9", 3);
        await KeyStroke(Key.Key9);
        await Until(() => player.ArmedWith == armed.Gun, "the shotgun held ready", 3);
        return armed;
    }

    /// <summary>Takes the shotgun, its shells and casings, the wolves and what they left away again, and brings back the morning.</summary>
    private async Task PutShotgunAway(ArmedWith armed, Vector2 home) {
        Drop(Hosted, armed.Gun); Drop(Hosted, Shotguns.Shell); Drop(Hosted, Shotguns.Casing);
        RemoveWolves(Hosted, _ => true);
        RemoveThings(Hosted, thing => thing.Kind is ThingKind.WolfCorpse or ThingKind.SpentCasing);
        SetHotbarSlot(Hosted, 8, armed.Slot);
        RunUntilMorning(Hosted); SetNeeds(Hosted, health: armed.Health);
        // Another slot a check selected may have started placing its plan.
        if (player.Mode is not ClickMode.Normal) await KeyStroke(Key.Escape);
        world.SelectHotbar(armed.Active);
        await WarpAndWait(home);
        await Until(() => player.ArmedWith == null && view.PlayerAnimation != ActorAction.Aim && world.HotbarItem(8) == armed.Slot,
            "the shotgun put away and its previous hotbar slot restored", 3);
    }

    /// <summary>The shells in the barrels of the shotgun, as the window's copy of the backpack has them.</summary>
    private int LoadedShells(ArmedWith armed) => Shotguns.Loaded(world.Backpack, armed.Gun);

    /// <summary>How far the line of the player's drawn barrels passes from a spot in the world, in metres.</summary>
    private float BarrelsMiss(Vector3 spot) {
        if (view.ShotgunBarrels(world.Me.Id) is not var (muzzle, way)) return float.MaxValue;
        var to = spot - muzzle;
        return (to - way * to.Dot(way)).Length();
    }

    /// <summary>The spot the middle of a first-person view is on, on ground level with the player's.</summary>
    private Vector3 GroundInView(Camera3D camera) {
        Vector3 from = camera.GlobalPosition, way = -camera.GlobalBasis.Z;
        Require(way.Y < -.05f, "the view should look down at the ground for this step");
        return from + way * ((world.WalkingHeight(world.Player) - from.Y) / way.Y);
    }

    /// <summary>How nearly the player's figure faces a way on the ground: 1 for exactly.</summary>
    private float Facing(Vector2 way) {
        var forward = view.PlayerRig.Root.Basis.Z;
        return new Vector2(forward.X, forward.Z).Normalized().Dot(way.Normalized());
    }
}
