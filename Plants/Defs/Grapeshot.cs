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

// Grapeshot - PvZ2, checked against https://plantsvszombies.wiki.gg/wiki/Grapeshot and PLANTPROPERTIES.json (GrapeshotDefault) /
// PROJECTILETYPES.json + the ripped PAM (GRAPESHOT, the grape and its splat).
//
// Wiki vs code:
//  * 150 sun, recharge 35 s, instant, family Bombard-mint                                  -> same.
//  * 1800 damage explosion on a 3x3 area (data ExplodeRadius, Burns)                       -> the Cherry Bomb blast (same numbers).
//  * then eight grapes fly off in eight directions, 200 damage each, ricocheting up to 5 times (data BounceAngle 45,
//    outward tendency 0.75), and they destroy tombstones                                   -> same: a bounce is a zombie hit or the
//    top/bottom of the lawn; a grape leaving the left or right end is gone.
// GUESS: grape speed (~650 board px/s), a little under the data's 800-880 so it can be followed by eye.
// Not ported: Plant Food, the Bombard-mint boost.
[RegisterTypeInIl2Cpp]
public class GrapeshotDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public GrapeshotDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Grapeshot", false);
        SetDescription("Grapeshot blows up like a Cherry Bomb, then sprays the lawn with grapes that bounce from zombie to zombie.", false);
        SetTooltip("Explodes (3x3, 1800 damage), then eight bouncing grapes deal 200 damage a hit.", false);

        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 3500;
        m_versusBaseRefreshTime = 3500;
        m_versusSuddenDeathRefreshTime = 875;

        m_mintFamily = MintFamily.BombardMint;

        SetSeedPacketImage(CompleteCollectionMod.GrapeshotBundleId, "assets/plantrip/grapeshot/spr_seedpacket_grapeshot.png");
        SetPreviewImage(CompleteCollectionMod.GrapeshotBundleId, "assets/plantrip/grapeshot/spr_seedpacket_grapeshot.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Grapeshot_Default",
            AssetBundleId = CompleteCollectionMod.GrapeshotBundleId,
            SkinPrefabId = "assets/plantrip/grapeshot/models/default/plant/grapeshot.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GrapeshotBehaviorController>();
    }
}

// Clips (30 fps): idle, attack (50 frames: swells, bursts on frame 21; the rest is the burst art, then the plant is gone).
[RegisterTypeInIl2Cpp]
public class GrapeshotBehaviorController : CustomPlantBehaviorController
{
    // ~100 ticks a second.
    private const int StartTicks = 10;
    private const int BurstFallbackTicks = 100;    // frame 21 is 70 ticks after the start
    private const int GiveUpTicks = 260;
    private const int Grapes = 8;
    private const int BlastRadius = 115;
    private const int BlastRows = 1;

    private int ticks;
    private bool started;
    private bool burst;

    public GrapeshotBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    // An instant plant is not flattened before it goes off.
    public override bool CanBeSquished()
    {
        return false;
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        ticks++;
        if (!started)
        {
            if (ticks >= StartTicks)
            {
                started = true;
                ticks = 0;
                PlayAnimation("attack");
            }

            return;
        }

        if (!burst && ticks >= BurstFallbackTicks)
        {
            Burst();
        }

        if (ticks >= GiveUpTicks && !Plant.mDead)
        {
            Plant.Die();
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();
        Burst();
    }

    private void Burst()
    {
        if (burst || !started || Board == null)
        {
            return;
        }

        burst = true;

        var rect = Plant.GetPlantRect();
        float centerX = rect.x + rect.width / 2f;
        float centerY = rect.y + rect.height / 2f;

        // Cherry Bomb's own blast, sound and shake.
        Board.KillAllZombiesInRadius(Plant.mRow, (int)centerX, (int)centerY, BlastRadius, BlastRows, true,
            DamageRangeFlags.Ground | DamageRangeFlags.Flying | DamageRangeFlags.Dog);
        Board.ShakeBoard(3, -4);
        AppCore.GetService<IAudioService>().PlayFoley(FoleyType.Cherrybomb);

        for (int row = Plant.mRow - 1; row <= Plant.mRow + 1; row++)
        {
            for (int column = Plant.mPlantCol - 1; column <= Plant.mPlantCol + 1; column++)
            {
                GrapeProjectileBehaviorController.BreakGrave(Board, column, row);
            }
        }

        for (int i = 0; i < Grapes; i++)
        {
            float angle = i * Mathf.PI * 2f / Grapes;
            var grape = SpawnProjectile(GrapeProjectileDefinition.GrapeProjectileType);
            grape.mDamageRangeFlags = (DamageRangeFlags)0;
            grape.mMotionType = ProjectileMotion.Straight;
            grape.mPosX = centerX;
            grape.mPosY = centerY;

            // The heading rides on the unused native velocities (read once by the grape's own controller).
            grape.mVelX = Mathf.Cos(angle);
            grape.mVelY = Mathf.Sin(angle);
            grape.mVelZ = 0f;
            grape.mAccZ = 0f;
        }
    }

    public override void Reset()
    {
        base.Reset();

        ticks = 0;
        started = false;
        burst = false;
    }
}

[RegisterTypeInIl2Cpp]
public class GrapeProjectileDefinition : CustomProjectileDefinition
{
    public static ProjectileType GrapeProjectileType;
    public static GameObject HitPrefab;

