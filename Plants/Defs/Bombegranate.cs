using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Common.Audio;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

[RegisterTypeInIl2Cpp]
public class BombegranateDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public BombegranateDefinition(IntPtr pointer) : base(pointer)
    {
        // Instant plant, same shape as Gold Bloom: the controller starts the clip, an Animation Event
        // on the clip does the action, another one removes the plant.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Bombegranate", false);
        SetDescription("Bombegranate is a pomegranate with a very short fuse. It blows up zombies in a 3x3 area and leaves nine clusters of pomegranate seeds behind, which go off under the first zombie to step on them.", false);
        SetTooltip("Explodes at once, destroying every zombie in a 3x3 area, and leaves seeds on those nine tiles that explode (200 damage) when a zombie steps on them.", false);

        // PvZ2 BombegranateDefault: Cost 150, Hitpoints 300, PacketCooldown 35, IsInstant/IsConsumable.
        // Replanted's Cherry Bomb costs 150 too (and recharges slower than this). PacketCooldown 35 ->
        // m_refreshTime 3500 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 3500;
        m_versusBaseRefreshTime = 3500;
        m_versusSuddenDeathRefreshTime = 875;

        // PvZ2 lists the Bombardmint family, but the plant is gone within about two seconds, so
        // there is nothing for a mint to buff (m_mintFamily stays None, like Gold Bloom).

        SetSeedPacketImage(CompleteCollectionMod.BombegranateBundleId, "assets/plantrip/bombegranate/spr_seedpacket_bombegranate.png");
        SetPreviewImage(CompleteCollectionMod.BombegranateBundleId, "assets/plantrip/bombegranate/spr_seedpacket_bombegranate.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Bombegranate_Default",
            AssetBundleId = CompleteCollectionMod.BombegranateBundleId,
            SkinPrefabId = "assets/plantrip/bombegranate/models/default/plant/bombegranate.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code: the fuse/blast sounds are PlaySound Animation
        // Events baked into the three attack clips from the PAM (see PvZRipTools plant_sounds.py),
        // and the blast itself (flash, crater, smoke) is part of those clips' art.

        PlantSeedType = m_seedType;
    }

    // The seed clusters it leaves behind are Bombegranates planted in a seed state (see BombegranateSeeds): they count as a layer
    // plant, so any plant may be planted on a tile that holds only seeds (the wiki: "these seeds can be planted on"), but a
    // Bombegranate the player plants is an ordinary plant.
    public override bool IsLayerPlant(Plant plant)
    {
        return BombegranateSeeds.IsSeed(plant);
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BombegranateBehaviorController>();
    }
}

