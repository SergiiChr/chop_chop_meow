using System;
using Godot;

namespace ChopChopMeow;

/// <summary>
/// The way each wolf's body faces in <paramref name="world"/> (<see cref="Wolf.Facing"/>), turned as the view draws it, so
/// the wolf on screen always stands where the game has it.
/// A scared or galloping wolf turns fast and as it runs. At a walk or a trot, one that sets off far from the way it faces
/// turns round where it stands first and only then walks off, and a wolf turning where it stands comes round about its
/// hips, which moves its middle.
/// </summary>
public sealed class WolfTurns(World world) {
    /// <summary>The slowest pace, in metres a second, that counts as the wolf moving rather than standing.</summary>
    public const float MovesFrom = .06f;
    /// <summary>
    /// How far short of the way it has to go a wolf at a walk or a trot may face and still set off: facing further away, it
    /// turns round where it stands first. The cosine of 75 degrees.
    /// </summary>
    public const float SetsOffWithin = .26f;
    /// <summary>How far behind its middle a wolf's hips are, which it turns about where it stands.</summary>
    public const float HipsBehind = .3f;
    /// <summary>
    /// How quickly a wolf's body turns, as a spring's rate a second: at a walk or a trot nine tenths of a turn in about a
    /// second, scared or galloping as fast as a person turns, and snapping round to whoever struck it faster still.
    /// </summary>
    public const float SlowTurn = 4, FastTurn = 13, StruckTurn = 16;

    /// <summary>
    /// After the wolves have moved this tick: turns each body toward the way it went or the player it watches, and holds
    /// back a calm wolf that set off far from the way it faces until it has turned round where it stands.
    /// </summary>
    internal void Tick(float dt) {
        if (dt <= 0) return;
        foreach (var wolf in world.S.Wolves) {
            float own = dt - world.HitStopLeft(wolf.Pos);
            if (wolf.TickFrom is Vector2 from && own > 0) Turn(wolf, from, own);
            wolf.SteppedAside = Vector2.Zero;
        }
    }

    private void Turn(Wolf wolf, Vector2 from, float dt) {
        // A wolf at a blow, in a bite, on a jump or holding a player faces the way the game set: along its leap or jump,
        // or at whoever struck it.
        if (wolf.Stagger > 0) { Spring(wolf, wolf.Heading, StruckTurn, dt); return; }
        // At a cabin's door it faces the way its door check turns it (DoorCheck.Tick).
        if (wolf.DoorCheck is >= DoorCheckStage.Scratching and <= DoorCheckStage.Launching) return;
        if (Held(wolf)) { wolf.Facing = wolf.Heading; wolf.FacingSpeed = 0; return; }
        // A step aside from a packmate is made facing whichever way the wolf faces: only its own way turns it.
        var aside = wolf.SteppedAside;
        var moved = wolf.Pos - from - aside;
        bool moving = moved.Length() > dt * MovesFrom;
        var hunted = wolf.Mode == WolfMode.Geologist ? world.GeologicalSurveys.Outside?.Pos : world.PlayerById(wolf.Target)?.Pos;
        bool fast = Fast(wolf), backing = moving && hunted is Vector2 prey && Backs(wolf, moved, prey, dt);
        var way = moving && !backing ? moved.Normalized() : hunted is Vector2 at && at != wolf.Pos ? (at - wolf.Pos).Normalized() : Vector2.FromAngle(wolf.Facing);
        bool turnsRound = moving && !backing && !fast && way.Dot(Vector2.FromAngle(wolf.Facing)) < SetsOffWithin;
        // It turns round before it goes after its way.
        if (turnsRound) wolf.Pos = from + aside;
        float faced = wolf.Facing;
        Spring(wolf, way.Angle(), fast ? FastTurn : SlowTurn, dt);
        float turned = Mathf.AngleDifference(faced, wolf.Facing);
        // Turning where it stands, it comes round about its hips: its middle swings round them. One coming up to a cabin's
        // door turns about its middle instead, as its door check brings it to an exact spot there that a swing would carry
        // it past.
        if (!fast && (turnsRound || !moving) && turned != 0 && wolf.DoorCheck != DoorCheckStage.Coming) {
            var swung = wolf.Pos + (Vector2.FromAngle(wolf.Facing) - Vector2.FromAngle(faced)) * HipsBehind;
            if (world.CanStand(swung)) wolf.Pos = swung;
        }
    }

    /// <summary>
    /// Whether something else sets the way the wolf's body faces: a bite, a jump, a door it is at, a counter, a player it
    /// holds, or a meal. One still on its way to a door turns to the way it walks.
    /// </summary>
    internal static bool Held(Wolf wolf) => WolfSnap.Active(wolf) || wolf.Recover > 0 || wolf.Skid > 0 || wolf.Pinning || wolf.Threaten > 0
        || wolf.Feeding || wolf.Jump is { RunUp: WolfRunUp.None } || wolf.Tugging || wolf.Side != 0 || wolf.DoorCheck > DoorCheckStage.Coming || WolfCounter.Active(wolf);

    /// <summary>Whether the wolf turns fast and as it runs: running at a ledge, turned on its player, galloping or running away.</summary>
    public static bool Fast(Wolf wolf) => wolf.Jump?.RunUp == WolfRunUp.Running || wolf.Aggressive || wolf.Galloping || wolf.Flee > 0;

    /// <summary>
    /// Whether a wolf that <paramref name="moved"/> this tick is easing back from its player at <paramref name="prey"/>,
    /// still facing them: backing up for a jump, or a calm one stepping back no faster than a wolf backs off.
    /// </summary>
    public bool Backs(Wolf wolf, Vector2 moved, Vector2 prey, float dt) =>
        wolf.Jump?.RunUp == WolfRunUp.BackingUp || !wolf.Aggressive && wolf.Flee <= 0 && !wolf.Following && !world.FireDeters(wolf, prey)
        && moved.Dot(prey - wolf.Pos) < 0 && moved.Length() <= dt * (WolfBodies.BackOffSpeed + MovesFrom);

    private static void Spring(Wolf wolf, float way, float rate, float dt) {
        float speed = wolf.FacingSpeed;
        wolf.Facing = Toward(wolf.Facing, ref speed, way, rate, dt); wolf.FacingSpeed = speed;
    }

    /// <summary>
    /// Turns a body facing <paramref name="facing"/> toward <paramref name="way"/>, both angles on the ground, as a
    /// critically damped spring of <paramref name="rate"/> carrying its turning <paramref name="speed"/>; a way half a turn
    /// off is turned toward the way the body already turns.
    /// </summary>
    public static float Toward(float facing, ref float speed, float way, float rate, float dt) {
        float gap = Mathf.AngleDifference(facing, way), turned = facing;
        if (MathF.Abs(gap) > MathF.PI - .05f && speed != 0) gap = MathF.CopySign(MathF.Abs(gap), speed);
        Movement.Spring(ref turned, ref speed, facing + gap, rate, dt);
        return Mathf.Wrap(turned, -MathF.PI, MathF.PI);
    }
}
