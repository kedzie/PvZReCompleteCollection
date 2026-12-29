using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Projectile;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Projectiles;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Corn-fetti Popper - PvZ2 plant (Arma-mint family; code name "cornfetti"), checked against
// https://plantsvszombies.wiki.gg/wiki/Corn-fetti_Popper and PLANTPROPERTIES.json (cornfetti) + the ripped PAM.
//
// Wiki (level 1) vs code:
//  * 175 sun, recharge 10 s, toughness 225, damage 50, a shot every 2.75-3 s                    -> same.
//  * The cob pierces zombies, not grid items                                                    -> DONE: the game's own collision is off and
//    the cob hits each zombie of its lane once as it passes.
//  * Knockback chance 40 % for zombies within 2 tiles in front (distance 64 px from the data)   -> DONE; machines, bosses and the like stay put.
//
// Not ported: Plant Food (3 lanes), the Arma-mint boost, level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: a huge blast in 3 lanes that damages and pushes back (no number). Built:
// 500 (guess) and one tile back.
[RegisterTypeInIl2Cpp]
public class CornfettiPopperDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public CornfettiPopperDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;
        m_notOnRoof = true;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Corn-fetti Popper", false);
        SetDescription("Corn-fetti Popper fires cobs of confetti that go right through zombies, and knock back the ones standing close.", false);
        SetTooltip("Piercing cobs, 50 damage. Zombies close to it are sometimes knocked back.", false);

        // Wiki: 175 sun, toughness 225, recharge 10 s, a shot every 2.75-3 s.
        m_seedCost = 175;
        m_versusCost = 175;
        m_health = 225;

        m_refreshTime = 1000;
        m_versusBaseRefreshTime = 1000;
        m_versusSuddenDeathRefreshTime = 250;

        m_launchRate = 290;

        m_mintFamily = MintFamily.ArmaMint;

        SetSeedPacketImage(CompleteCollectionMod.CornfettiPopperBundleId, "assets/plantrip/cornfettipopper/spr_seedpacket_cornfettipopper.png");
        SetPreviewImage(CompleteCollectionMod.CornfettiPopperBundleId, "assets/plantrip/cornfettipopper/spr_seedpacket_cornfettipopper.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "CornfettiPopper_Default",
            AssetBundleId = CompleteCollectionMod.CornfettiPopperBundleId,
            SkinPrefabId = "assets/plantrip/cornfettipopper/models/default/plant/cornfettipopper.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<CornfettiPopperBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loop), attack (a use_action marker at frame 13 = the burst leaves; exits into idle).
[RegisterTypeInIl2Cpp]
public class CornfettiPopperBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Measured 2026-12-23: the barrel is about 26 board px above the ground; the cob's art is centred 21 px above its spawn point.
    private const float MuzzleHeightOffset = 61f;
    private const float ShotSpeed = 3.3f;

    #endregion

    #region Constructors

    public CornfettiPopperBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (FindTarget() == null)
        {
            return;
        }

        PlayAnimation("attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (FindTarget() == null)
        {
            return;
        }

        var projectile = SpawnProjectile(CornfettiProjectileDefinition.CornfettiProjectileType);
        projectile.mPosY += MuzzleHeightOffset;
        projectile.mVelX = ShotSpeed;

        // The cob goes through zombies: no native collision, its own controller hits them.
        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
    }

    // Nearest living zombie ahead of the plant in its lane.
    private Zombie FindTarget()
    {
        if (Board?.m_zombies?.m_list == null)
        {
            return null;
        }

        return ZombieSnapshot.Items(Board)
            .Where(z => z.mItem != null
                        && !z.mItem.IsDeadOrDying()
                        && (z.mItem.mRow == Plant.mRow || z.mItem.mZombieType == ZombieType.Boss)
                        && z.mItem.EffectedByDamage(DamageRangeFlags.Ground)
                        && z.mItem.mPosX > Plant.mX)
            .OrderBy(z => z.mItem.mPosX)
            .Select(z => z.mItem)
            .FirstOrDefault();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class CornfettiProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType CornfettiProjectileType;

    // Instantiated per impact by CornfettiProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public CornfettiProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        CornfettiProjectileType = m_projectileType;

        m_damage = 50;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);

        // PvZ2's ImpactSoundEvent (Play_Plant_Peapod_Impact_Nitro, from the game's always-loaded bank).
        SetHitSfx(CompleteCollectionMod.CornfettiPopperBundleId, "assets/plantrip/cornfettipopper/sounds/184881107.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.CornfettiPopperBundleId,
            "assets/plantrip/cornfettipopper/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "CornfettiProjectile_Default",
            AssetBundleId = CompleteCollectionMod.CornfettiPopperBundleId,
            SkinPrefabId = "assets/plantrip/cornfettipopper/models/default/projectile/projectile.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<CornfettiProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class CornfettiProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // Wiki: 40 % within 2 tiles (80 px a tile); KnockbackDistance 64 from the data.
    private const float KnockbackChance = 0.4f;
    private const float KnockbackRange = 160f;
    private const float KnockbackDistance = 64f;

    // Where the burst left the popper.
    private float startX = -1f;

    // Zombies this cob has already gone through.
    private readonly HashSet<int> struck = new();

    // The cob's head, ahead of the spawn point, and how close a zombie has to be to it.
    private const float HeadOffset = 30f;
    private const float HeadHalfWidth = 15f;

    #endregion

    #region Constructors

    public CornfettiProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override bool PreUpdateNormalMotion()
    {
        if (startX < 0f)
        {
            startX = Projectile.mPosX;
        }

        Sweep();

        return base.PreUpdateNormalMotion();
    }

    private void Sweep()
    {
        float x = Projectile.mPosX + HeadOffset;
        int row = Projectile.mRow;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || (entry.Row != row && entry.Zombie.mZombieType != ZombieType.Boss)
                || entry.Left > x + HeadHalfWidth
                || entry.Right < x - HeadHalfWidth
                || entry.Zombie.IsDeadOrDying()
                || !struck.Add((int)Board.ZombieGetID(entry.Zombie)))
            {
                continue;
            }

            Hit(entry.Zombie, entry.Left);
        }
    }

    private void Hit(Zombie zombie, float left)
    {
        var customDef = ProjectileDefinition.TryCast<CornfettiProjectileDefinition>();

        DamageZombie(zombie);

        if (customDef?.m_hitSfx != null)
        {
            PlayAudio(customDef.m_hitSfx);
        }

        // Only a zombie close to the plant is pushed, and only some of the time; machines and the like stay put.
        if (!zombie.IsDeadOrDying()
            && left - startX < KnockbackRange
            && ZombieLaneLure.CanBeMoved(zombie)
            && UnityEngine.Random.value < KnockbackChance)
        {
            zombie.mPosX += KnockbackDistance;
        }

        if (customDef?.HitEffectPrefab != null && zombie.mController != null)
        {
            ZombieClipEffect.SpawnHit(zombie, customDef.HitEffectPrefab, 1f);
        }
    }

    public override void Reset()
    {
        base.Reset();

        startX = -1f;
        struck.Clear();
    }

    #endregion
}
