using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static Checks;
using static SetupSteps;
using static WorldSteps;

namespace ChopChopMeow;

/// <summary>
/// A real two-process session on this machine: build.py starts a host and a guest with --net-check host and --net-check guest.
/// Both drive their menus and the world through Input.ParseInputEvent, and each prints its own pass marker.
/// </summary>
public partial class Game {
    private static readonly Vector2 NetOre = Terrain.Spawn + new Vector2(2.5f, 2), NetCoal = Terrain.Spawn + new Vector2(-1.5f, 3.5f), NetChest = Terrain.Spawn + new Vector2(.5f, 3), NetAnvil = Terrain.Spawn + new Vector2(1.2f, -.6f);
    /// <summary>The session's scenes in the order both sides play them: a feature adds its own here.</summary>
    private NetScene[] NetScenes => [
        HiringNetScene, MedicalLeaveNetScene, WorkerSafetyNetScene, OccupiedWorkSpotNetScene, CancelBatchNetScene, PickRecipeNetScene,
        BoatNetScene, PierNetScene, SurfaceCrossingNetScene, GoalNetScene, CampfireMusicNetScene, SwingsNetScene, ShotgunNetScene, WeaponServiceNetScene,
        FriendlyFireNetScene, SweepContactNetScene, GravelPathNetScene, SteelPipeNetScene, StorageNetScene, GatheringNetScene,
        BarrelNetScene, ReplantingNetScene, FirebugNetScene, NettleNetScene, SandNetScene, LanternNetScene, ChargeNetScene,
        DiaryNetScene, TunnelNetScene, MineNetScene, CokeOvenNetScene, CabinNetScene, FoodEffectNetScene, FerryNetScene,
