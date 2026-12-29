using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Meteor Flower - PvZ2 plant (Pepper-mint), checked against https://plantsvszombies.wiki.gg/wiki/Meteor_Flower, PLANTPROPERTIES.json
// (MeteorFlowerDefault) and the ripped PAMs (METEORFLOWER, METEORFLOWER_METEOR / _MOLTENPOOL / _FX).
//
// Wiki vs code:
//  * 250 sun, recharge 5 s, 250 toughness                                              -> same.
//  * "Two meteors every 7 s on random targets anywhere, 35 % on the last spot again; 120 damage over three tiles of the lane" -> same.
//  * "Leaves a molten pool: 10 a second for 2 s"                                       -> same.
// Plant Food (wiki: great meteors) -> three, 140 over 3x3.
// Not ported: Pepper-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class MeteorFlowerDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject MeteorPrefab;
    public static GameObject BlastPrefab;
    public static GameObject PoolPrefab;

    public MeteorFlowerDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Meteor Flower", false);
        SetDescription("Meteor Flower has a friend in high places who throws rocks, mostly at zombies.", false);
        SetTooltip("Calls two meteors down anywhere on the lawn.", false);

        PlantSetup.Stats(this, 250, 250, 500, MintFamily.PepperMint);

        string bundle = CompleteCollectionMod.MeteorFlowerBundleId;
        PlantSetup.Art(this, bundle, "meteorflower", "MeteorFlower_Default");
        PlantSetup.Shot(bundle, "meteorflower", "projectile", p => MeteorPrefab = p);
        PlantSetup.Effect(bundle, "meteorflower", "blast", p => BlastPrefab = p);
        PlantSetup.Effect(bundle, "meteorflower", "molten", p => PoolPrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<MeteorFlowerBehaviorController>();
    }
}

// Clips: idle (default) and "attack" (the call, on its marker).
[RegisterTypeInIl2Cpp]
public class MeteorFlowerBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int CooldownTicks = 700;
    private const int FailsafeTicks = 90;
    private const int FallTicks = 60;
    private const int SecondDelay = 30;
    private const int Damage = 120;
    private const float HalfWidth = 120f;
    private const int PoolTicks = 200;
    private const int PoolDamage = 5;        // every half second: 10 a second

    private struct Spot
    {
        public float X;
        public int Row;
        public int Left;
        public bool Great;
    }

    private readonly FlyingArtList meteors = new();
    private readonly List<Spot> pools = new();
    private Spot? last;
    private int cooldown = 300;
    private int cast;
    private int second;
    private int great;

    #endregion

    public MeteorFlowerBehaviorController(IntPtr pointer) : base(pointer)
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

        meteors.Tick();
        Burn();

        if (cast > 0 && ++cast >= FailsafeTicks)
        {
            Call();
        }

        if (second > 0 && --second == 0)
        {
            Drop();
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        if (!ZombieSnapshot.Get(Board).Any(e => e.Targetable && e.Left < 800f))
        {
            cooldown = 20;
            return;
        }

        cooldown = CooldownTicks;
        cast = 1;
        PlayAnimation("attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (cast > 0)
        {
            Call();
        }
    }

    private void Call()
    {
        cast = 0;
        Drop();
        second = SecondDelay;
    }

    private void Drop()
    {
        if (Board == null)
        {
            return;
        }

        var targets = ZombieSnapshot.Get(Board).Where(e => e.Targetable && e.Left < 800f).ToList();
        Spot spot;
        if (last.HasValue && UnityEngine.Random.value < 0.35f)
        {
            spot = last.Value;
        }
        else if (targets.Count > 0)
        {
            var entry = targets[UnityEngine.Random.Range(0, targets.Count)];
            spot = new Spot { X = (entry.Left + entry.Right) / 2f, Row = entry.Row };
        }
        else
        {
            return;
        }

        spot.Great = great > 0;
        last = spot;

        if (!PlantEffectSpawner.TryGetAnchor(Plant, out var anchor, out _))
        {
            return;
        }

        float pixel = PlantArt.BoardPixel(Plant);
        int column = Plant.mPlantCol;
        var ground = anchor + new Vector3((spot.X - (Plant.mX + 40f)) * pixel,
            -(Board.GridToPixelY(column, spot.Row) - Board.GridToPixelY(column, Plant.mRow)) * pixel, 0f);
        var from = ground + new Vector3(-220f * pixel, 550f * pixel, 0f);

        meteors.Add(FlyingArt.Launch(MeteorFlowerDefinition.MeteorPrefab, Plant, from, () => ground + new Vector3(0f, 30f * pixel, 0f),
            FallTicks, at => Land(spot, ground), 0f, 0f, 1f, null, -90f));
    }

    private void Land(Spot spot, Vector3 ground)
    {
        if (PlantEffectSpawner.TryGetAnchor(Plant, out _, out float unit))
        {
            if (MeteorFlowerDefinition.BlastPrefab != null)
            {
                ZombieClipEffect.SpawnAtWorld(MeteorFlowerDefinition.BlastPrefab, ground, 1.2f, null, unit);
            }

            if (MeteorFlowerDefinition.PoolPrefab != null)
            {
                ZombieClipEffect.SpawnAtWorld(MeteorFlowerDefinition.PoolPrefab, ground, 2f, null, unit);
            }
        }

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && Math.Abs(entry.Row - spot.Row) <= (spot.Great ? 1 : 0) && entry.Right > spot.X - HalfWidth && entry.Left < spot.X + HalfWidth
                && !entry.Zombie.IsDeadOrDying())
            {
                entry.Zombie.TakeDamage(spot.Great ? 140 : Damage, DamageFlags.HitsShieldAndBody);
            }
        }

        spot.Left = PoolTicks;
        pools.Add(spot);
    }

    // The molten pools: one tile wide, twice a second.
    private void Burn()
    {
        for (int i = pools.Count - 1; i >= 0; i--)
        {
            var pool = pools[i];
            pool.Left--;

            if (pool.Left % 50 == 0)
            {
                foreach (var entry in ZombieSnapshot.Get(Board))
                {
                    if (entry.Targetable && entry.Row == pool.Row && entry.Right > pool.X - 40f && entry.Left < pool.X + 40f
                        && !entry.Zombie.IsDeadOrDying())
                    {
                        entry.Zombie.TakeDamage(PoolDamage, DamageFlags.HitsShieldAndBody);
                    }
                }
            }

            if (pool.Left <= 0)
            {
                pools.RemoveAt(i);
            }
            else
            {
                pools[i] = pool;
            }
        }
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        meteors.Clear();
        pools.Clear();
    }

    // Plant Food (wiki): three great meteors, 140 over 3x3.
    internal void Feed()
    {
        great = 3;
        Drop();
        Drop();
        Drop();
        great = 0;
    }

    public override void Reset()
    {
        base.Reset();
        meteors.Clear();
        pools.Clear();
        last = null;
        cooldown = 300;
        cast = 0;
        second = 0;
    }

    #endregion
}
