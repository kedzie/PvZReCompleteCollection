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

// Citron - PvZ2 plant (Far Future), checked against https://plantsvszombies.wiki.gg/wiki/Citron and PLANTPROPERTIES.json (CitronDefault) +
// PROJECTILETYPES.json (PlasmaBall) + the ripped PAM (CITRON, T_CITRON_CITRUS_ORB, T_CITRON_CITRUS_ORB_HIT).
//
// Wiki vs code:
//  * 350 sun, recharge 5 s, 300 HP, family Fila-mint                           -> same (Cost 350, PacketCooldown 5, Hitpoints 300).
//  * "periodically fires projectiles that deal 800 damage to zombies, with an attack cooldown of 9.5 seconds", "Citrons have to slowly charge
//    up when initially planted and in between attacks. If there are no zombies in front of the Citron, it will not fire until any other enemy
//    enters its range. The shot deals 800 damage, and is a single-target projectile"
//                                                                              -> DONE: he plays his 210-frame charge clip (7 s at 30 fps)
//    when planted and after every shot, then waits charged; the moment a zombie of his lane is ahead of him he fires the plasma ball on the
//    attack clip's marker (800 damage to the zombie it hits), and rests through the recovery clip before charging again. Shot to shot:
//    charge 7 s + attack 1.3 s + recovery 1.4 s = ~9.7 s, the wiki's 9.5 s.
//  * "Plasma ball" flies straight down the lane (data: InitialVelocity 200-220, DamageFlags shooter); it hits the first zombie it meets.
//
// Not ported: Plant Food (a giant plasma ball that flings zombies and destroys grid items, 2500 damage to mechs and bosses, with the costumes'
// lightning), the Fila-mint boost (twice as fast charge, +1000 damage), level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: one giant plasma ball that flings away most zombies and stops on mechanical
// / Gargantuar / boss for 2500. Built as said, the flung zombies simply die; it does not destroy tombstones.
[RegisterTypeInIl2Cpp]
public class CitronDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public CitronDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update (charge / ready / fire / recover), not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Citron", false);
        SetDescription("Citron shoots a ball of plasma that hits a single zombie like a truck. Then he has to charge up again.", false);
        SetTooltip("Charges for seven seconds, then fires a powerful plasma ball down the lane.", false);

        // PvZ2 CitronDefault: Cost 350, Hitpoints 300, PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec).
        m_seedCost = 350;
        m_versusCost = 350;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.FilaMint;

        SetSeedPacketImage(CompleteCollectionMod.CitronBundleId, "assets/plantrip/citron/spr_seedpacket_citron.png");
        SetPreviewImage(CompleteCollectionMod.CitronBundleId, "assets/plantrip/citron/spr_seedpacket_citron.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Citron_Default",
            AssetBundleId = CompleteCollectionMod.CitronBundleId,
            SkinPrefabId = "assets/plantrip/citron/models/default/plant/citron.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<CitronBehaviorController>();
    }
}

