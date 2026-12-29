using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Devour Bloom - PvZ2 plant (12.3), checked against https://plantsvszombies.wiki.gg/wiki/Devour_Bloom and PLANTPROPERTIES.json
// (DevourbloomDefault) + the ripped PAM (DEVOURBLOOM).
//
// Wiki vs code:
//  * 125 sun, recharge 20 s, 300 HP, single use, family Enforce-mint           -> same (the data's Cost 25 is an older balance pass).
//  * "gobbles up zombies that walk or fly over it. It can devour multiple zombies at the same time, instantly eliminating them.
//    However, larger zombies are a bit too much for Devour Bloom to eat up, so they only take damage instead" - Damage 200 -> DONE:
//    she opens when a zombie of her lane comes within the data's AttackReadyDistance (a rect 100 px wide around her middle), bites
//    when one reaches her mouth (AttackRange, 30 px left of her middle), and on the bite's marker every zombie of her lane over her
//    tile is eaten (killed outright, no loot, like Grimrose's drag) - except the large ones (Gargantuars, vehicles, the boss), which
//    take 200. Balloons fly over her tile and are eaten like the rest. She is then spent (OwnerDie).
//  * "generally ignored by zombies" (data: only a few zombie types ever attack her)  -> nothing targets her (CanBeTargetedBy false:
//    zombies walk over her tile); a smash or crush still flattens her (CanBeSquished is left alone).
//  * "cannot be planted on vine plants, Lily Pads, planks or minecarts"      -> not ported (Replanted has no such tiles for her).
//
// Not ported: Plant Food (a swarm of clones that digs towards the first zombie and devours a large area for 400), the Enforce-mint boost,
// level-ups, Mastery. If no zombie comes within a second of her opening she closes again and waits (the PAM's attack_close); the data does not say.
//
// Plant Food (planting it on itself): wiki: clones lunge at the first zombie of the lane and devour a large area, 400.
// Built as said over 3x3.
[RegisterTypeInIl2Cpp]
public class DevourBloomDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public DevourBloomDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Devour Bloom", false);
        SetDescription("In the deep jungle, where the air is thick and the zombies are clueless, Devour Bloom learned the ultimate survival trick: sit still, look pretty, and let dinner walk right in.", false);
        SetTooltip("Gobbles up the zombies that walk over it. Zombies too big to eat only take damage.", false);

        // Wiki: 125 sun, recharge 20 s -> m_refreshTime 2000 (~100 ticks/sec, same mapping as every other port).
        m_seedCost = 125;
        m_versusCost = 125;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        m_mintFamily = MintFamily.EnforceMint;

        SetSeedPacketImage(CompleteCollectionMod.DevourBloomBundleId, "assets/plantrip/devourbloom/spr_seedpacket_devourbloom.png");
        SetPreviewImage(CompleteCollectionMod.DevourBloomBundleId, "assets/plantrip/devourbloom/spr_seedpacket_devourbloom.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "DevourBloom_Default",
            AssetBundleId = CompleteCollectionMod.DevourBloomBundleId,
            SkinPrefabId = "assets/plantrip/devourbloom/models/default/plant/devourbloom.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<DevourBloomBehaviorController>();
    }
}

