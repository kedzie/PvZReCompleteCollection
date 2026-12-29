using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Electric Currant - PvZ2 plant (Fila-mint), checked against https://plantsvszombies.wiki.gg/wiki/Electric_Currant, PLANTPROPERTIES.json
// (ElectricCurrantDefault) and the ripped PAMs (ELECTRICCURRANT, ELECTRICCURRANT_GROUNDEFFECT_HORIZONTAL, ELECTRICCURRANT_HIT).
//
// Wiki vs code:
//  * 150 sun, recharge 10 s, 200 toughness                                             -> same.
//  * "Zaps the zombies on its tile, 48 damage every 1.5 s, knocking them back half a tile" -> same.
//  * "Two Currants in the same row or column make an electric fence, 40 damage a second to zombies crossing; it goes when either
//    Currant goes"                                                                      -> same: each joins its nearest partner to the
//    right and the nearest below.
// Plant Food (wiki: a stronger fence) -> bite and fence do 80 while he stands.
// Not ported: Fila-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class ElectricCurrantDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject FencePrefab;
    public static GameObject ZapPrefab;

    public ElectricCurrantDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Electric Currant", false);
        SetDescription("One Electric Currant bites. Two in a line make a fence of lightning between them.", false);
        SetTooltip("Zaps zombies on it. Two in the same row or column make an electric fence.", false);

        PlantSetup.Stats(this, 150, 200, 1000, MintFamily.FilaMint);

        string bundle = CompleteCollectionMod.ElectricCurrantBundleId;
        PlantSetup.Art(this, bundle, "electriccurrant", "ElectricCurrant_Default");
        PlantSetup.Effect(bundle, "electriccurrant", "fence_h", p => FencePrefab = p);
        PlantSetup.Effect(bundle, "electriccurrant", "zap", p => ZapPrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ElectricCurrantBehaviorController>();
    }
}

// Clips: idle (default), attack_start -> attack_loop (held while zombies are on it) -> attack_end -> idle.
[RegisterTypeInIl2Cpp]
public class ElectricCurrantBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int BiteDamage = 48;
    private const int BiteTicks = 150;
    private const float Knockback = 40f;
    private const int BoostDamage = 80;
    private const int FenceDamage = 40;
    private const int FenceTicks = 100;
    private const float NodeUp = 45f;        // art px above the anchor where the fence hangs

    private sealed class Fence
    {
        public Plant Partner;
        public LinkArt Art;
        public bool Across;      // along the row (else down the column)
    }

    private readonly Fence across = new() { Across = true };
    private readonly Fence down = new();
    private int tick;
    private int bite = 30;
    private bool attacking;
    private bool boosted;

    #endregion

    public ElectricCurrantBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        tick++;

        if (tick % 25 == 1)
        {
            FindPartners();
        }

        Draw(across);
        Draw(down);

        if (tick % FenceTicks == 0)
        {
            Shock(across);
            Shock(down);
        }

        if (bite > 0)
        {
            bite--;
        }

        if (tick % 10 == 0)
        {
            Bite();
        }
    }

    // Zap what stands on the tile, every 1.5 s.
    private void Bite()
    {
        float left = Plant.mX - 10f;
        float right = Plant.mX + 90f;
        var on = ZombieSnapshot.Get(Board)
            .Where(e => e.Targetable && e.Row == Plant.mRow && e.Left < right && e.Right > left && !e.Zombie.IsDeadOrDying())
            .Select(e => e.Zombie)
            .ToList();

        if (on.Count == 0)
        {
            if (attacking)
            {
                attacking = false;
                PlayAnimation("attack_end");
            }

            return;
        }

        if (!attacking)
        {
            attacking = true;
            PlayAnimation("attack_start");
        }

        if (bite > 0)
        {
            return;
        }

        bite = BiteTicks;
        foreach (var zombie in on)
        {
            zombie.TakeDamage(boosted ? BoostDamage : BiteDamage, DamageFlags.HitsShieldAndBody);
            ZombieClipEffect.SpawnHit(zombie, ElectricCurrantDefinition.ZapPrefab, 0.8f);
            if (!zombie.IsDeadOrDying() && !PlantSetup.IsBig(zombie.mZombieType))
            {
                ZombiePushBack.Push(zombie, Board, Knockback, 20, 10f);
            }
        }
    }

    private void FindPartners()
    {
        Plant right = null;
        Plant below = null;
        foreach (var item in Board.m_plants.m_list)
        {
            var plant = item?.mItem;
            if (plant == null || plant.mDead || plant.mSeedType != ElectricCurrantDefinition.PlantSeedType)
            {
                continue;
            }

            if (plant.mRow == Plant.mRow && plant.mPlantCol > Plant.mPlantCol && (right == null || plant.mPlantCol < right.mPlantCol))
            {
                right = plant;
            }

            if (plant.mPlantCol == Plant.mPlantCol && plant.mRow > Plant.mRow && (below == null || plant.mRow < below.mRow))
            {
                below = plant;
            }
        }

        Join(across, right);
        Join(down, below);
    }

    private static void Join(Fence fence, Plant partner)
    {
        if (partner?.Pointer == fence.Partner?.Pointer)
        {
            return;
        }

        fence.Art?.Discard();
        fence.Art = null;
        fence.Partner = partner;
    }

    private void Draw(Fence fence)
    {
        if (fence.Partner == null)
        {
            return;
        }

        if (fence.Partner.mDead || fence.Partner.mSeedType != ElectricCurrantDefinition.PlantSeedType)
        {
            Join(fence, null);
            return;
        }

        var from = PlantEffectSpawner.ArtPoint(Plant, 0f, NodeUp);
        var to = PlantEffectSpawner.ArtPoint(fence.Partner, 0f, NodeUp);
        if (from == null || to == null)
        {
            return;
        }

        // The art has a lifetime cap; make a new one when it is gone.
        if (fence.Art == null || !fence.Art.Alive)
        {
            fence.Art = LinkArt.Create(ElectricCurrantDefinition.FencePrefab, Plant, PlantArt.Order(Board, fence.Partner.mRow));
        }

        fence.Art?.Set(from.Value, to.Value);
    }

    private void Shock(Fence fence)
    {
        var partner = fence.Partner;
        if (partner == null || partner.mDead)
        {
            return;
        }

        float here = Plant.mX + 40f;
        float there = partner.mX + 40f;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Zombie.IsDeadOrDying())
            {
                continue;
            }

            bool crossing = fence.Across
                ? entry.Row == Plant.mRow && entry.Left < there && entry.Right > here
                : entry.Row >= Plant.mRow && entry.Row <= partner.mRow && entry.Left < here && entry.Right > here;
            if (crossing)
            {
                entry.Zombie.TakeDamage(boosted ? BoostDamage : FenceDamage, DamageFlags.HitsShieldAndBody);
                ZombieClipEffect.SpawnHit(entry.Zombie, ElectricCurrantDefinition.ZapPrefab, 0.8f);
            }
        }
    }

    private void DropFences()
    {
        Join(across, null);
        Join(down, null);
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        DropFences();
    }

    // Plant Food (wiki): the bite and the fence go up to 80 for as long as he stands.
    internal void Feed() => boosted = true;

    public override void Reset()
    {
        base.Reset();
        DropFences();
        tick = 0;
        bite = 30;
        attacking = false;
        boosted = false;
    }

    #endregion
}
