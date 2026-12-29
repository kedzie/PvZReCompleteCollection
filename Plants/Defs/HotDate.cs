using Il2CppInterop.Runtime;
using Il2CppReloaded;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using Il2CppReloaded.Services;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Hot Date - PvZ2 premium plant (Frostbite Caves), checked against https://plantsvszombies.wiki.gg/wiki/Hot_Date and PLANTPROPERTIES.json
// (HotDateDefault) + the ripped PAM (HOTDATE).
//
// Wiki vs code:
//  * 175 sun, recharge 25 s, toughness 2000 (the data file says 150 / 20 s / 4000: a later balance pass; the wiki wins)
//                                                                           -> Cost 175, PacketCooldown 25, Hitpoints 2000. (The data's
//    StartingCooldown 15 - the card starts half recharged in a level - is not ported.)
//  * "Zombies in lanes directly above and below him that get close enough switch into his lane, similar to Sweet Potato" (data:
//    NormalAttractRect x 0..80 on his column, +-1 lane; LaneChangeTime 0.6 s, TimeBetweenLaneChanges 5 s) -> DONE exactly like Sweet Potato
//    (the shared ZombieLaneLure): a zombie of the next lane whose body is over his column slides into his lane in 0.6 s, one lure every 5 s.
//    The data's MovableZombies exclusions (barrel roller, cannon, hamster ball, jetpack...) are the PvZ2 ones; ZombieLaneLure.CanBeMoved
//    already refuses what cannot be moved here (vehicles, bosses, flyers, water zombies out of their water...).
//  * "His appearance changes after absorbing 500, 1000 and 1500 damage" -> DONE: four poses (idle / damage / damage2 / damage3, the PAM's own)
//    at 1500 / 1000 / 500 health of 2000 (quarters, like Sweet Potato).
//  * "When eaten, he explodes like a Jalapeno, unleashing a lane of flame" (damage 1000) -> DONE: when chewing has brought him down to
//    5 % of his health (100 of 2000, just before the zombies would finish him) he plays his explosion ("death", 26 frames, the PAM's own
//    fireball) and on its 5th frame the lane burns: the game's own lane fire (Board.DoFwoosh, the Jalapeno's), a board shake and the
//    Jalapeno's ignite sound, and every zombie of his lane that is not mind-controlled takes 1000 damage (the wiki's number; the data says
//    1200). While the explosion plays he cannot be targeted, so nothing chews him any more and his health is lifted so a stray bite cannot
//    remove him early. Dr. Zomboss' ice ball in the lane is melted.
//  * "Excavator, Explorer and Turquoise Skull Zombies can destroy him without triggering his ability" -> the equivalent here: anything that
//    removes him without eating him down (a Gargantuar's smash, a Zomboni, a shovel, an instant kill) does not set off the blast.
//  * "He is freeze immune and warms nearby plants" (data NormalWarmingRadius: thaws frozen plants, 200 damage to ice grid items) -> NOT
//    ported (Replanted has no frozen plants or ice blocks); "freeze immune" is not needed for the same reason.
//  * "Trivia: he also deals separate, non-fire damage to the zombie that ate him" -> not ported (the lane blast hits it anyway).
//  * Zombies that burn to ash: the Jalapeno's ash death is not reproduced (plain TakeDamage; the blast reads as fire through DoFwoosh).
//
// Not ported: Plant Food (heals him fully and attracts zombies in a 4x3 area), the Pepper-mint boost (+1800), level-ups, Mastery, the warming
// pulses (above). The idle2 fidget is kept only as the "healed back to full" pose (see below), the Plant Food and tube clips are not
// imported. His looping idle/damage clips carry an idle voice line on frame 1 in the PAM; it is NOT baked (it would repeat every loop
// of every pose).
//
// Plant Food (planting it on itself): wiki: heals fully and attracts zombies in a 4x3 area, as Sweet Potato. Built as
// said.
[RegisterTypeInIl2Cpp]
public class HotDateDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public HotDateDefinition(IntPtr pointer) : base(pointer)
    {
        // A wall that lures and explodes: no projectile, no launch counter; the controller does everything.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Hot Date", false);
        SetDescription("Hot Date is a big, sturdy blocker that zombies in the next lanes wander over to. Once they have chewed him down, he goes off like a Jalapeno and burns his whole lane.", false);
        SetTooltip("A tough wall that lures zombies from the next lanes, and explodes into a lane of fire when eaten.", false);

        // PvZ2 wiki: Cost 175, Hitpoints 2000, PacketCooldown 25. PacketCooldown 25 -> m_refreshTime 2500 (~100 ticks/sec).
        m_seedCost = 175;
        m_versusCost = 175;
        m_health = 2000;

        m_refreshTime = 2500;
        m_versusBaseRefreshTime = 2500;
        m_versusSuddenDeathRefreshTime = 625;

        // PvZ2 family: Pepper-mint.
        m_mintFamily = MintFamily.PepperMint;

        SetSeedPacketImage(CompleteCollectionMod.HotDateBundleId, "assets/plantrip/hotdate/spr_seedpacket_hotdate.png");
        SetPreviewImage(CompleteCollectionMod.HotDateBundleId, "assets/plantrip/hotdate/spr_seedpacket_hotdate.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "HotDate_Default",
            AssetBundleId = CompleteCollectionMod.HotDateBundleId,
            SkinPrefabId = "assets/plantrip/hotdate/models/default/plant/hotdate.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from the plant's clips (see the header); the blast plays the game's Jalapeno ignite sound.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<HotDateBehaviorController>();
    }
}