// PvZ2 has three attack animations for it (AnimRigProps AttackAnimations: attack, attack2, attack3), one
// picked per planting; each has the PlaySound event on +1, a use_action marker on +12 (0.4 s: the
// fuse - PvZ2's CooldownTimeMin 1 "how long before we explode" is measured from the plant's start) and
// ends in an OwnerDie event. The bundle build bakes the ExecuteAttack and OwnerDie events on all three.
[RegisterTypeInIl2Cpp]
public class BombegranateBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private static readonly string[] AttackClips = { "attack", "attack2", "attack3" };

    // PvZ2 BombegranateDefault Action: "radius" explosion, ExplodeRadius 2.0736 (1.44 tiles, the
    // "3by3" of its stats), Damage 1800, Burns. Replanted's Cherry Bomb is the same thing (radius
    // 115 px, the lanes either side, 1800 damage, zombies burn to ash), so it is done the same way.
    private const int BlastRadius = 115;
    private const int RowRange = 1;

    private const DamageRangeFlags BlastTargets = DamageRangeFlags.Ground | DamageRangeFlags.Flying
                                                  | DamageRangeFlags.Submerged | DamageRangeFlags.OffGround;

    // Let the skin finish applying before asking it to play a clip.
    private const float StartDelaySeconds = 0.1f;

    // Safety net only: if the OwnerDie event never fires, remove the plant anyway.
    private const float GiveUpSeconds = 12f;

    private float elapsed;
    private bool started;
    private bool blasted;

    // Seed state (a Bombegranate that BombegranateSeeds.Scatter planted): lands, waits for a zombie, bursts once.
    private const int SeedBurstGiveUpTicks = 300;
    private bool seedStarted;
    private bool seedBurst;
    private int seedBurstTicks;

    #endregion

    #region Constructors

    public BombegranateBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void Update()
    {
        base.Update();

        elapsed += Time.deltaTime;

        if (BombegranateSeeds.IsSeed(Plant))
        {
            // Not a planted Bombegranate but one of its seeds: land (seed_land hands over to the looping seed_idle in the Animator).
            if (!seedStarted && IsSkinApplied)
            {
                seedStarted = true;
                PlayAnimation("seed_land");
            }

            return;
        }

        if (!started && elapsed >= StartDelaySeconds && IsSkinApplied)
        {
            started = true;
            PlayAnimation(AttackClips[UnityEngine.Random.Range(0, AttackClips.Length)]);
        }

        if (elapsed >= GiveUpSeconds)
        {
            elapsed = float.MinValue;
            Plant.Die();
        }
    }

    // Seed state: a zombie stepping on the cluster (or chewing it) sets it off. Counted in game ticks.
    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (!seedStarted || !BombegranateSeeds.IsSeed(Plant))
        {
            return;
        }

        if (seedBurst)
        {
            // Safety net only: seed_attack ends in an OwnerDie event that removes the spent seed.
            if (++seedBurstTicks >= SeedBurstGiveUpTicks)
            {
                seedBurstTicks = int.MinValue;
                Plant.Die();
            }

            return;
        }

        bool bitten = Plant.mPlantHealth < Plant.mPlantMaxHealth;
        var victim = BombegranateSeeds.FindVictim(Board, Plant, bitten);
        if (victim == null && !bitten)
        {
            return;
        }

        seedBurst = true;
        victim?.TakeDamage(BombegranateSeeds.SeedDamage, (DamageFlags)0);
        PlayAnimation("seed_attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (BombegranateSeeds.IsSeed(Plant))
        {
            return;
        }

        if (blasted)
        {
            return;
        }

        blasted = true;

        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float centerY = plantRect.y + plantRect.height / 2f;

        // The same native call Cherry Bomb uses: kills every zombie in the circle, in this and the
        // neighbouring lanes (burning them to ash).
        Board.KillAllZombiesInRadius(Plant.mRow, centerX, centerY, BlastRadius, RowRange, true, BlastTargets);
        Board.ShakeBoard(3, -4);

        // And the seed clusters on the nine tiles around (and under) it.
        BombegranateSeeds.Scatter(Board, Plant);
    }

    public override void Reset()
    {
        base.Reset();

        elapsed = 0f;
        started = false;
        blasted = false;
        seedStarted = false;
        seedBurst = false;
        seedBurstTicks = 0;
    }

    #endregion
}

// PvZ2 wiki: Bombegranate "explodes exactly like a Cherry Bomb and leaves behind nine clusters of pomegranate seeds in a 3x3
// area on the lawn, which will explode when a zombie steps on them, damaging the respective zombie" - 200 damage at level 1,
// "for each tile". "These seeds can be planted on and can also be shoveled up, but will not refund sun." Not on water, but on
// Lily Pads. The art is the plant's own PAM: seed_land (the cluster drops, 15 frames) -> seed_idle (loops) -> seed_attack (the
// burst, ending in an OwnerDie event).
//
// A seed is a real Bombegranate (Board.AddPlant) marked as a seed in the native Plant's mTargetX (a field nothing else uses for a
// non-stackable plant, and one the game saves, so a seed survives save/load). Its controller then plays the seed clips instead of
// the attack. The plants of a tile are native: the shovel, the sort order and the planting rules all work as for any plant, and
// BombegranateDefinition.IsLayerPlant lets the player plant on a tile that holds only seeds.
public static class BombegranateSeeds
{
    public const int SeedDamage = 200;

