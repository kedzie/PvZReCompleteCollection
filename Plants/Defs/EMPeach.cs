using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// EMPeach - PvZ2 plant (Future), checked against https://plantsvszombies.wiki.gg/wiki/E.M.Peach_(PvZ2) and PLANTPROPERTIES.json (EMPeaDefault)
// + the ripped PAM (EMPEACH, EMPEACH_BLAST, EMPEACH_DAMAGE).
//
// Wiki vs code:
//  * 25 sun, recharge 25 s, starting recharge 15 s, single instant use, family Fila-mint -> same (data Cost 25, PacketCooldown 25, StartingCooldown 15).
//  * "Disables all mechanical zombies in the area for 10 s, except Zombots. The stun doubles if the target is slowed (chilled) and does not reset
//    on an already-stunned target"                                                -> DONE for the machines Replanted has: every Zamboni within
//    200 px (the data's ActivationRadius, about 2.5 tiles each way, any lane) is stopped dead for 10 s (20 s if it is chilled); one that is already
//    stopped is left alone. Replanted has no other machine zombie (no mech cones, football mechs, Zombots, yetis' sleds ...): the catapult
//    never moves anyway and the data does not list it.
//  * Area: the wiki says "5x5 without the four corner tiles" (radius 200 around its tile) -> a circle of 200 px.
//
// Not ported: Plant Food (the wiki says there is none), the Fila-mint boost (area 400, as level 7).
[RegisterTypeInIl2Cpp]
public class EMPeachDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The pulse's art (EMPEACH_BLAST, drawn on the plant) and the damage sparks on a machine (EMPEACH_DAMAGE).
    public static GameObject BlastPrefab;
    public static GameObject DamagePrefab;

    public EMPeachDefinition(IntPtr pointer) : base(pointer)
    {
        // Instant plant: its own update and the "attack" clip's marker drive it (same shape as Thyme Warp).
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("EMPeach", false);
        SetDescription("EMPeach lets out a pulse of electromagnetic energy that shuts down the machinery of every mechanical zombie around it.", false);
        SetTooltip("Stops Zambonis nearby for 10 seconds (20 if they are chilled). Single use.", false);

        // Wiki: 25 sun, recharge 25 s, starting recharge 15 s. PacketCooldown 25 -> m_refreshTime 2500 (~100 ticks/sec).
        m_seedCost = 25;
        m_versusCost = 25;
        m_health = 100;

        m_refreshTime = 2500;
        m_versusBaseRefreshTime = 2500;
        m_versusSuddenDeathRefreshTime = 625;

        m_mintFamily = MintFamily.FilaMint;

        SetSeedPacketImage(CompleteCollectionMod.EMPeachBundleId, "assets/plantrip/empeach/spr_seedpacket_empeach.png");
        SetPreviewImage(CompleteCollectionMod.EMPeachBundleId, "assets/plantrip/empeach/spr_seedpacket_empeach.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "EMPeach_Default",
            AssetBundleId = CompleteCollectionMod.EMPeachBundleId,
            SkinPrefabId = "assets/plantrip/empeach/models/default/plant/empeach.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.EMPeachBundleId,
                "assets/plantrip/empeach/models/default/effects/blast/blast.prefab",
                prefab => BlastPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.EMPeachBundleId,
                "assets/plantrip/empeach/models/default/effects/damage/damage.prefab",
                prefab => DamagePrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"EMPeach: effect prefabs not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<EMPeachBehaviorController>();
    }
}

// A machine held where it stands (it does not roll, so it cannot reach the plants).
public sealed class MachineStopEffect : ZombieEffect
{
    private readonly float pinX;
    private int ticksLeft;

    public MachineStopEffect(float pinX, int ticks)
    {
        this.pinX = pinX;
        ticksLeft = ticks;
    }

    public override void OnTick(Zombie zombie)
    {
        zombie.mPosX = pinX;
        if (--ticksLeft <= 0)
        {
            Done = true;
        }
    }
}

// The "attack" clip (30 fps): a use_action marker at frame 9 = the pulse; the bundle build bakes the OwnerDie event near its end that removes
// the plant.
[RegisterTypeInIl2Cpp]
public class EMPeachBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 10 s stun, doubled when the target is slowed; data ActivationRadius 200 (~100 ticks/sec).
    private const int StunTicks = 1000;
    private const float Radius = 200f;

    // Let the skin finish applying before asking it to play a clip.
    private const float StartDelaySeconds = 0.1f;
    private const float FallbackSeconds = 0.6f;
    private const float GiveUpSeconds = 8f;

    private float elapsed;
    private float startedAt = -1f;
    private bool started;
    private bool pulsed;

    #endregion

    #region Constructors

    public EMPeachBehaviorController(IntPtr pointer) : base(pointer)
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

        if (started && !pulsed && elapsed - startedAt >= FallbackSeconds)
        {
            Pulse();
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
        Pulse();
    }

    private void Pulse()
    {
        if (pulsed || Board == null)
        {
            return;
        }

        pulsed = true;

        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float centerY = plantRect.y + plantRect.height / 2f;

        // The pulse itself, drawn on the plant.
        var plantObject = Plant.mController?.gameObject;
        if (EMPeachDefinition.BlastPrefab != null && plantObject != null)
        {
            var blast = ZombieClipEffect.SpawnAtWorld(EMPeachDefinition.BlastPrefab, plantObject.transform.position, 2f);
            CentreOn(blast, plantObject);
        }

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            var zombie = entry.Zombie;
            if (!entry.Targetable || zombie.mZombieType != ZombieType.Zamboni)
            {
                continue;
            }

            var rect = zombie.GetZombieRect();
            float dx = rect.x + rect.width / 2f - centerX;
            float dy = rect.y + rect.height / 2f - centerY;
            if (dx * dx + dy * dy > Radius * Radius)
            {
                continue;
            }

            // Already stopped: not reset.
            int ticks = zombie.mChilledCounter > 0 ? StunTicks * 2 : StunTicks;
            if (!ZombieEffects.Attach(zombie, new MachineStopEffect(zombie.mPosX, ticks), ZombieEffectAttach.KeepExisting))
            {
                continue;
            }

            if (EMPeachDefinition.DamagePrefab != null && zombie.mController != null)
            {
                ZombieClipEffect.SpawnHit(zombie, EMPeachDefinition.DamagePrefab, 1.5f);
            }
        }
    }

    // The pulse's art hangs from an anchor about two rows below its middle: move it so its middle is on the plant's.
    private static void CentreOn(GameObject effect, GameObject plantObject)
    {
        var skin = plantObject.transform.Find("SpriteRendererSkin");
        if (effect != null && SpriteRendererSkin.TryGetArtBounds(skin != null ? skin : plantObject.transform, out var plantArt))
        {
            SpriteRendererSkin.CentreArtOn(effect.transform, plantArt.center);
        }
    }

    public override void Reset()
    {
        base.Reset();

        elapsed = 0f;
        startedAt = -1f;
        started = false;
        pulsed = false;
    }

    #endregion
}
