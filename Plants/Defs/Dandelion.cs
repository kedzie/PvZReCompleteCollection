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

// Dandelion - PvZ2 premium plant (3.4.4), checked against https://plantsvszombies.wiki.gg/wiki/Dandelion_(PvZ2) and PLANTPROPERTIES.json
// (DandelionDefault) + PROJECTILETYPES.json (DandelionDefault) + the ripped PAM (DANDELION, T_DANDELION_PROJECTILE, T_DANDELION_EXPLOSION).
//
// Wiki vs code:
//  * 275 sun, recharge 15 s, 300 HP, family Appease-mint, 50 damage              -> same (data Cost 275, PacketCooldown 15, Hitpoints 300).
//  * "can attack on the lane he is placed on, as well as adjacent lanes by releasing slow-moving explosive dandelion seeds every 2 seconds,
//    one lane at a time. The seeds deal 50 splash damage to any enemy that is in that tile. If targets appear in three lanes at the same
//    time, Dandelion will attack the target in these lanes in order of priority 'middle - below - above'"
//                                                                                -> DONE: every 2 s (data CooldownTimeMin/Max 2, first shot
//    after 1 s) he looks at his lane, the one below and the one above (a zombie on the lawn ahead of him) and sends ONE seed to the first lane
//    of the cycle middle -> below -> above that has a target after the lane he served last. The seed drifts into its lane (data
//    LaneChangeStart) at 100 PvZ2 px/s = 125 board px/s, and bursts on the first zombie of that lane it meets (50 damage to every zombie
//    within 1.1 tiles of the burst).
//  * Seeds can fly over everything; the wiki's trivia says a seed shot in the first or fifth row may leave the lawn -> no seed leaves
//    the lawn here (only existing lanes are chosen).
//
// Not ported: the wind (Blover / Hurrikale / Draftodil blow seeds away and he recharges 12 s), Plant Food (ten large seeds on random zombies,
// 350 damage), the Appease-mint boost (+200 damage), level-ups (update 4.6: 1.5x attack speed, faster regrow), Mastery.
//
// Plant Food (planting it on itself): wiki: ten large seeds float down on random zombies, 350 to all in the tile. Built
// as said; regrowing lost seeds instantly is not ported.
[RegisterTypeInIl2Cpp]
public class DandelionDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public DandelionDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update (lane cycle), the attack clip's marker releases the seed.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Dandelion", false);
        SetDescription("Dandelion shakes explosive seeds loose, one lane at a time, into her own lane and the two beside it.", false);
        SetTooltip("Floats an exploding seed (50 damage) into her lane and the lanes next to it, taking turns.", false);

        // PvZ2 DandelionDefault: Cost 275, Hitpoints 300, PacketCooldown 15 -> m_refreshTime 1500 (~100 ticks/sec).
        m_seedCost = 275;
        m_versusCost = 275;
        m_health = 300;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        m_mintFamily = MintFamily.AppeaseMint;

        SetSeedPacketImage(CompleteCollectionMod.DandelionBundleId, "assets/plantrip/dandelion/spr_seedpacket_dandelion.png");
        SetPreviewImage(CompleteCollectionMod.DandelionBundleId, "assets/plantrip/dandelion/spr_seedpacket_dandelion.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Dandelion_Default",
            AssetBundleId = CompleteCollectionMod.DandelionBundleId,
            SkinPrefabId = "assets/plantrip/dandelion/models/default/plant/dandelion.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<DandelionBehaviorController>();
    }
}

// Clips (30 fps): idle (default, loops), attack (the dandelion shakes a seed loose; a use_action marker baked as an ExecuteAttack event,
// exits into idle).
[RegisterTypeInIl2Cpp]
public class DandelionBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2: the first seed after 1 s, then every 2 s (~100 ticks/sec). The attack clip is 65 frames = 217 ticks with the marker at its frame 31
    // (103 ticks); the failsafe only matters if that event never arrives.
    private const int FirstTicks = 100;
    private const int CooldownTicks = 200;
    private const int FailsafeTicks = 140;
    private const int ClipTicks = 235;
    private const int CheckInterval = 5;

    // Where the seed leaves, relative to the plant's rect (data SpawnOffset {15, -40}: in front of and above the middle).
    private const float MuzzleX = 0.75f;
    private const float MuzzleY = 1.27f;   // measured 2026-12-23: the seed art hangs 80 board px above its pivot, so the spawn point is this low

    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 40f;

    // The lane cycle: middle, below, above (rows grow downwards).
    private static readonly int[] LaneCycle = { 0, 1, -1 };

    private int cooldown = FirstTicks;
    private int cycleIndex = 2;
    private int pendingOffset;
    private int castTicks;
    private bool released;
    private int tick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public DandelionBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null)
        {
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

        tick++;

        if (castTicks > 0)
        {
            castTicks++;
            if (!released && castTicks >= FailsafeTicks)
            {
                Release();
            }

            // The clip is over (an Animator exit takes it back to idle).
            if (castTicks >= ClipTicks)
            {
                castTicks = 0;
            }

            return;
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        if (tick % CheckInterval != 0)
        {
            return;
        }

        // The next lane of the cycle (after the one served last) that has a zombie ahead of her.
        for (int step = 1; step <= LaneCycle.Length; step++)
        {
            int index = (cycleIndex + step) % LaneCycle.Length;
            int offset = LaneCycle[index];
            if (LaneHasTarget(Plant.mRow + offset))
            {
                cycleIndex = index;
                pendingOffset = offset;
                cooldown = CooldownTicks;
                castTicks = 1;
                released = false;
                PlayAnimation("attack");
                return;
            }
        }
    }

    // A zombie on the lawn, ahead of her, in the row (an existing one).
    private bool LaneHasTarget(int row)
    {
        if (row < 0 || row >= Board.GetNumRows())
        {
            return false;
        }

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable
                && entry.Row == row
                && entry.Right > Plant.mX
                && entry.Zombie.mPosX <= Board.GridToPixelX(LastColumnIndex, row) + 80f + RightEdgeSlack)
            {
                return true;
            }
        }

        return false;
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castTicks > 0)
        {
            Release();
        }
    }

    private void Release()
    {
        if (released)
        {
            return;
        }

        released = true;

        var rect = Plant.GetPlantRect();
        var projectile = SpawnProjectile(DandelionProjectileDefinition.SeedProjectileType);

        // Native motion and collision are off: the seed's own controller drives it. mVelY carries the lane offset to its controller.
        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
        projectile.mMotionType = ProjectileMotion.Straight;
        projectile.mVelX = 0f;
        projectile.mVelY = pendingOffset;
        projectile.mVelZ = 0f;
        projectile.mAccZ = 0f;
        projectile.mPosX = rect.x + rect.width * MuzzleX;
        projectile.mPosY = rect.y + rect.height * MuzzleY;
    }

    public override void Reset()
    {
        base.Reset();

        cooldown = FirstTicks;
        cycleIndex = 2;
        pendingOffset = 0;
        castTicks = 0;
        released = false;
        tick = 0;
        skinApplied = false;
    }

    #endregion
}

