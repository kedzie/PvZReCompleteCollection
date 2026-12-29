using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Plants.ZombieCards;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Caulipower - PvZ2 plant (Enchant-mint), checked against https://plantsvszombies.wiki.gg/wiki/Caulipower, PLANTPROPERTIES.json
// (CaulipowerDefault) and the ripped PAMs (CAULIPOWER, CAULIPOWER_PROJECTILE).
//
// Wiki vs code:
//  * 250 sun, recharge 45 s, 300 toughness (data Cost 150 is older)                  -> 250.
//  * "Hypnotises a random zombie anywhere about every 12 s, the first after 10 s"    -> same.
//  * Target weights: 55 % plain, 40 % other, 5 % Gargantuar                          -> same (cones and buckets count as "other").
//  * "The hypnotised zombie is healed (50 %)"                                        -> same: topped up to at least half its health.
//  * Cannot take Zombonis or other vehicles, Zomboss, submerged snorkels             -> same.
// The shot is a glowing orb that flies over the lawn to its zombie.
// Plant Food (wiki: five zombies are tossed off the lawn) -> same. Not ported: Enchant-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class CaulipowerDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject OrbPrefab;

    public CaulipowerDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Caulipower", false);
        SetDescription("Caulipower thinks very hard at a zombie somewhere on the lawn until it agrees to work for you.", false);
        SetTooltip("Every 12 seconds turns a random zombie anywhere on the lawn to your side.", false);

        PlantSetup.Stats(this, 250, 300, 4500, MintFamily.EnchantMint);

        string bundle = CompleteCollectionMod.CaulipowerBundleId;
        PlantSetup.Art(this, bundle, "caulipower", "Caulipower_Default");
        PlantSetup.Shot(bundle, "caulipower", "projectile", p => OrbPrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<CaulipowerBehaviorController>();
    }
}

// Clips: idle1_1 (default) and "attack" (the orb leaves on its marker, exits into idle).
[RegisterTypeInIl2Cpp]
public class CaulipowerBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int FirstTicks = 1000;
    private const int CooldownTicks = 1200;
    private const int FailsafeTicks = 90;
    private const int OrbTicks = 60;

    private const float OrbX = 0f;
    private const float OrbUp = 120f;

    private readonly FlyingArtList orbs = new();
    private int cooldown = FirstTicks;
    private int cast;      // > 0: attacking
    private bool released;

    #endregion

    public CaulipowerBehaviorController(IntPtr pointer) : base(pointer)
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

        orbs.Tick();

        if (cast > 0)
        {
            cast++;
            if (!released && cast >= FailsafeTicks)
            {
                Release();
            }

            if (cast >= 2 * FailsafeTicks)
            {
                cast = 0;
            }
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        if (cooldown == 0 && Pick() != null)
        {
            cooldown = CooldownTicks;
            cast = 1;
            released = false;
            PlayAnimation("attack");
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (cast > 0)
        {
            Release();
        }
    }

    private void Release()
    {
        if (released || Board == null)
        {
            return;
        }

        released = true;
        var zombie = Pick();
        var from = PlantEffectSpawner.ArtPoint(Plant, OrbX, OrbUp);
        if (zombie == null || from == null)
        {
            return;
        }

        float lift = 120f * PlantArt.BoardPixel(Plant);
        orbs.Add(FlyingArt.Launch(CaulipowerDefinition.OrbPrefab, Plant, from.Value,
            () => zombie.IsDeadOrDying() ? null : PlantArt.ZombiePoint(zombie, 0.7f), OrbTicks, _ => Charm(zombie), lift));
    }

    private static bool CanBeCharmed(Zombie zombie)
    {
        switch (zombie.mZombieType)
        {
            case ZombieType.Boss:
            case ZombieType.Zamboni:
            case ZombieType.Catapult:
            case ZombieType.Bobsled:
            case ZombieType.Gravestone:
            case ZombieType.Bungee:
                return false;
            default:
                return true;
        }
    }

    // A random zombie, weighted like PvZ2: plain 55, other 40, Gargantuar 5.
    private Zombie Pick()
    {
        var plain = new List<Zombie>();
        var other = new List<Zombie>();
        var giants = new List<Zombie>();
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            var zombie = entry.Zombie;
            if (!entry.Targetable || !CanBeCharmed(zombie) || entry.Left > 800f)
            {
                continue;
            }

            switch (zombie.mZombieType)
            {
                case ZombieType.Normal:
                case ZombieType.Flag:
                    plain.Add(zombie);
                    break;
                case ZombieType.Gargantuar:
                case ZombieType.RedeyeGargantuar:
                    giants.Add(zombie);
                    break;
                default:
                    other.Add(zombie);
                    break;
            }
        }

        int plainWeight = plain.Count > 0 ? 55 : 0;
        int otherWeight = other.Count > 0 ? 40 : 0;
        int giantWeight = giants.Count > 0 ? 5 : 0;
        int total = plainWeight + otherWeight + giantWeight;
        if (total == 0)
        {
            return null;
        }

        int roll = UnityEngine.Random.Range(0, total);
        var list = roll < plainWeight ? plain : roll < plainWeight + otherWeight ? other : giants;
        return list[UnityEngine.Random.Range(0, list.Count)];
    }

    internal static void Charm(Zombie zombie)
    {
        if (zombie == null || zombie.IsDeadOrDying() || zombie.mMindControlled)
        {
            return;
        }

        zombie.mBodyHealth = Math.Max(zombie.mBodyHealth, zombie.mBodyMaxHealth / 2);
        ZombieCardUtils.Hypnotize(zombie);
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        orbs.Clear();
    }

    // Plant Food (wiki): five random zombies are tossed off the lawn.
    internal void Feed()
    {
        var picked = ZombieSnapshot.Get(Board)
            .Where(e => e.Targetable && e.Left < 800f && !PlantSetup.IsBig(e.Zombie.mZombieType))
            .OrderBy(_ => UnityEngine.Random.value)
            .Take(5)
            .Select(e => e.Zombie)
            .ToList();
        foreach (var zombie in picked)
        {
            ZombieLawnToss.Launch(Board, zombie);
        }
    }

    public override void Reset()
    {
        base.Reset();
        orbs.Clear();
        cooldown = FirstTicks;
        cast = 0;
        released = false;
    }

    #endregion
}
