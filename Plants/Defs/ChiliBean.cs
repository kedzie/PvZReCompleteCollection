using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Chili Bean - PvZ2 plant, checked against https://plantsvszombies.wiki.gg/wiki/Chili_Bean_(PvZ2) and PLANTPROPERTIES.json
// (ChilibeanDefault) + the ripped PAM (CHILIBEAN, CHILIBEAN_GAS_ATTACK, CHILIBEAN_STUN_CLOUD).
//
// Wiki vs code:
//  * 50 sun, recharge 20 s, 300 toughness                                   -> same (PacketCooldown 20, Hitpoints 300).
//  * Usage "on being eaten": "When eaten by most zombies, they are stunned for 1.5 seconds and destroyed, releasing gasses that
//    stun other zombies for 7.5 seconds"                                    -> DONE: the moment a zombie of his lane bites
//    him (same overlap Stallia uses: the zombie is eating, or its bite rect reaches him) the bean is gone and the eater is
//    stunned 1.5 s with the game's butter immobiliser (Zombie.ApplyButter, as Stunion/Stallia/Tumbleweed); when the 1.5 s are
//    over it is destroyed (1800 damage to shield + body: the Chinese version's number, "destroyed" on the international
//    wiki; the data's 500 would leave armoured zombies standing) and the gas bursts out BEHIND it (the bundle's "gas" effect,
//    which extends to the right of its origin): every zombie of that lane within ZombieChiliGas.GasReach behind the eater is
//    stunned 7.5 s (data: StunDuration 7, the wiki's 5.7.1 patch made it 7.5 - the wiki wins) and wears the green "stun
//    cloud" bubble (CHILIBEAN_STUN_CLOUD: grow-in, two wobble clips repeated, pop-out) for as long as it is stunned.
//  * "If the zombie who ate him is defeated before it can release gas, it will not do so, wasting the Chili Bean"
//                                                                            -> same (a zombie killed during its 1.5 s stun
//    releases nothing).
//  * "He generally doesn't apply his ability to mechanical enemies"         -> a zombie the game's butter does not work on is
//    not stunned (machines, as with Stunion); Zamboni / Catapult / Bobsled never bite so they never trigger it anyway.
//
// Guesses (the wiki and the data give no figure): the gas's reach (3 tiles behind the eater; the art is about 5 tiles wide
// around its origin, mostly on the right) and that it covers the eater's own lane only (the art is about 1.7 tiles tall, and
// the wiki's strategy text talks about "the lane behind him").
//
// Not ported: Plant Food (clones himself onto random tiles), the Ail-mint boost, the idle gas puff ("if not eaten, he will
// release his own gas once in a while as part of an idle animation" - the art has it in idle2/idle3, as a pose only), level
// upgrades, Mastery, the zombie-facing-backwards exception, the butter-before-death exception, costumes.
// The PAM has no sounds and no attack clip, so the plant plays nothing when he is eaten: he simply disappears and the effects
// on the eater are the show. The idle fidget clips (idle2/idle3) are imported but never played from code (the game's own
// idle refresh picks them).
//
// Plant Food (planting it on itself): wiki: up to 3 Chili Beans on random free tiles. Built as said.
[RegisterTypeInIl2Cpp]
public class ChiliBeanDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The gas burst and the stun bubble, loaded from the bundle (the same loading the projectile definitions use).
    public static GameObject GasEffectPrefab;
    public static GameObject StunCloudPrefab;

    public ChiliBeanDefinition(IntPtr pointer) : base(pointer)
    {
        // Trigger plant: idles until a zombie bites him, behaviour entirely from the controller.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Chili Bean", false);
        SetDescription("Chili Bean looks like a snack, and that is the point. The zombie that bites him is stunned, then destroyed, and the gas it lets out stuns the zombies lined up behind it for seven and a half seconds.", false);
        SetTooltip("When a zombie eats him it is stunned, destroyed, and stuns the zombies behind it for 7.5 seconds.", false);

        // PvZ2 ChilibeanDefault: Cost 50, Hitpoints 300, PacketCooldown 20, IsConsumable.
        // PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 50;
        m_versusCost = 50;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        // PvZ2 family: Ail-mint (it lengthens the stun).
        m_mintFamily = MintFamily.AilMint;

        SetSeedPacketImage(CompleteCollectionMod.ChiliBeanBundleId, "assets/plantrip/chilibean/spr_seedpacket_chilibean.png");
        SetPreviewImage(CompleteCollectionMod.ChiliBeanBundleId, "assets/plantrip/chilibean/spr_seedpacket_chilibean.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "ChiliBean_Default",
            AssetBundleId = CompleteCollectionMod.ChiliBeanBundleId,
            SkinPrefabId = "assets/plantrip/chilibean/models/default/plant/chilibean.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.ChiliBeanBundleId,
            "assets/plantrip/chilibean/models/default/effects/gas/gas.prefab",
            prefab => GasEffectPrefab = prefab);
        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.ChiliBeanBundleId,
            "assets/plantrip/chilibean/models/default/effects/stun_cloud/stun_cloud.prefab",
            prefab => StunCloudPrefab = prefab);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ChiliBeanBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class ChiliBeanBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private bool triggered;

    #endregion

    #region Constructors

    public ChiliBeanBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The bean is a wall until a zombie of his lane starts eating him: a zombie that is eating while its bite rect reaches
    // his own rect (the overlap the game uses to start a zombie eating). The first loss of health is the fallback (a bite the
    // overlap test missed): then the eating zombie of the lane nearest to him is the eater.
    public override void Update()
    {
        base.Update();

        if (triggered || Board == null || !IsSkinApplied)
        {
            return;
        }

        var eater = FindEater(false);
        if (eater == null && Plant.mPlantHealth < Plant.mPlantMaxHealth)
        {
            eater = FindEater(true);
            if (eater == null)
            {
                // Hurt by something that is not a zombie: nobody to stun, but the bean is spent all the same.
                triggered = true;
                Plant.Die();
                return;
            }
        }

        if (eater == null)
        {
            return;
        }

        triggered = true;
        ZombieChiliGas.Begin(Board, eater, Plant.mRow);

        // He has been eaten: gone at once (the bite swallows him whole).
        Plant.Die();
    }

    private Zombie FindEater(bool nearestEating)
    {
        // Runs every frame while the bean waits: the cheap field tests come first, and the native rect / death calls are only
        // made for a zombie that is in the lane and eating (usually none).
        Rect plantRect = default;
        float plantX = 0f;
        bool haveRect = false;
        int row = Plant.mRow;
        Zombie nearest = null;
        float nearestDistance = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie.mRow != row
                || !zombie.mIsEating
                || zombie.mMindControlled
                || zombie.mZombieType == ZombieType.Gravestone
                || zombie.IsDeadOrDying())
            {
                continue;
            }

            if (!haveRect)
            {
                plantRect = Plant.GetPlantRect();
                plantX = plantRect.x + plantRect.width / 2f;
                haveRect = true;
            }

            if (!nearestEating)
            {
                if (plantRect.Overlaps(zombie.GetZombieAttackRect()))
                {
                    return zombie;
                }

                continue;
            }

            float distance = Mathf.Abs(zombie.mPosX - plantX);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = zombie;
            }
        }

        return nearest;
    }

    public override void Reset()
    {
        base.Reset();

        triggered = false;
    }

    #endregion
}

