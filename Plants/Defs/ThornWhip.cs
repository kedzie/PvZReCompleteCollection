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

// Thorn Whip - PvZ2 plant, checked against https://plantsvszombies.wiki.gg/wiki/Thorn_Whip and PLANTPROPERTIES.json (ThornWhipDefault) + the
// ripped PAM (THORNWHIP, THORNWHIP_BACKEFFECTS, THORNWHIP_FRONTEFFECTS).
//
// Wiki vs code:
//  * 175 sun, recharge 14 s, starting recharge 13 s, family Enforce-mint, melee    -> same wiki numbers (data Cost 200, PacketCooldown 10 and 400
//    toughness are an older balance pass); toughness 300 (wiki).
//  * "Whip Strike: hits all zombies within two tiles ahead for 40 damage, with a 50% chance to stun. Cannot attack backward. Attack cooldown 2 s"
//                                                                              -> DONE: every 2 s, while a zombie is in the two tiles in front of
//    it, it whips (attack / attack2 alternate; the clip's marker lands the hit): every zombie of its lane within 175 px ahead (the data's trigger
//    rect) takes 40, and each has a 50% chance to be stunned for 1 s (the game's butter; machines and the like do not stun).
//  * "Thorn Guard: zombies that attack it take extra thorn damage" (data PassiveThornDamage 20 every 1 s) -> DONE: a zombie that is eating it takes
//    20 every second.
//
// GUESS: the stun length (the wiki's table gives 1 s and 0.5 s without saying which is which; 1 s taken).
//
// Not ported: Plant Food (the whip storm that knocks survivors into the next lanes), the Enforce-mint boost, level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: a flurry that damages and knocks survivors into adjacent lanes (no number).
// Built: 600 (guess) to the lane within 3.5 tiles, survivors change lane.
[RegisterTypeInIl2Cpp]
public class ThornWhipDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The vines drawn behind / in front of the plant while it whips.
    public static GameObject BackPrefab;
    public static GameObject FrontPrefab;

    public ThornWhipDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update, not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Thorn Whip", false);
        SetDescription("Thorn Whip lashes everything within reach, and anything foolish enough to bite him pricks its tongue on the thorns.", false);
        SetTooltip("Whips all zombies up to two tiles ahead for 40 damage (a chance to stun). Zombies that bite him take thorn damage.", false);

        // Wiki: 175 sun, recharge 14 s, 300 toughness. PacketCooldown 14 -> m_refreshTime 1400 (~100 ticks/sec).
        m_seedCost = 175;
        m_versusCost = 175;
        m_health = 300;

        m_refreshTime = 1400;
        m_versusBaseRefreshTime = 1400;
        m_versusSuddenDeathRefreshTime = 350;

        m_mintFamily = MintFamily.EnforceMint;

        SetSeedPacketImage(CompleteCollectionMod.ThornWhipBundleId, "assets/plantrip/thornwhip/spr_seedpacket_thornwhip.png");
        SetPreviewImage(CompleteCollectionMod.ThornWhipBundleId, "assets/plantrip/thornwhip/spr_seedpacket_thornwhip.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "ThornWhip_Default",
            AssetBundleId = CompleteCollectionMod.ThornWhipBundleId,
            SkinPrefabId = "assets/plantrip/thornwhip/models/default/plant/thornwhip.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.ThornWhipBundleId,
                "assets/plantrip/thornwhip/models/default/effects/back/back.prefab",
                prefab => BackPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.ThornWhipBundleId,
                "assets/plantrip/thornwhip/models/default/effects/front/front.prefab",
                prefab => FrontPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Thorn Whip: effect prefabs not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ThornWhipBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loop), attack and attack2 (each with a use_action marker = the lash lands; exit into idle).