// Clips (30 fps): idle (default, loops), charge (210 frames, exits into idle), attack (39 frames, a use_action marker = the plasma ball leaves;
// exits into recovery), recovery (43 frames, exits into idle). The marker is baked as an ExecuteAttack event.
[RegisterTypeInIl2Cpp]
public class CitronBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // charge 210 frames = 700 ticks, attack 39 frames = 130, recovery 43 frames = 143 (~100 ticks a second).
    private const int ChargeTicks = 700;
    private const int AttackFailsafeTicks = 70;
    private const int RecoveryTicks = 275;

    // Where the ball leaves the plant: the data's SpawnOffset {20, -20} puts it at his mouth, a little in front of and above his middle.
    // (+19: the art's ground line was re-pinned to his resting pose, so the art sits 55 art px = 19 board px lower than it did.)
    internal const float MouthHeightOffset = 86f;   // measured 2026-12-23: the orb art hangs 48 board px above its pivot, 29 drew it over his head

    private const int CheckInterval = 5;
    private const int PoseCheckInterval = 50;

    private enum Phase
    {
        Charging,
        Ready,
        Firing,
        Recovering,
    }

    private Phase phase = Phase.Charging;
    private int phaseTicks;
    private int tick;
    private bool skinApplied;
    private bool fired;

    #endregion

    #region Constructors

    public CitronBehaviorController(IntPtr pointer) : base(pointer)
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
            StartCharging();
        }

        tick++;
        phaseTicks++;

        switch (phase)
        {
            case Phase.Charging:
                if (phaseTicks >= ChargeTicks)
                {
                    phase = Phase.Ready;
                    phaseTicks = 0;
                }

                break;

            case Phase.Ready:
                // He rests in his normal face (idle2, held by the Animator). If something knocked him out of it (the glowing default idle),
                // put the face back - the lit orb is only the charge-up, never a resting pose.
                if (tick % PoseCheckInterval == 0 && !IsCustomAnimationActive("idle2"))
                {
                    PlayAnimation("idle2");
                }

                if (tick % CheckInterval == 0 && FindTarget() != null)
                {
                    phase = Phase.Firing;
                    phaseTicks = 0;
                    fired = false;
                    PlayAnimation("attack");
                }

                break;

            case Phase.Firing:
                // The ball leaves on the clip's own marker (OnAnimationAttackEvent); this only matters if that event never arrives.
                if (!fired && phaseTicks >= AttackFailsafeTicks)
                {
                    Fire();
                }

                if (phaseTicks >= RecoveryTicks)
                {
                    // The Animator chain (recovery -> charge -> idle2) is already charging him; only start it by hand if it was knocked off.
                    StartCharging(!IsCustomAnimationActive("charge"));
                }

                break;
        }
    }

    private void StartCharging(bool play = true)
    {
        phase = Phase.Charging;
        phaseTicks = 0;
        if (play)
        {
            PlayAnimation("charge");
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (phase == Phase.Firing)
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

        var target = FindTarget();
        var projectile = SpawnProjectile(CitronProjectileDefinition.CitronProjectileType);
        projectile.mPosY += MouthHeightOffset;
        if (target != null)
        {
            projectile.mTargetZombieID = target.mRelatedZombieID;
        }

        // Native CheckForCollision ignores every zombie unless this is set (see FirePeashooter).
        projectile.mDamageRangeFlags = DamageRangeFlags.Ground;
    }

    // First living zombie ahead of the plant in its lane (or any Boss).
    private Zombie FindTarget()
    {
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

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Charging;
        phaseTicks = 0;
        tick = 0;
        skinApplied = false;
        fired = false;
    }

    #endregion
}

// PvZ2 PlasmaBall: BaseDamage 800, shooter damage flags, InitialVelocity 200-220, art T_CITRON_CITRUS_ORB, impact T_CITRON_CITRUS_ORB_HIT,
// impact sound Play_Plant_Future_Citron_Impact. Replanted has no such shot, so this is a custom projectile that flies like a pea.
[RegisterTypeInIl2Cpp]
public class CitronProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType CitronProjectileType;

    // Instantiated per impact by CitronProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public CitronProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        CitronProjectileType = m_projectileType;

        m_damage = 800;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);
        // Impact sound is code-driven (not in the PAM): Play_Plant_Future_Citron_Impact.
        SetHitSfx(CompleteCollectionMod.CitronBundleId, "assets/plantrip/citron/sounds/292213432.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.CitronBundleId,
            "assets/plantrip/citron/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "CitronProjectile_Default",
            AssetBundleId = CompleteCollectionMod.CitronBundleId,
            SkinPrefabId = "assets/plantrip/citron/models/default/projectile/projectile.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<CitronProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class CitronProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Constructors

    public CitronProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The engine only knows its own projectile types, so the hit is done here: the zombie takes the full 800 (and the hit sound plays), the
    // ball is gone.
    public override bool PreDoImpact(Zombie theZombie)
    {
        var customDef = ProjectileDefinition.TryCast<CitronProjectileDefinition>();

        if (theZombie != null)
        {
            DamageZombie(theZombie);
            if (customDef?.HitEffectPrefab != null && theZombie.mController != null)
            {
                ZombieClipEffect.SpawnHit(theZombie, customDef.HitEffectPrefab, 1.4f, "animation");
            }
        }

        // Returning false skips the native DoImpact, which is what normally ends the projectile.
        Projectile.Die();
        return false;
    }

    #endregion
}
