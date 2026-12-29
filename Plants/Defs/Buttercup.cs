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

// Buttercup - PvZ2 plant (9.5.1, Buttercup Brawl arena), checked against https://plantsvszombies.wiki.gg/wiki/Buttercup_(PvZ2) and the ripped PAM
// (BUTTERCUP, SPLAT_KERNALPULT_BUTTER, BUTTERCUP_BUTTER). The PLANTPROPERTIES data has no entry for her (an arena plant), so the numbers are the wiki's.
//
// Wiki vs code:
//  * 25 sun, recharge 10 s, 900 toughness, 100 damage, 8 s stun, family Contain-mint -> same.
//  * "throws butter at any zombie that attacks her, which stuns them and leaves a butter puddle on the tile (lasting for 120 seconds). Zombies
//    that touch the buttered tile will be damaged and buttered, but the butter puddle will also be destroyed"
//                                                                              -> DONE: when a zombie that is not already buttered reaches her
//    (walks onto her or is eating her) she plays her attack and on its marker the butter lands on THAT zombie: 100 damage and the game's
//    butter for 8 s (it stops walking and chewing). The tile the zombie stands on gets a butter puddle for 120 s; the first zombie that
//    steps on it unbuttered takes 100 and is buttered for 8 s, and the puddle is gone.
//  * One puddle at a time per Buttercup: a new throw moves it (PvZ2 stacks them; the puddles belong to her here - a plant's state lives on
//    the plant - so they also go when she is eaten). The puddle's art is a child of her, so it goes with her.
//  * Throws are 1 per 4 s at the most (the wiki gives no figure: a GUESS, so she cannot keep a zombie permanently buttered).
//
// Not ported: Plant Food (150 damage, 12 s butter and puddles in front of her), the Contain-mint boost, level-ups, Mastery; the Chinese
// version's 2-tile reach.
//
// Plant Food (planting it on itself): wiki: butter right in front, 150 damage, 12 s stuck, a puddle. Built as said with
// the usual puddle.
[RegisterTypeInIl2Cpp]
public class ButtercupDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The butter puddle (loops) and the splat on the zombie.
    public static GameObject PuddlePrefab;
    public static GameObject SplatPrefab;

    public ButtercupDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update (contact trigger, puddle).
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Buttercup", false);
        SetDescription("Buttercup throws butter at any zombie that dares to bite her, then leaves a slippery puddle for the next one.", false);
        SetTooltip("Butters zombies that reach her (100 damage, 8 s stun) and leaves a puddle that does it again.", false);

        // Wiki: 25 sun, recharge 10 s, 900 toughness -> m_refreshTime 1000 (~100 ticks/sec).
        m_seedCost = 25;
        m_versusCost = 25;
        m_health = 900;

        m_refreshTime = 1000;
        m_versusBaseRefreshTime = 1000;
        m_versusSuddenDeathRefreshTime = 250;

        m_mintFamily = MintFamily.ContainMint;

        SetSeedPacketImage(CompleteCollectionMod.ButtercupBundleId, "assets/plantrip/buttercup/spr_seedpacket_buttercup.png");
        SetPreviewImage(CompleteCollectionMod.ButtercupBundleId, "assets/plantrip/buttercup/spr_seedpacket_buttercup.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Buttercup_Default",
            AssetBundleId = CompleteCollectionMod.ButtercupBundleId,
            SkinPrefabId = "assets/plantrip/buttercup/models/default/plant/buttercup.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.ButtercupBundleId,
                "assets/plantrip/buttercup/models/default/effects/butter/butter.prefab",
                prefab => PuddlePrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.ButtercupBundleId,
                "assets/plantrip/buttercup/models/default/projectile_hit/projectile_hit.prefab",
                prefab => SplatPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Buttercup: effect prefabs not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ButtercupBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loops), attack (30 frames = 100 ticks, a use_action marker at its frame 13 = the butter lands; exits into
// idle).
[RegisterTypeInIl2Cpp]
public class ButtercupBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 100 damage, 8 s stun, puddle 120 s (~100 ticks/sec).
    private const int Damage = 100;
    private const int StunTicks = 800;
    private const int PuddleTicks = 12000;

    // GUESS: one throw per 4 s at the most. The attack clip's marker is at +43 ticks; this failsafe covers an event that never arrives.
    private const int ThrowCooldownTicks = 400;
    private const int FailsafeTicks = 80;

    // A zombie "reaches" her when its body is within this many px of her middle (ahead) or is eating her.
    private const float ReachAhead = 60f;
    private const float ReachBehind = 20f;

    private const int CheckInterval = 5;
    private const int LastColumnIndex = 8;

    // The puddle art's scale (board px -> world), as the other tile effects.
    private const float BoardScale = 2.82f;

    private int cooldown;
    private int castTicks;
    private bool thrown;
    private int tick;
    private bool skinApplied;

    // The puddle: its tile's x range in board pixels (puddleTicks 0 = none), its art.
    private int puddleTicks;
    private float puddleLeft;
    private float puddleRight;
    private GameObject puddleObject;

    #endregion

    #region Constructors

    public ButtercupBehaviorController(IntPtr pointer) : base(pointer)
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
            if (!thrown && castTicks >= FailsafeTicks)
            {
                Throw();
            }

            if (castTicks >= 3 * FailsafeTicks)
            {
                castTicks = 0;
            }
        }

        if (tick % CheckInterval != 0)
        {
            return;
        }

        if (puddleTicks > 0)
        {
            puddleTicks -= CheckInterval;
            CheckPuddle();
        }

        if (castTicks == 0 && cooldown <= 0 && FindAttacker() != null)
        {
            castTicks = 1;
            thrown = false;
            PlayAnimation("attack");
        }
    }

    // The nearest zombie of her lane that has reached her and is not buttered already.
    private Zombie FindAttacker()
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        Zombie best = null;
        float bestLeft = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != Plant.mRow || entry.Zombie.mButteredCounter > 0)
            {
                continue;
            }

            bool reaches = (entry.Left < centerX + ReachAhead && entry.Right > centerX - ReachBehind)
                           || (entry.Zombie.mIsEating && plantRect.Overlaps(entry.Zombie.GetZombieAttackRect()));
            if (reaches && entry.Left < bestLeft)
            {
                best = entry.Zombie;
                bestLeft = entry.Left;
            }
        }

        return best;
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castTicks > 0)
        {
            Throw();
        }
    }

    // The butter lands: the attacker takes 100 and is buttered for 8 s; its tile gets the puddle.
    private void Throw()
    {
        if (thrown)
        {
            return;
        }

        thrown = true;
        cooldown = ThrowCooldownTicks;

        var target = FindAttacker();
        if (target == null)
        {
            return;
        }

        target.TakeDamage(Damage, DamageFlags.HitsShieldAndBody);
        if (target.IsDeadOrDying())
        {
            return;
        }

        ZombieStun.Apply(target, StunTicks);
        if (ButtercupDefinition.SplatPrefab != null && target.mController != null)
        {
            ZombieClipEffect.SpawnHit(target, ButtercupDefinition.SplatPrefab, 1f);
        }

        PlacePuddle((target.GetZombieRect().x + target.GetZombieRect().width / 2f));
    }

    // The puddle on the tile that holds x (board pixels) in her lane.
    internal void PlacePuddle(float x)
    {
        int row = Plant.mRow;
        int column = 0;
        for (int candidate = 0; candidate <= LastColumnIndex; candidate++)
        {
            if (x >= Board.GridToPixelX(candidate, row))
            {
                column = candidate;
            }
        }

        RemovePuddle();

        puddleLeft = Board.GridToPixelX(column, row);
        puddleRight = puddleLeft + 80f;
        puddleTicks = PuddleTicks;

        if (ButtercupDefinition.PuddlePrefab == null || Plant.mController == null)
        {
            return;
        }

        var plantTransform = Plant.mController.gameObject.transform;
        float parentScale = plantTransform.parent != null ? plantTransform.parent.lossyScale.x : 1f;
        float worldPerPixel = BoardScale * parentScale;
        float dx = (puddleLeft + 40f - Plant.GetPlantRect().x - Plant.GetPlantRect().width / 2f) * worldPerPixel;

        puddleObject = ZombieClipEffect.SpawnAtWorld(ButtercupDefinition.PuddlePrefab, plantTransform.position + new Vector3(dx, 0f, 0f), PuddleTicks / 100f, "animation3");
        if (puddleObject != null)
        {
            // A child of the plant: it goes when she does.
            puddleObject.transform.SetParent(plantTransform, true);
        }
    }

    // The first unbuttered zombie of the lane that stands on the puddle takes 100 and is buttered; the puddle is spent.
    private void CheckPuddle()
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || entry.Row != Plant.mRow
                || entry.Zombie.mButteredCounter > 0
                || entry.Left >= puddleRight
                || entry.Right <= puddleLeft)
            {
                continue;
            }

            var zombie = entry.Zombie;
            zombie.TakeDamage(Damage, DamageFlags.HitsShieldAndBody);
            if (!zombie.IsDeadOrDying())
            {
                ZombieStun.Apply(zombie, StunTicks);
                if (ButtercupDefinition.SplatPrefab != null && zombie.mController != null)
                {
                    ZombieClipEffect.SpawnHit(zombie, ButtercupDefinition.SplatPrefab, 1f);
                }
            }

            RemovePuddle();
            return;
        }

        if (puddleTicks <= 0)
        {
            RemovePuddle();
        }
    }

    // The puddle does not last into the next round.
    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        RemovePuddle();
    }

    private void RemovePuddle()
    {
        puddleTicks = 0;
        if (puddleObject != null)
        {
            UnityEngine.Object.Destroy(puddleObject);
            puddleObject = null;
        }
    }

    public override void Reset()
    {
        base.Reset();

        RemovePuddle();
        cooldown = 0;
        castTicks = 0;
        thrown = false;
        tick = 0;
        skinApplied = false;
    }

    #endregion
}