[RegisterTypeInIl2Cpp]
public class ThornWhipBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 40 damage, 50% stun, 2 s between whips; data trigger rect 175 px ahead, thorns 20 a second (~100 ticks/sec).
    private const int Damage = 40;
    private const float StunChance = 0.5f;
    private const int StunTicks = 100;
    private const int WhipCooldownTicks = 200;
    private const float ReachAhead = 175f;
    private const float ReachBehind = 15f;
    private const int ThornDamage = 20;
    private const int ThornTicks = 100;

    private const int CheckInterval = 5;
    private const int FailsafeTicks = 60;

    private int tick;
    private int cooldown;
    private int castTicks;
    private bool landed;
    private bool second;
    private int thornCooldown;
    private bool skinApplied;

    #endregion

    #region Constructors

    public ThornWhipBehaviorController(IntPtr pointer) : base(pointer)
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

        if (cooldown > 0)
        {
            cooldown--;
        }

        if (thornCooldown > 0)
        {
            thornCooldown--;
        }

        if (tick % CheckInterval == 0)
        {
            PrickBiters();
        }

        if (castTicks > 0)
        {
            castTicks++;
            if (!landed && castTicks >= FailsafeTicks)
            {
                Lash();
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
            landed = false;
            second = !second;
            PlayAnimation(second ? "attack2" : "attack");
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castTicks > 0)
        {
            Lash();
        }
    }

    private bool InReach(ZombieSnapshot.Entry entry, float plantRight, float plantLeft)
    {
        return entry.Targetable
               && entry.Row == Plant.mRow
               && entry.Right > plantLeft - ReachBehind
               && entry.Left < plantRight + ReachAhead;
    }

    private bool AnyZombieInReach()
    {
        var plantRect = Plant.GetPlantRect();
        float plantLeft = plantRect.x;
        float plantRight = plantRect.x + plantRect.width / 2f;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (InReach(entry, plantRight, plantLeft))
            {
                return true;
            }
        }

        return false;
    }

    private void Lash()
    {
        if (landed)
        {
            return;
        }

        landed = true;
        cooldown = WhipCooldownTicks;

        var plantObject = Plant.mController?.gameObject;
        if (plantObject != null)
        {
            if (ThornWhipDefinition.BackPrefab != null)
            {
                ZombieClipEffect.SpawnAtWorld(ThornWhipDefinition.BackPrefab, plantObject.transform.position, 1.5f);
            }

            if (ThornWhipDefinition.FrontPrefab != null)
            {
                ZombieClipEffect.SpawnAtWorld(ThornWhipDefinition.FrontPrefab, plantObject.transform.position, 1.5f);
            }
        }

        var plantRect = Plant.GetPlantRect();
        float plantLeft = plantRect.x;
        float plantRight = plantRect.x + plantRect.width / 2f;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!InReach(entry, plantRight, plantLeft))
            {
                continue;
            }

            entry.Zombie.TakeDamage(Damage, DamageFlags.HitsShieldAndBody);

            if (!entry.Zombie.IsDeadOrDying() && UnityEngine.Random.value < StunChance)
            {
                ZombieStun.Apply(entry.Zombie, StunTicks);
            }
        }
    }

    // Thorn Guard: a zombie that is eating the plant takes thorn damage every second.
    private void PrickBiters()
    {
        if (thornCooldown > 0)
        {
            return;
        }

        var plantRect = Plant.GetPlantRect();
        bool any = false;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != Plant.mRow || !entry.Zombie.mIsEating)
            {
                continue;
            }

            if (!plantRect.Overlaps(entry.Zombie.GetZombieAttackRect()))
            {
                continue;
            }

            entry.Zombie.TakeDamage(ThornDamage, DamageFlags.HitsShieldAndBody | DamageFlags.DoesntCauseFlash);
            any = true;
        }

        if (any)
        {
            thornCooldown = ThornTicks;
        }
    }

    public override void Reset()
    {
        base.Reset();

        tick = 0;
        cooldown = 0;
        castTicks = 0;
        landed = false;
        second = false;
        thornCooldown = 0;
        skinApplied = false;
    }

    #endregion
}
