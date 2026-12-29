using Il2CppInterop.Runtime;
using Il2CppReloaded;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using Il2CppReloaded.Services;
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

// Banana Launcher - PvZ2, checked against https://plantsvszombies.wiki.gg/wiki/Banana_Launcher and PLANTPROPERTIES.json (BananaDefault) /
// PROJECTILETYPES.json (BananaDefault) + the ripped PAM (BANANA, falling banana and explosion).
//
// Wiki vs code:
//  * 500 sun, recharge 5 s, 300 HP, family Arma-mint, 1200 damage, "disabled for 20 seconds" after firing   -> same.
//  * "tap to arm, tap on target tile to fire, anywhere on lawn", attacks like the Cob Cannon                -> the game's own Cob Cannon
//    tap flow (CoreLib TapAimPatches), like Missile Toe. In co-op the game lets one player fire it.
//  * Data FireTime 1 s, SpawnOffset y -600                                                                 -> the banana falls from the sky
//    onto the tapped tile in 1 s.
// GUESS: the blast is "3x1" as the wiki's description says (the tapped tile and one either side, one lane); the data only says
// SplashRadius 1. Check in game. Not ported: Plant Food, the Arma-mint boost (+2000 damage, 2 s reload), level-ups.
//
// Plant Food (planting it on itself): wiki: four explosive bananas at random targets, then it must recharge. Built:
// four of its own bananas on random zombies; the reload state is left as it was (not forced to recharge).
[RegisterTypeInIl2Cpp]
public class BananaLauncherDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public BananaLauncherDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Banana Launcher", false);
        SetDescription("Banana Launcher drops an explosive banana anywhere on the lawn: tap him, then tap the tile.", false);
        SetTooltip("Tap him, then tap a tile: 1200 damage to it and the tiles either side. Reloads for 20 seconds.", false);

        m_seedCost = 500;
        m_versusCost = 500;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.ArmaMint;

        SetSeedPacketImage(CompleteCollectionMod.BananaBundleId, "assets/plantrip/banana/spr_seedpacket_banana.png");
        SetPreviewImage(CompleteCollectionMod.BananaBundleId, "assets/plantrip/banana/spr_seedpacket_banana.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "BananaLauncher_Default",
            AssetBundleId = CompleteCollectionMod.BananaBundleId,
            SkinPrefabId = "assets/plantrip/banana/models/default/plant/banana.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BananaLauncherBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (loaded, loop), special (25 frames: the launch), reload (14, exits into reload_idle), reload_idle (100,
// loops while he reloads: the controller ends it), reload_end (41, exits into idle). Sounds are baked into the clips.
[RegisterTypeInIl2Cpp]
public class BananaLauncherBehaviorController : CustomPlantBehaviorController
{
    private const int LaunchAtTicks = 35;
    private const int SpecialTicks = 83;
    private const int ReloadClipTicks = 47;
    private const int ReloadTicks = 2000;          // 20 s
    private const int ReloadEndTicks = 137;
    private const int LastColumnIndex = 8;
    private const int PoseCheckInterval = 50;

    private enum Phase
    {
        Ready,
        Firing,
        Reloading,
    }

    private Phase phase = Phase.Ready;
    private int phaseTicks;
    private int tick;
    private bool launched;
    private bool endPlayed;
    private float aimX;
    private float aimY;
    private int aimRow;

    public BananaLauncherBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        tick++;
        phaseTicks++;

        if (phase == Phase.Firing)
        {
            if (!launched && phaseTicks >= LaunchAtTicks)
            {
                Launch();
            }

            if (phaseTicks >= SpecialTicks)
            {
                // special exits into reload -> reload_idle on the Animator's own transitions.
                phase = Phase.Reloading;
                phaseTicks = 0;
                endPlayed = false;
            }
        }
        else if (phase == Phase.Reloading)
        {
            if (!endPlayed && phaseTicks >= ReloadTicks - ReloadEndTicks)
            {
                endPlayed = true;
                PlayAnimation("reload_end");
            }
            else if (!endPlayed && phaseTicks > ReloadClipTicks && tick % PoseCheckInterval == 0 && !IsCustomAnimationActive("reload_idle"))
            {
                // The held loop can be knocked off by the game's own idle calls: put it back.
                PlayAnimation("reload_idle");
            }

            if (phaseTicks >= ReloadTicks)
            {
                phase = Phase.Ready;
                phaseTicks = 0;
            }
        }
    }

    public override bool UsesTapAim()
    {
        return true;
    }

    public override bool IsTapAimReady()
    {
        return IsSkinApplied && phase == Phase.Ready;
    }

    public override void OnTapAimFired(int targetX, int targetY)
    {
        if (Board == null || phase != Phase.Ready)
        {
            return;
        }

        aimRow = Board.PixelToGridYKeepOnBoard(targetX, targetY);
        int column = 0;
        for (int candidate = 0; candidate <= LastColumnIndex; candidate++)
        {
            if (targetX >= Board.GridToPixelX(candidate, aimRow))
            {
                column = candidate;
            }
        }

        aimX = Board.GridToPixelX(column, aimRow) + 40f;
        aimY = Board.GridToPixelY(column, aimRow) + 75f;

        phase = Phase.Firing;
        phaseTicks = 0;
        launched = false;
        PlayAnimation("special");
    }

    private void Launch()
    {
        launched = true;
        LaunchAt(aimX, aimY, aimRow);
    }

    // One shot falling on a board point (also the Plant Food's).
    internal void LaunchAt(float aimX, float aimY, int aimRow)
    {
        var projectile = SpawnProjectile(BananaProjectileDefinition.BananaProjectileType);
        projectile.mRow = aimRow;
        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
        projectile.mMotionType = ProjectileMotion.Straight;

        // The target rides on the unused native velocities (read once by the banana's own controller).
        projectile.mVelX = aimX;
        projectile.mVelY = aimY;
        projectile.mVelZ = 0f;
        projectile.mAccZ = 0f;
        projectile.mPosX = aimX;
        projectile.mPosY = aimY - BananaProjectileBehaviorController.StartHeight;
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Ready;
        phaseTicks = 0;
        tick = 0;
        launched = false;
        endPlayed = false;
    }
}

