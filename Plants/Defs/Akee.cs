using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Projectile;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Projectiles;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// A.K.E.E. - PvZ2, checked against https://plantsvszombies.wiki.gg/wiki/A.K.E.E. and PLANTPROPERTIES.json (AkeeDefault) /
// PROJECTILETYPES.json (AkeeDefault) + the ripped PAM (AKEE, seed and hit effects).
//
// Wiki vs code:
//  * 175 sun, recharge 5 s, 300 HP, family Arma-mint, a lobbed seed every 2.85-3 s       -> same.
//  * "60 to the first zombie, 10 less per bounce, three bounces, up to 4 zombies" (data BaseDamage 60, DamageReductionAmountPerBounce 10,
//    NormalProjectileBounceCount 4 = hits)                                                -> same: 60, 50, 40, 30.
//  * "does not bounce if the next zombie is more than five tiles away, shrinking with each bounce" (data ProjectileRetargetingRadius 300,
//    PropertyReductionMultiplierPerBounce 0.85)                                           -> 5 tiles (400 px) x 0.85 per bounce.
//  * "does not bounce to a zombie that has not fully entered the lawn"                    -> same.
//  * "if many zombies are in a small space it damages all of them"                        -> every zombie overlapping the landing spot.
//  * Lobbed: goes past screen doors and ladders                                           -> DamageFlags.BypassesShield.
// GUESS: it bounces only along its own lane (the wiki's China table says "whole lane"; the global page does not say).
// Not ported: bouncing off gravestones, Jester/Parasol reflection (no such zombies here), Plant Food, the Arma-mint boost.
//
// Plant Food (planting it on itself): wiki: a big seed at the first zombie of every lane, 450, losing 50 per bounce,
// three bounces. Built as said.
[RegisterTypeInIl2Cpp]
public class AkeeDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject HitPrefab;

    public AkeeDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("A.K.E.E.", false);
        SetDescription("A.K.E.E. lobs a seed that bounces from zombie to zombie, hitting a little softer with every hop.", false);
        SetTooltip("Lobs a seed that bounces to up to four zombies (60, 50, 40, 30 damage).", false);

        m_seedCost = 175;
        m_versusCost = 175;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.ArmaMint;

        SetSeedPacketImage(CompleteCollectionMod.AkeeBundleId, "assets/plantrip/akee/spr_seedpacket_akee.png");
        SetPreviewImage(CompleteCollectionMod.AkeeBundleId, "assets/plantrip/akee/spr_seedpacket_akee.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Akee_Default",
            AssetBundleId = CompleteCollectionMod.AkeeBundleId,
            SkinPrefabId = "assets/plantrip/akee/models/default/plant/akee.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(CompleteCollectionMod.AkeeBundleId,
                "assets/plantrip/akee/models/default/effects/hit/hit.prefab", prefab => HitPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[Akee] hit effect not loaded: {e.Message}");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<AkeeBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (loop), attack (89 frames: the seed leaves on frame 12, the rest is the pod reloading; exits into idle).
// The fire and reload sounds are Animation Events baked into "attack".
[RegisterTypeInIl2Cpp]
public class AkeeBehaviorController : CustomPlantBehaviorController
{
    // ~100 ticks a second. Data: first shot after 1 s, then every 2.85-3 s.
    private const int FirstShotTicks = 100;
    private const int CooldownMin = 285;
    private const int CooldownMax = 300;

    // Frame 12 of "attack" is 40 ticks; if the baked launch event never arrives, the seed leaves anyway.
    private const int ReleaseFallbackTicks = 60;

    // Zombies count once they are on the lawn (the right edge of the last column).
    private const float LawnRight = 800f;

    private int cooldown = FirstShotTicks;
    private int castTicks = -1;

    public AkeeBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        if (castTicks >= 0 && ++castTicks >= ReleaseFallbackTicks)
        {
            Release();
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        if (FindTarget() == null)
        {
            return;
        }

        cooldown = UnityEngine.Random.Range(CooldownMin, CooldownMax + 1);
        castTicks = 0;
        PlayAnimation("attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();
        Release();
    }

    // The frontmost zombie of the lane: the one nearest to her on her right.
    private Zombie FindTarget()
    {
        var rect = Plant.GetPlantRect();
        float ownCenter = rect.x + rect.width / 2f;
        Zombie best = null;
        float bestX = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            float center = (entry.Left + entry.Right) / 2f;
            if (!entry.Targetable || entry.Row != Plant.mRow || center < ownCenter || center > LawnRight || center >= bestX)
            {
                continue;
            }

            best = entry.Zombie;
            bestX = center;
        }

        return best;
    }

    private void Release()
    {
        if (castTicks < 0 || Board == null)
        {
            return;
        }

        castTicks = -1;

        var target = FindTarget();
        if (target == null)
        {
            return;
        }

        var rect = Plant.GetPlantRect();
        var projectile = SpawnProjectile(AkeeProjectileDefinition.SeedProjectileType);
        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
        projectile.mMotionType = ProjectileMotion.Straight;
        projectile.mVelX = 0f;
        projectile.mVelY = 0f;
        projectile.mVelZ = 0f;
        projectile.mAccZ = 0f;
        projectile.mPosX = rect.x + rect.width * 0.6f;
        projectile.mPosY = rect.y + rect.height * 0.1f;
        AimedFlight.SetTarget(Board, projectile, target);
    }

    public override void Reset()
    {
        base.Reset();

        cooldown = FirstShotTicks;
        castTicks = -1;
    }
}

[RegisterTypeInIl2Cpp]
public class AkeeProjectileDefinition : CustomProjectileDefinition
{
    public static ProjectileType SeedProjectileType;

    // PvZ2 AkeeDefault impact event Play_Plant_Akee_Impact (first variant of the bank's container).
    private const string ImpactSound = "assets/plantrip/akee/sounds/604996242.ogg";

    public AkeeProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        SeedProjectileType = m_projectileType;
        m_damage = 60;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        SetHitSfx(CompleteCollectionMod.AkeeBundleId, ImpactSound);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "AkeeSeed_Default",
            AssetBundleId = CompleteCollectionMod.AkeeBundleId,
            SkinPrefabId = "assets/plantrip/akee/models/default/effects/projectile/projectile.prefab",
        });
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<AkeeProjectileBehaviorController>();
    }
}

