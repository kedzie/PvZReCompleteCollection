using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Projectile;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Projectiles;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Red Stinger - PvZ2 plant (Appease-mint), checked against https://plantsvszombies.wiki.gg/wiki/Red_Stinger_(PvZ2), PLANTPROPERTIES.json
// (RedStingerDefault) and the ripped PAMs (REDSTINGER, REDSTINGER_PROJECTILE / _HIT).
//
// Wiki vs code:
//  * 150 sun, recharge 5 s, a shot every 2 s                                          -> same.
//  * "What it does depends on its column: columns 1-3 two petals of 30, 300 toughness; 4-6 one petal of 15, 900 toughness;
//    7-9 no attack, 1500 toughness"                                                    -> same.
//  * A straight shot, stopped by the roof slope                                        -> same.
// Plant Food (wiki: a slowing laser) -> a stream of 23 strong petals, no slow (GUESS).
// Not ported: Appease-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class RedStingerDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public RedStingerDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;
        m_notOnRoof = true;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Red Stinger", false);
        SetDescription("Red Stinger fights as hard as his place in line asks: fiercely at the back, carefully in the middle, and as a wall at the front.", false);
        SetTooltip("Back columns: two strong shots. Middle: one weak shot, tougher. Front: no shot, very tough.", false);

        PlantSetup.Stats(this, 150, 300, 500, MintFamily.AppeaseMint);
        m_launchRate = 200;

        PlantSetup.Art(this, CompleteCollectionMod.RedStingerBundleId, "redstinger", "RedStinger_Default");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<RedStingerBehaviorController>();
    }
}

// Clips: idle1_1 (default) with "attack1", and "idle2_1" (middle, held) with "attack2"; "idle3_1" (front, held).
[RegisterTypeInIl2Cpp]
public class RedStingerBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const float MouthHeightOffset = 23f;
    private const float PetalDrop = 20f;     // tune by eye

    private int form = -1;       // 0 back, 1 middle, 2 front
    private int tick;
    private int stream;

    #endregion

    public RedStingerBehaviorController(IntPtr pointer) : base(pointer)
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

        if (form < 0)
        {
            TakePlace();
        }

        if (stream > 0 && tick % 6 == 0)
        {
            stream--;
            FirePetal(RedStingerPetalDefinition.StrongType);
        }

        // Keep the column's pose: the middle and front ones are not the Animator's default.
        if (form > 0 && tick % 30 == 0)
        {
            string idle = form == 1 ? "idle2_1" : "idle3_1";
            if (!IsCustomAnimationActive(idle) && !(form == 1 && IsCustomAnimationActive("attack2")))
            {
                PlayAnimation(idle);
            }
        }
    }

    private void TakePlace()
    {
        form = Plant.mPlantCol <= 2 ? 0 : Plant.mPlantCol <= 5 ? 1 : 2;
        int health = form == 0 ? 300 : form == 1 ? 900 : 1500;
        Plant.mPlantHealth = Math.Max(Plant.mPlantHealth + health - Plant.mPlantMaxHealth, 1);
        Plant.mPlantMaxHealth = health;

        if (form > 0)
        {
            PlayAnimation(form == 1 ? "idle2_1" : "idle3_1");
        }
    }

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (form < 0 || form > 1 || FindTarget() == null)
        {
            return;
        }

        PlayAnimation(form == 0 ? "attack1" : "attack2");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        // The back pose marks both of its petals in the clip, the middle pose its one.
        if (form == 0)
        {
            FirePetal(RedStingerPetalDefinition.StrongType);
        }
        else if (form == 1)
        {
            FirePetal(RedStingerPetalDefinition.WeakType);
        }
    }

    private void FirePetal(ProjectileType type)
    {
        var target = FindTarget();
        if (target == null)
        {
            return;
        }

        var projectile = SpawnProjectile(type);
        projectile.mPosY += MouthHeightOffset + PetalDrop;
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

    // Plant Food: a stream of petals down the lane (PvZ2 fires a beam of 690; 23 strong petals here).
    internal void Feed() => stream = 23;

    public override void Reset()
    {
        base.Reset();
        form = -1;
        tick = 0;
    }

    #endregion
}

// The petal: a pea-like shot. The two strengths are two shot types with the same art.
[RegisterTypeInIl2Cpp]
public class RedStingerPetalDefinition : CustomProjectileDefinition
{
    public static ProjectileType StrongType;
    public static ProjectileType WeakType;

    // Set before each CreateInstance.
    internal static bool Weak;

    public GameObject HitEffectPrefab;

    public RedStingerPetalDefinition(IntPtr pointer) : base(pointer)
    {
        if (Weak)
        {
            WeakType = m_projectileType;
        }
        else
        {
            StrongType = m_projectileType;
        }

        m_damage = Weak ? 15 : 30;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);

        string bundle = CompleteCollectionMod.RedStingerBundleId;
        PlantSetup.Shot(bundle, "redstinger", "projectile_hit", p => HitEffectPrefab = p);
        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = Weak ? "RedStingerPetalWeak_Default" : "RedStingerPetal_Default",
            AssetBundleId = bundle,
            SkinPrefabId = "assets/plantrip/redstinger/models/default/projectile/projectile.prefab",
        });
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<RedStingerPetalBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class RedStingerPetalBehaviorController : CustomProjectileBehaviorController
{
    public RedStingerPetalBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override bool PreDoImpact(Zombie theZombie)
    {
        if (theZombie != null)
        {
            DamageZombie(theZombie);
            var definition = ProjectileDefinition.TryCast<RedStingerPetalDefinition>();
            ZombieClipEffect.SpawnHit(theZombie, definition?.HitEffectPrefab, 0.8f);
        }

        Projectile.Die();
        return false;
    }
}
