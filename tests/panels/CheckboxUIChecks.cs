using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;

namespace ChopChopMeow;

public partial class Game {

    /// <summary>A tick box asks the server, so it must not read the old answer back at once, and must follow what the server decides.</summary>
    private async Task CheckTickBoxesFollowTheServer() {
        await CloseWithEsc();
        var sign = Hosted.Add(ThingKind.Signpost, world.Player + new Vector2(2, 0));
        await Click(view.Screen(sign.Pos, .8f)); await Click(Named("coins")!);
        var auto = (CheckBox)Named("auto_sell")!;
        await Click(auto);
        await Until(() => sign.AutoSell, "the tick turning the post's sending on", 2);
        await Click(auto);
        await Until(() => !sign.AutoSell, "a second click turning the post's sending off", 2);
        await Click(auto);
        await Until(() => sign.AutoSell, "the tick turning the post's sending on again", 2);
        // What a refusal leaves: the box said yes and the server says no.
        sign.AutoSell = false;
        await Until(() => !auto.ButtonPressed, "the box going back to what the server says", 2);
        var forge = Hosted.Add(ThingKind.Reinforced, world.Player + new Vector2(-2, 0));
        var worker = AddWorker(Hosted, world.Player + Vector2.One);
        await ClickOn(forge);
        var job = world.Jobs(Shown(forge))[0];
        await OpenWorkers();
        await Click(Named($"job_{job.Id()}")!); await Click(Named($"duty_{worker.Id}")!);
        await Until(() => World.HasDuty(worker, forge.Id, job), "the tick giving the worker the job", 2);
        await Click(Named($"duty_{worker.Id}")!);
        await Until(() => !World.HasDuty(worker, forge.Id, job), "a second click taking the job away", 2);
        await CloseWithEsc();
        Hosted.Fire(worker); RemoveThings(Hosted, t => t == sign || t == forge || t.Kind == ThingKind.Grave);
        Settle();
    }
}
