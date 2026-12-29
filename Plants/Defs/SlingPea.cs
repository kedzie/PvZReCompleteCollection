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

// Sling Pea - PvZ2 premium plant, checked against https://plantsvszombies.wiki.gg/wiki/Sling_Pea and PLANTPROPERTIES.json /
// PROJECTILETYPES.json (SlingPeaDefault).
//
// Wiki vs code:
//  * 125 sun, recharge 5 s, 300 toughness, 20 damage (+5 splash)             -> same (the wiki's international figures; the
//    data file and the Chinese version say 250 sun / 8 s - the wiki wins, as everywhere else in this mod).
//  * "He fires five peas every 4 - 5 seconds, targeting the five zombies closest to your house each time, similar to Homing
//    Thistle"                                                                -> DONE: when a zombie is in range and he is ready he
//    plays his attack clip (76 frames at 30 fps = 2.5 s) and on its marker (use_action at +26) five peas leave, one for each of the
//    five zombies nearest the house (smallest X). The next volley comes 4 - 5 s after the previous one started (data:
//    CooldownTimeMin 4 / Max 5, InitialMinCooldownTime 1: the first volley is ready 1 s after planting). With fewer than five
//    zombies the nearest ones get the extra peas (GUESS: the wiki does not say what happens - the peas are released a few ticks
//    apart, so a zombie that gets two takes two separate hits).
//  * Range: the Chinese infobox says "from leftmost third column to right"  -> only zombies at or to the right of the third
//    column are targets (the data's rect_grid trigger {mX -3, mWidth 20} reads as relative to the plant and would put no limit
//    on a plant in the back of the lawn; the wiki's wording is used).
//  * Each pea is lobbed: it flies to its zombie's body in an arc in ProjectileTimeOfFlight 1.2 s (120 game ticks), following the
//    zombie as it walks, and lands on it - in any lane. A pea whose zombie is gone before it lands comes down where the zombie
//    last was. On landing it does 20 damage to its zombie and "5 damage worth of splash damage on the tile they land on": every
//    other zombie of that lane within half a tile of the landing point takes 5.
//  * The impact plays the green pea splat (the PAM's T_SPLAT_PEA, first clip) and the code-driven Play_Splat sound (first
//    variant, SetHitSfx). The data names the splat's clips animation4..6 per damage tier; those are small bursts of a different
//    kind, so the plain pea splat (animation) is used.
//
// Not ported: Plant Food (75 stunning giant peas), the Arma-mint boost, level-ups (the 50/150/... damage tiers and their larger
// pea art - the tier2/tier3 clips are in the bundle, unused), Mastery, costumes (fire / napalm peas), the Chinese version's bouncing
// pea. The pea's art is centred on the projectile by the importer (CenteredProjectilePivot).
//
// Plant Food (planting it on itself): wiki: 5 massive peas at the closest zombie of each lane, three times (75). Built
// as said; 40 damage per massive pea is a guess.
[RegisterTypeInIl2Cpp]
public class SlingPeaDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public SlingPeaDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (any-lane trigger, aimed volley), like Nightshade.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Sling Pea", false);
        SetDescription("Sling Pea keeps an eye on the whole battlefield. Every few seconds he lobs five peas at the five zombies closest to your house, wherever they are.", false);
        SetTooltip("Lobs five peas at the five zombies nearest your house (20 damage, 5 splash), every 4 to 5 seconds.", false);

        // PvZ2 wiki (international): 125 sun, 5 s recharge, 300 toughness. PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec).
        m_seedCost = 125;
        m_versusCost = 125;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        // PvZ2 family: Arma-mint.
        m_mintFamily = MintFamily.ArmaMint;

        SetSeedPacketImage(CompleteCollectionMod.SlingPeaBundleId, "assets/plantrip/slingpea/spr_seedpacket_slingpea.png");
        SetPreviewImage(CompleteCollectionMod.SlingPeaBundleId, "assets/plantrip/slingpea/spr_seedpacket_slingpea.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "SlingPea_Default",
            AssetBundleId = CompleteCollectionMod.SlingPeaBundleId,
            SkinPrefabId = "assets/plantrip/slingpea/models/default/plant/slingpea.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The launch sound is a PlaySound Animation Event baked into the "attack" clip from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<SlingPeaBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class SlingPeaBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    public const int PeasPerVolley = 5;

    // PvZ2: a volley every 4 - 5 s (~100 ticks a second); the first one is ready 1 s after planting.
    private const int CooldownMinTicks = 400;
    private const int CooldownMaxTicks = 500;
    private const int InitialTicks = 100;
    private const int CheckInterval = 5;

    // The peas are released this many ticks apart (the first leaves on the clip's marker).
    private const int PeaStaggerTicks = 6;

    // "From the leftmost third column to the right": zombies in columns 1 and 2 are not targets.
    private const int FirstTargetColumn = 2;

    // Where the peas leave, as a fraction of the plant's rect (the top of the plant).
    private const float MuzzleX = 0.55f;
    private const float MuzzleY = 0.64f;   // measured 2026-12-23: the top of the sling, not a tile above it

    private int cooldownTicks = InitialTicks;
    private int checkTick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public SlingPeaBehaviorController(IntPtr pointer) : base(pointer)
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

        if (AimedFlight.ClosestToHouse(Board, 1, false, MinTargetX()).Count == 0)
        {
            return;
        }

        cooldownTicks = UnityEngine.Random.Range(CooldownMinTicks, CooldownMaxTicks + 1);
        PlayAnimation("attack");
    }

    // ExecuteAttack event on the clip's use_action frame: five peas, one for each of the zombies nearest the house.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (Board == null)
        {
            return;
        }

        var targets = AimedFlight.ClosestToHouse(Board, PeasPerVolley, false, MinTargetX());
        if (targets.Count == 0)
        {
            return;
        }

        var rect = Plant.GetPlantRect();
        float startX = rect.x + rect.width * MuzzleX;
        float startY = rect.y + rect.height * MuzzleY;

        for (int i = 0; i < PeasPerVolley; i++)
        {
            var projectile = SpawnProjectile(SlingPeaProjectileDefinition.SlingPeaProjectileType);
            AimedFlight.SetTarget(Board, projectile, targets[i % targets.Count]);

            // Flight driven by the projectile's controller (see HomingThistle): no native collision, no native motion. A
            // negative age holds the pea at the muzzle until its turn comes.
            projectile.mDamageRangeFlags = (DamageRangeFlags)0;
            projectile.mMotionType = ProjectileMotion.Straight;
            projectile.mVelX = 0f;
            projectile.mVelY = 0f;
            projectile.mVelZ = 0f;
            projectile.mAccZ = 0f;
            projectile.mPosX = startX;
            projectile.mPosY = startY;
            projectile.mProjectileAge = -i * PeaStaggerTicks;
        }
    }

    private float MinTargetX()
    {
        return Board.GridToPixelX(FirstTargetColumn, Plant.mRow);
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
public class SlingPeaProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType SlingPeaProjectileType;

    // PvZ2 SlingPeaDefault: BaseDamage 20, SplashDamage 5.
    public const int SplashDamage = 5;

    // Instantiated per impact by SlingPeaProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public SlingPeaProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        SlingPeaProjectileType = m_projectileType;

        m_damage = 20;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        // Impact sound (not in the PAM): Play_Splat, first variant.
        SetHitSfx(CompleteCollectionMod.SlingPeaBundleId, "assets/plantrip/slingpea/sounds/475957.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.SlingPeaBundleId,
            "assets/plantrip/slingpea/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "SlingPeaProjectile_Default",
            AssetBundleId = CompleteCollectionMod.SlingPeaBundleId,
            SkinPrefabId = "assets/plantrip/slingpea/models/default/projectile/projectile.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<SlingPeaProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class SlingPeaProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // PvZ2 ProjectileTimeOfFlight 1.2 s = 120 game ticks.
    private const int FlightTicks = 120;

    // Height of the lob's apex above the straight line to the target, in board pixels.
    private const float ArcHeight = 200f;

    // Where on the zombie it lands: a fraction of the way down its rect.
    private const float AimHeight = 0.45f;

    // "The tile they land on": half a tile either side of the landing point, in the landing row.
    private const float SplashHalfWidth = 40f;

    private const string HitClip = "animation";
    private const float HitSeconds = 0.7f;

    private bool started;
    private float startX;
    private float startY;
    private float aimX;
    private float aimY;
    private int aimRow;
    private bool haveAim;
    private int raisedRow = -1;

    #endregion

    #region Constructors

    public SlingPeaProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The whole flight, one game tick at a time (the age counts the ticks: negative = still waiting at the muzzle). Returning
    // false skips the native motion.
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
            aimRow = projectile.mRow;
        }

        var target = AimedFlight.Target(Board, projectile);
        if (target != null)
        {
            AimedFlight.AimPoint(target, AimHeight, out aimX, out aimY);
            aimRow = target.mRow;
            haveAim = true;

            if (aimRow != raisedRow && AimedFlight.RaiseToRow(projectile, aimRow))
            {
                raisedRow = aimRow;
            }
        }
        else if (!haveAim)
        {
            // Nothing was ever aimed at (cannot happen with a volley that found targets): drop it.
            projectile.Die();
            return false;
        }

        int age = projectile.mProjectileAge;
        if (age < 0)
        {
            projectile.mPosX = startX;
            projectile.mPosY = startY;
            return false;
        }

        float t = (float)age / FlightTicks;
        AimedFlight.Place(projectile, startX, startY, aimX, aimY, t, ArcHeight);

        if (t >= 1f)
        {
            Land(target);
        }

        return false;
    }

    // Lands on the zombie (or on the spot where it was): 20 damage to the zombie, 5 to every other zombie of the tile.
    private void Land(Zombie target)
    {
        var customDef = ProjectileDefinition.TryCast<SlingPeaProjectileDefinition>();

        if (target != null && !target.IsDeadOrDying())
        {
            DamageZombie(target);
        }

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie == target
                || zombie.mRow != aimRow
                || zombie.IsDeadOrDying()
                || zombie.mMindControlled
                || zombie.mZombieType == ZombieType.Gravestone)
            {
                continue;
            }

            var rect = zombie.GetZombieRect();
            if (Mathf.Abs(rect.x + rect.width / 2f - aimX) > SplashHalfWidth)
            {
                continue;
            }

            zombie.TakeDamage(SlingPeaProjectileDefinition.SplashDamage, customDef != null ? customDef.m_damageFlags : (DamageFlags)0);
        }

        SpawnHitEffect(customDef, target);
        Projectile.Die();
    }

    private void SpawnHitEffect(SlingPeaProjectileDefinition customDef, Zombie target)
    {
        if (customDef?.HitEffectPrefab == null)
        {
            return;
        }

        if (target != null && target.mController != null)
        {
            ZombieClipEffect.Spawn(target, customDef.HitEffectPrefab, HitClip, HitSeconds, null, 1f, null, ZombieClipEffect.TorsoHeight);
            return;
        }

        var obj = Projectile.mController?.gameObject;
        if (obj != null)
        {
            ZombieClipEffect.SpawnAtWorld(customDef.HitEffectPrefab, obj.transform.position, HitSeconds, HitClip);
        }
    }

    public override void Reset()
    {
        base.Reset();

        started = false;
        haveAim = false;
        raisedRow = -1;
        aimRow = 0;
    }

    #endregion
}