[RegisterTypeInIl2Cpp]
public class BananaProjectileDefinition : CustomProjectileDefinition
{
    public static ProjectileType BananaProjectileType;
    public static GameObject ExplosionPrefab;

    public BananaProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        BananaProjectileType = m_projectileType;
        m_damage = 1200;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "Banana_Default",
            AssetBundleId = CompleteCollectionMod.BananaBundleId,
            SkinPrefabId = "assets/plantrip/banana/models/default/effects/projectile/projectile.prefab",
        });

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(CompleteCollectionMod.BananaBundleId,
                "assets/plantrip/banana/models/default/effects/explosion/explosion.prefab", prefab => ExplosionPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[BananaLauncher] explosion not loaded: {e.Message}");
        }
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BananaProjectileBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class BananaProjectileBehaviorController : CustomProjectileBehaviorController
{
    public const float StartHeight = 600f;
    private const int FallTicks = 100;
    private const float AreaHalfWidth = 120f;
    private const float ExplosionSeconds = 1.2f;
    private const float ExplosionScale = 1.2f;

    private bool started;
    private float targetX;
    private float targetY;
    private int targetRow;
    private int ticks;

    public BananaProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override bool PreUpdateNormalMotion()
    {
        var projectile = Projectile;
        if (projectile.mDead)
        {
            return false;
        }

        if (!started)
        {
            started = true;
            targetX = projectile.mVelX;
            targetY = projectile.mVelY;
            targetRow = projectile.mRow;
            projectile.mVelX = 0f;
            projectile.mVelY = 0f;
        }

        float t = Mathf.Clamp01(++ticks / (float)FallTicks);
        projectile.mPosX = targetX;
        projectile.mPosY = targetY - StartHeight * (1f - t);
        AimedFlight.RaiseToRow(projectile, targetRow);

        if (t >= 1f)
        {
            Blast();
        }

        return false;
    }

    private void Blast()
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != targetRow
                || entry.Left > targetX + AreaHalfWidth || entry.Right < targetX - AreaHalfWidth)
            {
                continue;
            }

            if (entry.Zombie.mZombieType != ZombieType.Boss)
            {
                entry.Zombie.TakeDamage(ProjectileDefinition.m_damage, DamageFlags.HitsShieldAndBody);
            }
        }

        if (BananaProjectileDefinition.ExplosionPrefab != null && Projectile.mController != null)
        {
            ZombieClipEffect.SpawnAtWorld(BananaProjectileDefinition.ExplosionPrefab, Projectile.mController.transform.position,
                ExplosionSeconds, "animation", ExplosionScale);
        }

        AppCore.GetService<IAudioService>().PlayFoley(FoleyType.Cherrybomb);
        Board.ShakeBoard(3, -4);
        Projectile.Die();
    }

    public override void Reset()
    {
        base.Reset();

        started = false;
        ticks = 0;
    }
}
