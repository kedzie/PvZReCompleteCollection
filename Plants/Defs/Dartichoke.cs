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

// Dartichoke - PvZ2 premium plant, checked against https://plantsvszombies.wiki.gg/wiki/Dartichoke and PLANTPROPERTIES.json /
// PROJECTILETYPES.json (DartichokeLeafDefault / DartichokeLeafPerfect) + the ripped PAMs (DARTICHOKE, DARTICHOKE_PROJECTILE(_HIT),
// DARTICHOKE_CRITICAL_PROJECTILE(_HIT)).
//
// Wiki vs code:
//  * 225 sun, recharge 8.5 s, 300 toughness                                -> same (Cost 225, PacketCooldown 8.5, Hitpoints 300).
//  * "Fires artichoke darts at zombies in her lane" (data: CooldownTimeMin 1.7 / Max 2, trigger rect_grid = the whole lane) -> DONE: a dart
//    leaves on the marker of her attack clip (use_action at +32 of 62 frames at 30 fps) every 1.7 - 2 s (launch rate 185) while a zombie is
//    in her lane in front of her; it flies straight like a pea.
//  * "Normal darts deal 75 damage; each shot has a 30% chance to be a critical hit for 225 damage" (the wiki's level 1 row; the data file's
//    BaseDamage 40 / 80 is a different scale - the wiki wins, as everywhere else in this mod) -> DONE: each dart rolls 30 % for the critical
//    one (its own, bigger art - DARTICHOKE_CRITICAL_PROJECTILE - and burst, 225 damage, a little faster in the data).
//  * "She can only fire a limited amount of darts, after which she cannot attack and must recharge ... It takes 3.25 seconds to reload her
//    darts" (data: DartichokeMaxAmmo 6, DartichokeOutOfAmmoSadSeconds 3.25) -> DONE: six darts; after the sixth (once its attack clip has
//    played out) she plays reload_start -> reload_loop (the sad face) for 3.25 s -> reload_end and has six darts again.
//  * "Her darts do not target grid items such as tombstones"; targeting priority (flying zombies first, then ...) -> the dart simply goes
//    for the nearest zombie of her lane (the priority lists name PvZ2-only zombies); gravestones are never targets.
//  * "Excavator, Jester and Shield Zombie can block or deflect her darts" -> not in Replanted.
//
// Not ported: Plant Food (a spread of darts from her whole head), the Spear-mint boost, level-ups, Mastery. The idle fidgets and the Plant
// Food / tube clips are not imported. The darts' hit sound is code-driven (Play_Plant_Thistle_Impact, first variant: the same event the
// data gives both leaves); the dart's spawn point (35 px in front, ~55 px below the top of the tile) is a GUESS from the art and the data's
// SpawnOffset (35, -32).
//
// Plant Food (planting it on itself): wiki: 6 darts of critical damage at random zombies. Built as said, 225 each (its
// own crit); the spiral with an empty lawn is not ported.
[RegisterTypeInIl2Cpp]
public class DartichokeDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public DartichokeDefinition(IntPtr pointer) : base(pointer)
    {
        // A plain lane shooter: the game's shooter update counts the launch rate down and reports each beat (like Pea Vine).
        m_subClass = PlantSubClass.Shooter;

        // Shoots straight along the lane, which the roof's slope stops: not for a roof level's conveyor belt (see m_notOnRoof).
        m_notOnRoof = true;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Dartichoke", false);
        SetDescription("Dartichoke fires sharp artichoke darts down her lane, and sometimes one hits extra hard. She carries six darts at a time, then has to stop and reload.", false);
        SetTooltip("Fires 75 damage darts (30% chance of 225). Six darts, then a 3 second reload.", false);

        // PvZ2 DartichokeDefault: Cost 225, Hitpoints 300, PacketCooldown 8.5 -> m_refreshTime 850 (~100 ticks/sec). A dart every 1.7 - 2 s -> 185.
        m_seedCost = 225;
        m_versusCost = 225;
        m_health = 300;

        m_refreshTime = 850;
        m_versusBaseRefreshTime = 850;
        m_versusSuddenDeathRefreshTime = 213;

        m_launchRate = 185;

        // PvZ2 family: Spear-mint.
        m_mintFamily = MintFamily.SpearMint;

        SetSeedPacketImage(CompleteCollectionMod.DartichokeBundleId, "assets/plantrip/dartichoke/spr_seedpacket_dartichoke.png");
        SetPreviewImage(CompleteCollectionMod.DartichokeBundleId, "assets/plantrip/dartichoke/spr_seedpacket_dartichoke.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Dartichoke_Default",
            AssetBundleId = CompleteCollectionMod.DartichokeBundleId,
            SkinPrefabId = "assets/plantrip/dartichoke/models/default/plant/dartichoke.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The launch / reload sounds are PlaySound Animation Events baked into the clips from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<DartichokeBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class DartichokeBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2: DartichokeMaxAmmo 6, DartichokeNormalBoostChance 0.3 (critical), DartichokeOutOfAmmoSadSeconds 3.25 s (~100 ticks a second).
    private const int MaxAmmo = 6;
    private const float CriticalChance = 0.3f;
    private const int SadTicks = 325;

    // The attack clip: 62 frames at 30 fps = 207 ticks, the dart leaves at +32 (107 ticks), so 100 ticks of it are left.
    private const int ClipTicksAfterLaunch = 100;

    // reload_start is 14 frames = 47 ticks, then reload_loop starts by itself.
    private const int ReloadStartTicks = 47;

    // Where the dart leaves, from the plant's top-left (board pixels): the data's SpawnOffset (35, -32) from the plant's feet.
    private const float MuzzleDx = 35f;
    private const float MuzzleDy = 55f;

    private const int CheckInterval = 5;
    private const int PoseCheckInterval = 50;

    private enum Phase
    {
        Ready,
        WaitingForClipEnd,
        ReloadStart,
        Sad,
    }

    private Phase phase = Phase.Ready;
    private int ammo = MaxAmmo;
    private int phaseTicks;
    private int tick;

    #endregion

    #region Constructors

    public DartichokeBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (phase != Phase.Ready || ammo <= 0 || FindTarget() == null)
        {
            return;
        }

        PlayAnimation("attack");
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        tick++;

        switch (phase)
        {
            case Phase.WaitingForClipEnd:
                if (++phaseTicks >= ClipTicksAfterLaunch)
                {
                    phase = Phase.ReloadStart;
                    phaseTicks = 0;
                    PlayAnimation("reload_start");
                }

                break;

            case Phase.ReloadStart:
                if (++phaseTicks >= ReloadStartTicks)
                {
                    phase = Phase.Sad;
                    phaseTicks = 0;
                }

                break;

            case Phase.Sad:
                phaseTicks++;
                if (phaseTicks >= SadTicks)
                {
                    // The darts are back: the clip that leaves the sad pose exits into idle by itself.
                    phase = Phase.Ready;
                    phaseTicks = 0;
                    ammo = MaxAmmo;
                    PlayAnimation("reload_end");
                }
                else if (tick % PoseCheckInterval < 1 && !IsCustomAnimationActive("reload_loop"))
                {
                    // The Animator can be knocked off the sad loop (the game's own idle calls): put it back.
                    PlayAnimation("reload_loop");
                }

                break;
        }
    }

    // ExecuteAttack event on the attack clip's use_action frame (+32): a dart leaves.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (phase != Phase.Ready || ammo <= 0 || Board == null)
        {
            return;
        }

        var target = FindTarget();
        if (target == null)
        {
            return;
        }

        bool critical = UnityEngine.Random.value < CriticalChance;
        var type = critical ? DartichokeCritProjectileDefinition.CritProjectileType : DartichokeLeafProjectileDefinition.LeafProjectileType;

        // A custom projectile that flies like a pea (see Pea Vine).
        var projectile = SpawnProjectile(type);
        projectile.mPosX += MuzzleDx;
        projectile.mPosY += MuzzleDy;
        projectile.mTargetZombieID = target.mRelatedZombieID;
        projectile.mDamageRangeFlags = DamageRangeFlags.Ground;

        ammo--;
        if (ammo <= 0)
        {
            // Out of darts: reload once this clip has played out.
            phase = Phase.WaitingForClipEnd;
            phaseTicks = 0;
        }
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
                        && z.mItem.mZombieType != ZombieType.Gravestone
                        && z.mItem.EffectedByDamage(DamageRangeFlags.Ground)
                        && z.mItem.mPosX > Plant.mX)
            .OrderBy(z => z.mItem.mPosX)
            .Select(z => z.mItem)
            .FirstOrDefault();
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Ready;
        ammo = MaxAmmo;
        phaseTicks = 0;
        tick = 0;
    }

    #endregion
}

