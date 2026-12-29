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

// Coconut Cannon - PvZ2 plant (Pirate Seas), checked against https://plantsvszombies.wiki.gg/wiki/Coconut_Cannon and PLANTPROPERTIES.json
// (CoconutCannonDefault) + PROJECTILETYPES.json (CannonballDefault) + the ripped PAM (COCONUTCANNON, T_COCONUT_PROJECTILE_EXPLOSION).
//
// Wiki vs code:
//  * 400 sun, recharge 5 s, 300 HP, family Arma-mint                             -> same (data Cost 400, PacketCooldown 5, Hitpoints 300).
//  * "The player can tap on the Coconut Cannon to fire a coconut in a straight line. Upon impact with a zombie, the coconut will explode,
//    dealing 900 damage to the initial target as well as 300 damage to all enemies in a 3x3 area around it, followed by a 15-second reload
//    during which he cannot fire at all"                                           -> DONE: tap him while he is loaded and the attack clip's
//    marker launches the coconut down his lane (250 px/s, data speed 200); no target is needed, the tap is the trigger (CoreLib
//    TapAimPatches.OnPlantTapped). It explodes on the first zombie it meets: that one takes 900, every other zombie of the 3x3 around the
//    impact (the lane either side, 1.5 tiles either way) takes 300. Then 15 s of reload (the recover clips play, then he idles) before
//    he can fire again; the planting itself has no wait (data: no StartingCooldown).
//  * The data's ExplodeAtXPosition 750 (a coconut that meets no zombie bursts at the end of the lane) is not ported: it leaves the lawn.
//
// Not ported: Plant Food (a giant coconut that pushes every zombie to the right edge and deals 1200 in a 3x3 at the end), the Arma-mint boost
// (+1200 damage, 2 s reload), level-ups, Mastery, tap to fire.
//
// Plant Food (planting it on itself): wiki: a gigantic coconut that pushes every zombie to the right edge and deals
// 1200 over 3x3 there; bursts early on obstacles. Built as said, bursting early on a big zombie (Gargantuar, Zomboni,
// catapult, bobsled, boss); tombstones are passed. The coconut is the normal one drawn larger.
[RegisterTypeInIl2Cpp]
public class CoconutCannonDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public CoconutCannonDefinition(IntPtr pointer) : base(pointer)
    {
        // Fires on the player's tap; his own update runs the reload.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Coconut Cannon", false);
        SetDescription("Coconut Cannon blasts a coconut down his lane. It bursts on the first zombie and the shrapnel hurts the ones around it. Then he needs a good while to reload.", false);
        SetTooltip("Tap him to fire a coconut down the lane: 900 damage to the first zombie, 300 to all around it. Reloads for 15 seconds.", false);

        // PvZ2 CoconutCannonDefault: Cost 400, Hitpoints 300, PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec).
        m_seedCost = 400;
        m_versusCost = 400;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.ArmaMint;

        SetSeedPacketImage(CompleteCollectionMod.CoconutCannonBundleId, "assets/plantrip/coconutcannon/spr_seedpacket_coconutcannon.png");
        SetPreviewImage(CompleteCollectionMod.CoconutCannonBundleId, "assets/plantrip/coconutcannon/spr_seedpacket_coconutcannon.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "CoconutCannon_Default",
            AssetBundleId = CompleteCollectionMod.CoconutCannonBundleId,
            SkinPrefabId = "assets/plantrip/coconutcannon/models/default/plant/coconutcannon.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<CoconutCannonBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 / idle3 (default, loop), attack (40 frames, a use_action marker at its frame 12 = the coconut leaves; exits
// into recover), recover (51 frames, exits into recover2), recover2 (30 frames, exits into idle).
[RegisterTypeInIl2Cpp]
public class CoconutCannonBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2: reload 15 s (~100 ticks/sec). The coconut leaves on the marker (+40 ticks); this failsafe covers an event that never arrives.
    private const int ReloadTicks = 1500;
    private const int FailsafeTicks = 90;

    // Where the coconut leaves: the data's SpawnOffset {15, -35}, in front of and a little above his middle.
    // Where the coconut's CENTRE should be, in board px below the tile's top: the PvZ2 data's SpawnOffset y of -10 is relative to the plant's
    // middle (a native pea sits at +23 for a data y of -32, i.e. middle = tile top + 55), so -10 -> 45; the barrel mouth in the ripped attack
    // frames is about 125 art px (44 board px) above the ground line, which agrees. 42 splits the difference.
    internal const float MuzzleHeightOffset = 42f;

    // The coconut art is anchored far BELOW its centre (manifest pivot y -1.93 of a 102 px sprite = 248 art px = 88 board px at 2.82 world units a
    // board pixel; Pepperpult / Electric Peashooter use the same trick). The manifest value was not enough: a screenshot of the first fix attempt
    // (old build: origin at tile top - 7.5) showed the coconut's centre ~185 board px above the barrel mouth (cannon 255 art px = 195 screen px,
    // coconut ~395 screen px above the muzzle). So the origin has to go 7.5 + 185 = ~180 board px below the tile top in total; with the muzzle
    // centre at 42 that makes the drop 138. Played: 138 shot a bit too low, 113 was in the right row but still a bit low, 98 (-15) looked the same, so 68 (-30). Tune by eye.
    // The skin's size does not move it (SpriteRendererSkin.ScaleAboutArt), so this is the drop for the art at 1x.
    internal const float CoconutAnchorDrop = 68f;
    private const float CoconutSpeed = 2.5f;

    private int reload;
    private int castTicks;
    private bool fired;
    private int tick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public CoconutCannonBehaviorController(IntPtr pointer) : base(pointer)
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

        if (reload > 0)
        {
            reload--;
        }

        if (castTicks > 0)
        {
            castTicks++;
            if (!fired && castTicks >= FailsafeTicks)
            {
                Fire();
            }

            // attack 133 + recover 170 + recover2 100 ticks: the clips are over.
            if (castTicks >= 420)
            {
                castTicks = 0;
            }

            return;
        }
    }

    // The player taps him: if he is loaded he fires.
    // Loaded: a controller press with the cannon's own seed in hand fires, not feeds (CoreLib TapAimPatches).
    public override bool IsTapAimReady() => skinApplied && reload <= 0 && castTicks <= 0;

    public override void OnPlantTapped(int x, int y)
    {
        if (Board == null || !skinApplied || reload > 0 || castTicks > 0)
        {
            return;
        }

        castTicks = 1;
        fired = false;
        reload = ReloadTicks;
        PlayAnimation("attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castTicks > 0)
        {
            Fire();
        }
    }

    private void Fire()
    {
        if (fired)
        {
            return;
        }

        fired = true;

        var projectile = SpawnProjectile(CoconutCannonProjectileDefinition.CoconutProjectileType);
        projectile.mPosY += MuzzleHeightOffset + CoconutAnchorDrop;
        projectile.mVelX = CoconutSpeed;

        // Native CheckForCollision ignores every zombie unless this is set (see FirePeashooter).
        projectile.mDamageRangeFlags = DamageRangeFlags.Ground;
    }

    public override void Reset()
    {
        base.Reset();

        reload = 0;
        castTicks = 0;
        fired = false;
        tick = 0;
        skinApplied = false;
    }

    #endregion
}

// PvZ2 CannonballDefault: BaseDamage 900 (splash 300 in a 3x3), art/burst T_COCONUT_PROJECTILE_EXPLOSION. Replanted has no such shot, so this is a
// custom projectile that flies like a pea.
[RegisterTypeInIl2Cpp]
public class CoconutCannonProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType CoconutProjectileType;

    // Instantiated per impact by CoconutCannonProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public CoconutCannonProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        CoconutProjectileType = m_projectileType;

        m_damage = 900;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);

        // The burst's sound (not in the PAM): Play_Plant_CoconutCannon_Impact; the build prints the ready-made line.
        SetHitSfx(CompleteCollectionMod.CoconutCannonBundleId, "assets/plantrip/coconutcannon/sounds/50817982.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.CoconutCannonBundleId,
            "assets/plantrip/coconutcannon/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "CoconutCannonProjectile_Default",
            AssetBundleId = CompleteCollectionMod.CoconutCannonBundleId,
            SkinPrefabId = "assets/plantrip/coconutcannon/models/default/projectile/projectile.prefab",
            // The art alone draws about pea-sized. The pivot gap scales with it: see CoconutAnchorDrop.
            ScaleOverride = new Vector3(1.6f, 1.6f, 1f),
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<CoconutCannonProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class CoconutCannonProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // Wiki: 300 damage to the others in a 3x3 (the lane either side, 1.5 tiles either way).
    private const int SplashDamage = 300;
    private const float SplashHalfWidth = 120f;
    private const int SplashRows = 1;

    #endregion

    #region Constructors

    public CoconutCannonProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The first zombie it meets takes the 900 (and the burst sound plays); every other zombie of the 3x3 around it takes 300; the coconut is gone.
    public override bool PreDoImpact(Zombie theZombie)
    {
        var customDef = ProjectileDefinition.TryCast<CoconutCannonProjectileDefinition>();

        if (theZombie != null)
        {
            DamageZombie(theZombie);

            var rect = theZombie.GetZombieRect();
            float impactX = rect.x + rect.width / 2f;
            int impactRow = theZombie.mRow;

            foreach (var entry in ZombieSnapshot.Get(Board))
            {
                if (!entry.Targetable
                    || entry.Zombie.Pointer == theZombie.Pointer
                    || Math.Abs(entry.Row - impactRow) > SplashRows
                    || entry.Left > impactX + SplashHalfWidth
                    || entry.Right < impactX - SplashHalfWidth)
                {
                    continue;
                }

                entry.Zombie.TakeDamage(SplashDamage, DamageFlags.HitsShieldAndBody);
            }

            if (customDef?.HitEffectPrefab != null && theZombie.mController != null)
            {
                ZombieClipEffect.SpawnHit(theZombie, customDef.HitEffectPrefab, 1.8f, "coconut_explosion");
            }
        }

        // Returning false skips the native DoImpact, which is what normally ends the projectile.
        Projectile.Die();
        return false;
    }

    #endregion
}