// What happens after the bite, outside the plant (the plant is already gone): the eater's 1.5 s stun, its destruction and the
// gas that stuns the lane behind it. Driven in game ticks (so it follows the game speed) by two ZombieEffects on the shared CoreLib
// dispatcher - ChiliEaterEffect on the eater and ChiliStunBubbleEffect on every gassed zombie - not by a Zombie.Update patch.
public static class ZombieChiliGas
{
    // PvZ2: the eater is stunned 1.5 s, the gas stuns for 7.5 s. ~100 ticks a second.
    public const int EaterStunTicks = 150;
    public const int GasStunTicks = 750;

    // Damage that "destroys" the eater (the Chinese version's figure).
    public const int DestroyDamage = 1800;

    // Guess: how far behind the eater (to the right) the gas stuns, in board pixels (3 tiles of 80).
    public const float GasReach = 3f * 80f;

    // The stun bubble: clips of 30 / 30 / 30 / 45 frames at 30 fps (1 s, 1 s, 1 s, 1.5 s). "animation" grows in, "animation2" and
    // "animation3" are the hold (they begin and end on the same pose, so repeating them is seamless), "animation4" pops out.
    internal const float BubbleClipSeconds = 1f;
    internal const float BubbleFadeSeconds = 1.5f;
    internal const float BubbleScale = 1.25f;

