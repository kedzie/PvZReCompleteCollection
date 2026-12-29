using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Boingsetta - PvZ2 plant (8.5.1), checked against https://plantsvszombies.wiki.gg/wiki/Boingsetta and PLANTPROPERTIES.json
// (BoingsettaDefault) + the ripped PAM (BOINGSETTA).
//
// Wiki vs code:
//  * 150 sun, recharge 30 s, 300 HP, family Winter-mint                        -> same (PacketCooldown 30; the data's StartingCooldown 10 is not
//    ported).
//  * "When planted, she fires off a special attack covering the whole screen, dealing 1000 damage to grid objects, while instantly destroying
//    critters and harmlessly knocking back zombies for 1.2 tiles and chilling them for 5 seconds. Her subsequent attacks have a 25-second
//    delay, and only affect her lane if there is a valid target"             -> DONE: the planting slam reaches every zombie of the lawn
//    (knocked back 94 px = 1.17 tiles in half a second with a hop - the data's KnockbackOffset 75 + 0.5 s, chilled 5 s), gravestones take
//    1000 (the wiki says 1000 DAMAGE, never an instant kill. A graveyard lawn's graves are grid items without HP, so they are broken outright with GridItemDie, as the Grave Buster does. The Versus gravestones are zombies and take the 1000 damage). Her next slams come every 25 s (Arming Time) and only when a zombie is in her own lane; they hit that lane only.
//  * "Heavily damages octopuses, surfboards & gravestones", "destroys chickens & weasels", "Glitter Zombie shields", "Nutcracker immune
//    to knockback"                                                           -> only the gravestones exist in Replanted. The boss and the
//    scenery are neither pushed nor chilled.
//  * Fire plants neutralise her chill (a lit zombie keeps no chill)           -> not ported (the game's own chill is cleared by the game's fire).
//
// Not ported: Plant Food (heavy damage to every obstacle and slight damage to every zombie), the Winter-mint boost, level-ups, Mastery.
[RegisterTypeInIl2Cpp]
public class BoingsettaDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public BoingsettaDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Boingsetta", false);
        SetDescription("Boingsetta's a springy plant whose positive outlook is infectiously delightful! The chilling effect is merely a secondary consequence.", false);
        SetTooltip("Slams the ground: gravestones shatter, zombies bounce back and get chilled. The first slam hits the whole lawn.", false);

        // PvZ2 BoingsettaDefault: Cost 150, Hitpoints 300, PacketCooldown 30 -> m_refreshTime 3000 (~100 ticks/sec).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 3000;
        m_versusBaseRefreshTime = 3000;
        m_versusSuddenDeathRefreshTime = 750;

        // Polls twice a second; the controller keeps the 25 s arming time itself.
        m_launchRate = 50;

        m_mintFamily = MintFamily.WinterMint;

        SetSeedPacketImage(CompleteCollectionMod.BoingsettaBundleId, "assets/plantrip/boingsetta/spr_seedpacket_boingsetta.png");
        SetPreviewImage(CompleteCollectionMod.BoingsettaBundleId, "assets/plantrip/boingsetta/spr_seedpacket_boingsetta.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Boingsetta_Default",
            AssetBundleId = CompleteCollectionMod.BoingsettaBundleId,
            SkinPrefabId = "assets/plantrip/boingsetta/models/default/plant/boingsetta.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BoingsettaBehaviorController>();
    }
}

