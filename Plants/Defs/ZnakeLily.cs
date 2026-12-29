using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Plants.ZombieCards;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Znake Lily - PvZ2 plant (Enchant-mint), checked against https://plantsvszombies.wiki.gg/wiki/Znake_Lily and PLANTPROPERTIES.json (ZnakeLilyDefault)
// + PROJECTILETYPES.json (ZnakeLilyProjectileDefault) + the ripped PAM (ZNAKELILY, ZNAKELILY_PROJECTILE).
//
// Wiki vs code:
//  * 200 sun, recharge 45 s, 300 toughness, damage 100 (to what it cannot transform), attack recharge 9 s, family Enchant-mint -> same wiki numbers
//    (the data's Cost 125 / PacketCooldown 10 / 6 s attack are an older balance pass; the wiki wins).
//  * "Tornados transform zombies within three columns of it, in any lane, into Zomboids"
//                                                                              -> DONE: every 9 s, when a zombie it can charm is within three tiles ahead
//    of it (any lane), it casts (the attack clip's marker releases the tornado) and every such zombie in that area is hypnotized: it turns round
//    and fights for the plants, as the Zomboids do. (Replanted has no plant Zomboids; the hypnosis the game already has is the closest thing: the
//    zombie keeps its own look and health.)
//  * "Cannot transform Gargantuar variants, Pianist, General Zombies, Roman Healer, Zombie Medusa. Those take the 100 damage instead."
//                                                                              -> the Gargantuars, the boss and the machines (Zamboni, catapult,
//    bobsled) take 100 damage instead of being charmed.
//
// Not ported: Plant Food (five tornados that make Zomboids of several kinds, 1000 damage), the Enchant-mint boost.
//
// Plant Food (planting it on itself): wiki: several tornadoes turn zombies into plant zomboids. Built: five of its
// usual tornadoes on random zombies.
[RegisterTypeInIl2Cpp]
public class ZnakeLilyDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The tornado (ZNAKELILY_PROJECTILE), drawn on every zombie it charms.
    public static GameObject TornadoPrefab;

    public ZnakeLilyDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update, not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Znake Lily", false);
        SetDescription("Znake Lily whips up a tornado of pure enchantment: the zombies it sweeps up come out the other side on your side.", false);
        SetTooltip("Every 9 seconds, charms the zombies within three tiles ahead of it, in any lane (big ones take 100 damage instead).", false);

        // Wiki: 200 sun, recharge 45 s, 300 toughness. PacketCooldown 45 -> m_refreshTime 4500 (~100 ticks/sec).
        m_seedCost = 200;
        m_versusCost = 200;
        m_health = 300;

        m_refreshTime = 4500;
        m_versusBaseRefreshTime = 4500;
        m_versusSuddenDeathRefreshTime = 1125;

        m_mintFamily = MintFamily.EnchantMint;

        SetSeedPacketImage(CompleteCollectionMod.ZnakeLilyBundleId, "assets/plantrip/znakelily/spr_seedpacket_znakelily.png");
        SetPreviewImage(CompleteCollectionMod.ZnakeLilyBundleId, "assets/plantrip/znakelily/spr_seedpacket_znakelily.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "ZnakeLily_Default",
            AssetBundleId = CompleteCollectionMod.ZnakeLilyBundleId,
            SkinPrefabId = "assets/plantrip/znakelily/models/default/plant/znakelily.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.ZnakeLilyBundleId,
                "assets/plantrip/znakelily/models/default/projectile/projectile.prefab",
                prefab => TornadoPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Znake Lily: effect prefab not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ZnakeLilyBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loop), attack (a use_action marker at frame 20 = the tornado leaves; exits into idle).
[RegisterTypeInIl2Cpp]
public class ZnakeLilyBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 9 s between casts, 100 damage to what it cannot charm (~100 ticks/sec); three tiles of 80 px.
    private const int CastCooldownTicks = 900;
    private const int Damage = 100;
    private const float ReachAhead = 240f;
    private const float ReachBehind = 20f;

    private const int CheckInterval = 5;
    private const int FailsafeTicks = 80;

    private int tick;
    private int cooldown;
    private int castTicks;
    private bool cast;
    private bool skinApplied;

    #endregion

    #region Constructors

    public ZnakeLilyBehaviorController(IntPtr pointer) : base(pointer)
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

        if (castTicks > 0)
        {
            castTicks++;
            if (!cast && castTicks >= FailsafeTicks)
            {
                Cast();
            }

            if (castTicks >= 2 * FailsafeTicks)
            {
                castTicks = 0;
            }

            return;
        }

        if (cooldown <= 0 && tick % CheckInterval == 0 && AnyCharmable())
        {
            castTicks = 1;
            cast = false;
            PlayAnimation("attack");
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castTicks > 0)
        {
            Cast();
        }
    }

    // In the three tiles ahead, in any lane.
    private bool InArea(ZombieSnapshot.Entry entry, float plantLeft, float plantRight)
    {
        return entry.Targetable && entry.Right > plantLeft - ReachBehind && entry.Left < plantRight + ReachAhead;
    }

    private static bool IsBig(Zombie zombie)
    {
        switch (zombie.mZombieType)
        {
            case ZombieType.Gargantuar:
            case ZombieType.RedeyeGargantuar:
            case ZombieType.Boss:
            case ZombieType.Zamboni:
            case ZombieType.Catapult:
            case ZombieType.Bobsled:
                return true;
            default:
                return !ZombieLaneLure.CanBeMoved(zombie);
        }
    }

    private bool AnyCharmable()
    {
        var plantRect = Plant.GetPlantRect();
        float plantLeft = plantRect.x;
        float plantRight = plantRect.x + plantRect.width / 2f;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (InArea(entry, plantLeft, plantRight))
            {
                return true;
            }
        }

        return false;
    }

    private void Cast()
    {
        if (cast)
        {
            return;
        }

        cast = true;
        cooldown = CastCooldownTicks;

        var plantRect = Plant.GetPlantRect();
        float plantLeft = plantRect.x;
        float plantRight = plantRect.x + plantRect.width / 2f;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!InArea(entry, plantLeft, plantRight))
            {
                continue;
            }

            Transform(entry.Zombie);
        }
    }

    // One tornado (also the Plant Food's).
    internal void Transform(Zombie zombie)
    {
        if (IsBig(zombie))
        {
            zombie.TakeDamage(Damage, DamageFlags.HitsShieldAndBody);
        }
        else
        {
            ZombieCardUtils.Hypnotize(zombie);
        }

        if (ZnakeLilyDefinition.TornadoPrefab != null && zombie.mController != null && !zombie.IsDeadOrDying())
        {
            ZombieClipEffect.SpawnHit(zombie, ZnakeLilyDefinition.TornadoPrefab, 1.2f);
        }
    }

    public override void Reset()
    {
        base.Reset();

        tick = 0;
        cooldown = 0;
        castTicks = 0;
        cast = false;
        skinApplied = false;
    }

    #endregion
}