    public GrapeProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        GrapeProjectileType = m_projectileType;
        m_damage = 200;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "Grape_Default",
            AssetBundleId = CompleteCollectionMod.GrapeshotBundleId,
            SkinPrefabId = "assets/plantrip/grapeshot/models/default/effects/grape/grape.prefab",
        });

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(CompleteCollectionMod.GrapeshotBundleId,
                "assets/plantrip/grapeshot/models/default/effects/hit/hit.prefab", prefab => HitPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[Grapeshot] hit effect not loaded: {e.Message}");
        }
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GrapeProjectileBehaviorController>();
    }
}

// A grape flies straight until it meets a zombie or the top/bottom of the lawn, then glances off.
[RegisterTypeInIl2Cpp]
public class GrapeProjectileBehaviorController : CustomProjectileBehaviorController
{
    private const float Speed = 6.5f;              // board px per tick
    private const int MaxBounces = 5;
    private const int LifeTicks = 600;
    private const int Columns = 9;
    private const float LawnLeft = 30f;
    private const float LawnRight = 810f;
    private const float TouchHalfWidth = 15f;
    private const float Turn = 45f * Mathf.Deg2Rad;
    private const float OutwardChance = 0.75f;
    private const float HitSeconds = 0.5f;

    private bool started;
    private float headingX, headingY;
    private float originX, originY;
    private int ticks;
    private int bounces;
    private int lastStruck = -1;

    public GrapeProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public static void BreakGrave(Board board, int column, int row)
    {
        if (column < 0 || column >= Columns || row < 0 || row >= board.GetNumRows())
        {
            return;
        }

        var grave = board.GetGraveStoneAt(column, row);
        if (grave != null && !grave.mDead)
        {
            grave.GridItemDie();
        }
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
            headingX = projectile.mVelX;
            headingY = projectile.mVelY;
            originX = projectile.mPosX;
            originY = projectile.mPosY;
            projectile.mVelX = 0f;
            projectile.mVelY = 0f;
        }

        float x = projectile.mPosX + headingX * Speed;
        float y = projectile.mPosY + headingY * Speed;
        int rows = Board.GetNumRows();
        float top = Board.GridToPixelY(0, 0);
        float bottom = Board.GridToPixelY(0, rows - 1) + 85f;

        if ((y < top && headingY < 0f) || (y > bottom && headingY > 0f))
        {
            headingY = -headingY;
            y = Mathf.Clamp(y, top, bottom);
            lastStruck = -1;
            bounces++;
        }

        projectile.mPosX = x;
        projectile.mPosY = y;
        AimedFlight.Face(projectile, headingX, headingY);

        int row = Board.PixelToGridYKeepOnBoard((int)x, (int)y);
        projectile.mRow = row;
        AimedFlight.RaiseToRow(projectile, row);

        for (int column = 0; column < Columns; column++)
        {
            float left = Board.GridToPixelX(column, row);
            if (x >= left && x < left + 80f)
            {
                BreakGrave(Board, column, row);
            }
        }

        Touch(x, row);

        if (++ticks > LifeTicks || bounces > MaxBounces || x < LawnLeft || x > LawnRight)
        {
            projectile.Die();
        }

        return false;
    }

    private void Touch(float x, int row)
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row || entry.Left > x + TouchHalfWidth || entry.Right < x - TouchHalfWidth)
            {
                continue;
            }

            var zombie = entry.Zombie;
            int id = (int)Board.ZombieGetID(zombie);
            if (id == lastStruck)
            {
                continue;
            }

            lastStruck = id;
            zombie.TakeDamage(ProjectileDefinition.m_damage, DamageFlags.HitsShieldAndBody);
            if (GrapeProjectileDefinition.HitPrefab != null && zombie.mController != null)
            {
                ZombieClipEffect.SpawnHit(zombie, GrapeProjectileDefinition.HitPrefab, HitSeconds, "animation");
            }

            bounces++;
            Glance();
            return;
        }
    }

    // Turns 45 degrees one way or the other, mostly the way that carries it further from where the bunch burst.
    private void Glance()
    {
        float awayX = Projectile.mPosX - originX;
        float awayY = Projectile.mPosY - originY;
        float current = Mathf.Atan2(headingY, headingX);
        float first = current + Turn;
        float second = current - Turn;
        bool firstIsOutward = Mathf.Cos(first) * awayX + Mathf.Sin(first) * awayY
                              >= Mathf.Cos(second) * awayX + Mathf.Sin(second) * awayY;
        bool outward = UnityEngine.Random.value < OutwardChance;
        float chosen = firstIsOutward == outward ? first : second;
        headingX = Mathf.Cos(chosen);
        headingY = Mathf.Sin(chosen);
    }

    public override void Reset()
    {
        base.Reset();

        started = false;
        ticks = 0;
        bounces = 0;
        lastStruck = -1;
    }
}
