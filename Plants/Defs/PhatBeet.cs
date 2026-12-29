using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Phat Beet - PvZ2 plant (Neon Mixtape Tour), checked against https://plantsvszombies.wiki.gg/wiki/Phat_Beet and PLANTPROPERTIES.json
// (PhatBeetDefault) + the ripped PAM (PHATBEETS, PHATBEETS_ATTACK_PULSE, _TILE_HIT).
//
// Wiki vs code:
//  * 150 sun, recharge 5 s, 300 toughness, 3x3 range, family Enforce-mint        -> same (data Cost 150, PacketCooldown 5, Hitpoints 300).
//  * "Sends a shockwave every attack in a 3x3 area, each dealing 15 damage. Attacks 4-6 can be a critical hit for 45."
//                                                                              -> DONE: while a zombie is in the 3x3 around it (the lane either side,
//    1.5 tiles either way) it thumps once a second (the data's 1 s cooldown): 15 damage to EVERY zombie of the 3x3. Every 4th-6th thump
//    (picked at random each time) is the critical one: 45.
//  * "Immune to Boombox Zombie's ability; cannot be affected by the ballad jam"  -> not applicable (no such zombie here).
//
// Not ported: Plant Food (a 400 / 200 damage thump on the 3x3 / 5x5), the Enforce-mint boost, level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: 400 to the 3x3 around it, 200 to the rest of the 5x5. Built as said.
[RegisterTypeInIl2Cpp]
public class PhatBeetDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The pulse drawn on the plant and the thump that lands on each zombie.
    public static GameObject PulsePrefab;
    public static GameObject TileHitPrefab;

    public PhatBeetDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update, not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Phat Beet", false);
        SetDescription("Phat Beet drops a bass line so heavy that every zombie around it feels it in their feet. Every so often the drop is a big one.", false);
        SetTooltip("Thumps all zombies in a 3x3 area for 15 damage every second. Every few thumps hits for 45.", false);

        // Wiki: 150 sun, recharge 5 s, 300 toughness. PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.EnforceMint;

        SetSeedPacketImage(CompleteCollectionMod.PhatBeetBundleId, "assets/plantrip/phatbeets/spr_seedpacket_phatbeets.png");
        SetPreviewImage(CompleteCollectionMod.PhatBeetBundleId, "assets/plantrip/phatbeets/spr_seedpacket_phatbeets.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "PhatBeet_Default",
            AssetBundleId = CompleteCollectionMod.PhatBeetBundleId,
            SkinPrefabId = "assets/plantrip/phatbeets/models/default/plant/phatbeets.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.PhatBeetBundleId,
                "assets/plantrip/phatbeets/models/default/effects/attack_pulse/attack_pulse.prefab",
                prefab => PulsePrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.PhatBeetBundleId,
                "assets/plantrip/phatbeets/models/default/effects/tile_hit_small/tile_hit_small.prefab",
                prefab => TileHitPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Phat Beet: effect prefabs not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<PhatBeetBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loop), attack (a use_action marker at frame 15 = the thump; exits into idle).
[RegisterTypeInIl2Cpp]
public class PhatBeetBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 15 damage, critical 45 on attacks 4-6; data: one thump a second (~100 ticks/sec).
    private const int Damage = 15;
    private const int CriticalDamage = 45;
    private const int ThumpTicks = 100;
    private const int CriticalMin = 4;
    private const int CriticalMax = 6;

    // The 3x3: the lane either side, 1.5 tiles either way of its middle.
    private const float ReachX = 120f;
    private const int ReachRows = 1;

    private const int CheckInterval = 5;
    private const int FailsafeTicks = 80;

    private int tick;
    private int cooldown;
    private int castTicks;
    private bool thumped;
    private int thumpCount;
    private int criticalAt;
    private bool skinApplied;

    #endregion

    #region Constructors

    public PhatBeetBehaviorController(IntPtr pointer) : base(pointer)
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
            criticalAt = UnityEngine.Random.Range(CriticalMin, CriticalMax + 1);
        }

        tick++;

        if (cooldown > 0)
        {
            cooldown--;
        }

        if (castTicks > 0)
        {
            castTicks++;
            if (!thumped && castTicks >= FailsafeTicks)
            {
                Thump();
            }

            if (castTicks >= 2 * FailsafeTicks)
            {
                castTicks = 0;
            }

            return;
        }

        if (cooldown <= 0 && tick % CheckInterval == 0 && AnyZombieInReach())
        {
            castTicks = 1;
            thumped = false;
            PlayAnimation("attack");
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castTicks > 0)
        {
            Thump();
        }
    }

    private bool AnyZombieInReach()
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable
                && Math.Abs(entry.Row - Plant.mRow) <= ReachRows
                && entry.Left < centerX + ReachX
                && entry.Right > centerX - ReachX)
            {
                return true;
            }
        }

        return false;
    }

    private void Thump()
    {
        if (thumped)
        {
            return;
        }

        thumped = true;
        cooldown = ThumpTicks;

        thumpCount++;
        bool critical = thumpCount >= criticalAt;
        if (critical)
        {
            thumpCount = 0;
            criticalAt = UnityEngine.Random.Range(CriticalMin, CriticalMax + 1);
        }

        var plantObject = Plant.mController?.gameObject;
        if (PhatBeetDefinition.PulsePrefab != null && plantObject != null)
        {
            ZombieClipEffect.SpawnAtWorld(PhatBeetDefinition.PulsePrefab, plantObject.transform.position, 1f);
        }

        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || Math.Abs(entry.Row - Plant.mRow) > ReachRows
                || entry.Left >= centerX + ReachX
                || entry.Right <= centerX - ReachX)
            {
                continue;
            }

            entry.Zombie.TakeDamage(critical ? CriticalDamage : Damage, DamageFlags.HitsShieldAndBody);

            if (PhatBeetDefinition.TileHitPrefab != null && entry.Zombie.mController != null && !entry.Zombie.IsDeadOrDying())
            {
                ZombieClipEffect.SpawnHit(entry.Zombie, PhatBeetDefinition.TileHitPrefab, 0.6f);
            }
        }
    }

    public override void Reset()
    {
        base.Reset();

        tick = 0;
        cooldown = 0;
        castTicks = 0;
        thumped = false;
        thumpCount = 0;
        skinApplied = false;
    }

    #endregion
}
