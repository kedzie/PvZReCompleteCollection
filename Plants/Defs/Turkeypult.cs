using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Turkey-pult - PvZ2 plant (Arma-mint), checked against https://plantsvszombies.wiki.gg/wiki/Turkey-pult, PLANTPROPERTIES.json
// (TurkeypultDefault) and the ripped PAMs (TURKEYPULT, TURKEYPULT_PROJECTILE / _HIT, TURKEYPULT_TURKEY).
//
// Wiki vs code:
//  * 150 sun, recharge 5 s, 300 toughness, lobs a turkey about every 3 s, 10 damage on landing -> same.
//  * "The turkey pecks that zombie (65 a second), then walks on to the right pecking until it leaves the lawn" -> same.
// GUESS: at most three of one pult's turkeys walk at a time. The turkeys are tofu; nothing attacks them.
// Plant Food (wiki: Turkzillas) -> six ordinary turkeys at random zombies. Not ported: the giant turkeys, Arma-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class TurkeypultDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject ThrownPrefab;
    public static GameObject HitPrefab;
    public static GameObject TurkeyPrefab;

    public TurkeypultDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Turkey-pult", false);
        SetDescription("Turkey-pult flings a tofu turkey that lands pecking and does not stop until it has walked off the lawn.", false);
        SetTooltip("Lobs a turkey that pecks its way down the lane.", false);

        PlantSetup.Stats(this, 150, 300, 500, MintFamily.ArmaMint);

        string bundle = CompleteCollectionMod.TurkeypultBundleId;
        PlantSetup.Art(this, bundle, "turkeypult", "Turkeypult_Default");
        PlantSetup.Shot(bundle, "turkeypult", "projectile", p => ThrownPrefab = p);
        PlantSetup.Shot(bundle, "turkeypult", "projectile_hit", p => HitPrefab = p);
        PlantSetup.Effect(bundle, "turkeypult", "turkey", p => TurkeyPrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<TurkeypultBehaviorController>();
    }
}

