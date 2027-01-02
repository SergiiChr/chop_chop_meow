using Godot;
using static ChopChopMeow.ModelKit;

namespace ChopChopMeow;

/// <summary>The pump in the world with its hand lever and removable Steam engine.</summary>
internal sealed class WaterPumpProp : Prop {
    public readonly WaterPumpShape Pump;
    private readonly SteamEngineShape engine;
    internal Node3D EngineMount { get; }
    internal static readonly Aabb EnginePickBox = new(new(-.41f, .06f, -.84f), new(.82f, 1.57f, 1.68f));
    private float lastPress, returnTime, flywheelAngle;

    /// <summary>Lets go of an interrupted stroke without the lever snapping back to the top.</summary>
    public void ShowStroke(float? pressed, float dt) {
        if (pressed is float active) (lastPress, returnTime) = (active, 0);
        else returnTime = System.Math.Min(ActorAnimation.BlendSeconds, returnTime + dt);
        Pump.SetPress(lastPress * (1 - WorldView.Ease(returnTime / ActorAnimation.BlendSeconds)));
    }

    internal void ShowEngine(bool installed, bool running, float dt) {
        if (EngineMount.Visible != installed) EngineMount.Visible = installed;
        if (!installed || !running || dt <= 0) return;
        flywheelAngle = (flywheelAngle + dt * Mathf.Tau * 1.25f) % Mathf.Tau;
        engine.TurnFlywheel(flywheelAngle);
    }

    public WaterPumpProp() {
        Pump = new WaterPumpShape(Body);
        EngineMount = Pivot(Body, new(1.12f, 0, .38f));
        EngineMount.Name = "SteamEngineMount";
        var timber = Wood("75604a");
        for (int i = -1; i <= 1; i++)
            Box(EngineMount, new(.266f, .09f, 1.63f), new(i * .274f, .225f, 0), timber);
        foreach (float z in (System.ReadOnlySpan<float>)[-.55f, .55f]) {
            Box(EngineMount, new(.87f, .125f, .16f), new(0, .134f, z), timber);
            foreach (float x in (System.ReadOnlySpan<float>)[-.31f, .31f])
                Box(EngineMount, new(.125f, .49f, .128f), new(x, -.09f, z), timber);
        }
        var iron = Metal("687171", .6f, .45f);
        var across = new Vector3(0, 0, 90);
        Cylinder(EngineMount, .046f, .046f, .82f, new(-.45f, .202f, 0), iron, across, 8, rings: 0);
        Cylinder(EngineMount, .067f, .067f, .07f, new(-.75f, .202f, 0), iron, across, 8, rings: 0);
        engine = new SteamEngineShape(EngineMount, lightFlywheel: true);
        engine.Root.Position = Vector3.Up * .27f;
        engine.Root.RotationDegrees = new Vector3(0, 180, 0);
        EngineMount.Hide();
    }
}