    // The value in Plant.mTargetX that marks a Bombegranate as a seed cluster (PlantInitialize resets it to -1).
    public const int SeedMarker = 9001;

    // The zombie's body centre within this many board pixels of the seed's tile centre sets it off; one that is chewing it
    // (the seed has lost health) within SeedChewReach.
    private const float TriggerHalfWidth = 30f;
    private const float ChewReach = 100f;

    private const int LastColumnIndex = 8;

    public static bool IsSeed(Plant plant)
    {
        return plant != null && plant.mSeedType == BombegranateDefinition.PlantSeedType && plant.mTargetX == SeedMarker;
    }

    // Called when the Bombegranate goes off: a seed on each of the nine tiles around (and under) it.
    public static void Scatter(Board board, Plant plant)
    {
        try
        {
            if (board == null || plant == null)
            {
                return;
            }

            int rows = board.GetNumRows();
            for (int row = plant.mRow - 1; row <= plant.mRow + 1; row++)
            {
                for (int column = plant.mPlantCol - 1; column <= plant.mPlantCol + 1; column++)
                {
                    if (column < 0 || column > LastColumnIndex || row < 0 || row >= rows)
                    {
                        continue;
                    }

                    // Not on water (a Lily Pad, or any plant, on it is fine), except where the Bombegranate itself stands.
                    bool isOwnTile = column == plant.mPlantCol && row == plant.mRow;
                    if (!isOwnTile && board.IsPoolSquare(column, row) && board.GetTopPlantAt(column, row, PlantPriority.Any) == null)
                    {
                        continue;
                    }

                    if (HasSeed(board, column, row))
                    {
                        continue;
                    }

                    var seed = board.AddPlant(column, row, BombegranateDefinition.PlantSeedType, SeedType.None, false, false);
                    if (seed != null)
                    {
                        seed.mTargetX = SeedMarker;
                    }
                }
            }
        }
        catch (Exception e)
        {
            MelonLogger.Error($"[Bombegranate] seeds not placed: {e}");
        }
    }

    private static bool HasSeed(Board board, int column, int row)
    {
        if (board.m_plants == null)
        {
            return false;
        }

        foreach (var item in board.m_plants.m_list)
        {
            var other = item.mItem;
            if (other != null && !other.mDead && other.mPlantCol == column && other.mRow == row && IsSeed(other))
            {
                return true;
            }
        }

        return false;
    }

    // The zombie of the seed's lane standing on it (or, when the seed is being chewed, the one within reach), nearest first.
    public static Zombie FindVictim(Board board, Plant seed, bool chewed)
    {
        if (board == null)
        {
            return null;
        }

        float tileCenter = board.GridToPixelX(seed.mPlantCol, seed.mRow) + 40f;
        float reach = chewed ? ChewReach : TriggerHalfWidth;
        Zombie best = null;
        float bestDistance = float.MaxValue;
        foreach (var entry in ZombieSnapshot.Get(board))
        {
            if (!entry.Targetable || entry.Row != seed.mRow)
            {
                continue;
            }

            var zombie = entry.Zombie;
            if (zombie.IsDeadOrDying() || zombie.mMindControlled || zombie.IsFlying() || !CanSetOff(zombie.mZombieType))
            {
                continue;
            }

            float distance = System.Math.Abs((entry.Left + entry.Right) / 2f - tileCenter);
            if (distance <= reach && distance < bestDistance)
            {
                bestDistance = distance;
                best = zombie;
            }
        }

        return best;
    }

    private static bool CanSetOff(ZombieType type)
    {
        switch (type)
        {
            case ZombieType.Gravestone:
            case ZombieType.Balloon:
            case ZombieType.Bungee:
            case ZombieType.Digger:
            case ZombieType.Boss:
                return false;
            default:
                return true;
        }
    }
}