// Clips: idle (default) and "attack" (the turkey leaves on its marker).
[RegisterTypeInIl2Cpp]
public class TurkeypultBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int CooldownMin = 285;
    private const int CooldownMax = 300;
    private const int FailsafeTicks = 90;
    private const int FlightTicks = 80;
    private const int LandingDamage = 10;
    private const int PeckTicks = 20;
    private const int PeckDamage = 13;       // 65 a second
    private const float WalkSpeed = 0.6f;    // board px a tick
    private const int MaxTurkeys = 3;

    private sealed class Turkey
    {
        public GameObject Art;
        public float X;
        public int Row;
        public int Age;
        public string Clip;
    }

    private readonly FlyingArtList thrown = new();
    private readonly List<Turkey> turkeys = new();
    private int cooldown = 100;
    private int cast;
    private bool released;

    #endregion

    public TurkeypultBehaviorController(IntPtr pointer) : base(pointer)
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

        thrown.Tick();
        Walk();

        if (cast > 0 && ++cast >= FailsafeTicks)
        {
            Throw();
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        if (turkeys.Count + thrown.Count >= MaxTurkeys || Target() == null)
        {
            cooldown = 10;
            return;
        }

        cooldown = UnityEngine.Random.Range(CooldownMin, CooldownMax + 1);
        cast = 1;
        released = false;
        PlayAnimation("attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (cast > 0)
        {
            Throw();
        }
    }

    private Zombie Target()
    {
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
        cast = 0;
        if (released || Board == null)
        {
            return;
        }

        released = true;
        var zombie = Target();
        var from = PlantEffectSpawner.ArtPoint(Plant, -10f, 140f);
        if (zombie == null || from == null)
        {
            return;
        }

        float landed = zombie.mPosX + 20f;
        Func<Vector3?> aim = () =>
        {
            if (zombie.IsDeadOrDying())
            {
                return null;
            }

            landed = zombie.mPosX + 20f;
            return PlantArt.ZombiePoint(zombie);
        };

        thrown.Add(FlyingArt.Launch(TurkeypultDefinition.ThrownPrefab, Plant, from.Value, aim, FlightTicks, at =>
        {
            if (!zombie.IsDeadOrDying())
            {
                zombie.TakeDamage(LandingDamage, default);
            }

            if (TurkeypultDefinition.HitPrefab != null && PlantEffectSpawner.TryGetAnchor(Plant, out _, out float unit))
            {
                ZombieClipEffect.SpawnAtWorld(TurkeypultDefinition.HitPrefab, at, 1f, null, unit);
            }

            turkeys.Add(new Turkey { X = landed, Row = Plant.mRow });
        }, 200f * PlantArt.BoardPixel(Plant), 8f));
    }

    private void Walk()
    {
        if (turkeys.Count == 0 || !PlantEffectSpawner.TryGetAnchor(Plant, out var anchor, out float unit))
        {
            return;
        }

        float pixel = PlantArt.BoardPixel(Plant);

        for (int i = turkeys.Count - 1; i >= 0; i--)
        {
            var turkey = turkeys[i];
            turkey.Age++;

            Zombie pecked = null;
            foreach (var entry in ZombieSnapshot.Get(Board))
            {
                if (entry.Targetable && entry.Row == turkey.Row && turkey.X > entry.Left - 20f && turkey.X < entry.Right
                    && !entry.Zombie.IsDeadOrDying())
                {
                    pecked = entry.Zombie;
                    break;
                }
            }

            if (pecked == null)
            {
                turkey.X += WalkSpeed;
            }
            else if (turkey.Age % PeckTicks == 0)
            {
                pecked.TakeDamage(PeckDamage, DamageFlags.HitsShieldAndBody);
            }

            string clip = pecked == null ? "walk" : "eat";

            if (turkey.X > 850f)
            {
                if (turkey.Art != null)
                {
                    UnityEngine.Object.Destroy(turkey.Art);
                }

                turkeys.RemoveAt(i);
                continue;
            }

            // The art has a lifetime cap; make it again when it is gone.
            if (turkey.Art == null && TurkeypultDefinition.TurkeyPrefab != null)
            {
                turkey.Art = PlantEffectSpawner.Spawn(TurkeypultDefinition.TurkeyPrefab, anchor, unit, 0f, 0f,
                    PlantArt.Order(Board, turkey.Row), 20f);
                turkey.Clip = null;
            }

            if (turkey.Art != null && turkey.Clip != clip && UnityUtil.PlayAnimatorState(turkey.Art, clip))
            {
                turkey.Clip = clip;
            }

            if (turkey.Art != null)
            {
                float drop = Board.GridToPixelY(Plant.mPlantCol, turkey.Row) - Board.GridToPixelY(Plant.mPlantCol, Plant.mRow);
                turkey.Art.transform.position = anchor + new Vector3((turkey.X - (Plant.mX + 40f)) * pixel, -drop * pixel, 0f);
            }
        }
    }

    private void DropTurkeys()
    {
        thrown.Clear();
        foreach (var turkey in turkeys)
        {
            if (turkey.Art != null)
            {
                UnityEngine.Object.Destroy(turkey.Art);
            }
        }

        turkeys.Clear();
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        DropTurkeys();
    }

    // Plant Food (wiki): six turkeys at random zombies.
    internal void Feed()
    {
        var spots = ZombieSnapshot.Get(Board)
            .Where(e => e.Targetable && e.Left < 800f)
            .OrderBy(_ => UnityEngine.Random.value)
            .Select(e => (X: e.Zombie.mPosX + 20f, e.Row))
            .ToList();
        for (int i = 0; i < 6 && spots.Count > 0; i++)
        {
            var spot = spots[i % spots.Count];
            turkeys.Add(new Turkey { X = spot.X - i * 10f, Row = spot.Row });
        }
    }

    public override void Reset()
    {
        base.Reset();
        DropTurkeys();
        cooldown = 100;
        cast = 0;
        released = false;
    }

    #endregion
}
