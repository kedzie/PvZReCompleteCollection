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

// Electric Blueberry - PvZ2 plant (Neon Mixtape Tour side B), checked against https://plantsvszombies.wiki.gg/wiki/Electric_Blueberry
// and PLANTPROPERTIES.json (ElectricBlueberryDefault) + the ripped PAM (ELECTRICBLUEBERRY, ELECTRICBLUEBERRY_CLOUD_PROJECTILE).
//
// Wiki vs code:
//  * 150 sun, recharge 45 s, 300 HP, family Fila-mint                          -> same (PacketCooldown 45; the data's StartingCooldown 15 is
//    not ported).
//  * "Approximately every 12 seconds (10 seconds for the first time), Electric Blueberry creates a thundercloud that has 55 % chance to
//    target a normal zombie, 40 % for a unique zombie, or 5 % for a Gargantuar on the lawn and electrocutes it with a blast of lightning,
//    dealing 5000 damage" (data: Normal/Resistant bolt damage 5000 / 500, NormalAttackCooldown 1 s, cloud speed 500)
//                                                                              -> DONE: first strike 10 s after planting, then every 12 s;
//    the target class is rolled 55 / 40 / 5 among the classes that have a zombie on the lawn; "normal" = the plain walkers (Normal, Flag,
//    cone, bucket), "Gargantuar" = the giants, "unique" = everything else. 5000 damage (500 to a Gargantuar: the data's resistant bolt;
//    the wiki says a lightning strike kills one in a single blow only in the Chinese version). The cloud art plays over the target and
//    the bolt lands 1 s later (NormalAttackCooldown).
//  * "If there are no targets available, the cloud will just disappear"        -> with no zombie on the lawn she waits (the berry's
//    attack clip is not played) and tries again at the next poll.
//  * "She will not attack destructible grid items"                             -> nothing to port.
//
// Not ported: Plant Food (a cloud that targets 3 zombies), the Fila-mint boost's target weights, the costume's shrink, level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: a quick thundercloud that strikes up to three zombies; PvZ2 data 5000, 500
// against resistant ones, 1 s apart. Built as said.
[RegisterTypeInIl2Cpp]
public class ElectricBlueberryDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The thundercloud + bolt (ELECTRICBLUEBERRY_CLOUD_PROJECTILE, clip "animation"), drawn on the target zombie.
    public static GameObject CloudPrefab;

    public ElectricBlueberryDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Electric Blueberry", false);
        SetDescription("Electric Blueberry is a berry with a big idea: every so often she whistles up a thundercloud and sends it to sit on a zombie. Then, zap.", false);
        SetTooltip("Every 12 seconds a thundercloud strikes a random zombie with lightning.", false);

        // PvZ2 ElectricBlueberryDefault: Cost 150, Hitpoints 300, PacketCooldown 45 -> m_refreshTime 4500 (~100 ticks/sec).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 4500;
        m_versusBaseRefreshTime = 4500;
        m_versusSuddenDeathRefreshTime = 1125;

        // Polls four times a second; the controller keeps the 10 s / 12 s recharge itself.
        m_launchRate = 25;

        m_mintFamily = MintFamily.FilaMint;

        SetSeedPacketImage(CompleteCollectionMod.ElectricBlueberryBundleId, "assets/plantrip/electricblueberry/spr_seedpacket_electricblueberry.png");
        SetPreviewImage(CompleteCollectionMod.ElectricBlueberryBundleId, "assets/plantrip/electricblueberry/spr_seedpacket_electricblueberry.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "ElectricBlueberry_Default",
            AssetBundleId = CompleteCollectionMod.ElectricBlueberryBundleId,
            SkinPrefabId = "assets/plantrip/electricblueberry/models/default/plant/electricblueberry.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.ElectricBlueberryBundleId,
                "assets/plantrip/electricblueberry/models/default/effects/cloud/cloud.prefab",
                prefab => CloudPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[ElectricBlueberry] cloud effect not loaded, the strike is not drawn: {e.Message}");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ElectricBlueberryBehaviorController>();
    }
}