// A lobbed arc to the target, then hop after hop down the lane, 10 damage less each time.
[RegisterTypeInIl2Cpp]
public class AkeeProjectileBehaviorController : CustomProjectileBehaviorController
{
    private const int FirstFlightTicks = 120;      // data ProjectileTimeOfFlight 1.2 s
    private const int HopFlightTicks = 60;
    private const float FirstArc = 190f;
    private const float HopArc = 100f;
    private const int MaxHits = 4;
    private const int DamagePerBounce = 10;
    private const float BounceRange = 400f;        // 5 tiles
    private const float RangeFactor = 0.85f;
    private const float LawnRight = 800f;
    private const float SplashHalfWidth = 20f;
    private const float HitSeconds = 0.5f;

    private readonly HashSet<int> struck = new();
    private bool started;
    private float startX, startY, aimX, aimY;
    private int row;
    private int ticks;
    private int hits;

    public AkeeProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override bool PreUpdateNormalMotion()
    {
        var projectile = Projectile;
        if (projectile.mDead)
        {
            return false;
        }

        var target = AimedFlight.Target(Board, projectile);

        if (!started)
        {
            started = true;
            startX = projectile.mPosX;
            startY = projectile.mPosY;
            row = projectile.mRow;
            aimX = startX + 160f;
            aimY = startY + 60f;
        }

        if (target != null)
        {
            AimedFlight.AimPoint(target, 0.35f, out aimX, out aimY);
        }

        float flight = hits == 0 ? FirstFlightTicks : HopFlightTicks;
        float t = ++ticks / flight;
        float previousX = projectile.mPosX;
        float previousY = projectile.mPosY;
        AimedFlight.Place(projectile, startX, startY, aimX, aimY, t, hits == 0 ? FirstArc : HopArc);
        AimedFlight.Face(projectile, projectile.mPosX - previousX, projectile.mPosY - previousY);
        AimedFlight.RaiseToRow(projectile, row);

        if (t >= 1f)
        {
            Land(target);
        }

        return false;
    }

    private void Land(Zombie target)
    {
        int damage = ProjectileDefinition.m_damage - hits * DamagePerBounce;
        bool struckSomething = false;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row
                || entry.Left > aimX + SplashHalfWidth || entry.Right < aimX - SplashHalfWidth)
            {
                continue;
            }

            var zombie = entry.Zombie;
            struck.Add((int)Board.ZombieGetID(zombie));
            zombie.TakeDamage(damage, DamageFlags.BypassesShield);
            struckSomething = true;

            if (AkeeDefinition.HitPrefab != null && zombie.mController != null)
            {
                ZombieClipEffect.SpawnHit(zombie, AkeeDefinition.HitPrefab, HitSeconds, "animation");
            }
        }

        if (!struckSomething)
        {
            Projectile.Die();
            return;
        }

        var sound = ProjectileDefinition.TryCast<AkeeProjectileDefinition>()?.m_hitSfx;
        if (sound != null)
        {
            PlayAudio(sound);
        }

        hits++;
        var next = hits < MaxHits ? NextTarget() : null;
        if (next == null)
        {
            Projectile.Die();
            return;
        }

        startX = aimX;
        startY = aimY;
        ticks = 0;
        AimedFlight.SetTarget(Board, Projectile, next);
    }

    // The nearest zombie of the lane not struck yet, onward from here and within the (shrinking) reach.
    private Zombie NextTarget()
    {
        float reach = BounceRange * Mathf.Pow(RangeFactor, hits - 1);
        Zombie best = null;
        float bestDistance = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            float center = (entry.Left + entry.Right) / 2f;
            float distance = center - aimX;
            if (!entry.Targetable || entry.Row != row || center > LawnRight || distance < -SplashHalfWidth
                || distance > reach || distance >= bestDistance || struck.Contains((int)Board.ZombieGetID(entry.Zombie)))
            {
                continue;
            }

            best = entry.Zombie;
            bestDistance = distance;
        }

        return best;
    }

    public override void Reset()
    {
        base.Reset();

        struck.Clear();
        started = false;
        ticks = 0;
        hits = 0;
    }
}
