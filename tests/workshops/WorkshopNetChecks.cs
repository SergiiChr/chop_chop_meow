using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {
    private NetScene WorkshopNetScene => new("workshop", null, HostUsesTheWorkshopParts, GuestSuppliesTheWorkshop, Slow: true);

    private async Task HostUsesTheWorkshopParts(PlayerState guest) {
        using var project = WorkshopSteps.RegisterReviewProject(Hosted.Data);
        var home = guest.Pos;
        var workshop = Hosted.Add(ThingKind.Workshop, new Vector2(26, 26), rotation: Mathf.Pi / 2);
        int original = guest.Backpack["steel_parts"];
        Warp(guest, workshop.ToWorld(WorkshopSite.IntakeStand));
        Give(guest, "steel_parts", 2);
        Signal("workshop-id", workshop.Id.ToString());
        Signal("workshop-original", original.ToString());
        await Until(() => workshop.Inventory["steel_parts"] == 2 && guest.Backpack["steel_parts"] == original,
            "the guest putting the components on the host's shelf", 15);
        await Signaled("workshop-supplied");
        Warp(guest, workshop.ToWorld(WorkshopSite.WorkStand));
        Require(Hosted.Workshops.Start(workshop, WorkshopSteps.Project) && Hosted.Workshops.Work(workshop, guest, 1),
            "the Workshop should use the guest's parts and make progress on the host");
        await Signaled("workshop-progress-seen");
        RemoveThings(Hosted, t => t == workshop);
        Warp(guest, home);
        Signal("workshop-return", GD.VarToStr(home));
    }

    private async Task GuestSuppliesTheWorkshop() {
        using var project = WorkshopSteps.RegisterReviewProject(world.Data);
        int id = int.Parse(await Signaled("workshop-id"));
        int original = int.Parse(await Signaled("workshop-original"));
        var workshop = await Until(() => world.Find(id), t => t != null && world.Reaches(t) && world.Backpack["steel_parts"] == original + 2,
            "the Workshop coming into reach with the parts in the guest's backpack", 15);
        world.Transfer(world.Backpack, workshop!.Inventory, "steel_parts", 2);
        await Until(() => workshop.Inventory["steel_parts"] == 2 && world.Backpack["steel_parts"] == original,
            "the shared receiving shelf showing the guest's parts", 15);
        Signal("workshop-supplied");
        await Until(() => workshop.WorkshopWork is { Step: 0, Progress: .5f, ComponentSlot: 0 } && workshop.Inventory["steel_parts"] == 0,
            "the guest seeing the host's stage progress and the parts leaving the shelf", 15);
        Signal("workshop-progress-seen");
        var home = GD.StrToVar(await Signaled("workshop-return")).AsVector2();
        await Until(() => world.Find(id) == null && world.Player.DistanceTo(home) < .05f,
            "the guest seeing the Workshop removed and their original position restored", 15);
    }
}