// PvZ2 DandelionDefault: BaseDamage 50, SplashDamage 50, SplashRadius 1.1 tiles, speed 100 (a 64 px tile -> 125 board px/s), art
// T_DANDELION_PROJECTILE, burst T_DANDELION_EXPLOSION, impact sound Play_Plant_Dandelion_Impact.
[RegisterTypeInIl2Cpp]
public class DandelionProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType SeedProjectileType;

    // Instantiated per burst by DandelionProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public DandelionProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        SeedProjectileType = m_projectileType;

        m_damage = 50;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        // The burst's sound (not in the PAM): Play_Plant_Dandelion_Impact.
        SetHitSfx(CompleteCollectionMod.DandelionBundleId, DandelionHitSound);

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.DandelionBundleId,
            "assets/plantrip/dandelion/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "DandelionProjectile_Default",
            AssetBundleId = CompleteCollectionMod.DandelionBundleId,
            SkinPrefabId = "assets/plantrip/dandelion/models/default/projectile/projectile.prefab",
        });
    }

    // Filled in from the rip's sound listing (the build prints the ready-made line).
    private const string DandelionHitSound = "assets/plantrip/dandelion/sounds/815501617.ogg";

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<DandelionProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class DandelionProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // 100 PvZ2 px/s of a 64 px tile = 125 board px/s = 1.25 px per game tick.
    private const float SpeedPerTick = 1.25f;

    // The drift into the target lane (data LaneChangeStartVelocityY 100): the sideways change takes about this many ticks.
    private const int LaneChangeTicks = 70;

    // PvZ2 SplashRadius 1.1 tiles (80 px each), SplashDamage 50.
    private const float SplashRadius = 88f;
    private const int Damage = 50;

    // Past the right edge of the lawn the seed is gone.
    private const float EdgeX = 860f;
    private const int MaxAgeTicks = 2500;

    private bool started;
    private int targetRow;
    private float startY;
    private float endY;
    private int ticks;

    #endregion

    #region Constructors

    public DandelionProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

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
            int originRow = projectile.mRow;
            int offset = Mathf.RoundToInt(projectile.mVelY);
            projectile.mVelY = 0f;
            targetRow = Mathf.Clamp(originRow + offset, 0, Board.GetNumRows() - 1);
            startY = projectile.mPosY;
            endY = startY + (Board.GridToPixelY(0, targetRow) - Board.GridToPixelY(0, originRow));
            projectile.mRow = targetRow;
        }

        ticks++;
        if (ticks > MaxAgeTicks || projectile.mPosX > EdgeX)
        {
            projectile.Die();
            return false;
        }

        projectile.mPosX += SpeedPerTick;
        projectile.mPosY = Mathf.Lerp(startY, endY, Mathf.Clamp01(ticks / (float)LaneChangeTicks));
        AimedFlight.RaiseToRow(projectile, targetRow);

        // Bursts on the first zombie of its lane the seed touches.
        var hit = FirstZombieAt(projectile.mPosX);
        if (hit != null)
        {
            Burst(hit, projectile.mPosX);
        }

        return false;
    }

    private Zombie FirstZombieAt(float x)
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == targetRow && entry.Left <= x + 12f && entry.Right >= x - 12f)
            {
                return entry.Zombie;
            }
        }

        return null;
    }

    private void Burst(Zombie first, float x)
    {
        var customDef = ProjectileDefinition.TryCast<DandelionProjectileDefinition>();

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != targetRow || entry.Left > x + SplashRadius || entry.Right < x - SplashRadius)
            {
                continue;
            }

            var zombie = entry.Zombie;
            zombie.TakeDamage(Damage, DamageFlags.HitsShieldAndBody);
            if (zombie.Pointer == first.Pointer && customDef?.HitEffectPrefab != null && zombie.mController != null)
            {
                ZombieClipEffect.SpawnHit(zombie, customDef.HitEffectPrefab, 1f);
            }
        }

        if (customDef?.m_hitSfx != null)
        {
            PlayAudio(customDef.m_hitSfx);
        }

        Projectile.Die();
    }

    public override void Reset()
    {
        base.Reset();

        started = false;
        ticks = 0;
    }

    #endregion
}
