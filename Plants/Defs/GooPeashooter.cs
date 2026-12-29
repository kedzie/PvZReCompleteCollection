using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Projectile;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Projectiles;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Goo Peashooter - PvZ2 plant (Ail-mint), checked against https://plantsvszombies.wiki.gg/wiki/Goo_Peashooter, PLANTPROPERTIES.json
// (PoisonPeashooterDefault) and the ripped PAMs (GOOPEASHOOTER, GOOPEASHOOTER_PROJECTILES).
//
// Wiki vs code:
//  * 125 sun, recharge 5 s, 300 toughness, 30 damage, a shot every 1.35-1.5 s        -> same.
//  * "Poison 3 per hit; each stack also slows the zombie by 2 %, up to 25 stacks"      -> same: 3 damage a second per stack, the walk 2 % slower
//    per stack. GUESS: the poison lasts 5 s after the last hit (the data's PoisonAndSlowDuration).
// Plant Food (wiki: a giant goo ball) -> a stream of 25 goo peas (GUESS).
// Not ported: Ail-mint boost, level-ups, the goo tile.
[RegisterTypeInIl2Cpp]
public class GooPeashooterDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public GooPeashooterDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;
        m_notOnRoof = true;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Goo Peashooter", false);
        SetDescription("Goo Peashooter's peas keep working after they land: they eat away at the zombie and gum up its feet. More goo, more trouble.", false);
        SetTooltip("Peas that poison and slow. The poison stacks.", false);

        PlantSetup.Stats(this, 125, 300, 500, MintFamily.AilMint);
        m_launchRate = 142;

        PlantSetup.Art(this, CompleteCollectionMod.GooPeashooterBundleId, "goopeashooter", "GooPeashooter_Default");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GooPeashooterBehaviorController>();
    }
}

// Clips: idle (default) and "attack" (the pea leaves on its marker, exits into idle).
[RegisterTypeInIl2Cpp]
public class GooPeashooterBehaviorController : CustomPlantBehaviorController
{
    // The pea's art hangs about 143 px above its pivot and the mouth is 29 px off the ground: 66 + 143 - 29.
    private const float SpawnDrop = 180f;

    public GooPeashooterBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (FindTarget() != null)
        {
            PlayAnimation("attack");
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();
        Fire();
    }

    // Plant Food: a stream of goo peas, enough to max out the poison (PvZ2 spits one giant ball).
    internal void Feed() => stream = 25;

    private int stream;
    private int clock;

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board != null && stream > 0 && ++clock % 8 == 0)
        {
            stream--;
            Fire();
        }
    }

    public override void Reset()
    {
        base.Reset();
        stream = 0;
    }

    private void Fire()
    {
        var target = FindTarget();
        if (target == null)
        {
            return;
        }

        var projectile = SpawnProjectile(GooPeaDefinition.GooPeaType);
        projectile.mPosY += SpawnDrop;
        projectile.mTargetZombieID = target.mRelatedZombieID;
        projectile.mDamageRangeFlags = DamageRangeFlags.Ground;
    }

    private Zombie FindTarget()
    {
        return ZombieSnapshot.Get(Board)
            .Where(e => e.Targetable && e.Row == Plant.mRow && e.Right > Plant.mX && e.Left < 800f)
            .Select(e => e.Zombie)
            .FirstOrDefault();
    }
}

[RegisterTypeInIl2Cpp]
public class GooPeaDefinition : CustomProjectileDefinition
{
    public static ProjectileType GooPeaType;
    public static GameObject SplashPrefab;

    public GooPeaDefinition(IntPtr pointer) : base(pointer)
    {
        GooPeaType = m_projectileType;

        m_damage = 30;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);

        // The splash is a clip of the pea's own art.
        PlantSetup.Shot(CompleteCollectionMod.GooPeashooterBundleId, "goopeashooter", "projectile", p => SplashPrefab = p);
        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "GooPea_Default",
            AssetBundleId = CompleteCollectionMod.GooPeashooterBundleId,
            SkinPrefabId = "assets/plantrip/goopeashooter/models/default/projectile/projectile.prefab",
        });
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GooPeaBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class GooPeaBehaviorController : CustomProjectileBehaviorController
{
    public GooPeaBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override bool PreDoImpact(Zombie theZombie)
    {
        if (theZombie != null)
        {
            DamageZombie(theZombie);
            ZombieClipEffect.SpawnHit(theZombie, GooPeaDefinition.SplashPrefab, 0.5f, "hit_t1");

            if (!theZombie.IsDeadOrDying())
            {
                if (ZombieEffects.TryGet<GooPoison>(theZombie, out var poison))
                {
                    poison.Add();
                }
                else
                {
                    ZombieEffects.Attach(theZombie, new GooPoison());
                }
            }
        }

        Projectile.Die();
        return false;
    }
}

// The goo on a zombie: 3 damage a second and 2 % off its walk for each stack, gone 5 s after the last hit.
internal sealed class GooPoison : ZombieEffect
{
    private const int MaxStacks = 25;
    private const int DurationTicks = 500;
    private const int DamagePerStack = 3;
    private const float SlowPerStack = 0.02f;

    private int stacks = 1;
    private int left = DurationTicks;
    private int clock;
    private float lastX = float.NaN;

    public void Add()
    {
        stacks = Math.Min(stacks + 1, MaxStacks);
        left = DurationTicks;
    }

    public override void OnTick(Zombie zombie)
    {
        // The walk: give back the goo's share of the step just taken. A jump (a shove, a lane change) is left alone.
        float x = zombie.mPosX;
        if (!float.IsNaN(lastX))
        {
            float step = lastX - x;
            if (step > 0f && step < 3f)
            {
                x += step * stacks * SlowPerStack;
                zombie.mPosX = x;
            }
        }

        lastX = x;

        if (++clock % 100 == 0)
        {
            zombie.TakeDamage(stacks * DamagePerStack, DamageFlags.HitsShieldAndBody);
        }

        if (--left <= 0)
        {
            Done = true;
        }
    }
}
