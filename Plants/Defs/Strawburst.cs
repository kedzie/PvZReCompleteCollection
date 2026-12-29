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

// Strawburst - PvZ2 plant (Bombard-mint), checked against https://plantsvszombies.wiki.gg/wiki/Strawburst, PLANTPROPERTIES.json
// (StrawburstDefault) and the ripped PAMs (STRAWBURST, STRAWBURST_PROJECTILES).
//
// Wiki vs code:
//  * 400 sun, recharge 5 s, 300 toughness; tap to fire                                 -> same.
//  * "Grows: 10 s to medium, 15 s more to big; small 200 on one zombie, medium 400 and large 900 on 3x3" -> same.
//  * "Regrows 7.5 s after firing"                                                      -> same, then it grows again from small.
//  * "Eaten, it bursts for the small berry's damage"                                   -> DONE (on 3x3 here).
// GUESS: the berry is lobbed at the nearest zombie of its own lane.
// Plant Food (wiki: strawberries for every zombie) -> a 400 strawberry each. Not ported: Bombard-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class StrawburstDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject BerryPrefab;
    public static GameObject HitPrefab;

    public StrawburstDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Strawburst", false);
        SetDescription("Strawburst's berry keeps ripening. Fire it early for a quick hit, or wait and burst a whole crowd.", false);
        SetTooltip("Tap to lob his berry. The longer it grows, the bigger the burst: 200, 400, 900.", false);

        PlantSetup.Stats(this, 400, 300, 500, MintFamily.BombardMint);

        string bundle = CompleteCollectionMod.StrawburstBundleId;
        PlantSetup.Art(this, bundle, "strawburst", "Strawburst_Default");
        PlantSetup.Shot(bundle, "strawburst", "projectile", p => BerryPrefab = p);
        PlantSetup.Shot(bundle, "strawburst", "projectile", p => HitPrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<StrawburstBehaviorController>();
    }
}

