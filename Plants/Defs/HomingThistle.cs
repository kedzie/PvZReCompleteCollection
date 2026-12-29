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

// Homing Thistle - PvZ2 premium plant, checked against https://plantsvszombies.wiki.gg/wiki/Homing_Thistle and PLANTPROPERTIES.json /
// PROJECTILETYPES.json (HomingThistleDefault, HomingThistleLeaf).
//
// Wiki vs code:
//  * 250 sun, recharge 15 s, 300 toughness, 40 damage                       -> same (data: Cost 250, PacketCooldown 15,
//    Hitpoints 300, BaseDamage 40). The wiki's Chinese-version figures (7.5 s recharge, 60 damage) are not used.
//  * "Shoots spikes (every 1.7 - 2 seconds) that home in on the zombie nearest to the Player's House; like Cattail, his attack is
//    triggered by a zombie appearing in any lane"                           -> DONE: whenever a living zombie is on the lawn (any
//    lane, ground or air) and the plant is ready, he plays his attack clip and the spike leaves on its marker (use_action at
//    +19) towards the zombie with the smallest X (nearest the house). The data's Actions: CooldownTimeMin 1.7 / Max 2, TriggerType
//    "board". The attack clip is 56 frames at 30 fps = 1.87 s, so the real interval is 1.87 - 2.0 s (the next attack may not start
//    before the clip has played out).
//  * The spike HOMES: it flies at 416 px/s (data InitialVelocity 333 in PvZ2's 64-unit tile = 5.2 tiles/s, kept as 5.2 x 80 px)
//    straight at its target's body and follows it as it walks; if the target dies on the way it picks the zombie nearest the house at
//    that moment, and if there is none it flies on to where the target was and is gone (the wiki: "he still shoots randomly after
//    defeating a zombie" - there is no randomness here). It flies over everything: only its target is hit (the data's
//    collision flags would let it hit any zombie on its path, but a homing shot aimed at one zombie is what the wiki describes).
//  * Impact: the spike's hit effect plays on the zombie; the hit sound is code-driven (SetHitSfx, the first of the two
//    Play_Plant_Thistle_Impact variants - no random pick in code).
//
// Not ported: Plant Food (the 240-damage needle barrage), the Spear-mint boost, level-ups (the wiki's damage / recharge tiers),
// Mastery, costumes. The spike's two other art variants (animation2 / animation3 = the upgraded flame spikes) are in the bundle but
// unused. The projectile art is drawn centred on the shot and rotated towards its flight direction by code (mRotation).
//
// Plant Food (planting it on itself): wiki: needles of 240 at zombies anywhere; the Chinese version at least 10. Built:
// 10 needles over 2 s (PvZ2 data) at random zombies; obstacles and the spiral with an empty lawn are not ported.
[RegisterTypeInIl2Cpp]
public class HomingThistleDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public HomingThistleDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (any-lane trigger, aimed spike), like Nightshade.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Homing Thistle", false);
        SetDescription("Homing Thistle fires thorny spikes that home in on the zombie closest to your house - in any lane, from anywhere on the lawn.", false);
        SetTooltip("Fires a seeking spike (40 damage) at the zombie nearest your house, in any lane.", false);

        // PvZ2 HomingThistleDefault: Cost 250, Hitpoints 300, PacketCooldown 15 -> m_refreshTime 1500 (~100 ticks/sec).
        m_seedCost = 250;
        m_versusCost = 250;
        m_health = 300;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        // PvZ2 family: Spear-mint.
        m_mintFamily = MintFamily.SpearMint;

        SetSeedPacketImage(CompleteCollectionMod.HomingThistleBundleId, "assets/plantrip/homingthistle/spr_seedpacket_homingthistle.png");
        SetPreviewImage(CompleteCollectionMod.HomingThistleBundleId, "assets/plantrip/homingthistle/spr_seedpacket_homingthistle.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "HomingThistle_Default",
            AssetBundleId = CompleteCollectionMod.HomingThistleBundleId,
            SkinPrefabId = "assets/plantrip/homingthistle/models/default/plant/homingthistle.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The attack sounds are PlaySound Animation Events baked into the "attack" clip from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<HomingThistleBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class HomingThistleBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // The "attack" clip is 56 frames at 30 fps = 187 ticks (~100 a second); PvZ2 waits 1.7 - 2 s between shots, so the next attack
    // starts after the clip has played out, plus up to 13 random ticks (to 2.0 s).
    private const int AttackClipTicks = 187;
    private const int RandomExtraTicks = 13;
    private const int CheckInterval = 5;

    // Where the spike leaves, as a fraction of the plant's rect (the head, on the right of the plant).
    private const float MuzzleX = 0.75f;
    private const float MuzzleY = 0.2f;

    private int cooldownTicks;
    private int checkTick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public HomingThistleBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (cooldownTicks > 0)
        {
            cooldownTicks--;
            return;
        }

        if (!skinApplied)
        {
            if (!IsSkinApplied)
            {
                return;
            }

            skinApplied = true;
        }

        if (++checkTick % CheckInterval != 0 || Board == null)
        {
            return;
        }

        if (AimedFlight.ClosestToHouse(Board, 1, false).Count == 0)
        {
            return;
        }

        cooldownTicks = AttackClipTicks + UnityEngine.Random.Range(0, RandomExtraTicks + 1);
        PlayAnimation("attack");
    }

    // ExecuteAttack event on the clip's use_action frame: the spike leaves for the zombie nearest the house.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (Board == null)
        {
            return;
        }

        var targets = AimedFlight.ClosestToHouse(Board, 1, false);
        if (targets.Count == 0)
        {
            return;
        }

        var rect = Plant.GetPlantRect();
        var projectile = SpawnProjectile(HomingThistleProjectileDefinition.ThistleProjectileType);
        AimedFlight.SetTarget(Board, projectile, targets[0]);

        // The flight is driven by the projectile's controller; the native collision is off (CheckForCollision ignores every
        // zombie while the damage range is empty) and so is the native motion (zero velocity, and the controller skips it).
        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
        projectile.mMotionType = ProjectileMotion.Straight;
        projectile.mVelX = 0f;
        projectile.mVelY = 0f;
        projectile.mVelZ = 0f;
        projectile.mAccZ = 0f;
        projectile.mPosX = rect.x + rect.width * MuzzleX;
        projectile.mPosY = rect.y + rect.height * MuzzleY;
    }

    public override void Reset()
    {
        base.Reset();

        cooldownTicks = 0;
        checkTick = 0;
        skinApplied = false;
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class HomingThistleProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType ThistleProjectileType;

    // Instantiated per impact by HomingThistleProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public HomingThistleProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        ThistleProjectileType = m_projectileType;

        // PvZ2 HomingThistleDefault: BaseDamage 40.
        m_damage = 40;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        // Impact sound (not in the PAM): Play_Plant_Thistle_Impact, first of its two variants.
        SetHitSfx(CompleteCollectionMod.HomingThistleBundleId, "assets/plantrip/homingthistle/sounds/376237273.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.HomingThistleBundleId,
            "assets/plantrip/homingthistle/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "HomingThistleProjectile_Default",
            AssetBundleId = CompleteCollectionMod.HomingThistleBundleId,
            SkinPrefabId = "assets/plantrip/homingthistle/models/default/projectile/projectile.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<HomingThistleProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class HomingThistleProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // 333 PvZ2 px/s (64-unit tile) = 5.2 tiles/s = 416 board px/s = 4.16 px per game tick (~100 a second).
    private const float SpeedPerTick = 4.16f;

    // Within this many px of the aim point (the body of the target) the spike has hit.
    private const float HitDistance = 12f;

    // PvZ2: Lifetime 5 s.
    private const int MaxAgeTicks = 500;

    // Where on the zombie it aims: a fraction of the way down its rect (the upper body).
    private const float AimHeight = 0.4f;

    private const string HitClip = "animation";
    private const float HitSeconds = 0.7f;

    private float aimX;
    private float aimY;
    private bool haveAim;
    private int raisedRow = -1;

    #endregion

    #region Constructors

    public HomingThistleProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The whole flight: every game tick the spike moves 4.16 px towards its target's current body and turns to face the way it
    // goes. Returning false skips the native motion.
    public override bool PreUpdateNormalMotion()
    {
        var projectile = Projectile;
        if (projectile.mDead)
        {
            return false;
        }

        if (projectile.mProjectileAge > MaxAgeTicks)
        {
            projectile.Die();
            return false;
        }

        var target = AimedFlight.Target(Board, projectile);
        if (target == null)
        {
            // The target is gone: the next zombie nearest the house takes over.
            var next = AimedFlight.ClosestToHouse(Board, 1, false);
            if (next.Count > 0)
            {
                target = next[0];
                AimedFlight.SetTarget(Board, projectile, target);
            }
        }

        if (target != null)
        {
            AimedFlight.AimPoint(target, AimHeight, out aimX, out aimY);
            haveAim = true;

            if (target.mRow != raisedRow && AimedFlight.RaiseToRow(projectile, target.mRow))
            {
                raisedRow = target.mRow;
            }
        }
        else if (!haveAim)
        {
            projectile.Die();
            return false;
        }

        float dx = aimX - projectile.mPosX;
        float dy = aimY - projectile.mPosY;
        float distance = Mathf.Sqrt(dx * dx + dy * dy);

        if (distance <= SpeedPerTick + HitDistance)
        {
            Impact(target);
            return false;
        }

        projectile.mPosX += dx / distance * SpeedPerTick;
        projectile.mPosY += dy / distance * SpeedPerTick;
        AimedFlight.Face(projectile, dx, dy);
        return false;
    }

    private void Impact(Zombie target)
    {
        if (target != null && !target.IsDeadOrDying())
        {
            DamageZombie(target);

            var customDef = ProjectileDefinition.TryCast<HomingThistleProjectileDefinition>();
            if (customDef?.HitEffectPrefab != null && target.mController != null)
            {
                ZombieClipEffect.Spawn(target, customDef.HitEffectPrefab, HitClip, HitSeconds, null, 1f, null, ZombieClipEffect.TorsoHeight);
            }
        }

        Projectile.Die();
    }

    public override void Reset()
    {
        base.Reset();

        haveAim = false;
        raisedRow = -1;
    }

    #endregion
}
