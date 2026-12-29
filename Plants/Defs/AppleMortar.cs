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

// Apple Mortar - PvZ2 premium plant, checked against https://plantsvszombies.wiki.gg/wiki/Apple_Mortar and PLANTPROPERTIES.json /
// PROJECTILETYPES.json (AppleMortarDefault) + the ripped PAMs (APPLEMORTAR, T_APPLEMORTAR_PROJECTILE, T_APPLEMORTAR_EXPLOSION).
//
// Wiki vs code:
//  * 250 sun, recharge 8 s, 300 toughness                                   -> same (Cost 250, PacketCooldown 8, Hitpoints 300).
//  * "Lobs apple cores in three lanes every 1.75 to 2 seconds, similar to Threepeater" (data: CooldownTimeMin 1.75 / Max 2,
//    InitialMinCooldownTime 1)                                              -> DONE: when a zombie is in front of her in her own lane or the
//    lane above or below she plays her attack clip (47 frames at 30 fps = 1.57 s) and on its marker (use_action at +24) lobs one apple
//    core into each of those three lanes that has a zombie in front of her, at the nearest one; the next volley is ready 1.75 - 2 s after
//    the previous one started; the first one 1 s after planting.
//  * "30 damage per core, 0.75 s stun" (data: BaseDamage 30, StunDuration 0.75) -> the core flies for ProjectileTimeOfFlight 1.2 s (120
//    game ticks) in an arc to its zombie, following it as it walks, and on landing does 30 damage to that one zombie and stuns it for
//    0.75 s with the game's butter immobiliser (Zombie.ApplyButter, as Stunion / Tumbleweed). The international wiki gives a single target
//    (only the Chinese version hits "all zombies on the tile"), so no splash. Its explosion (T_APPLEMORTAR_EXPLOSION) plays at the
//    zombie's feet (data: ImpactShowsAtZombieFeet), with the code-driven impact sound (Play_Plant_AppleMortar_Impact, first variant).
//  * "Jester and Parasol Zombies deflect its projectiles", "an apple core grounds a flying Dodo Rider" -> not in Replanted.
//
// Not ported: Plant Food (large apples at every zombie, stunning), the Arma-mint boost (+120 damage, 1.5 s stun), level-ups, Mastery, the
// "homing" archetype's re-aiming of a core already in the air at a different zombie (a core follows its own zombie, or lands where it died),
// the three apple-core art variants (only the first, the plain core, is used), the data's launch height (500) is a GUESS in board pixels
// (280 above the straight line).
//
// Plant Food (planting it on itself): wiki: big apples at every zombie, 50 damage to the tile and 0.5 s stun. Built as
// said (at most 20 apples).
[RegisterTypeInIl2Cpp]
public class AppleMortarDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public AppleMortarDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (three-lane trigger, aimed lobs), like Sling Pea.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Apple Mortar", false);
        SetDescription("Apple Mortar lobs apple cores at the first zombie in her lane and in the lanes above and below her. Each core hits for a little damage and knocks the zombie dizzy for a moment.", false);
        SetTooltip("Lobs an apple core into each of 3 lanes every 2 seconds: 30 damage and a short stun.", false);

        // PvZ2 AppleMortarDefault: Cost 250, Hitpoints 300, PacketCooldown 8. PacketCooldown 8 -> m_refreshTime 800 (~100 ticks/sec).
        m_seedCost = 250;
        m_versusCost = 250;
        m_health = 300;

        m_refreshTime = 800;
        m_versusBaseRefreshTime = 800;
        m_versusSuddenDeathRefreshTime = 200;

        // PvZ2 family: Arma-mint.
        m_mintFamily = MintFamily.ArmaMint;

        SetSeedPacketImage(CompleteCollectionMod.AppleMortarBundleId, "assets/plantrip/applemortar/spr_seedpacket_applemortar.png");
        SetPreviewImage(CompleteCollectionMod.AppleMortarBundleId, "assets/plantrip/applemortar/spr_seedpacket_applemortar.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "AppleMortar_Default",
            AssetBundleId = CompleteCollectionMod.AppleMortarBundleId,
            SkinPrefabId = "assets/plantrip/applemortar/models/default/plant/applemortar.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The launch sounds are PlaySound Animation Events baked into the "attack" clip from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<AppleMortarBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class AppleMortarBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2: a volley every 1.75 - 2 s (~100 ticks a second); the first one is ready 1 s after planting.
    private const int CooldownMinTicks = 175;
    private const int CooldownMaxTicks = 200;
    private const int InitialTicks = 100;
    private const int CheckInterval = 5;

    // The lanes she shoots at: her own and one either side.
    private const int LaneSpread = 1;

    // Zombies queued beyond the right edge (not on the lawn yet) are not targets.
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 40f;

    // Where the cores leave, as a fraction of the plant's rect (the mouth of the mortar, top middle).
    private const float MuzzleX = 0.5f;
    private const float MuzzleY = 0.1f;

    private int cooldownTicks = InitialTicks;
    private int checkTick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public AppleMortarBehaviorController(IntPtr pointer) : base(pointer)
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

        if (!AnyTarget())
        {
            return;
        }

        cooldownTicks = UnityEngine.Random.Range(CooldownMinTicks, CooldownMaxTicks + 1);
        PlayAnimation("attack");
    }

    // ExecuteAttack event on the clip's use_action frame: one core for each lane that has a zombie to hit.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (Board == null)
        {
            return;
        }

        var rect = Plant.GetPlantRect();
        float startX = rect.x + rect.width * MuzzleX;
        float startY = rect.y + rect.height * MuzzleY;

        int rows = Board.GetNumRows();
        for (int lane = Plant.mRow - LaneSpread; lane <= Plant.mRow + LaneSpread; lane++)
        {
            if (lane < 0 || lane >= rows)
            {
                continue;
            }

            var target = NearestInLane(lane);
            if (target == null)
            {
                continue;
            }

            var projectile = SpawnProjectile(AppleMortarProjectileDefinition.AppleMortarProjectileType);
            AimedFlight.SetTarget(Board, projectile, target);

            // Flight driven by the projectile's controller (see Sling Pea): no native collision, no native motion.
            projectile.mDamageRangeFlags = (DamageRangeFlags)0;
            projectile.mMotionType = ProjectileMotion.Straight;
            projectile.mVelX = 0f;
            projectile.mVelY = 0f;
            projectile.mVelZ = 0f;
            projectile.mAccZ = 0f;
            projectile.mPosX = startX;
            projectile.mPosY = startY;
        }
    }

    private bool AnyTarget()
    {
        int rows = Board.GetNumRows();
        for (int lane = Plant.mRow - LaneSpread; lane <= Plant.mRow + LaneSpread; lane++)
        {
            if (lane >= 0 && lane < rows && NearestInLane(lane) != null)
            {
                return true;
            }
        }

        return false;
    }

    // The nearest living ground zombie in front of the plant in a lane, on the lawn.
    private Zombie NearestInLane(int lane)
    {
        float plantX = Plant.GetPlantRect().x + Plant.GetPlantRect().width / 2f;
        Zombie nearest = null;
        float nearestX = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie.mRow != lane
                || zombie.IsDeadOrDying()
                || zombie.mMindControlled
                || zombie.mZombieType == ZombieType.Gravestone
                || !zombie.EffectedByDamage(DamageRangeFlags.Ground)
                || zombie.mPosX < plantX - 40f
                || zombie.mPosX > Board.GridToPixelX(LastColumnIndex, zombie.mRow) + 80f + RightEdgeSlack)
            {
                continue;
            }

            if (zombie.mPosX < nearestX)
            {
                nearestX = zombie.mPosX;
                nearest = zombie;
            }
        }

        return nearest;
    }

    public override void Reset()
    {
        base.Reset();

        cooldownTicks = InitialTicks;
        checkTick = 0;
        skinApplied = false;
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class AppleMortarProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType AppleMortarProjectileType;

    // PvZ2 AppleMortarDefault: BaseDamage 30. StunDuration 0.75 s (the plant's action) at ~100 ticks a second.
    public const int StunTicks = 75;

    // Instantiated per impact by AppleMortarProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public AppleMortarProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        AppleMortarProjectileType = m_projectileType;

        m_damage = 30;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        // Impact sound (not in the PAM): Play_Plant_AppleMortar_Impact, first variant.
        SetHitSfx(CompleteCollectionMod.AppleMortarBundleId, "assets/plantrip/applemortar/sounds/802875132.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.AppleMortarBundleId,
            "assets/plantrip/applemortar/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "AppleMortarProjectile_Default",
            AssetBundleId = CompleteCollectionMod.AppleMortarBundleId,
            SkinPrefabId = "assets/plantrip/applemortar/models/default/projectile/projectile.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<AppleMortarProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class AppleMortarProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // PvZ2 ProjectileTimeOfFlight 1.2 s = 120 game ticks.
    private const int FlightTicks = 120;

    // Height of the lob's apex above the straight line to the target, in board pixels (data ProjectileLobHeight 500: GUESS for the unit).
    private const float ArcHeight = 280f;

    // Where on the zombie it lands: a fraction of the way down its rect.
    private const float AimHeight = 0.5f;

    private const float HitSeconds = 1.4f;

    private bool started;
    private float startX;
    private float startY;
    private float aimX;
    private float aimY;
    private float lastX;
    private float lastY;
    private bool haveAim;
    private int raisedRow = -1;

    #endregion

    #region Constructors

    public AppleMortarProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The whole flight, one game tick at a time (returning false skips the native motion).
    public override bool PreUpdateNormalMotion()
    {
        var projectile = Projectile;
        if (projectile.mDead)
        {
            return false;
        }

        if (!started)
        {
            started = true;
            startX = projectile.mPosX;
            startY = projectile.mPosY;
            lastX = startX;
            lastY = startY;
        }

        var target = AimedFlight.Target(Board, projectile);
        if (target != null)
        {
            AimedFlight.AimPoint(target, AimHeight, out aimX, out aimY);
            haveAim = true;
        }
        else if (!haveAim)
        {
            // Nothing was ever aimed at: drop it.
            projectile.Die();
            return false;
        }

        // The core is spawned in its plant's row and flies to a zombie of the lane above or below: draw it in front of that row's zombies.
        int aimRow = target != null ? target.mRow : projectile.mRow;
        if (aimRow != raisedRow && AimedFlight.RaiseToRow(projectile, aimRow))
        {
            raisedRow = aimRow;
        }

        float t = (float)projectile.mProjectileAge / FlightTicks;
        AimedFlight.Place(projectile, startX, startY, aimX, aimY, t, ArcHeight);

        // RotateToMatchVelocity (data): the core turns to the way it is going.
        AimedFlight.Face(projectile, projectile.mPosX - lastX, projectile.mPosY - lastY);
        lastX = projectile.mPosX;
        lastY = projectile.mPosY;

        if (t >= 1f)
        {
            Land(target);
        }

        return false;
    }

    // Lands on the zombie (or on the spot where it was): 30 damage and a 0.75 s stun, then the explosion at its feet.
    private void Land(Zombie target)
    {
        var customDef = ProjectileDefinition.TryCast<AppleMortarProjectileDefinition>();

        if (target != null && !target.IsDeadOrDying())
        {
            DamageZombie(target);
            ZombieStun.Apply(target, AppleMortarProjectileDefinition.StunTicks);
        }

        SpawnHitEffect(customDef, target);
        Projectile.Die();
    }

    private void SpawnHitEffect(AppleMortarProjectileDefinition customDef, Zombie target)
    {
        if (customDef?.HitEffectPrefab == null)
        {
            return;
        }

        if (target != null && target.mController != null)
        {
            // ImpactShowsAtZombieFeet: the zombie's own origin is its feet.
            ZombieClipEffect.SpawnHit(target, customDef.HitEffectPrefab, HitSeconds, "animation");
            return;
        }

        var obj = Projectile.mController?.gameObject;
        if (obj != null)
        {
            ZombieClipEffect.SpawnAtWorld(customDef.HitEffectPrefab, obj.transform.position, HitSeconds, "animation");
        }
    }

    public override void Reset()
    {
        base.Reset();

        started = false;
        haveAim = false;
        raisedRow = -1;
    }

    #endregion
}
