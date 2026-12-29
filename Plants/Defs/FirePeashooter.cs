using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Plant Food (planting it on itself): wiki: about 3 s of fire that hits zombies in front eight times, 225 each. Built
// as said, down the whole lane ahead; melts ice and lights Scorchoak / Tumbleweed. The flames are Snapdragon's art.
[RegisterTypeInIl2Cpp]
public class FirePeashooterDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public FirePeashooterDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;

        // Shoots or rolls straight along the lane, which the roof's slope stops: not for a roof level's conveyor belt (see m_notOnRoof).
        m_notOnRoof = true;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Fire Peashooter", false);
        SetDescription("Fire Peashooters are immune to frost and shoot flaming peas down the lane.", false);
        SetTooltip("Fire Peashooters are immune to frost and shoot flaming peas down the lane.", false);

        // Cost/hitpoints/recharge tier pulled directly from the real
        // FirePeashooterDefault@PlantProperties entry (Cost 175, PacketCooldown 5 -
        // same tier as Bloomerang/Bonkchoy, which both use 500/500/125 below).
        m_seedCost = 175;
        m_versusCost = 175;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        // Real game's basic-attack cooldown is 1.35-1.5s; Bloomerang's real 2.85-3s
        // maps to m_launchRate 300, i.e. ~100 ticks/sec, so ~140 here.
        m_launchRate = 140;

        SetSeedPacketImage(CompleteCollectionMod.FirepeashooterBundleId, "assets/plantrip/firepeashooter/spr_seedpacket_firepeashooter.png");
        SetPreviewImage(CompleteCollectionMod.FirepeashooterBundleId, "assets/plantrip/firepeashooter/spr_seedpacket_firepeashooter.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "FirePeashooter_Default",
            AssetBundleId = CompleteCollectionMod.FirepeashooterBundleId,
            SkinPrefabId = "assets/plantrip/firepeashooter/models/default/plant/firepeashooter.prefab",
            // 1.35 was copied from Bloomerang's own tuned value without
            // justification - our compositor's FirePeashooter crop runs
            // noticeably bigger than Bloomerang's (partly the flame overlay
            // inflating the bbox), so it visibly oversized the plant. Testing 1.0.
            ScaleOverride = new Vector3(1.0f, 1.0f, 1)
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<FirePeashooterBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class FirePeashooterBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Throttles the passing-pea scan in PostPlantUpdate - iterating Board's native
    // projectile list and calling the native ConvertToFireball every single frame,
    // for every FirePeashooter on the board, was causing visible stutter (each
    // element access and each call crosses the IL2CPP interop boundary, which is
    // expensive regardless of managed-side allocations). A pea takes many frames to
    // cross one tile, so checking a few times a second instead of 60x/sec is still
    // plenty responsive.
    private int postUpdateTick;

    // SpawnProjectile() spawns strictly at (Plant.mX, Plant.mY) with no vertical
    // correction - a real PeashooterPea's mouth-height look comes from an offset
    // baked into vanilla Peashooter's own sprite/prefab, tuned for vanilla's
    // proportions, not this ripped PvZ2 sprite's. Bloomerang doesn't hit this
    // (checked its full source - it spawns the exact same way, no position
    // tweaking at all) because its own custom projectile skin controls its own
    // visual offset independently of Plant.mY. Since FirePeashooter fires a real
    // native PeashooterPea (not a custom projectile definition), we don't get a
    // prefab offset to tune - this constant is the one lever available, a
    // one-time nudge applied right after spawn. Start here and adjust sign/
    // magnitude by eye in-game.
    private const float MouthHeightOffset = 23f;

    #endregion

    #region Constructors

    public FirePeashooterBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // Starts the attack animation when a zombie is in the lane; the pea itself leaves the mouth on the
    // clip's own launch frame (the PAM's use_action, baked as an "ExecuteAttack" Animation Event by
    // PvZRipTools, see OnAnimationAttackEvent). Spawning here, at the START of the clip, was fine while
    // the clip ran at 12 fps (it restarted on every shot, so the mouth opened right as the NEXT pea
    // appeared); at the real 30 fps the pea would appear ~0.5 s before the mouth fires.
    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (FindTarget() == null)
        {
            return;
        }

        PlayAnimation("attack");
    }

    // Frame 16 of the 31-frame "attack" clip (use_action in the PAM). Needs the pvzfirepeashooterbundle
    // that has the ExecuteAttack event baked in - with an older bundle no pea is ever fired.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        var m_currentTarget = FindTarget();
        if (m_currentTarget == null)
        {
            return;
        }

        // Spawn a real vanilla PeashooterPea, then flip it to PeashooterFireball via
        // the game's own Torchwood-conversion method - gives the authentic classic
        // fireball behavior/damage/visuals without a custom projectile definition.
        // ConvertToFireball(aGridX) no-ops if aGridX == mHitTorchwoodGridX (the
        // "already converted by this exact torchwood cell" guard) - and
        // ProjectileInitialize sets a fresh projectile's mHitTorchwoodGridX to -1 as
        // its sentinel default, so passing -1 here matched immediately and silently
        // skipped conversion every time. Real Torchwood passes its own grid column,
        // which is never -1, so it always converts; use Plant.mPlantCol here too.
        var projectile = SpawnProjectile(ProjectileType.PeashooterPea);
        // + not -: this engine's Y increases downward on screen (confirmed
        // in-game - the original -= moved it up, the opposite of intended).
        projectile.mPosY += MouthHeightOffset;
        projectile.mTargetZombieID = m_currentTarget.mRelatedZombieID;
        // The real Plant.Fire() always sets this right after spawning (via
        // Plant.GetDamageRangeFlags()) - native CheckForCollision() checks
        // Zombie.EffectedByDamage(mDamageRangeFlags) before ever calling DoImpact,
        // and PvZReCoreLib's generic SpawnProjectile() leaves it unset (defaults to
        // none), so the pea flies through every zombie without ever damaging one.
        // Bloomerang never hits this because its custom PreDoImpact bypasses native
        // collision entirely and checks EffectedByDamage(DamageRangeFlags.Ground)
        // itself before calling DamageZombie() directly.
        projectile.mDamageRangeFlags = DamageRangeFlags.Ground;
        projectile.ConvertToFireball(Plant.mPlantCol);
    }

    // First living zombie ahead of the plant in its lane (or any Boss), same filter the plant always used.
    private Zombie FindTarget()
    {
        // One pass over the shared zombie list, the cheap tests first, stopping at the first match.
        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie != null
                && zombie.mPosX > Plant.mX
                && (zombie.mRow == Plant.mRow || zombie.mZombieType == ZombieType.Boss)
                && !zombie.IsDeadOrDying()
                && zombie.EffectedByDamage(DamageRangeFlags.Ground))
            {
                return zombie;
            }
        }

        return null;
    }

    // Dr. Zomboss' rolling ice ball is not a projectile: the boss Zombie itself holds it
    // (mBossFireball reanimation, mFireballRow, and mIsFireBall = false for the ice variant).
    // Jalapeno's BurnRow melts it through the boss' own BossDestroyIceballInRow, which no-ops
    // unless the ball is actually in that row - so the plant's heat does the same for its own
    // and the two neighbouring rows. One native GetBossZombie() lookup every 10 ticks is cheap,
    // unlike the per-plant projectile scan disabled below.
    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        postUpdateTick++;
        if (postUpdateTick % 10 != 0)
        {
            return;
        }

        var boss = Board.GetBossZombie();
        if (boss == null || boss.mBossFireball == null || boss.mIsFireBall)
        {
            return;
        }

        if (Math.Abs(boss.mFireballRow - Plant.mRow) <= 1)
        {
            boss.BossDestroyIceballInRow(boss.mFireballRow);
        }
    }

    // Disabled for now - even throttled to ~6x/sec, scanning Board.m_projectiles
    // per FirePeashooter every tick still noticeably slowed down as more were
    // planted (each element access and each ConvertToFireball call crosses the
    // IL2CPP interop boundary, which real native Torchwood code never pays).
    // Re-enable once we've looked at how the real engine does this more cheaply.
    // public override void PostPlantUpdate()
    // {
    //     base.PostPlantUpdate();
    //
    //     postUpdateTick++;
    //     if (postUpdateTick % 10 != 0)
    //     {
    //         return;
    //     }
    //
    //     foreach (var p in Board.m_projectiles.m_list)
    //     {
    //         var proj = p.mItem;
    //         if (proj == null || proj.mRow != Plant.mRow) continue;
    //         if (proj.mProjectileType != ProjectileType.PeashooterPea) continue;
    //         if (Mathf.Abs(proj.mPosX - Plant.mX) > Plant.mWidth / 2f) continue;
    //
    //         proj.ConvertToFireball(Plant.mPlantCol);
    //     }
    // }

    #endregion
}
