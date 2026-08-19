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

// Thyme Warp - PvZ2 plant (Neon Mixtape Tour), checked against https://plantsvszombies.wiki.gg/wiki/Thyme_Warp and
// PLANTPROPERTIES.json (ThymeWarpDefault) + the ripped PAM (THYMEWARP, THYMEWARP_ZOMBIE_WARP).
//
// Wiki vs code:
//  * 100 sun, recharge 90 s, instant, single use, "full board"                -> same (Cost 100, PacketCooldown 90, IsInstant /
//    IsConsumable, Hitpoints 300). The data's StartingCooldown 45 (a level opens with the card half recharged) is not ported.
//  * "When planted, it returns all zombies to their starting positions (the ninth column of the lawn) and restores them to full
//    health"                                                                  -> DONE (ZombieWarp): every zombie on the lawn is
//    taken out of time, put back in the ninth column and healed. The timeline is the data's: 0.1 s before it starts, 2.5 s warp-out,
//    3 s gone, 2.5 s warp-in (8.1 s lost per zombie). The zombie stays where it stands for the first 0.5 s while the warp-out
//    light rings play on it, then vanishes; it re-appears in the ninth column with the warp-in rings and waits there until they
//    are over. The data's ConditionsRemovedByWarping (chill, freeze, stun, butter, ...) are cleared when it vanishes (the ones
//    Replanted has: butter, chill, ice trap).
//  * "Thyme Warp will not restore armor if a zombie already lost it"         -> same (armour that is still on is restored to its
//    full health, armour already gone stays gone).
//  * "nor can it restore an Imp that was already thrown by a Gargantuar"      -> NOT ported (a thrown Imp is warped like any other
//    zombie); likewise zombies that arrive in the middle of the lawn (grave zombies) are simply put back like the rest.
//  * "very long ability animation" (the wiki's strategy text lets a Primal Potato Mine arm during it)  -> the "attack" clip is
//    212 frames at 30 fps = 7 s; the plant stays on its tile until it has played out (OwnerDie removes it).
//  * Sound: the rewind sound is baked into the "attack" clip from the PAM (frame +1). The wiki lists a second sound for "the
//    zombies appearing in the ninth column": it is not in the PAM, so it is not played (no code-driven sounds for effects).
//
// Not ported: the Chinese version's caps (5 zombies; 7 at the top level) and its 60 % "time-space turbulence" that destroys warped
// zombies; level-ups; the Contain-mint boost; a thrown Imp (above); not warped at all (a deliberate exclusion, see
// ZombieWarp.CanBeWarped): gravestones, the boss, bungees, Zambonis, catapults, diggers (they have no sensible
// "starting position"), and zombies not yet on the lawn (still queued off the right edge) - they are on their way anyway.
[RegisterTypeInIl2Cpp]
public class ThymeWarpDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public ThymeWarpDefinition(IntPtr pointer) : base(pointer)
    {
        // Instant plant: no launch counter, the controller drives everything from its own Update and from the Animation Event
        // baked into its "attack" clip (same shape as Hurrikale).
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Thyme Warp", false);
        SetDescription("Thyme Warp rewinds time: every zombie on the lawn is swept back to where it started and made whole again - and loses about eight seconds doing it.", false);
        SetTooltip("Sends every zombie back to the start of the lawn at full health, and holds them there for about 8 seconds.", false);

        // PvZ2 ThymeWarpDefault: Cost 100, Hitpoints 300, PacketCooldown 90, IsInstant / IsConsumable.
        // PacketCooldown 90 -> m_refreshTime 9000 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 100;
        m_versusCost = 100;
        m_health = 300;

        m_refreshTime = 9000;
        m_versusBaseRefreshTime = 9000;
        m_versusSuddenDeathRefreshTime = 2250;

        // PvZ2 family: Contain-mint.
        m_mintFamily = MintFamily.ContainMint;

        SetSeedPacketImage(CompleteCollectionMod.ThymeWarpBundleId, "assets/plantrip/thymewarp/spr_seedpacket_thymewarp.png");
        SetPreviewImage(CompleteCollectionMod.ThymeWarpBundleId, "assets/plantrip/thymewarp/spr_seedpacket_thymewarp.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "ThymeWarp_Default",
            AssetBundleId = CompleteCollectionMod.ThymeWarpBundleId,
            SkinPrefabId = "assets/plantrip/thymewarp/models/default/plant/thymewarp.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.ThymeWarpBundleId,
            "assets/plantrip/thymewarp/models/default/effects/zombie_warp/zombie_warp.prefab",
            prefab => ZombieWarp.RingsPrefab = prefab);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ThymeWarpBehaviorController>();
    }
}

// The "attack" clip (30 fps, 212 frames) has the PlaySound event at +1, a PAM use_action marker at +0 (the rewind starts; the
// bundle build bakes an ExecuteAttack event there) and an OwnerDie event near its end that removes the plant.
[RegisterTypeInIl2Cpp]
public class ThymeWarpBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Let the skin finish applying before asking it to play a clip.
    private const float StartDelaySeconds = 0.1f;

    // If the marker's event has not fired this long after the clip started (an Animation Event on the very first frame is easy to
    // miss), the rewind starts anyway. PvZ2: TimeBeforeWarpStart 0.1 s.
    private const float FallbackSeconds = 0.6f;

    // Safety net only: if the OwnerDie event never fires, remove the plant anyway (the clip is 7 s).
    private const float GiveUpSeconds = 15f;

    private float elapsed;
    private float startedAt = -1f;
    private bool started;
    private bool warped;

    #endregion

    #region Constructors

    public ThymeWarpBehaviorController(IntPtr pointer) : base(pointer)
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

        if (started && !warped && elapsed - startedAt >= FallbackSeconds)
        {
            Warp();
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
        Warp();
    }

    private void Warp()
    {
        if (warped)
        {
            return;
        }

        warped = true;
        ZombieWarp.Begin(Board);
    }

    public override void Reset()
    {
        base.Reset();

        elapsed = 0f;
        startedAt = -1f;
        started = false;
        warped = false;
    }

    #endregion
}