// Clips (30 fps): idle (default, loops), attack_ready (30 frames, exits into attack_ready_loop), attack_ready_loop (25, loops: she waits open),
// attack_close (30, exits into idle), attack (40 frames, a use_action marker = the bite; exits into attack_end), attack_end (25 frames, carries
// the OwnerDie event that removes her).
[RegisterTypeInIl2Cpp]
public class DevourBloomBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2 trigger rects, in board pixels around the plant's middle: AttackReadyDistance x -52..+48, AttackRange x -32..-2.
    private const float ReadyBehind = 52f;
    private const float ReadyAhead = 48f;
    private const float MouthLeft = 32f;
    private const float MouthRight = 2f;

    // The tile she covers when she bites (the plant's own rect).
    private const int CheckInterval = 5;

    // Opened for a second without a zombie in reach: she closes again (attack_close = 30 frames = 100 ticks).
    private const int GiveUpTicks = 100;
    private const int CloseClipTicks = 100;

    // The eaten zombies' damage: a big one takes the wiki's 200.
    private const int BigZombieDamage = 200;
    private const int EatDamage = 5000;

    // attack is 40 frames = 133 ticks, its marker mid-clip; attack_end is 25 frames = 83 ticks. Failsafes only matter if the events never arrive.
    private const int BiteFailsafeTicks = 70;
    private const int LeaveFailsafeTicks = 300;

    private enum Phase
    {
        Idle,
        Opening,
        Waiting,
        Closing,
        Biting,
    }

    private Phase phase = Phase.Idle;
    private int phaseTicks;
    private int tick;
    private int idleTicks;
    private bool ate;
    private bool skinApplied;

    #endregion

    #region Constructors

    public DevourBloomBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // "Generally ignored by zombies": they walk over her tile.
    public override bool CanBeTargetedBy(ZombieAttackType attackType)
    {
        return false;
    }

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
        phaseTicks++;

        switch (phase)
        {
            case Phase.Idle:
                if (tick % CheckInterval == 0 && AnyZombie(ReadyBehind, ReadyAhead))
                {
                    phase = Phase.Opening;
                    phaseTicks = 0;
                    idleTicks = 0;
                    PlayAnimation("attack_ready");
                }

                break;

            case Phase.Opening:
            case Phase.Waiting:
                if (tick % CheckInterval != 0)
                {
                    break;
                }

                if (AnyZombie(MouthLeft, -MouthRight))
                {
                    phase = Phase.Biting;
                    phaseTicks = 0;
                    PlayAnimation("attack");
                }
                else if (AnyZombie(ReadyBehind, ReadyAhead))
                {
                    idleTicks = 0;
                }
                else if (phaseTicks > GiveUpTicks && (idleTicks += CheckInterval) >= GiveUpTicks)
                {
                    phase = Phase.Closing;
                    phaseTicks = 0;
                    PlayAnimation("attack_close");
                }

                break;

            case Phase.Closing:
                if (phaseTicks >= CloseClipTicks)
                {
                    phase = Phase.Idle;
                    phaseTicks = 0;
                }

                break;

            case Phase.Biting:
                // The bite lands on the clip's use_action marker (OnAnimationAttackEvent).
                if (!ate && phaseTicks >= BiteFailsafeTicks)
                {
                    Eat();
                }

                if (phaseTicks >= LeaveFailsafeTicks)
                {
                    phaseTicks = int.MinValue;
                    Plant.Die();
                }

                break;
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (phase == Phase.Biting)
        {
            Eat();
        }
    }

    private static bool IsLarge(Zombie zombie)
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
                return false;
        }
    }

    // A living, hostile zombie of her lane (flyers included: she eats what flies over her too) that the rect [middle - behind, middle + ahead] touches.
    private bool Touches(Zombie zombie, float left, float right)
    {
        if (zombie == null
            || zombie.IsDeadOrDying()
            || zombie.mMindControlled
            || zombie.mRow != Plant.mRow
            || zombie.mZombieType == ZombieType.Gravestone
            || zombie.mZombieType == ZombieType.Target)
        {
            return false;
        }

        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        var rect = zombie.GetZombieRect();
        return rect.x < centerX + right && rect.x + rect.width > centerX - left;
    }

    private bool AnyZombie(float left, float right)
    {
        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            if (Touches(entry.mItem, left, right))
            {
                return true;
            }
        }

        return false;
    }

    // The bite: every zombie of her lane over her mouth/tile is eaten, the large ones only hurt; then she is spent (attack_end carries OwnerDie).
    private void Eat()
    {
        if (ate)
        {
            return;
        }

        ate = true;

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (!Touches(zombie, MouthLeft + 40f, MouthRight + 40f))
            {
                continue;
            }

            if (IsLarge(zombie))
            {
                zombie.TakeDamage(BigZombieDamage, DamageFlags.HitsShieldAndBody);
            }
            else
            {
                // Eaten whole: gone without loot or a body.
                zombie.DieNoLoot();
            }
        }
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Idle;
        phaseTicks = 0;
        tick = 0;
        idleTicks = 0;
        ate = false;
        skinApplied = false;
    }

    #endregion
}
