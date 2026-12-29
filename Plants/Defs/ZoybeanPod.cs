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

// Zoybean Pod - PvZ2 plant (Enchant-mint), checked against https://plantsvszombies.wiki.gg/wiki/Zoybean_Pod and PLANTPROPERTIES.json
// (ZoybeanPodDefault) + the ripped PAM (ZOYBEANPOD, ZOYBEANPOD_SMOKE).
//
// Wiki vs code:
//  * 200 sun, recharge 20 s, starting recharge 5 s, 300 toughness, grow time 18 s, family Enchant-mint -> same wiki numbers (the data's Cost 100 /
//    PacketCooldown 5 are an older balance pass; the wiki wins).
//  * "Grows a pod that splits into a Zomboid (a Lettucehead at level 1: 190 health, 100 damage per attack) walking right in its lane and
//    attacking zombies"                                                         -> DONE: the pod grows through its four stages in 18 s, then opens
//    and a Zomboid steps out onto the tile in front of it, and the pod starts growing again. The Zomboid is a hypnotized Normal Zombie with 190
//    health (Replanted has no plant Zomboids; the hypnosis the game has is the closest thing): it walks right and fights the zombies it meets.
//
// GUESS: the pod keeps making Zomboids every 18 s (the wiki gives a "production time" under Enchant-mint, so it repeats); the Zomboid's damage is the
// hypnotized zombie's own (not exactly 100 a hit).
//
// OUR ADDITION (asked for by the user, not wiki behaviour): the tougher Zomboids PvZ2 gives through levels, the mint boost and Plant Food
// (Carrothead 560, Melonhead 1290, Gargantuar 3600) come out by a lucky roll instead, as the game's own zombies: Normal (190 health) 60%,
// Conehead 25%, Buckethead 12%, Gargantuar 2.5%, Giga Gargantuar 0.5%. A lane with a pool gets a Buckethead instead of a Gargantuar.
//
// Not ported: Plant Food, the Enchant-mint boost, level-ups, Mastery, the China version's attack and Gatlinghead.
[RegisterTypeInIl2Cpp]
public class ZoybeanPodDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The smoke when the pod opens (ZOYBEANPOD_SMOKE).
    public static GameObject SmokePrefab;

    public ZoybeanPodDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update, not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Zoybean Pod", false);
        SetDescription("Zoybean Pod grows a pod full of something that has no business being alive. Out steps a zombie who works for you. You never quite know how big.", false);
        SetTooltip("Every 18 seconds a friendly zombie walks out and fights. Now and then it is a much bigger one.", false);

        // Wiki: 200 sun, recharge 20 s, 300 toughness. PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec).
        m_seedCost = 200;
        m_versusCost = 200;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        m_mintFamily = MintFamily.EnchantMint;

        SetSeedPacketImage(CompleteCollectionMod.ZoybeanPodBundleId, "assets/plantrip/zoybeanpod/spr_seedpacket_zoybeanpod.png");
        SetPreviewImage(CompleteCollectionMod.ZoybeanPodBundleId, "assets/plantrip/zoybeanpod/spr_seedpacket_zoybeanpod.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "ZoybeanPod_Default",
            AssetBundleId = CompleteCollectionMod.ZoybeanPodBundleId,
            SkinPrefabId = "assets/plantrip/zoybeanpod/models/default/plant/zoybeanpod.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.ZoybeanPodBundleId,
                "assets/plantrip/zoybeanpod/models/default/effects/smoke/smoke.prefab",
                prefab => SmokePrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Zoybean Pod: effect prefab not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ZoybeanPodBehaviorController>();
    }
}

// Clips (30 fps): idle (stage 1) -> transition -> idle2 (stage 2) -> transition2 -> idle3 -> transition3 -> idle4 (stage 4) -> transition4 (the
// pod opens; exits into idle). The bundle build chains each transition into the next stage's loop; the controller starts each transition.
[RegisterTypeInIl2Cpp]
public class ZoybeanPodBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 18 s to grow (~100 ticks/sec), four stages; the transitions start at these ticks of the cycle, the pod opens (the Zomboid steps out)
    // 40 ticks into transition4.
    private const int CycleTicks = 1800;
    private const int Transition1At = 450;
    private const int Transition2At = 900;
    private const int Transition3At = 1350;
    private const int Transition4At = 1700;
    private const int ReleaseAt = 1740;

    // Where it steps out: the tile in front of the pod; the health of the plain one.
    private const int ZomboidHealth = 190;

    // Who steps out, in chances per thousand; the rest are plain Normal Zombies.
    private const int GigaChance = 5;
    private const int GargantuarChance = 25;
    private const int BucketChance = 120;
    private const int ConeChance = 250;
    private const int LastColumnIndex = 8;

    // The first pod needs the full time too, less the wiki's 5 s starting recharge head start is not modelled.
    private int cycle;
    private bool released;
    private bool skinApplied;

    #endregion

    #region Constructors

    public ZoybeanPodBehaviorController(IntPtr pointer) : base(pointer)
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

        cycle++;

        switch (cycle)
        {
            case Transition1At:
                PlayAnimation("transition");
                break;
            case Transition2At:
                PlayAnimation("transition2");
                break;
            case Transition3At:
                PlayAnimation("transition3");
                break;
            case Transition4At:
                PlayAnimation("transition4");
                SpawnSmoke();
                break;
            case ReleaseAt:
                Release();
                break;
            case CycleTicks:
                cycle = 0;
                released = false;
                break;
        }
    }

    private void SpawnSmoke()
    {
        var plantObject = Plant.mController?.gameObject;
        if (ZoybeanPodDefinition.SmokePrefab != null && plantObject != null)
        {
            ZombieClipEffect.SpawnAtWorld(ZoybeanPodDefinition.SmokePrefab, plantObject.transform.position, 2f);
        }
    }

    // The Zomboid steps out onto the tile in front of the pod.
    private void Release()
    {
        if (released)
        {
            return;
        }

        released = true;

        int column = Math.Min(Plant.mPlantCol + 1, LastColumnIndex);
        var type = RollZomboid();
        bool gargantuar = type == ZombieType.Gargantuar || type == ZombieType.RedeyeGargantuar;
        if (gargantuar && ZombieCardUtils.RowHasPool(Board, Plant.mRow))
        {
            // Gargantuars cannot swim.
            type = ZombieType.Pail;
            gargantuar = false;
        }

        // A Gargantuar is placed standing, like his zombie card; the others rise from the ground.
        var zomboid = ZombieCardUtils.SpawnHypnotizedZombie(Board, type, column, Plant.mRow, !gargantuar);
        if (zomboid == null || type != ZombieType.Normal)
        {
            // The others keep the game's own health.
            return;
        }

        zomboid.mBodyHealth = ZomboidHealth;
        zomboid.mBodyMaxHealth = ZomboidHealth;
    }

    private static ZombieType RollZomboid()
    {
        int roll = UnityEngine.Random.Range(0, 1000);

        if ((roll -= GigaChance) < 0)
        {
            return ZombieType.RedeyeGargantuar;
        }

        if ((roll -= GargantuarChance) < 0)
        {
            return ZombieType.Gargantuar;
        }

        if ((roll -= BucketChance) < 0)
        {
            return ZombieType.Pail;
        }

        return roll < ConeChance ? ZombieType.TrafficCone : ZombieType.Normal;
    }

    public override void Reset()
    {
        base.Reset();

        cycle = 0;
        released = false;
        skinApplied = false;
    }

    #endregion
}