// She polls four times a second; once her timer has run out and a zombie is on the lawn she plays "attack" (the thundercloud forms) and
// the cloud art goes onto the rolled zombie; the lightning lands StrikeTicks later, driven by her own PostPlantUpdate (no global state).
[RegisterTypeInIl2Cpp]
public class ElectricBlueberryBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: first strike after 10 s, then every 12 s (~100 ticks/sec). The launch counter polls every m_launchRate ticks.
    private const int FirstStrikeTicks = 1000;
    private const int RechargeTicks = 1200;
    private const int PollTicks = 25;

    // PvZ2 NormalAttackCooldown 1 s: the cloud forms over the zombie (its "start" clip, 27 frames = 90 ticks) and the bolt falls when its
    // "attack" clip begins; that clip (40 frames = 133 ticks) is followed by "death" (the cloud thins away, 40 frames).
    private const int StrikeTicks = 90;
    private const int CloudLeaveTicks = 225;
    private const float CloudSeconds = 3.8f;

    // PvZ2 NormalLightningBoltDamage 5000, resistant 500.
    private const int BoltDamage = 5000;
    private const int ResistantBoltDamage = 500;

    // PvZ2 weights: 55 % a normal zombie, 40 % a unique one, 5 % a Gargantuar.
    private const float WeightNormal = 55f;
    private const float WeightOther = 40f;
    private const float WeightGargantuar = 5f;

    // Zombies queued beyond the right edge (not on the lawn yet) are not targets.
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 40f;

    private int cooldown = FirstStrikeTicks;
    private Zombie struck;
    private int strikeTicks;

    // The cloud effect (its holder; the first child is the instance whose clips are played in turn).
    private GameObject cloud;

    #endregion

    #region Constructors

    public ElectricBlueberryBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (cooldown > 0)
        {
            cooldown = Math.Max(0, cooldown - PollTicks);
        }

        if (cooldown > 0 || struck != null)
        {
            return;
        }

        var target = Roll();
        if (target == null)
        {
            return;
        }

        struck = target;
        strikeTicks = 0;
        cooldown = RechargeTicks;
        PlayAnimation("attack");

        if (ElectricBlueberryDefinition.CloudPrefab != null)
        {
            // Over the zombie's head: start (forms) -> attack (the bolt falls) -> death (thins away), played by PostPlantUpdate.
            cloud = ZombieClipEffect.Spawn(target, ElectricBlueberryDefinition.CloudPrefab, "start", 1f, null, 1f, null, 1f, CloudSeconds);
        }
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (struck == null)
        {
            return;
        }

        strikeTicks++;
        if (strikeTicks == CloudLeaveTicks)
        {
            PlayCloudClip("death");
        }

        if (strikeTicks < StrikeTicks)
        {
            return;
        }

        if (strikeTicks == StrikeTicks)
        {
            PlayCloudClip("attack");
            var target = struck;
            if (!target.IsDeadOrDying())
            {
                bool giant = IsGargantuar(target);
                target.TakeDamage(giant ? ResistantBoltDamage : BoltDamage, DamageFlags.HitsShieldAndBody);
            }
        }

        if (strikeTicks >= CloudLeaveTicks)
        {
            struck = null;
        }
    }

    private void PlayCloudClip(string clip)
    {
        if (cloud != null && cloud.transform.childCount > 0)
        {
            UnityUtil.PlayAnimatorState(cloud.transform.GetChild(0).gameObject, clip);
        }
    }

    private static bool IsGargantuar(Zombie zombie)
    {
        return zombie.mZombieType == ZombieType.Gargantuar || zombie.mZombieType == ZombieType.RedeyeGargantuar;
    }

    private static bool IsNormal(Zombie zombie)
    {
        switch (zombie.mZombieType)
        {
            case ZombieType.Normal:
            case ZombieType.Flag:
            case ZombieType.TrafficCone:
            case ZombieType.Pail:
                return true;
            default:
                return false;
        }
    }

    // One pass over the lawn counting the three classes (and remembering a random member of each by reservoir sampling), then the
    // class is rolled among those that have a zombie. Null when there is nobody to strike.
    private Zombie Roll()
    {
        if (Board == null)
        {
            return null;
        }

        Zombie normal = null, other = null, giant = null;
        int normalCount = 0, otherCount = 0, giantCount = 0;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || entry.Left > Board.GridToPixelX(LastColumnIndex, entry.Row) + 80f + RightEdgeSlack)
            {
                continue;
            }

            var zombie = entry.Zombie;
            switch (zombie.mZombieType)
            {
                case ZombieType.Boss:
                case ZombieType.Gravestone:
                case ZombieType.Target:
                    continue;
            }

            if (IsGargantuar(zombie))
            {
                giantCount++;
                if (UnityEngine.Random.Range(0, giantCount) == 0)
                {
                    giant = zombie;
                }
            }
            else if (IsNormal(zombie))
            {
                normalCount++;
                if (UnityEngine.Random.Range(0, normalCount) == 0)
                {
                    normal = zombie;
                }
            }
            else
            {
                otherCount++;
                if (UnityEngine.Random.Range(0, otherCount) == 0)
                {
                    other = zombie;
                }
            }
        }

        float total = (normal != null ? WeightNormal : 0f) + (other != null ? WeightOther : 0f) + (giant != null ? WeightGargantuar : 0f);
        if (total <= 0f)
        {
            return null;
        }

        float roll = UnityEngine.Random.value * total;
        if (normal != null)
        {
            if (roll < WeightNormal)
            {
                return normal;
            }

            roll -= WeightNormal;
        }

        if (other != null)
        {
            if (roll < WeightOther)
            {
                return other;
            }
        }

        return giant ?? other ?? normal;
    }

    public override void Reset()
    {
        base.Reset();

        cooldown = FirstStrikeTicks;
        struck = null;
        strikeTicks = 0;
        cloud = null;
    }

    #endregion
}