// Clips (30 fps): "idle" (fresh, the Animator's default, loops), "damage" / "damage2" / "damage3" (the worn looks, loop), "idle2" (a second
// fresh look, loops: used to go back to the fresh pose after a heal, because "idle" itself is never played from code), "death" (26 frames,
// the explosion; a launch event baked on its 5th frame (frame 4) is the blast, an OwnerDie event near its end removes the plant).
[RegisterTypeInIl2Cpp]
public class HotDateBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // The poses by tier: tier 0 is the Animator's default "idle" (never played by code), "idle2" is the way back to it after a heal.
    private static readonly string[] TierClips = { "idle2", "damage", "damage2", "damage3" };

    // PvZ2: NormalAttractRect x 0..80 on his column, the lane above and below; TimeBetweenLaneChanges 5 s (~100 ticks/sec).
    private const float AttractWidth = 80f;
    private const int CheckInterval = 10;
    private const int LureCooldownTicks = 500;

    // Wiki: 1000 damage to the zombies of the lane.
    private const int BlastDamage = 1000;

    // He goes off once chewing has brought him this low (a fraction of his health): the zombies' bites would otherwise finish him inside a
    // single tick and the plant is gone before this controller can look (the game removes a plant at 0 health in the zombie's own update).
    private const float TriggerHealthFraction = 0.05f;

    // While the explosion plays his health is lifted so nothing can remove him before the clip's OwnerDie event.
    private const int ExplodingHealth = 100000;

    // Safety net: if the clip's events never arrive, blast and leave anyway (the clip is 26 frames = 87 ticks).
    private const int BlastFailsafeTicks = 150;
    private const int LeaveFailsafeTicks = 350;

    private int tickCounter;
    private int shownTier = 0;
    private int lureCooldown;
    private bool exploding;
    private bool blasted;
    private int explodingTicks;

    #endregion

    #region Constructors

    public HotDateBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    private int CurrentTier
    {
        get
        {
            int health = Plant.mPlantHealth;
            int max = Plant.mPlantMaxHealth;
            return health * 4 > max * 3 ? 0 : health * 2 > max ? 1 : health * 4 > max ? 2 : 3;
        }
    }

    // While he explodes, zombies must stop chewing him (the same native route Lava Guava uses: a plant that cannot be targeted is "not there"
    // for FindPlantTarget).
    public override bool CanBeTargetedBy(ZombieAttackType attackType)
    {
        return !exploding;
    }

    public override bool CanBeSquished()
    {
        return !exploding;
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (exploding)
        {
            TickExplosion();
            return;
        }

        tickCounter++;
        if (lureCooldown > 0)
        {
            lureCooldown--;
        }

        // Every tick (two field reads): a bite could take him from above the threshold to nothing between two interval checks.
        if (Plant.mPlantMaxHealth > 0 && Plant.mPlantHealth <= Plant.mPlantMaxHealth * TriggerHealthFraction)
        {
            StartExploding();
            return;
        }

        if (tickCounter % CheckInterval != 0 || Board == null)
        {
            return;
        }

        if (lureCooldown <= 0)
        {
            TryLure();
        }

        int tier = CurrentTier;
        if (tier == shownTier)
        {
            return;
        }

        shownTier = tier;
        PlayAnimation(TierClips[tier]);
    }

    // The first ticks of the explosion: he cannot be hurt any more, and the failsafes count.
    private void StartExploding()
    {
        exploding = true;
        explodingTicks = 0;
        Plant.mPlantHealth = ExplodingHealth;
        PlayAnimation("death");
    }

    private void TickExplosion()
    {
        explodingTicks++;
        if (!blasted && explodingTicks >= BlastFailsafeTicks)
        {
            Blast();
        }

        if (explodingTicks >= LeaveFailsafeTicks)
        {
            explodingTicks = int.MinValue;
            Plant.Die();
        }
    }

    // ExecuteAttack event on the 5th frame (frame 4) of the "death" clip: the lane burns.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (exploding)
        {
            Blast();
        }
    }

    private void Blast()
    {
        if (blasted || Board == null)
        {
            return;
        }

        blasted = true;
        int row = Plant.mRow;

        Board.DoFwoosh(row);
        ScorchoakBehaviorController.LightArea(Board, row, row, 0f, 900f);
        Board.ShakeBoard(3, -4);
        AppCore.GetService<IAudioService>().PlayFoley(FoleyType.JalapenoIgnite);
        BossBalls.MeltIceBall(Board, row);

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row)
            {
                continue;
            }

            var zombie = entry.Zombie;
            if (!zombie.IsDeadOrDying())
            {
                zombie.TakeDamage(BlastDamage, DamageFlags.HitsShieldAndBody);
            }
        }
    }

    // Pull one zombie from the lane above or below into this lane when its body is over his column (the same as Sweet Potato).
    private void TryLure()
    {
        var board = Board;
        if (board?.m_zombies?.m_list == null)
        {
            return;
        }

        int rows = board.GetNumRows();
        float left = board.GridToPixelX(Plant.mPlantCol, Plant.mRow);
        float right = left + AttractWidth;

        foreach (var entry in ZombieSnapshot.Items(board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || Math.Abs(zombie.mRow - Plant.mRow) != 1
                || zombie.mRow < 0 || zombie.mRow >= rows
                || !ZombieLaneLure.CanBeMoved(zombie))
            {
                continue;
            }

            var rect = zombie.GetZombieRect();
            if (rect.x >= right || rect.x + rect.width <= left
                || ZombieLaneLure.CrossesWater(board, zombie, Plant.mRow))
            {
                continue;
            }

            ZombieLaneLure.Start(zombie, Plant.mRow);
            lureCooldown = LureCooldownTicks;
            return;
        }
    }

    public override void Reset()
    {
        base.Reset();

        tickCounter = 0;
        shownTier = 0;
        lureCooldown = 0;
        exploding = false;
        blasted = false;
        explodingTicks = 0;
    }

    #endregion
}
