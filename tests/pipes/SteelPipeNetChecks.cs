using System.Threading.Tasks;
using Godot;
using static Checks;
using static SteelPipeSteps;
using static SetupSteps;
using static PlumbingSteps;

namespace ChopChopMeow;

public partial class Game {
    private static readonly Vector2I NetPipe = Terrain.TileAt(Terrain.Spawn) + new Vector2I(-2, -2);
    private static readonly Vector2I NetPipeSouth = NetPipe + Vector2I.Down, NetPipeEast = NetPipe + Vector2I.Right;

    private static readonly Vector2I NetJam = NetPipe + Vector2I.Right * 5;
    private Thing? netPipePump;

    private NetScene SteelPipeNetScene => new("steel-pipes", () => {
        LayPipe(Hosted, NetPipe, shape: PipeShape.Tee);
        LayPipe(Hosted, NetPipeSouth, Mathf.Pi / 2);
        netPipePump = Hosted.Add(ThingKind.Pump, NetPipe);
    }, HostSeesTheGuestMoveAPipe, GuestMovesTheHostsPipe);

    private async Task HostSeesTheGuestMoveAPipe(PlayerState guest) {
        var stood = Hosted.Player;
        Give(guest, "pipe_insulation");
        PumpFully(Hosted, netPipePump!);
        Hosted.Player = stood;
        await Until(() => !Hosted.SteelPipes.Laid(NetPipeSouth) && Hosted.SteelPipes.RotationAt(NetPipeEast) == Mathf.Pi
            && Hosted.SteelPipes.ShapeAt(NetPipeEast) == PipeShape.Elbow,
            "the guest taking up the south pipe and laying it east of the host's pipe", 90);
        Require(world.Backpack["steel_pipe"] == 0 && guest.Backpack["steel_pipe"] == 0,
            "The lifted pipe must go back into the ground without reaching the host's backpack.");
        await Until(() => Hosted.SteelPipes.Insulated(NetPipeEast) && guest.Backpack["pipe_insulation"] == 0,
            "the server applying the guest's insulation to the elbow", 8);
        await HostShowsAGuestJamInAPipe();
    }

    private async Task HostShowsAGuestJamInAPipe() {
        var stood = Hosted.Player;
        var tank = Hosted.Add(ThingKind.Barrel, NetJam);
        var cannery = Hosted.Add(ThingKind.Cannery, NetJam + Vector2I.Right);
        Hosted.SetRecipe(cannery, "canned_jam");
        InstallPlumbing(Hosted, tank); InstallPlumbing(Hosted, cannery);
        LayPipe(Hosted, NetJam); LayPipe(Hosted, NetJam + Vector2I.Right);
        tank.Inventory.Add(BerryJam.Liquid, 12);
        Hosted.Tick(3);
        Hosted.Player = stood;

        await Signaled("guest-saw-pipe-jam");
        stood = Hosted.Player;
        Hosted.Player = NetJam + Vector2I.Down;
        Require(Hosted.Construction.TakeUpPipe(NetJam) && Hosted.Construction.TakeUpPipe(NetJam + Vector2I.Right),
            "The host should take up both test pipes after the guest sees the jam.");
        Drop(Hosted, "steel_pipe", 2);
        RemoveThings(Hosted, t => t == tank || t == cannery);
        Hosted.Player = stood;
    }

    private async Task GuestMovesTheHostsPipe() {
        Require(world.SteelPipes.Laid(NetPipe) && world.SteelPipes.RotationAt(NetPipeSouth) == Mathf.Pi / 2,
            "Joining must bring over both steel pipes and their rotations.");
        Require(world.SteelPipes.ConnectionMask(NetPipe) == 0b0000_0100,
            "The guest must see the south pipe connected to the host's tee.");
        await Until(() => world.PipeReading(NetPipeSouth).Liters == 1,
            "the server's water reaching the south pipe on the guest");
        var removal = world.Construction.RemovalAt(null, NetPipeSouth, Layer.Underground);
        Require(world.Construction.Remove(removal), "The guest should be able to take up the host's pipe in reach.");
        await Until(() => !world.SteelPipes.Laid(NetPipeSouth) && world.Backpack["steel_pipe"] == 1,
            "the server taking up the south pipe and giving it to the guest");
        world.Construction.Build(ThingKind.SteelPiping, NetPipeEast, Mathf.Pi, PipeShape.Elbow);
        await Until(() => world.SteelPipes.RotationAt(NetPipeEast) == Mathf.Pi
            && world.SteelPipes.ShapeAt(NetPipeEast) == PipeShape.Elbow && world.Backpack["steel_pipe"] == 0,
            "the server laying the guest's elbow with a west opening");
        Require(world.SteelPipes.ConnectionMask(NetPipe) == 0b0000_0001,
            "Moving the pipe must move its connection from the south side to the east side.");
        world.Construction.Build(ThingKind.InsulatedPipe, NetPipeEast);
        await Until(() => world.SteelPipes.Insulated(NetPipeEast) && world.Backpack["pipe_insulation"] == 0
            && world.SteelPipes.ShapeAt(NetPipeEast) == PipeShape.Elbow, "the insulated elbow returning to the guest", 6);
        await Until(() => world.PipeReading(NetJam).Liters == 1 && world.PipeLiquid(NetJam) == BerryJam.Liquid,
            "the guest seeing both the level and kind of liquid in the jam pipe", 20);
        Signal("guest-saw-pipe-jam");
    }
}