// Clips: stageN_idle (held), stage1_transform / stage2_transform (into the next stage's idle), stageN_attack (into stage1_cooldown, held
// while he regrows), stage1_spawn (into stage1_idle, the default).
[RegisterTypeInIl2Cpp]
public class StrawburstBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int ToMedium = 1000;
    private const int ToLarge = 2500;
    private const int RegrowTicks = 750;
    private const int ThrowDelay = 60;      // ticks into the attack clip
    private const int FlightTicks = 80;

    private static readonly int[] Damage = { 200, 400, 900 };

    private readonly FlyingArtList berries = new();
    private int grown;          // ticks of growth
    private int stage;          // 0 small, 1 medium, 2 large
    private int regrow;         // > 0: nothing to fire
    private int throwing;       // > 0: the attack clip is running
    private int thrownStage;
    private bool burst;

    #endregion

    public StrawburstBehaviorController(IntPtr pointer) : base(pointer)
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

        berries.Tick();

        if (!burst && Plant.mPlantHealth <= 20)
        {
            burst = true;
            Blast(Plant.mX + 40f, Plant.mRow, Damage[0], true);
            Plant.Die();
            return;
        }

        if (throwing > 0)
        {
            if (++throwing == ThrowDelay)
            {
                Throw();
            }

            if (throwing >= 130)
            {
                throwing = 0;
                regrow = RegrowTicks;
                PlayAnimation("stage1_cooldown");
            }

            return;
        }

        if (regrow > 0)
        {
            if (--regrow == 0)
            {
                grown = 0;
                stage = 0;
                PlayAnimation("stage1_spawn");
            }

            return;
        }

        if (stage < 2)
        {
            grown++;
            if (grown == ToMedium)
            {
                stage = 1;
                PlayAnimation("stage1_transform");
            }
            else if (grown == ToLarge)
            {
                stage = 2;
                PlayAnimation("stage2_transform");
            }
        }
    }

    public override bool IsTapAimReady() => regrow <= 0 && throwing <= 0 && Target() != null;

    public override void OnPlantTapped(int x, int y)
    {
        if (Board == null || regrow > 0 || throwing > 0 || Target() == null)
        {
            return;
        }

        throwing = 1;
        thrownStage = stage;
        PlayAnimation($"stage{stage + 1}_attack");
    }

    // The nearest zombie of the lane.
    private Zombie Target()
    {
        if (Board == null)
        {
            return null;
        }

        Zombie nearest = null;
        float nearestLeft = float.MaxValue;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == Plant.mRow && entry.Right > Plant.mX && entry.Left < 800f && entry.Left < nearestLeft)
            {
                nearest = entry.Zombie;
                nearestLeft = entry.Left;
            }
        }

        return nearest;
    }

    private void Throw()
    {
        var zombie = Target();
        var from = PlantEffectSpawner.ArtPoint(Plant, 0f, 120f);
        if (zombie == null || from == null)
        {
            return;
        }

        int size = thrownStage;
        int row = zombie.mRow;
        float atX = 0f;
        Func<Vector3?> aim = () =>
        {
            if (!zombie.IsDeadOrDying())
            {
                var rect = zombie.GetZombieRect();
                atX = rect.x + rect.width / 2f;
                return PlantArt.ZombiePoint(zombie);
            }

            return null;
        };
        aim();

        berries.Add(FlyingArt.Launch(StrawburstDefinition.BerryPrefab, Plant, from.Value, aim, FlightTicks, at =>
        {
            Blast(atX, row, Damage[size], size > 0);
            if (StrawburstDefinition.HitPrefab != null)
            {
                ZombieClipEffect.SpawnAtWorld(StrawburstDefinition.HitPrefab, at, 1.2f, $"impact{size + 1}");
            }
        }, 220f * PlantArt.BoardPixel(Plant), 6f, 1f, $"projectile{size + 1}"));
    }

    // One zombie (the small berry) or everything in 3x3.
    private void Blast(float x, int row, int damage, bool wide)
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Zombie.IsDeadOrDying())
            {
                continue;
            }

            int rows = Math.Abs(entry.Row - row);
            bool hit = wide
                ? rows <= 1 && entry.Right > x - 120f && entry.Left < x + 120f
                : rows == 0 && entry.Right > x - 30f && entry.Left < x + 30f;
            if (hit)
            {
                entry.Zombie.TakeDamage(damage, DamageFlags.HitsShieldAndBody);
                if (!wide)
                {
                    return;
                }
            }
        }
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        berries.Clear();
    }

    // Plant Food (wiki): a huge strawberry for every zombie on the lawn, 400 each.
    internal void Feed()
    {
        var from = PlantEffectSpawner.ArtPoint(Plant, 0f, 120f);
        if (from == null)
        {
            return;
        }

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Left > 800f)
            {
                continue;
            }

            var zombie = entry.Zombie;
            berries.Add(FlyingArt.Launch(StrawburstDefinition.BerryPrefab, Plant, from.Value,
                () => zombie.IsDeadOrDying() ? null : PlantArt.ZombiePoint(zombie), FlightTicks + UnityEngine.Random.Range(0, 40), at =>
                {
                    if (!zombie.IsDeadOrDying())
                    {
                        zombie.TakeDamage(400, DamageFlags.HitsShieldAndBody);
                    }

                    if (StrawburstDefinition.HitPrefab != null)
                    {
                        ZombieClipEffect.SpawnAtWorld(StrawburstDefinition.HitPrefab, at, 1.2f, "impact3");
                    }
                }, 260f * PlantArt.BoardPixel(Plant), 6f, 1f, "projectile3"));
        }
    }

    public override void Reset()
    {
        base.Reset();
        berries.Clear();
        grown = 0;
        stage = 0;
        regrow = 0;
        throwing = 0;
        burst = false;
    }

    #endregion
}