// PvZ2 DartichokeLeafDefault (the wiki's 75 damage) and DartichokeLeafPerfect (225): straight shots like a pea. The art is centred on
// the projectile (importer CenteredProjectilePivot).
[RegisterTypeInIl2Cpp]
public class DartichokeLeafProjectileDefinition : CustomProjectileDefinition
{
    public static ProjectileType LeafProjectileType;

    // Instantiated per impact by DartichokeProjectileBehaviorController (three splat variants: clips animation, animation2, animation3).
    public GameObject HitEffectPrefab;

    public DartichokeLeafProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        LeafProjectileType = m_projectileType;

        m_damage = 75;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);

        // Impact sound (not in the PAM): Play_Plant_Thistle_Impact, first variant.
        SetHitSfx(CompleteCollectionMod.DartichokeBundleId, "assets/plantrip/dartichoke/sounds/376237273.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.DartichokeBundleId,
            "assets/plantrip/dartichoke/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "DartichokeLeaf_Default",
            AssetBundleId = CompleteCollectionMod.DartichokeBundleId,
            SkinPrefabId = "assets/plantrip/dartichoke/models/default/projectile/projectile.prefab",
        });
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<DartichokeProjectileBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class DartichokeCritProjectileDefinition : CustomProjectileDefinition
{
    public static ProjectileType CritProjectileType;

    // Instantiated per impact by DartichokeProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    public DartichokeCritProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        CritProjectileType = m_projectileType;

        m_damage = 225;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);

        SetHitSfx(CompleteCollectionMod.DartichokeBundleId, "assets/plantrip/dartichoke/sounds/376237273.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.DartichokeBundleId,
            "assets/plantrip/dartichoke/models/default/effects/crit_hit/crit_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        // The critical leaf's flight art is an effect prefab of the bundle (ripped as an effect, looped by the builder).
        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "DartichokeCrit_Default",
            AssetBundleId = CompleteCollectionMod.DartichokeBundleId,
            SkinPrefabId = "assets/plantrip/dartichoke/models/default/effects/crit/crit.prefab",
        });
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<DartichokeProjectileBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class DartichokeProjectileBehaviorController : CustomProjectileBehaviorController
{
    private const float NormalHitSeconds = 1.3f;
    private const float CritHitSeconds = 1.3f;

    public DartichokeProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    // The engine only knows its own projectile types, so the hit is done here: the zombie takes the damage (and the hit sound plays),
    // the burst is shown on it, then the dart is gone.
    public override bool PreDoImpact(Zombie theZombie)
    {
        if (theZombie != null)
        {
            DamageZombie(theZombie);
            SpawnHitEffect(theZombie);
        }

        // Returning false skips the native DoImpact, which is what normally ends the projectile.
        Projectile.Die();
        return false;
    }

    private void SpawnHitEffect(Zombie zombie)
    {
        if (zombie.mController == null)
        {
            return;
        }

        var normal = ProjectileDefinition.TryCast<DartichokeLeafProjectileDefinition>();
        if (normal != null)
        {
            if (normal.HitEffectPrefab != null)
            {
                string[] clips = { "animation", "animation2", "animation3" };
                ZombieClipEffect.Spawn(zombie, normal.HitEffectPrefab, clips[UnityEngine.Random.Range(0, clips.Length)], NormalHitSeconds);
            }

            return;
        }

        var crit = ProjectileDefinition.TryCast<DartichokeCritProjectileDefinition>();
        if (crit?.HitEffectPrefab != null)
        {
            ZombieClipEffect.Spawn(zombie, crit.HitEffectPrefab, "animation", CritHitSeconds);
        }
    }
}
