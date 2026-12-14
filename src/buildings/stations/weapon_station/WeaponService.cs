namespace ChopChopMeow;

/// <summary>Services weapons at a Weapon station without changing their identity or what they hold.</summary>
public sealed class WeaponService(World world) {
    public const float Seconds = 4;

    /// <summary>Whether service is the station's current work, after a crafting batch already in progress has finished.</summary>
    internal static bool Active(Thing station) => !station.Processing && station.WeaponService is { Queued: true };

    /// <summary>Advances the service only while someone works at the bench. Returns false when normal crafting can run instead.</summary>
    internal bool Tick(Thing station, float dt) {
        if (station.Processing || station.WeaponService is not { } service) return false;
        if (!service.Queued && (service.Output.Count != 0 || service.Input.First() is not string input || service.Input.TransferTo(service.Working, input, 1) == 0)) return false;
        float work = dt * world.HammeringRate(station);
        if (work == 0) return true;
        if (station.Progress + work < Seconds) { station.Progress += work; return true; }
        string weapon = service.Working.First()!;
        if (service.Working.Object(weapon) is { Kind: Shotguns.Item } gun) gun.ShotsSinceService = 0;
        service.Working.TransferTo(service.Output, weapon, 1);
        station.Progress = 0;
        station.Rounds++;
        return true;
    }

    internal bool Valid(Thing station) {
        if (station.Kind != ThingKind.WeaponStation) return station.WeaponService == null;
        return station.WeaponService is { } service && ValidSlot(service.Input) && ValidSlot(service.Working) && ValidSlot(service.Output)
            && (service.Queued
                ? !station.Processing && station.Progress is >= 0 and < Seconds && service.Output.Count == 0
                : station.Processing || station.Progress == 0)
            && (service.Output.First() is not string output || !Shotguns.Damaged(service.Output.Object(output)));
    }

    private bool ValidSlot(Inventory? box) =>
        box is { Slots: 1, StackSize: 1, Capacity: 1, CarriedBy: Inventory.Carrier.None, Gated: false, Count: <= 1 }
        && (box.First() is not string weapon || world.IsWeapon(weapon));
}
