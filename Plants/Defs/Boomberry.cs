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

// Boomberry - PvZ2 plant (Pirate Seas event plant), checked against https://plantsvszombies.wiki.gg/wiki/Boomberry and PLANTPROPERTIES.json /
// PROJECTILETYPES.json (BoomberryDefault) + the ripped PAMs (BOOMBERRY, BOOMBERRY_PROJECTILE, BOOMBERRY_EXPLOSION).
//
// Wiki vs code:
//  * 225 sun, recharge 12 s (data: 10), toughness 175                       -> Cost 225, PacketCooldown 12 (wiki wins), Hitpoints 175.
//  * "Launches explosive berries at the last zombie in its lane, stunning them for a short time" -> DONE: when a zombie is on the lawn in
//    her lane in front of her she plays her attack clip (100 frames at 30 fps) and on its marker (use_action at +19) lobs one berry at the
//    zombie of her lane that is FARTHEST from the house (the wiki's trivia: 13.1.1 briefly made it the closest, which was a bug). The berry
//    flies a lob of 0.6 s (ProjectileTimeOfFlight, 60 game ticks) following its target, and lands where the zombie is.
//  * "Attack interval 4.6 to 5.3 seconds" (the data's 0.75 - 0.95 s CooldownTime is the Plant Food burst's) -> a berry every 4.6 - 5.3 s
//    (launch rate 460 - 530 ticks, counted from the start of the attack clip), the first one as soon as there is a target.
//  * "Direct damage 90 at level 1, +10 per other Boomberry on the lawn, capped at 80" -> DONE (counted when the berry is thrown).
//  * "Each berry deals splash damage to nearby zombies; the direct hit and the splash both stun for 0.8 s" -> DONE: zombies of the same lane
//    and the lanes above and below within 1 tile (data SplashRadius 1) of the one hit take the splash and the stun. The wiki gives no splash
//    number: GUESS = half of the direct damage (the data's SplashDamage 100 / BaseDamage 200 ratio). Stun = the game's butter immobiliser.
//  * "Mini-berries can wall zombies together" / the data's ChildProjectileType (BoomberrySecondaryProjectile: small berries scattered round
//    the impact, 0.2 s stun, 0.2 tile splash) -> NOT ported (the wiki gives no mechanics for them).
//  * The wiki gives no HP-based or lane exceptions; a flying zombie is not a special case here.
//
// Not ported: Plant Food (a blanket of berries), the Arma-mint boost, level-ups, Mastery, the mini-berries (above). The idle2 fidget and the
// tube pose are not imported. The launch sound is a PlaySound event baked from the PAM; the impact sound (the explosion's
// Play_Plant_BoomBerry_Explosion) is code-driven (SetHitSfx). The muzzle (top middle of the plant) and the lob's apex (220 px above the line) are GUESSES from the art.
//
// Plant Food (planting it on itself): wiki: several projectiles that blanket the target column with explosive berries
// (no numbers). Built: three volleys at the zombies of the farthest zombie's column, each berry doing its normal
// damage, splash and stun.
[RegisterTypeInIl2Cpp]
public class BoomberryDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public BoomberryDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (target = the farthest zombie of the lane, aimed lobs), like Apple Mortar.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Boomberry", false);
        SetDescription("Boomberry lobs explosive berries at the zombie farthest down her lane. Each berry blasts the zombies around it and leaves them dazed for a moment.", false);
        SetTooltip("Lobs an exploding berry at the last zombie in her lane: 90 damage, splash, and a short stun.", false);

        // PvZ2 BoomberryDefault: Cost 225, Hitpoints 175; the wiki's PacketCooldown 12 -> m_refreshTime 1200 (~100 ticks/sec).
        m_seedCost = 225;
        m_versusCost = 225;
        m_health = 175;

        m_refreshTime = 1200;
        m_versusBaseRefreshTime = 1200;
        m_versusSuddenDeathRefreshTime = 300;

        // PvZ2 family: Arma-mint.
        m_mintFamily = MintFamily.ArmaMint;

        SetSeedPacketImage(CompleteCollectionMod.BoomberryBundleId, "assets/plantrip/boomberry/spr_seedpacket_boomberry.png");
        SetPreviewImage(CompleteCollectionMod.BoomberryBundleId, "assets/plantrip/boomberry/spr_seedpacket_boomberry.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Boomberry_Default",
            AssetBundleId = CompleteCollectionMod.BoomberryBundleId,
            SkinPrefabId = "assets/plantrip/boomberry/models/default/plant/boomberry.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The launch sound is a PlaySound Animation Event baked into the "attack" clip from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BoomberryBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class BoomberryBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: a berry every 4.6 - 5.3 s (~100 ticks a second), from the start of the attack clip.
    private const int CooldownMinTicks = 460;
    private const int CooldownMaxTicks = 530;
    private const int CheckInterval = 5;

    // Zombies queued beyond the right edge (not on the lawn yet) are not targets.
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 40f;

    // Where the berry leaves, as a fraction of the plant's rect (the top middle: GUESS).
    private const float MuzzleX = 0.5f;
    private const float MuzzleY = 0.15f;

    // Wiki: +10 damage per other Boomberry on the lawn, capped at +80.
    private const int BonusPerBoomberry = 10;
    private const int BonusCap = 80;

    private int cooldownTicks;
    private int checkTick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public BoomberryBehaviorController(IntPtr pointer) : base(pointer)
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

        if (FarthestInLane() == null)
        {
            return;
        }

        cooldownTicks = UnityEngine.Random.Range(CooldownMinTicks, CooldownMaxTicks + 1);
        PlayAnimation("attack");
    }

    // ExecuteAttack event on the clip's use_action frame (+19): the berry leaves, at the last zombie of the lane as it is NOW.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (Board == null)
        {
            return;
        }

        var target = FarthestInLane();
        if (target == null)
        {
            return;
        }

        var rect = Plant.GetPlantRect();
        float startX = rect.x + rect.width * MuzzleX;
        float startY = rect.y + rect.height * MuzzleY;

        var projectile = SpawnProjectile(BoomberryProjectileDefinition.BerryProjectileType);
        AimedFlight.SetTarget(Board, projectile, target);

        // The damage bonus (+10 per other Boomberry, capped at +80) travels in the berry's own game-saved field mCobTargetRow (a Cob
        // Cannon's field the custom shot never uses).
        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
        projectile.mMotionType = ProjectileMotion.Straight;
        projectile.mVelX = 0f;
        projectile.mVelY = 0f;
        projectile.mVelZ = 0f;
        projectile.mAccZ = 0f;
        projectile.mPosX = startX;
        projectile.mPosY = startY;
        projectile.mCobTargetRow = Math.Min(BonusCap, BonusPerBoomberry * CountOtherBoomberries());
    }

    // The living ground zombie of the plant's lane that is farthest from the house, on the lawn and in front of her.
    private Zombie FarthestInLane()
    {
        float plantX = Plant.GetPlantRect().x + Plant.GetPlantRect().width / 2f;
        Zombie farthest = null;
        float farthestX = float.MinValue;

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie.mRow != Plant.mRow
                || zombie.IsDeadOrDying()
                || zombie.mMindControlled
                || zombie.mZombieType == ZombieType.Gravestone
                || !zombie.EffectedByDamage(DamageRangeFlags.Ground)
                || zombie.mPosX < plantX - 40f
                || zombie.mPosX > Board.GridToPixelX(LastColumnIndex, zombie.mRow) + 80f + RightEdgeSlack)
            {
                continue;
            }

            if (zombie.mPosX > farthestX)
            {
                farthestX = zombie.mPosX;
                farthest = zombie;
            }
        }

        return farthest;
    }

    private int CountOtherBoomberries()
    {
        int count = 0;
        if (Board?.m_plants?.m_list == null)
        {
            return 0;
        }

        foreach (var item in Board.m_plants.m_list)
        {
            var plant = item.mItem;
            if (plant != null && !plant.mDead && plant.mSeedType == BoomberryDefinition.PlantSeedType && plant.Pointer != Plant.Pointer)
            {
                count++;
            }
        }

        return count;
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
public class BoomberryProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType BerryProjectileType;

    // Wiki: direct damage 90 (level 1). The splash is a GUESS (half, as the data's SplashDamage 100 / BaseDamage 200).
    public const int BaseDamage = 90;
    public const int SplashDamage = 45;

    // Wiki: the direct hit and the splash both stun for 0.8 s (~100 ticks a second).
    public const int StunTicks = 80;

    // Data SplashRadius 1 (squared grid squares: 1 tile).
    public const float SplashReach = 80f;

    // Instantiated per impact by BoomberryProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public BoomberryProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        BerryProjectileType = m_projectileType;

        m_damage = BaseDamage;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        // Impact sound: the PAM's explosion plays Play_Plant_BoomBerry_Explosion (first variant 846197592); the data's own impact event
        // (Play_Plant_PepperPult_Impact) resolves to nothing in this plant's bank. Code-driven, as for every projectile hit.
        SetHitSfx(CompleteCollectionMod.BoomberryBundleId, "assets/plantrip/boomberry/sounds/846197592.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.BoomberryBundleId,
            "assets/plantrip/boomberry/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "BoomberryProjectile_Default",
            AssetBundleId = CompleteCollectionMod.BoomberryBundleId,
            SkinPrefabId = "assets/plantrip/boomberry/models/default/projectile/projectile.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BoomberryProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class BoomberryProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // PvZ2 ProjectileTimeOfFlight 0.6 s = 60 game ticks.
    private const int FlightTicks = 60;

    // Height of the lob's apex above the straight line to the target, in board pixels (data ProjectileLobHeight 1000: GUESS for the unit).
    private const float ArcHeight = 220f;

    // Where on the zombie it lands: a fraction of the way down its rect.
    private const float AimHeight = 0.5f;

    private const float HitSeconds = 1.2f;

    private bool started;
    private float startX;
    private float startY;
    private float aimX;
    private float aimY;
    private float lastX;
    private float lastY;
    private bool haveAim;
    private int landingRow;

    #endregion

    #region Constructors

    public BoomberryProjectileBehaviorController(IntPtr pointer) : base(pointer)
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
            landingRow = projectile.mRow;
        }

        var target = AimedFlight.Target(Board, projectile);
        if (target != null)
        {
            AimedFlight.AimPoint(target, AimHeight, out aimX, out aimY);
            landingRow = target.mRow;
            haveAim = true;
        }
        else if (!haveAim)
        {
            // Nothing was ever aimed at: drop it.
            projectile.Die();
            return false;
        }

        float t = (float)projectile.mProjectileAge / FlightTicks;
        AimedFlight.Place(projectile, startX, startY, aimX, aimY, t, ArcHeight);

        // RotateToMatchVelocity (data): the berry turns to the way it is going.
        AimedFlight.Face(projectile, projectile.mPosX - lastX, projectile.mPosY - lastY);
        lastX = projectile.mPosX;
        lastY = projectile.mPosY;

        if (t >= 1f)
        {
            Land(target);
        }

        return false;
    }

    // Lands on the zombie (or on the spot where it was): the direct damage and stun on it, the splash and stun on its neighbours, then the explosion.
    private void Land(Zombie target)
    {
        var customDef = ProjectileDefinition.TryCast<BoomberryProjectileDefinition>();

        if (target != null && !target.IsDeadOrDying())
        {
            // The direct hit: 90 + the other-Boomberry bonus the plant stored in the berry, and the hit sound.
            target.TakeDamage(BoomberryProjectileDefinition.BaseDamage + Projectile.mCobTargetRow, customDef.m_damageFlags);
            if (customDef.m_hitSfx != null)
            {
                PlayAudio(customDef.m_hitSfx);
            }

            ZombieStun.Apply(target, BoomberryProjectileDefinition.StunTicks);
        }

        Splash(target, aimX);
        SpawnHitEffect(customDef, target);
        Projectile.Die();
    }

    // Every other zombie of the lanes above, below and the hit one's own, whose body is within a tile of the impact.
    private void Splash(Zombie target, float impactX)
    {
        if (Board == null)
        {
            return;
        }

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || (target != null && entry.Zombie.Pointer == target.Pointer) || Math.Abs(entry.Row - landingRow) > 1)
            {
                continue;
            }

            float center = (entry.Left + entry.Right) / 2f;
            if (Math.Abs(center - impactX) > BoomberryProjectileDefinition.SplashReach)
            {
                continue;
            }

            var zombie = entry.Zombie;
            if (zombie.IsDeadOrDying())
            {
                continue;
            }

            zombie.TakeDamage(BoomberryProjectileDefinition.SplashDamage, DamageFlags.HitsShieldAndBody);
            ZombieStun.Apply(zombie, BoomberryProjectileDefinition.StunTicks);
        }
    }

    private void SpawnHitEffect(BoomberryProjectileDefinition customDef, Zombie target)
    {
        if (customDef?.HitEffectPrefab == null)
        {
            return;
        }

        if (target != null && target.mController != null)
        {
            // ImpactShowsAtZombieFeet (data): the zombie's own origin is its feet.
            ZombieClipEffect.SpawnHit(target, customDef.HitEffectPrefab, HitSeconds, "boomberry_explosion");
            return;
        }

        var obj = Projectile.mController?.gameObject;
        if (obj != null)
        {
            ZombieClipEffect.SpawnAtWorld(customDef.HitEffectPrefab, obj.transform.position, HitSeconds, "boomberry_explosion");
        }
    }

    public override void Reset()
    {
        base.Reset();

        started = false;
        haveAim = false;
        landingRow = 0;
    }

    #endregion
}
