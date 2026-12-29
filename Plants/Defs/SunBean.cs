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
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Sun Bean - PvZ2 plant, checked against https://plantsvszombies.wiki.gg/wiki/Sun_Bean and PLANTPROPERTIES.json (SunBeanDefault)
// + the ripped PAM (SUNBEAN).
//
// Wiki vs code:
//  * 50 sun, recharge 20 s, 50 toughness (data: Cost 50, PacketCooldown 20, Hitpoints 50)  -> same. (The wiki's infobox calls the 50
//    "damage" by mistake; the data's Hitpoints is 50 and a bean is meant to be eaten at once.)
//  * Usage "when eaten": a zombie that eats him "produces sun from damage it takes, at 0.2 sun per point of damage (SunPerHitpoint 0.2).
//    Sun drops in multiples of 5, a remainder carries over to the next hit"                 -> DONE: the bean is gone the moment a
//    zombie of his lane bites him (same overlap Chili Bean / Stallia use) and that zombie is marked; from then on every point of
//    health it loses (body + helmet + shield, whatever hurt it) is worth 0.2 sun. Replanted's coins are 15 / 25 / 50, so the sun
//    is paid out as 25-sun coins dropped at the zombie as soon as 25 sun is owed, the remainder carries over, and when the zombie
//    dies the rest is paid out (a 15-sun coin if at least 15 is left; anything under 15 is lost - Replanted has no smaller coin).
//  * "Several beans can stack on one zombie"                                               -> DONE: every extra bean adds 0.2 sun per
//    point of damage (and its own cap), so two beans make it 0.4.
//  * "At Level 1 the zombie can drop up to 300 sun" (data: MaxSunPerZombie 300)           -> same, per bean.
//  * "Gargantuars destroy the bean, so it's a poor fit for them"                           -> a Gargantuar (squash, never a bite) never
//    triggers him: the plant is simply gone, nothing is marked. Health a zombie gets BACK (Thyme Warp) is not worth anything.
//
// Not ported: Plant Food (the sun-burst version: doubled yield, 600 cap), the Enlighten-mint boost, "Magnet-shroom, Imp Pear and
// poison plants produce sun as if the zombie had been killed normally", the Lawn of Doom stun (data: StunDuration 7 - the wiki's
// description of the bean mentions no stun), level-ups, Mastery. The PAM has no attack clip and no sounds for him: he just
// disappears when eaten, and the sun coins dropping are the show. The idle2 fidget and the Plant Food / tube clips are not imported.
//
// Plant Food (planting it on itself): wiki: turns yellow; the zombie that eats it burns and pays 0.75 sun per health.
// Built as said (lasting, saved in mTargetX), with PvZ2's sun burst as it turns; the burning tint is not drawn.
[RegisterTypeInIl2Cpp]
public class SunBeanDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public SunBeanDefinition(IntPtr pointer) : base(pointer)
    {
        // Trigger plant: idles until a zombie bites him, behaviour entirely from the controller.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        // Makes sun, and a Vasebreaker level has none: never in a vase.
        m_notInVase = true;

        SetName("Sun Bean", false);
        SetDescription("Sun Bean is a snack with a secret. The zombie that eats him turns every bit of damage it takes into sun, up to 300 sun per bean: sweeten the zombie that is about to be blown up.", false);
        SetTooltip("A zombie that eats him drops 1 sun for every 5 damage it takes afterwards (up to 300 sun).", false);

        // PvZ2 SunBeanDefault: Cost 50, Hitpoints 50, PacketCooldown 20, IsConsumable.
        // PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 50;
        m_versusCost = 50;
        m_health = 50;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        // PvZ2 family: Enlighten-mint (the sun plants).
        m_mintFamily = MintFamily.EnlightenMint;

        SetSeedPacketImage(CompleteCollectionMod.SunBeanBundleId, "assets/plantrip/sunbean/spr_seedpacket_sunbean.png");
        SetPreviewImage(CompleteCollectionMod.SunBeanBundleId, "assets/plantrip/sunbean/spr_seedpacket_sunbean.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "SunBean_Default",
            AssetBundleId = CompleteCollectionMod.SunBeanBundleId,
            SkinPrefabId = "assets/plantrip/sunbean/models/default/plant/sunbean.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<SunBeanBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class SunBeanBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private bool triggered;

    #endregion

    #region Constructors

    public SunBeanBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The bean is a wall (50 health) until a zombie of his lane starts eating him: a zombie that is eating while its bite rect
    // reaches his own rect (the overlap the game uses to start a zombie eating, also used by Chili Bean). The first loss of
    // health is the fallback (a bite the overlap test missed): then the eating zombie of the lane nearest to him is the eater.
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
                // Hurt by something that is not a biting zombie (a Gargantuar's squash, ...): nobody to sweeten, he is spent.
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
        ZombieSunBean.Attach(eater, Plant.mTargetX == PlantFoods.SpecialPlantFoods.FedMarker);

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
                || zombie.mZombieType == ZombieType.Gargantuar
                || zombie.mZombieType == ZombieType.RedeyeGargantuar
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

// What happens after the bite, outside the plant (the plant is already gone): the marked zombie turns the health it loses into sun.
// Driven in game ticks by a ZombieEffect (SunBeanEffect) on the shared CoreLib dispatcher, like ZombieChiliGas.
public static class ZombieSunBean
{
    // PvZ2 SunBeanDefault: SunPerHitpoint 0.2, MaxSunPerZombie 300 (Level 1).
    internal const float SunPerHitpoint = 0.2f;
    internal const int MaxSunPerBean = 300;

    // Replanted's coin sizes.
    internal const int SunCoin = 25;
    internal const int SmallSunCoin = 15;

    // The zombie has just eaten a bean. A second bean on the same zombie stacks.
    public static void Attach(Zombie zombie, bool golden = false)
    {
        if (zombie == null)
        {
            return;
        }

        if (ZombieEffects.TryGet<SunBeanEffect>(zombie, out var marked))
        {
            marked.Beans++;
            marked.Golden |= golden;
            return;
        }

        ZombieEffects.Attach(zombie, new SunBeanEffect { Beans = 1, Golden = golden, LastHealth = TotalHealth(zombie) }, ZombieEffectAttach.KeepExisting);
    }

    internal static int TotalHealth(Zombie zombie)
    {
        return Math.Max(0, zombie.mBodyHealth) + Math.Max(0, zombie.mHelmHealth)
            + Math.Max(0, zombie.mShieldHealth) + Math.Max(0, zombie.mFlyingHealth);
    }

    internal static void Drop(Zombie zombie, CoinType coin)
    {
        var board = zombie.mBoard;
        if (board == null)
        {
            return;
        }

        var rect = zombie.GetZombieRect();
        board.AddCoin(rect.x + rect.width / 2f, rect.y + rect.height * 0.4f, coin, CoinMotion.FromPlant);
    }
}

// The mark on a zombie that ate a Sun Bean. It handles the dying tick itself (the last payout), so it does not end on death.
internal sealed class SunBeanEffect : ZombieEffect
{
    public int Beans;
    public bool Golden;      // the Plant Food bean: 0.75 sun a point
    public int LastHealth;
    private float owed;
    private int produced;

    public override string Kind => "sunbean";
    public override bool EndsOnDeath => false;

    public override void OnTick(Zombie zombie)
    {
        bool dying = zombie.IsDeadOrDying();

        int health = ZombieSunBean.TotalHealth(zombie);
        if (health < LastHealth)
        {
            int cap = ZombieSunBean.MaxSunPerBean * Beans;
            float worth = (LastHealth - health) * (Golden ? 0.75f : ZombieSunBean.SunPerHitpoint) * Beans;
            owed = Math.Max(0f, Math.Min(owed + worth, cap - produced));
        }

        // Health that comes back (Thyme Warp's rewind) is not worth anything, and is not owed back either.
        LastHealth = health;

        while (owed >= ZombieSunBean.SunCoin)
        {
            ZombieSunBean.Drop(zombie, CoinType.Sun);
            owed -= ZombieSunBean.SunCoin;
            produced += ZombieSunBean.SunCoin;
        }

        if (dying)
        {
            // The rest of what it was worth: a small sun if there is enough for one; under 15 sun is lost (no coin that small).
            if (owed >= ZombieSunBean.SmallSunCoin)
            {
                ZombieSunBean.Drop(zombie, CoinType.SmallSun);
            }

            Done = true;
        }
    }
}