    // A zombie has just bitten the bean.
    public static void Begin(Board board, Zombie eater, int row)
    {
        if (eater == null || ZombieEffects.Has<ChiliEaterEffect>(eater))
        {
            return;
        }

        ZombieEffects.Attach(eater, new ChiliEaterEffect(board, row), ZombieEffectAttach.KeepExisting);
        Stun(eater, EaterStunTicks, false);
    }

    // The game's own butter immobiliser (what Stunion and Stallia use): the zombie neither walks nor chews while
    // Zombie.mButteredCounter runs, and may still be damaged. ApplyButter() is the native entry point (it skips what butter
    // never works on); it sets 4 s, stretched here to the requested time.
    internal static bool Stun(Zombie zombie, int ticks, bool withBubble)
    {
        zombie.ApplyButter();
        if (zombie.mButteredCounter <= 0)
        {
            return false;
        }

        zombie.mButteredCounter = Math.Max(zombie.mButteredCounter, ticks);

        if (withBubble)
        {
            ZombieEffects.Attach(zombie, new ChiliStunBubbleEffect());
        }

        return true;
    }

    internal static void Release(Board board, Zombie eater, int row)
    {
        float originX = eater.mPosX;

        // The gas comes out where the eater stands and drifts right (behind it): played in the world at the eater's origin.
        var controllerObject = eater.mController?.gameObject;
        if (controllerObject != null)
        {
            ZombieClipEffect.SpawnAtWorld(ChiliBeanDefinition.GasEffectPrefab, controllerObject.transform.position, 4.1f, "animation");
        }

        // Stun the lane behind it first (the eater is excluded), then destroy the eater.
        foreach (var entry in ZombieSnapshot.Items(board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie == eater
                || zombie.mRow != row
                || zombie.IsDeadOrDying()
                || zombie.mMindControlled
                || zombie.mZombieType == ZombieType.Gravestone
                || zombie.mPosX < originX
                || zombie.mPosX > originX + GasReach)
            {
                continue;
            }

            Stun(zombie, GasStunTicks, true);
        }

        eater.TakeDamage(DestroyDamage, DamageFlags.HitsShieldAndBody);
    }
}

// The bitten eater: counts its 1.5 s stun, then releases the gas and is destroyed. "If the zombie who ate him is defeated before it
// can release gas, it will not do so" - a dead eater ends the effect (EndsOnDeath, default) without releasing anything.
internal sealed class ChiliEaterEffect : ZombieEffect
{
    private readonly Board board;
    private readonly int row;
    private int ticks;

    public ChiliEaterEffect(Board board, int row)
    {
        this.board = board;
        this.row = row;
    }

    public override string Kind => "stun";

    public override void OnTick(Zombie zombie)
    {
        ticks++;
        if (ticks >= ZombieChiliGas.EaterStunTicks)
        {
            Done = true;
            ZombieChiliGas.Release(board, zombie, row);
        }
    }
}

// The green stun-cloud bubble on a gassed zombie, one bubble clip after the other for as long as the stun lasts: grow-in, the hold
// clips repeated, pop-out for the last 1.5 s. The bubble clips run in real time while the stun counts game ticks, so the next one is
// due by the clock (Time.time), not by the tick count: a faster game speed then runs the clips faster as well instead of stacking them.
internal sealed class ChiliStunBubbleEffect : ZombieEffect
{
    private int cycle;
    private float nextBubble;
    private bool fadeStarted;

    public override string Kind => "stun";

    public override void OnTick(Zombie zombie)
    {
        if (zombie.mButteredCounter <= 0)
        {
            Done = true;
            return;
        }

        if (fadeStarted || Time.time < nextBubble)
        {
            return;
        }

        var prefab = ChiliBeanDefinition.StunCloudPrefab;
        if (prefab == null)
        {
            Done = true;
            return;
        }

        bool lastStretch = zombie.mButteredCounter <= (int)(ZombieChiliGas.BubbleFadeSeconds * 100f);
        if (lastStretch && cycle > 0)
        {
            fadeStarted = true;
            ZombieClipEffect.Spawn(zombie, prefab, "animation4", ZombieChiliGas.BubbleFadeSeconds, null, ZombieChiliGas.BubbleScale);
            return;
        }

        string clip = cycle == 0 ? "animation" : (cycle % 2 == 1 ? "animation2" : "animation3");
        cycle++;
        nextBubble = Time.time + ZombieChiliGas.BubbleClipSeconds;
        ZombieClipEffect.Spawn(zombie, prefab, clip, ZombieChiliGas.BubbleClipSeconds, null, ZombieChiliGas.BubbleScale);
    }
}
