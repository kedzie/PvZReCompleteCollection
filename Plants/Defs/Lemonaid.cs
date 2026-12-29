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

// Lemon-Aid - PvZ2 plant, checked against https://plantsvszombies.wiki.gg/wiki/Lemonaid_(PvZ2) and
// PLANTPROPERTIES.json (LemonaidDefault) + the ripped PAM (LEMONAID, LEMONAID_PROJECTILE, LEMONAID_EFFECTS).
//
// Wiki vs code:
//  * 150 sun, recharge 20 s, starting recharge 10 s, 300 toughness, family Enlighten-mint -> same wiki numbers (the data's Cost 75 is an older
//    balance pass; the wiki wins).
//  * "Generates sun at regular intervals: 25 sun, every 14-16 s"                 -> DONE: a sun of 25 every 15 s (the sungenerate clip's
//    marker releases it), like the game's own sun plants (Primal Sunflower is the model).
//  * "Heals a damaged plant in its lane: 100 healing, 5 s heal cooldown"         -> DONE: every 5 s the most hurt plant of its lane that is at
//    or under 50% health (the data's TargetHPTriggerPercent 0.5; a plant PvZ2 keeps unhealable is left alone, as Aloe does) is healed for 100
//    (the healing clip's marker applies it). The healed plant gets the lemonade splash.
//  * "Revives a recently defeated plant in its lane (revival count 1 at level 1)" and "15% chance to grant Plant Food to healed plants" -> not
//    ported: the game has no revive / no Plant Food boost on a plant.
//
// Not ported: Plant Food (heals the whole lane, revives, +sun), the Enlighten-mint boost beyond the extra sun CoreLib already gives a sun plant.
//
// Plant Food (planting it on itself): wiki: 'Lemon Zest' massively speeds up the eight plants around it (no numbers).
// Built: their launch counters run about three times as fast for 8 s (guess); plants that time themselves on their own
// are not affected.
[RegisterTypeInIl2Cpp]
public class LemonaidDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The splash drawn on a healed plant (LEMONAID_EFFECTS).
    public static GameObject SplashPrefab;

    public LemonaidDefinition(IntPtr pointer) : base(pointer)
    {
        // Same trick as every other timed custom plant: the Shooter subclass makes the native update count mLaunchCounter down; the sun plant
        // produces its own sun from the controller (see Primal Sunflower).
        m_subClass = PlantSubClass.Shooter;

        m_entryStatus = ReloadedEntryStatus.Ready;

        // Makes sun, and a Vasebreaker level has none: never in a vase.
        m_notInVase = true;

        SetName("Lemon-Aid", false);
        SetDescription("Lemon-Aid pours cool, sweet sun-juice for the whole lawn and patches up a plant in its lane that has taken a beating.", false);
        SetTooltip("Makes 25 sun every 15 seconds and heals a plant in its lane that is down to half health.", false);

        // Wiki: 150 sun, recharge 20 s, 300 toughness. PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        // Sun every 14-16 s.
        m_launchRate = 1500;

        m_mintFamily = MintFamily.EnlightenMint;

        SetSeedPacketImage(CompleteCollectionMod.LemonaidBundleId, "assets/plantrip/lemonaid/spr_seedpacket_lemonaid.png");
        SetPreviewImage(CompleteCollectionMod.LemonaidBundleId, "assets/plantrip/lemonaid/spr_seedpacket_lemonaid.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Lemonaid_Default",
            AssetBundleId = CompleteCollectionMod.LemonaidBundleId,
            SkinPrefabId = "assets/plantrip/lemonaid/models/default/plant/lemonaid.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.LemonaidBundleId,
                "assets/plantrip/lemonaid/models/default/projectile_hit/projectile_hit.prefab",
                prefab => SplashPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Lemon-Aid: effect prefab not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<LemonaidBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loop), sungenerate (a use_action marker at frame 24 = the sun leaves), healing (a use_action marker
// at frame 10 = the heal lands). Both exit into idle.
[RegisterTypeInIl2Cpp]
public class LemonaidBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 100 healing, 5 s cooldown, only a plant at 50% or less (~100 ticks/sec).
    private const int HealAmount = 100;
    private const int HealCooldownTicks = 500;
    private const float HealTriggerFraction = 0.5f;
    private const int CheckInterval = 10;

    // How long the lemonade splash stays drawn.
    private const float SplashSeconds = 1.5f;

    private int tick;
    private int healCooldown;
    private bool healing;
    private int healingTicks;
    private bool skinApplied;

    #endregion

    #region Constructors

    public LemonaidBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // Native sun plants start with a first sun after RandRange(300, launchRate / 2) ticks.
    public override void PostInitialize()
    {
        base.PostInitialize();

        int upper = Math.Max(301, Plant.mLaunchRate / 2);
        Plant.mLaunchCounter = UnityEngine.Random.Range(300, upper);
    }

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        // The sun leaves on the sungenerate clip's marker.
        sunPending = true;
        PlayAnimation("sungenerate");
    }

    private bool sunPending;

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

        if (healCooldown > 0)
        {
            healCooldown--;
        }

        // A heal whose marker never arrived.
        if (healing && ++healingTicks > 150)
        {
            ApplyHeal();
        }

        if (!healing && healCooldown <= 0 && tick % CheckInterval == 0 && FindPatient() != null)
        {
            healing = true;
            healingTicks = 0;
            PlayAnimation("healing");
        }
    }

    // Both clips have a use_action marker: which one fired is whichever was started.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (sunPending)
        {
            sunPending = false;
            Board.AddCoin(Plant.mX, Plant.mY, CoinType.Sun, CoinMotion.FromPlant);

            // Same as CoreLib's own Sunflower: an active Enlighten-mint boost adds one more sun per cycle.
            if (bMintEffectActive)
            {
                Board.AddCoin(Plant.mX, Plant.mY, CoinType.Sun, CoinMotion.FromPlant);
            }

            return;
        }

        if (healing)
        {
            ApplyHeal();
        }
    }

    private void ApplyHeal()
    {
        healing = false;
        healCooldown = HealCooldownTicks;

        var patient = FindPatient();
        if (patient == null)
        {
            return;
        }

        patient.mPlantHealth = Math.Min(patient.mPlantMaxHealth, patient.mPlantHealth + HealAmount);

        if (LemonaidDefinition.SplashPrefab != null && patient.mController != null)
        {
            ZombieClipEffect.SpawnAtWorld(LemonaidDefinition.SplashPrefab, patient.mController.gameObject.transform.position, SplashSeconds);
        }
    }

    // The most hurt healable plant of her lane (herself included) at or under half health.
    private Plant FindPatient()
    {
        if (Board?.m_plants?.m_list == null)
        {
            return null;
        }

        Plant best = null;
        float bestFraction = float.MaxValue;
        foreach (var item in Board.m_plants.m_list)
        {
            var plant = item.mItem;
            if (plant == null
                || plant.mDead
                || plant.mRow != Plant.mRow
                || plant.mPlantMaxHealth <= 0
                || plant.mPlantHealth <= 0
                || plant.mPlantHealth > plant.mPlantMaxHealth * HealTriggerFraction
                || IsUnhealable(plant.mSeedType))
            {
                continue;
            }

            float fraction = (float)plant.mPlantHealth / plant.mPlantMaxHealth;
            if (fraction < bestFraction)
            {
                best = plant;
                bestFraction = fraction;
            }
        }

        return best;
    }

    // PvZ2's UnhealablePlants list, as far as this game has the plants (same as Aloe).
    private static bool IsUnhealable(SeedType seedType)
    {
        return seedType == SeedType.ExplodeONut
               || seedType == SeedType.Hypnoshroom
               || seedType == SeedType.Squash
               || seedType == ExplodeONutDefinition.PlantSeedType
               || seedType == StalliaDefinition.PlantSeedType
               || seedType == BambooSpartanDefinition.PlantSeedType;
    }

    public override void Reset()
    {
        base.Reset();

        tick = 0;
        healCooldown = 0;
        healing = false;
        healingTicks = 0;
        sunPending = false;
        skinApplied = false;
    }

    #endregion
}
