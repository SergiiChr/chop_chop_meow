using System;
using Godot;

namespace ChopChopMeow;

/// <summary>A playable den approach, with movement and kicks resolved before the wolf's bite or drag on each tick.</summary>
internal sealed class CaveDenEncounter(World world, Den den) {
    public const float Mouth = 8.6f, CrawlStart = 1.7f, Inside = 10.75f;
    public const float CrawlSpeed = .92f, KickSeconds = .55f, BiteSeconds = .52f;
    private const float KickContact = .18f, BiteReach = 1.22f, KickReach = 1.48f;
    private float warning, stagger, biteWait, pullTick, kickLeft;
    private CaveTorchHeat heat;
    public int TorchBurns { get; private set; }
    public float BurnAge { get; private set; } = 1;

    public float PlayerAt { get; private set; } = .45f;
    public float WolfAt { get; private set; } = Mouth;
    public float WolfHealth { get; private set; } = world.Data.WolfHealth;
    public bool FacingInward { get; private set; } = true;
    public bool Crawling => PlayerAt >= CrawlStart;
    public float StageAge { get; private set; }
    public float Stagger => stagger;
    public float KickProgress => kickLeft > 0 ? 1 - kickLeft / KickSeconds : -1;
    public Vector2 Inward => -den.Face;
    public Vector2 WorldPosition => At(PlayerAt);
    public CaveDenStage Stage { get; private set; }
    public int Kicks { get; private set; }
    public bool WolfVisible => Stage is not (CaveDenStage.Approach or CaveDenStage.Home);

    public void Move(Vector2 delta) {
        if (Stage is CaveDenStage.Pull or CaveDenStage.DragIn or CaveDenStage.Feeding || kickLeft > 0) return;
        float along = delta.Dot(Inward);
        if (Math.Abs(along) < .0001f) return;
        FacingInward = along > 0;
        PutPlayer(Math.Clamp(PlayerAt + along, .30f, WolfVisible && Stage != CaveDenStage.Retreat
            ? Math.Max(.30f, WolfAt - BiteReach) : Mouth - .65f));
    }

    public bool Kick() {
        if (kickLeft > 0 || Stage is not (CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull)
            || Stage == CaveDenStage.Pull && StageAge < 1) return false;
        FacingInward = false;
        kickLeft = KickSeconds;
        return true;
    }

    public void Tick(float dt) {
        StageAge += dt;
        if (world.Dead) return;
        BurnAge += dt;
        if (heat.Tick(dt, world.TorchLit && Crawling)) {
            if (++TorchBurns == 1) world.Say("Torch burns you in tight spaces");
            BurnAge = 0;
            world.Me.Health = Math.Max(0, world.Health - CaveTorchHeat.Hit);
        }
        if (kickLeft > 0) {
            float before = KickProgress;
            kickLeft = Math.Max(0, kickLeft - dt);
            if (before < KickContact / KickSeconds && (kickLeft <= 0 || KickProgress >= KickContact / KickSeconds))
                LandKick();
        }
        if (stagger > 0) { stagger = Math.Max(0, stagger - dt); return; }
        biteWait = Math.Max(0, biteWait - dt);

        switch (Stage) {
            case CaveDenStage.Approach:
                float distance = Mouth - PlayerAt;
                if (distance > CaveLayout.GrowlDistance) { warning = 0; break; }
                if ((warning -= dt) <= 0) { world.Play("wolf_growl_distance", At(Mouth)); warning = 3; }
                if (distance <= CaveLayout.ChaseDistance) {
                    Change(CaveDenStage.Chase);
                    world.Play("wolf_growl_approaching", At(Mouth));
                    world.Notify?.Invoke("A wolf is coming. Back away and press Space to kick.");
                }
                break;
            case CaveDenStage.Chase:
                WolfAt = Mathf.MoveToward(WolfAt, PlayerAt + BiteReach, dt * 2.5f);
                if (WolfAt - PlayerAt <= BiteReach + .02f && biteWait <= 0) Change(CaveDenStage.Bite);
                break;
            case CaveDenStage.Bite:
                if (StageAge < BiteSeconds) break;
                if (WolfAt - PlayerAt <= BiteReach + .20f) Hurt();
                if (world.Health < World.TakedownHealth) {
                    FacingInward = false;
                    Change(CaveDenStage.Pull);
                    pullTick = 1;
                    world.Play("tug_scream", WorldPosition);
                    world.Notify?.Invoke("The wolf grabs your leg. You can kick again after a second.");
                } else {
                    Change(CaveDenStage.Chase);
                    biteWait = .72f;
                }
                break;
            case CaveDenStage.Pull:
                Pull(dt, .67f);
                if ((pullTick -= dt) <= 0) { Hurt(); pullTick += 1; }
                if (world.Health <= world.Data.WolfBite || PlayerAt >= Mouth - .48f) Change(CaveDenStage.DragIn);
                break;
            case CaveDenStage.DragIn:
                Pull(dt, 1.70f);
                if (PlayerAt >= Inside) {
                    world.Play("wolf_bite", WorldPosition);
                    Change(CaveDenStage.Feeding);
                }
                break;
            case CaveDenStage.Retreat:
                WolfAt = Mathf.MoveToward(WolfAt, Inside + .55f, dt * 2.18f);
                if (WolfAt >= Inside + .55f) Change(CaveDenStage.Home);
                break;
        }
    }

    private void LandKick() {
        if (WolfAt - PlayerAt > KickReach || Stage is not (CaveDenStage.Chase or CaveDenStage.Bite or CaveDenStage.Pull))
            return;
        Kicks++;
        WolfHealth -= world.Data.WolfHealth / 5;
        world.Play("wolf_hit", At(WolfAt));
        stagger = .40f;
        if (Kicks >= 4) {
            Change(CaveDenStage.Retreat);
            world.Notify?.Invoke("The wolf retreats into its den.");
        } else if (Stage != CaveDenStage.Pull) {
            WolfAt = Math.Min(Mouth, WolfAt + .22f);
            Change(CaveDenStage.Chase);
        } else pullTick = Math.Max(.5f, pullTick);
    }

    private void Hurt() {
        world.Me.Health = Math.Max(1, world.Health - world.Data.WolfBite);
        world.Play("wolf_bite", WorldPosition);
    }

    private void Pull(float dt, float speed) {
        PutPlayer(Math.Min(Inside, PlayerAt + dt * speed));
        WolfAt = PlayerAt + BiteReach;
    }

    private void PutPlayer(float place) { PlayerAt = place; world.Player = WorldPosition; }
    private void Change(CaveDenStage stage) { Stage = stage; StageAge = 0; }
    private Vector2 At(float z) {
        var across = new Vector2(Inward.Y, -Inward.X);
        return den.Mouth + Inward * (z - Mouth) + across * (CaveDenPath.Center(z) - CaveDenPath.Center(Mouth));
    }
}