// The slam is the "attack" clip (75 frames at 30 fps) with a PAM use_action marker (baked as an ExecuteAttack event): the ground is hit
// then. The first slam is her planting slam (the whole lawn), the later ones her lane's.
[RegisterTypeInIl2Cpp]
public class BoingsettaBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: Arming Time 25 s (~100 ticks/sec).
    private const int ArmingTicks = 2500;
    private const int PollTicks = 50;

    // Wiki: 1000 damage to grid objects (gravestones), knockback 1.17 tiles = 94 px (data: 75 + a hop of 130, 0.5 s), chill 5 s.
    private const int GridDamage = 1000;
    private const float KnockbackDistance = 94f;
    private const int KnockbackTicks = 50;
    private const float KnockbackHop = 60f;
    private const int ChillTicks = 500;

    // Zombies queued beyond the right edge (not on the lawn yet) are left alone.
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 40f;

    // The clip is 75 frames at 30 fps = 250 ticks; if its marker has not fired this long after it started, slam anyway.
    private const int FallbackTicks = 120;
    private const int ClipTicks = 260;

    private int cooldown;
    private const int MaxLawnRows = 6;
    private const int MaxLawnColumns = 10;

    private bool plantingSlamDone;
    private bool wholeLawn;
    private int castTicks;
    private bool slammed;
    private bool skinApplied;

    #endregion

    #region Constructors

    public BoingsettaBehaviorController(IntPtr pointer) : base(pointer)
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

        if (castTicks > 0)
        {
            castTicks++;
            if (!slammed && castTicks >= FallbackTicks)
            {
                Slam();
            }

            if (castTicks >= ClipTicks)
            {
                castTicks = 0;
            }

            return;
        }

        // The planting slam: as soon as the skin is ready.
        if (!plantingSlamDone)
        {
            plantingSlamDone = true;
            Begin(true);
        }
    }

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (cooldown > 0)
        {
            cooldown = Math.Max(0, cooldown - PollTicks);
        }

        if (cooldown > 0 || castTicks > 0 || !plantingSlamDone || !AnyZombieInLane())
        {
            return;
        }

        Begin(false);
    }

    private void Begin(bool lawn)
    {
        wholeLawn = lawn;
        slammed = false;
        castTicks = 1;
        cooldown = ArmingTicks;
        PlayAnimation("attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();
        Slam();
    }

    private bool OnLawn(Zombie zombie)
    {
        return zombie.mPosX <= Board.GridToPixelX(LastColumnIndex, zombie.mRow) + 80f + RightEdgeSlack;
    }

    private bool AnyZombieInLane()
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == Plant.mRow && entry.Zombie.mZombieType != ZombieType.Boss && OnLawn(entry.Zombie))
            {
                return true;
            }
        }

        return false;
    }

    // The ground is hit: the gravestones break, the zombies bounce back and are chilled.
    private void Slam()
    {
        if (slammed)
        {
            return;
        }

        slammed = true;

        // The graves of a graveyard lawn are grid items (GridItemType.Gravestone), not zombies: the whole lawn on the planting slam, her own
        // lane afterwards. (The Gravestone ZOMBIE type below is the Versus one.)
        for (int row = 0; row < MaxLawnRows; row++)
        {
            if (!wholeLawn && row != Plant.mRow)
            {
                continue;
            }

            for (int column = 0; column < MaxLawnColumns; column++)
            {
                var grave = Board.GetGraveStoneAt(column, row);
                if (grave != null && !grave.mDead)
                {
                    grave.GridItemDie();
                }
            }
        }

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null || zombie.IsDeadOrDying() || zombie.mMindControlled || (!wholeLawn && zombie.mRow != Plant.mRow))
            {
                continue;
            }

            // The Versus gravestones are zombies: the wiki's 1000 damage (damage, not a kill).
            if (zombie.mZombieType == ZombieType.Gravestone)
            {
                zombie.TakeDamage(GridDamage, DamageFlags.HitsShieldAndBody);
                continue;
            }

            if (zombie.mZombieType == ZombieType.Boss || !OnLawn(zombie))
            {
                continue;
            }

            ZombiePushBack.Push(zombie, Board, KnockbackDistance, KnockbackTicks, KnockbackHop);
            // The game's chill (its slow and blue tint), cut to PvZ2's 5 s unless the zombie was already chilled for longer.
            int chilledBefore = zombie.mChilledCounter;
            zombie.ApplyChill(false);
            zombie.mChilledCounter = Math.Max(chilledBefore, ChillTicks);
        }
    }

    public override void Reset()
    {
        base.Reset();

        cooldown = 0;
        plantingSlamDone = false;
        wholeLawn = false;
        castTicks = 0;
        slammed = false;
        skinApplied = false;
    }

    #endregion
}
