using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Plants.ZombieCards;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Perfume-shroom - PvZ2 plant (Jurassic Marsh), checked against https://plantsvszombies.wiki.gg/wiki/Perfume-shroom and PLANTPROPERTIES.json
// (PerfumeShroomDefault) + the ripped PAM (PERFSHROOM, PERFSHROOM_CLOUDS).
//
// Wiki vs code:
//  * 150 sun, recharge 30 s, starting recharge 20 s, single instant use, area = its lane, family Ail-mint -> same (data Cost 150, PacketCooldown
//    30, StartingCooldown 20, ExplodeType row). Toughness 300 (data).
//  * "Charms all dinosaurs in its lane so they fight for the plants until they leave the lawn. Update 12.5.1: if the lane has no dinosaurs, it
//    spawns a charmed Raptor at a random position and duration."                  -> ADAPTED: Replanted has no dinosaurs, so it always does the
//    second half: it puffs perfume down its lane and a charmed "raptor" bursts out of the ground in front of it - a hypnotized Football Zombie
//    (the fast, tough rusher of this game) - which fights for the plants for 10 s (the data's RaptorTimeout) and then leaves (is removed).
//  * The China version's "zombies in the lane move back four to five tiles" is not ported.
//
// GUESS: the Football Zombie standing in for the Raptor (and the 10 s it stays).
//
// Not ported: Plant Food (spawns a Raptor in a lane with no enemy dinosaurs - what the plant already does here), the Ail-mint boost.
[RegisterTypeInIl2Cpp]
public class PerfumeShroomDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The perfume clouds drawn along the lane.
    public static GameObject CloudsPrefab;

    public PerfumeShroomDefinition(IntPtr pointer) : base(pointer)
    {
        // Instant plant: its own update and the "attack" clip's marker drive it (same shape as Thyme Warp).
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Perfume-shroom", false);
        SetDescription("Perfume-shroom's irresistible scent charms the beasts of the lane. With no beast around, one answers the call anyway.", false);
        SetTooltip("Calls a charmed raptor (a hypnotized Football Zombie) that fights for you for 10 seconds. Single use.", false);

        // Wiki: 150 sun, recharge 30 s. PacketCooldown 30 -> m_refreshTime 3000 (~100 ticks/sec).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 3000;
        m_versusBaseRefreshTime = 3000;
        m_versusSuddenDeathRefreshTime = 750;

        m_mintFamily = MintFamily.AilMint;

        SetSeedPacketImage(CompleteCollectionMod.PerfumeShroomBundleId, "assets/plantrip/perfshroom/spr_seedpacket_perfshroom.png");
        SetPreviewImage(CompleteCollectionMod.PerfumeShroomBundleId, "assets/plantrip/perfshroom/spr_seedpacket_perfshroom.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "PerfumeShroom_Default",
            AssetBundleId = CompleteCollectionMod.PerfumeShroomBundleId,
            SkinPrefabId = "assets/plantrip/perfshroom/models/default/plant/perfshroom.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.PerfumeShroomBundleId,
                "assets/plantrip/perfshroom/models/default/effects/clouds/clouds.prefab",
                prefab => CloudsPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Perfume-shroom: effect prefab not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<PerfumeShroomBehaviorController>();
    }
}

// A charmed helper that leaves after its time is up.
public sealed class CharmedLeaveEffect : ZombieEffect
{
    private int ticksLeft;

    public CharmedLeaveEffect(int ticks)
    {
        ticksLeft = ticks;
    }

    public override void OnTick(Zombie zombie)
    {
        if (--ticksLeft > 0)
        {
            return;
        }

        Done = true;
        if (!zombie.IsDeadOrDying())
        {
            zombie.TakeDamage(30000, DamageFlags.HitsShieldAndBody);
        }
    }
}

// The "attack" clip (30 fps): a use_action marker at frame 11 = the perfume goes out; the bundle build bakes the OwnerDie event near its end
// that removes the plant.
[RegisterTypeInIl2Cpp]
public class PerfumeShroomBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Data RaptorTimeout 10 s (~100 ticks/sec).
    private const int CharmTicks = 1000;

    // Let the skin finish applying before asking it to play a clip.
    private const float StartDelaySeconds = 0.1f;
    private const float FallbackSeconds = 0.8f;
    private const float GiveUpSeconds = 8f;

    private float elapsed;
    private float startedAt = -1f;
    private bool started;
    private bool puffed;

    #endregion

    #region Constructors

    public PerfumeShroomBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void Update()
    {
        base.Update();

        elapsed += Time.deltaTime;

        if (!started && elapsed >= StartDelaySeconds && IsSkinApplied)
        {
            started = true;
            startedAt = elapsed;
            PlayAnimation("attack");
        }

        if (started && !puffed && elapsed - startedAt >= FallbackSeconds)
        {
            Puff();
        }

        if (elapsed >= GiveUpSeconds)
        {
            elapsed = float.MinValue;
            Plant.Die();
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();
        Puff();
    }

    private void Puff()
    {
        if (puffed || Board == null)
        {
            return;
        }

        puffed = true;

        var plantObject = Plant.mController?.gameObject;
        if (PerfumeShroomDefinition.CloudsPrefab != null && plantObject != null)
        {
            ZombieClipEffect.SpawnAtWorld(PerfumeShroomDefinition.CloudsPrefab, plantObject.transform.position, 3f);
        }

        // The charmed "raptor": a hypnotized Football Zombie one tile in front of the plant (or at the last tile).
        int column = Math.Min(Plant.mPlantCol + 1, 8);
        var raptor = ZombieCardUtils.SpawnHypnotizedZombie(Board, ZombieType.Football, column, Plant.mRow, true);
        if (raptor != null)
        {
            ZombieEffects.Attach(raptor, new CharmedLeaveEffect(CharmTicks), ZombieEffectAttach.KeepExisting);
        }
    }

    public override void Reset()
    {
        base.Reset();

        elapsed = 0f;
        startedAt = -1f;
        started = false;
        puffed = false;
    }

    #endregion
}
