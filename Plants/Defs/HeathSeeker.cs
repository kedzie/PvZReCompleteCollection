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

// Heath Seeker - PvZ2 plant (Spear-mint), checked against https://plantsvszombies.wiki.gg/wiki/Heath_Seeker, PLANTPROPERTIES.json
// (HeathSeekerDefault) and the ripped PAMs (HEATHSEEKER, HEATHSEEKER_PROJECTILE / _HIT).
//
// Wiki vs code:
//  * 125 sun, recharge 20 s, single use, reaches anywhere on the lawn                  -> same.
//  * "560 to its target, then it bursts into nine homing darts of 190 that go through up to three zombies" -> the target takes 560, then
//    nine darts fly, each at one of the other zombies (the target again if it is alone), at most three darts to a zombie.
//    GUESS: which zombie first: the one with the most health.
// Not ported: Spear-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class HeathSeekerDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject DartPrefab;
    public static GameObject HitPrefab;

    public HeathSeekerDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Heath Seeker", false);
        SetDescription("Heath Seeker picks the biggest problem on the lawn, flies at it and comes apart into a volley of darts.", false);
        SetTooltip("One use: 560 damage to the toughest zombie, then nine homing darts.", false);

        PlantSetup.Stats(this, 125, 300, 2000, MintFamily.SpearMint);

        string bundle = CompleteCollectionMod.HeathSeekerBundleId;
        PlantSetup.Art(this, bundle, "heathseeker", "HeathSeeker_Default");
        PlantSetup.Shot(bundle, "heathseeker", "projectile", p => DartPrefab = p);
        PlantSetup.Shot(bundle, "heathseeker", "projectile_hit", p => HitPrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<HeathSeekerBehaviorController>();
    }
}

// Clips: idle (default), attack_start -> attack_loop (held) -> attack_end.
[RegisterTypeInIl2Cpp]
public class HeathSeekerBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int LaunchTicks = 60;
    private const int FlightTicks = 55;
    private const int FinalDamage = 560;
    private const int DartDamage = 190;
    private const int Darts = 9;
    private const int DartsPerZombie = 3;
    private const int DartTicks = 40;

    private readonly FlyingArtList flights = new();
    private int tick;
    private int going;         // > 0: launching
    private bool launched;
    private int sent;          // darts sent; -1 = the main shot has not landed

    #endregion

    public HeathSeekerBehaviorController(IntPtr pointer) : base(pointer)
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
        flights.Tick();

        if (launched)
        {
            if (flights.Count == 0)
            {
                Plant.Die();
            }

            return;
        }

        if (going > 0)
        {
            if (++going >= LaunchTicks)
            {
                Launch();
            }

            return;
        }

        if (tick % 10 == 0 && Toughest() != null)
        {
            going = 1;
            PlayAnimation("attack_start");
        }
    }

    private Zombie Toughest()
    {
        Zombie best = null;
        int bestHealth = 0;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Left > 800f)
            {
                continue;
            }

            var zombie = entry.Zombie;
            int health = zombie.mBodyHealth + zombie.mHelmHealth + zombie.mShieldHealth;
            if (health > bestHealth)
            {
                best = zombie;
                bestHealth = health;
            }
        }

        return best;
    }

    private void Launch()
    {
        var target = Toughest();
        var from = PlantEffectSpawner.ArtPoint(Plant, 0f, 80f);
        if (target == null || from == null)
        {
            // Nothing left to seek: wait for the next one.
            going = 0;
            ReturnToDefaultState();
            return;
        }

        launched = true;
        PlayAnimation("attack_end");
        flights.Add(FlyingArt.Launch(HeathSeekerDefinition.DartPrefab, Plant, from.Value,
            () => target.IsDeadOrDying() ? null : PlantArt.ZombiePoint(target), FlightTicks, at =>
            {
                Hit(target, FinalDamage, at);
                Burst(target, at);
            }, 60f * PlantArt.BoardPixel(Plant), 0f, 1.4f, null, 0f));
    }

    private void Burst(Zombie main, Vector3 at)
    {
        var others = ZombieSnapshot.Get(Board)
            .Where(e => e.Targetable && e.Left <= 800f && e.Zombie.Pointer != main.Pointer && !e.Zombie.IsDeadOrDying())
            .OrderBy(e => Math.Abs(e.Row - main.mRow) * 100f + Mathf.Abs(e.Zombie.mPosX - main.mPosX))
            .Select(e => e.Zombie)
            .ToList();
        if (others.Count == 0 && !main.IsDeadOrDying())
        {
            others.Add(main);
        }

        int darts = Math.Min(Darts, others.Count * DartsPerZombie);
        float pixel = PlantArt.BoardPixel(Plant);
        for (int i = 0; i < darts; i++)
        {
            var zombie = others[i % others.Count];
            var point = PlantArt.ZombiePoint(zombie) ?? at;
            flights.Add(FlyingArt.Launch(HeathSeekerDefinition.DartPrefab, Plant, at,
                () => zombie.IsDeadOrDying() ? point : PlantArt.ZombiePoint(zombie), DartTicks + i,
                landed => Hit(zombie, DartDamage, landed), (i % 2 == 0 ? 90f : -40f) * pixel, 0f, 0.7f, null, 0f));
        }
    }

    private static void Hit(Zombie zombie, int damage, Vector3 at)
    {
        if (zombie.IsDeadOrDying())
        {
            return;
        }

        zombie.TakeDamage(damage, DamageFlags.HitsShieldAndBody);
        ZombieClipEffect.SpawnHit(zombie, HeathSeekerDefinition.HitPrefab, 1f);
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        flights.Clear();
    }

    public override void Reset()
    {
        base.Reset();
        flights.Clear();
        tick = 0;
        going = 0;
        launched = false;
    }

    #endregion
}
