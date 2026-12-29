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

// Headbutter Lettuce - PvZ2 plant (8.5.1), checked against https://plantsvszombies.wiki.gg/wiki/Headbutter_Lettuce and PLANTPROPERTIES.json
// (HeadbutterDefault) + the ripped PAM (HEADBUTTER_LETTUCE, HEADBUTTERLETTUCE_HITFX).
//
// Wiki vs code:
//  * 175 sun, recharge 7 s, toughness 900, family Enforce-mint                 -> same (Cost 175, PacketCooldown 7, Hitpoints 900).
//  * "deals heavy close ranged damage to zombies both in front and behind him in a similar manner to Bonk Choy", Damage 100,
//    "1 Tile to the Left and Right", single target, attack rate 0.5 s          -> DONE: every 0.53 s (the length of his 16-frame bash
//    clip) he bashes ONE zombie of his lane within a tile in front or behind him for 100, and the damage lands on the clip's own
//    marker. Data trigger rect: x -98..+107, y -60..+10 (his lane); a zombie that overlaps it is a target.
//  * "10 % chance to butter the zombies he attacks", Stun 8 s (data ButterChance 0.1, ButterDuration 8) -> DONE with the game's own
//    butter (Zombie.ApplyButter, lifted to 8 s): the zombie stops walking and chewing, as Kernel-pult's butter does. The data's
//    butter is a lobbed butter pat; here the stun is applied at once to the zombie he hit and the PAM's hit effect
//    (HEADBUTTERLETTUCE_HITFX) plays on it.
//  * Jester / Parasol zombies deflect butter                                   -> neither exists in Replanted.
//
// Not ported: Plant Food (bashes and throws butter at the surrounding area), the Enforce-mint boost, level-ups, Mastery, the 3-pat
// butter of the Plant Food, which side he bashes first.
//
// Plant Food (planting it on itself): wiki: hits everything within 3 tiles on its lane and throws up to 9 butters.
// Built: 300 (guess) and nine butters of 8 s, each lobbed at its zombie.
[RegisterTypeInIl2Cpp]
public class HeadbutterLettuceDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The bash's hit effect (HEADBUTTERLETTUCE_HITFX, clip "animation"), drawn on the zombie.
    public static GameObject HitPrefab;

    public HeadbutterLettuceDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Headbutter Lettuce", false);
        SetDescription("Headbutter Lettuce yawns. \"Oh, is it that time? Time to headbutt zombies? Let me put on my butting face and I'll be right out!\" He's a champ.", false);
        SetTooltip("Bashes the zombies in front of and behind him, and sometimes butters them.", false);

        // PvZ2 HeadbutterDefault: Cost 175, Hitpoints 900, PacketCooldown 7 -> m_refreshTime 700 (~100 ticks/sec).
        m_seedCost = 175;
        m_versusCost = 175;
        m_health = 900;

        m_refreshTime = 700;
        m_versusBaseRefreshTime = 700;
        m_versusSuddenDeathRefreshTime = 175;

        // One bash clip is 16 frames at 30 fps = 0.53 s.
        m_launchRate = 53;

        m_mintFamily = MintFamily.EnforceMint;

        SetSeedPacketImage(CompleteCollectionMod.HeadbutterLettuceBundleId, "assets/plantrip/headbutter_lettuce/spr_seedpacket_headbutter_lettuce.png");
        SetPreviewImage(CompleteCollectionMod.HeadbutterLettuceBundleId, "assets/plantrip/headbutter_lettuce/spr_seedpacket_headbutter_lettuce.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "HeadbutterLettuce_Default",
            AssetBundleId = CompleteCollectionMod.HeadbutterLettuceBundleId,
            SkinPrefabId = "assets/plantrip/headbutter_lettuce/models/default/plant/headbutter_lettuce.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.HeadbutterLettuceBundleId,
                "assets/plantrip/headbutter_lettuce/models/default/effects/hitfx/hitfx.prefab",
                prefab => HitPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[HeadbutterLettuce] hit effect not loaded: {e.Message}");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<HeadbutterLettuceBehaviorController>();
    }
}

// Each bash is one launch-counter beat: pick a zombie (nearest ahead, else nearest behind; the sides alternate when both have one),
// play the clip for that side, and hit on the clip's marker (ExecuteAttack). No marker within FallbackTicks: hit anyway.
[RegisterTypeInIl2Cpp]
public class HeadbutterLettuceBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2 trigger rect, in board pixels from the plant's origin: x -98..+107 (a tile either side), his own lane.
    private const float ReachBehind = 98f;
    private const float ReachAhead = 107f;

    private const int BashDamage = 100;

    // PvZ2 ButterChance 0.1, ButterDuration 8 s (~100 ticks/sec).
    private const float ButterChance = 0.1f;
    private const int ButterTicks = 800;

    // The clip is 16 frames at 30 fps = ~53 ticks; the marker normally fires well before this.
    private const int FallbackTicks = 30;

    // Clip names of the two sides; "attack" is the bash to the right (towards the zombies), "attack2" to the left.
    private const string ClipAhead = "attack";
    private const string ClipBehind = "attack2";

    private Zombie pending;
    private int pendingTicks;
    private bool lastWasAhead;

    #endregion

    #region Constructors

    public HeadbutterLettuceBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (pending != null)
        {
            return;
        }

        // One pass over the shared zombie list: the nearest zombie ahead and the nearest behind.
        Zombie front = null;
        Zombie back = null;
        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var candidate = entry.mItem;
            if (candidate == null
                || (candidate.mRow != Plant.mRow && candidate.mZombieType != ZombieType.Boss)
                || candidate.IsDeadOrDying()
                || candidate.mMindControlled
                || !candidate.EffectedByDamage(DamageRangeFlags.Ground))
            {
                continue;
            }

            float dx = candidate.mPosX - Plant.mX;
            if (dx > ReachAhead || dx < -ReachBehind)
            {
                continue;
            }

            if (dx >= 0f)
            {
                if (front == null || candidate.mPosX < front.mPosX)
                {
                    front = candidate;
                }
            }
            else if (back == null || candidate.mPosX > back.mPosX)
            {
                back = candidate;
            }
        }

        bool ahead = front != null && (back == null || !lastWasAhead);
        var target = ahead ? front : back;
        if (target == null)
        {
            return;
        }

        lastWasAhead = ahead;
        pending = target;
        pendingTicks = 0;
        PlayAnimation(ahead ? ClipAhead : ClipBehind);
    }

    // The clip's own marker: the bash lands.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();
        Bash();
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (pending == null)
        {
            return;
        }

        pendingTicks++;
        if (pendingTicks >= FallbackTicks)
        {
            Bash();
        }
    }

    private void Bash()
    {
        var target = pending;
        pending = null;
        pendingTicks = 0;
        if (target == null || target.IsDeadOrDying())
        {
            return;
        }

        DamageZombie(target, BashDamage, 0);
        if (target.IsDeadOrDying())
        {
            return;
        }

        if (HeadbutterLettuceDefinition.HitPrefab != null)
        {
            ZombieClipEffect.Spawn(target, HeadbutterLettuceDefinition.HitPrefab, "animation", 1f);
        }

        if (UnityEngine.Random.value < ButterChance)
        {
            // The game's butter (it skips what cannot be buttered), lifted to PvZ2's 8 s.
            target.ApplyButter();
            if (target.mButteredCounter > 0)
            {
                target.mButteredCounter = Math.Max(target.mButteredCounter, ButterTicks);
            }
        }
    }

    public override void Reset()
    {
        base.Reset();

        pending = null;
        pendingTicks = 0;
        lastWasAhead = false;
    }

    #endregion
}
