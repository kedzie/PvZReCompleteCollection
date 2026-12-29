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

// Bowling Bulb - PvZ2 plant (Big Wave Beach), checked against https://plantsvszombies.wiki.gg/wiki/Bowling_Bulb and PLANTPROPERTIES.json
// (BowlingBulbDefault) + PROJECTILETYPES.json (BowlingBulbDefault / 2 / 3) + the ripped PAM (BOWLINGBULB, BOWLINGBULB_PROJECTILE1..3).
//
// Wiki vs code:
//  * 200 sun, recharge 5 s, 300 HP, family Appease-mint                         -> same (data Cost 200, PacketCooldown 5, Hitpoints 300).
//  * "They shoot every 2 - 2.25 seconds. They can roll up to three types of bulbs (one at a time) of varying damage and recharge rate. Their
//    bulbs bounce between zombies, crossing lanes, similar to Wall-nuts in Wall-nut Bowling", "the order of the bulbs is aquamarine first, then
//    blue, and finally orange", "attacks are only triggered by a zombie appearing in the same lane", "Larger bulbs do more damage"
//                                                                              -> DONE: she holds three bulbs (MaxAmmo 3), small (aquamarine,
//    40 damage, fastest) -> medium (blue, 120) -> large (orange, 180, slowest, data InitialVelocity 365 / 325 / 285). A zombie in her lane makes
//    her roll the first bulb she has, every 2 - 2.25 s; a thrown bulb grows back after 4 s (AmmoRefreshTime, in the order small, medium, large
//    - the data's RegenOrder "sml"). The bulb rolls down her lane to the first zombie, hits it, then bounces on to the nearest other zombie
//    ahead of it in its own lane or the lane either side (up to 3 tiles on), and so on; when no other zombie is in reach it rolls on
//    straight and leaves the lawn. A bulb never hits the zombie it just hit twice running.
//  * The bulbs' colour effects (large sets on fire, medium chills 10 s, small shocks 1 s) are from an updated-version note that the page's
//    main text does not carry -> not ported.
//
// Not ported: Plant Food (the three-bulb giant bowler with 600 damage and a splash), the Appease-mint boost, level-ups (a bulb per level,
// shorter recharge), Mastery, the data's mini-game version.
//
// Plant Food (planting it on itself): wiki: three plasma bulbs down the lane, only with a target, bouncing, 600 on
// impact; then fully reloaded. Built as said with the large bulb and one bounce each.
[RegisterTypeInIl2Cpp]
public class BowlingBulbDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public BowlingBulbDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update (ammo, cadence); the clips' markers release the bulbs.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Bowling Bulb", false);
        SetDescription("Bowling Bulb rolls colourful bulbs that bounce from zombie to zombie, the bigger the bulb the harder the hit.", false);
        SetTooltip("Rolls three sizes of bulb (40, 120, 180 damage) that bounce between zombies, across lanes.", false);

        // PvZ2 BowlingBulbDefault: Cost 200, Hitpoints 300, PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec).
        m_seedCost = 200;
        m_versusCost = 200;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.AppeaseMint;

        SetSeedPacketImage(CompleteCollectionMod.BowlingBulbBundleId, "assets/plantrip/bowlingbulb/spr_seedpacket_bowlingbulb.png");
        SetPreviewImage(CompleteCollectionMod.BowlingBulbBundleId, "assets/plantrip/bowlingbulb/spr_seedpacket_bowlingbulb.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "BowlingBulb_Default",
            AssetBundleId = CompleteCollectionMod.BowlingBulbBundleId,
            SkinPrefabId = "assets/plantrip/bowlingbulb/models/default/plant/bowlingbulb.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BowlingBulbBehaviorController>();
    }
}

// Clips (30 fps): idle (default, loops), special / special2 / special3 (the three throws, 80 frames each, a use_action marker at +19 frames
// = the bulb leaves; each exits into idle), reload / reload2 / reload3 (the bulbs growing back, 25 frames, exit into idle).
[RegisterTypeInIl2Cpp]
public class BowlingBulbBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2: a shot every 2 - 2.25 s, a bulb back after 4 s (~100 ticks/sec).
    private const int ShotMinTicks = 200;
    private const int ShotExtraTicks = 25;
    private const int RefreshTicks = 400;

    // The marker is at frame 19 of an 80-frame clip (63 of 267 ticks); the throw's failsafe, and when the clip is over.
    private const int FailsafeTicks = 120;
    private const int ClipTicks = 270;
    private const int ReloadClipTicks = 85;

    private const int CheckInterval = 5;
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 40f;

    // Where the bulb leaves, as a fraction of the plant's rect.
    private const float MuzzleX = 0.7f;
    private const float MuzzleY = 0.7f;

    private static readonly string[] ThrowClips = { "special", "special2", "special3" };
    private static readonly string[] ReloadClips = { "reload", "reload2", "reload3" };

    // Ticks until each bulb is back (0 = she has it).
    private readonly int[] regrow = new int[3];

    private int cooldown;
    private int castSlot = -1;
    private int castTicks;
    private bool released;
    private int reloadClipTicks;
    private int tick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public BowlingBulbBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null)
        {
            return;
        }

        if (!skinApplied)
        {
            if (!IsSkinApplied)
            {
                return;
            }

            skinApplied = true;
        }

        tick++;

        if (cooldown > 0)
        {
            cooldown--;
        }

        if (reloadClipTicks > 0)
        {
            reloadClipTicks--;
        }

        int regrown = -1;
        for (int slot = 0; slot < regrow.Length; slot++)
        {
            if (regrow[slot] > 0 && --regrow[slot] == 0)
            {
                regrown = slot;
            }
        }

        if (castSlot >= 0)
        {
            castTicks++;
            if (!released && castTicks >= FailsafeTicks)
            {
                Release();
            }

            if (castTicks >= ClipTicks)
            {
                castSlot = -1;
            }

            return;
        }

        // A bulb grew back: its growing clip plays (never over a throw or another regrow clip).
        if (regrown >= 0 && reloadClipTicks <= 0)
        {
            reloadClipTicks = ReloadClipTicks;
            PlayAnimation(ReloadClips[regrown]);
        }

        if (cooldown > 0 || tick % CheckInterval != 0 || !ZombieInLane())
        {
            return;
        }

        // The first bulb she holds, smallest first (RegenOrder "sml").
        for (int slot = 0; slot < regrow.Length; slot++)
        {
            if (regrow[slot] == 0)
            {
                castSlot = slot;
                castTicks = 0;
                released = false;
                reloadClipTicks = 0;
                cooldown = ShotMinTicks + UnityEngine.Random.Range(0, ShotExtraTicks + 1);
                PlayAnimation(ThrowClips[slot]);
                return;
            }
        }
    }

    // A zombie of her lane ahead of her on the lawn (not hidden under water: Targetable covers what the ground reaches).
    // All three bulbs back (after the Plant Food).
    internal void ReloadAll()
    {
        Array.Clear(regrow, 0, regrow.Length);
        cooldown = 0;
        PlayAnimation(ReloadClips[2]);
    }

    private bool ZombieInLane()
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable
                && entry.Row == Plant.mRow
                && entry.Right > Plant.mX
                && entry.Zombie.mPosX <= Board.GridToPixelX(LastColumnIndex, entry.Row) + 80f + RightEdgeSlack)
            {
                return true;
            }
        }

        return false;
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castSlot >= 0)
        {
            Release();
        }
    }

    private void Release()
    {
        if (released || castSlot < 0)
        {
            return;
        }

        released = true;
        regrow[castSlot] = RefreshTicks;

        ProjectileType type;
        switch (castSlot)
        {
            case 0:
                type = BowlingBulbSmallProjectileDefinition.SmallProjectileType;
                break;
            case 1:
                type = BowlingBulbMediumProjectileDefinition.MediumProjectileType;
                break;
            default:
                type = BowlingBulbLargeProjectileDefinition.LargeProjectileType;
                break;
        }

        var rect = Plant.GetPlantRect();
        var projectile = SpawnProjectile(type);
        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
        projectile.mMotionType = ProjectileMotion.Straight;
        projectile.mVelX = 0f;
        projectile.mVelY = 0f;
        projectile.mVelZ = 0f;
        projectile.mAccZ = 0f;
        projectile.mPosX = rect.x + rect.width * MuzzleX;
        projectile.mPosY = rect.y + rect.height * MuzzleY;
    }

    public override void Reset()
    {
        base.Reset();

        for (int slot = 0; slot < regrow.Length; slot++)
        {
            regrow[slot] = 0;
        }

        cooldown = 0;
        castSlot = -1;
        castTicks = 0;
        released = false;
        reloadClipTicks = 0;
        tick = 0;
        skinApplied = false;
    }

    #endregion
}

// The three bulbs: PvZ2 BowlingBulbDefault (BaseDamage 40, speed 350-380), BowlingBulbDefault2 (120, 310-340), BowlingBulbDefault3 (180, 270-300);
// art BOWLINGBULB_PROJECTILE1..3, impact sound Play_Plant_BowlingBulb_Impact (code-driven, SetHitSfx).
[RegisterTypeInIl2Cpp]
public class BowlingBulbSmallProjectileDefinition : CustomProjectileDefinition
{
    public static ProjectileType SmallProjectileType;

    public BowlingBulbSmallProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        SmallProjectileType = m_projectileType;
        m_damage = 40;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetHitSfx(CompleteCollectionMod.BowlingBulbBundleId, BowlingBulbSounds.Impact);
        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "BowlingBulbSmall_Default",
            AssetBundleId = CompleteCollectionMod.BowlingBulbBundleId,
            SkinPrefabId = "assets/plantrip/bowlingbulb/models/default/effects/bulb1/bulb1.prefab",
        });
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BowlingBulbProjectileBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class BowlingBulbMediumProjectileDefinition : CustomProjectileDefinition
{
    public static ProjectileType MediumProjectileType;

    public BowlingBulbMediumProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        MediumProjectileType = m_projectileType;
        m_damage = 120;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetHitSfx(CompleteCollectionMod.BowlingBulbBundleId, BowlingBulbSounds.Impact);
        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "BowlingBulbMedium_Default",
            AssetBundleId = CompleteCollectionMod.BowlingBulbBundleId,
            SkinPrefabId = "assets/plantrip/bowlingbulb/models/default/effects/bulb2/bulb2.prefab",
        });
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BowlingBulbProjectileBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class BowlingBulbLargeProjectileDefinition : CustomProjectileDefinition
{
    public static ProjectileType LargeProjectileType;

    public BowlingBulbLargeProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        LargeProjectileType = m_projectileType;
        m_damage = 180;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetHitSfx(CompleteCollectionMod.BowlingBulbBundleId, BowlingBulbSounds.Impact);
        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "BowlingBulbLarge_Default",
            AssetBundleId = CompleteCollectionMod.BowlingBulbBundleId,
            SkinPrefabId = "assets/plantrip/bowlingbulb/models/default/effects/bulb3/bulb3.prefab",
        });
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BowlingBulbProjectileBehaviorController>();
    }
}

public static class BowlingBulbSounds
{
    // The bundle's sound file for Play_Plant_BowlingBulb_Impact (the build prints the ready-made line from the rip's listing).
    public const string Impact = "assets/plantrip/bowlingbulb/sounds/516661569.ogg";
}

[RegisterTypeInIl2Cpp]
public class BowlingBulbProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // PvZ2 InitialVelocity (a 64 px tile -> 80 board px): small 365, medium 325, large 285 px/s -> board px per game tick (~100 a second).
    private const float SmallSpeed = 4.56f;
    private const float MediumSpeed = 4.06f;
    private const float LargeSpeed = 3.56f;

    // How far ahead (px) the ricochet looks for a lane to go to, and the diagonal (45 degrees, like Tumbleweed and Wall-nut Bowling).
    private const float BounceReach = 400f;

    // A bulb that has bounced this many times is spent (a safety against zombies ping-ponging it forever).
    private const int MaxHits = 14;
    private const int MaxAgeTicks = 4000;
    private const float EdgeX = 860f;

    // The bulb touches a zombie when its x is inside the zombie's body (plus this margin) and it is in that zombie's lane.
    private const float TouchMargin = 14f;

    private int row = -1;
    private int hits;
    private int lastHitId = -1;
    private int ticks;

    // The ricochet: the lane it is crossing into, and the Y it is travelling to (board px).
    private int targetRow = -1;
    private float targetY;
    private float laneOffsetY = float.NaN;
    private int startColumn = -1;

    #endregion

    #region Constructors

    public BowlingBulbProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    private float Speed()
    {
        var type = Projectile.mProjectileType;
        if (type == BowlingBulbMediumProjectileDefinition.MediumProjectileType)
        {
            return MediumSpeed;
        }

        return type == BowlingBulbLargeProjectileDefinition.LargeProjectileType ? LargeSpeed : SmallSpeed;
    }

    private int Damage()
    {
        return ProjectileDefinition.m_damage;
    }

    // The Y (board px) of a lane at the bulb's column; the bulb keeps the same offset from the lane's top as it was launched with.
    private float LaneY(int laneRow)
    {
        return Board.GridToPixelY(Math.Max(0, startColumn), laneRow) + laneOffsetY;
    }

    public override bool PreUpdateNormalMotion()
    {
        var projectile = Projectile;
        if (projectile.mDead)
        {
            return false;
        }

        if (row < 0)
        {
            row = projectile.mRow;
            startColumn = Board.PixelToGridX((int)projectile.mPosX, (int)projectile.mPosY);
            laneOffsetY = projectile.mPosY - Board.GridToPixelY(Math.Max(0, startColumn), row);
        }

        ticks++;
        if (ticks > MaxAgeTicks || projectile.mPosX > EdgeX || hits >= MaxHits)
        {
            projectile.Die();
            return false;
        }

        float speed = Speed();

        // Moving: straight along the lane, or 45 degrees into the next lane until it gets there.
        projectile.mPosX += speed;
        if (targetRow >= 0)
        {
            float dy = targetY - projectile.mPosY;
            if (Mathf.Abs(dy) <= speed)
            {
                projectile.mPosY = targetY;
                row = targetRow;
                targetRow = -1;
            }
            else
            {
                projectile.mPosY += Mathf.Sign(dy) * speed;
            }
        }

        // The lane it is in (a bulb halfway between two lanes counts as the one it is closer to).
        int laneNow = row;
        if (targetRow >= 0)
        {
            laneNow = Mathf.Abs(projectile.mPosY - LaneY(targetRow)) < Mathf.Abs(projectile.mPosY - LaneY(row)) ? targetRow : row;
        }

        var touched = FindTouched(projectile.mPosX, laneNow);
        if (touched.HasValue)
        {
            Hit(touched.Value.Zombie, laneNow, projectile);
        }

        AimedFlight.RaiseToRow(projectile, laneNow);
        return false;
    }

    // The nearest zombie of the bulb's lane whose body it is inside, never the one it hit last.
    private ZombieSnapshot.Entry? FindTouched(float x, int lane)
    {
        ZombieSnapshot.Entry? best = null;
        float bestDistance = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != lane)
            {
                continue;
            }

            if (x < entry.Left - TouchMargin || x > entry.Right + TouchMargin)
            {
                continue;
            }

            if (lastHitId >= 0 && Board.ZombieGetID(entry.Zombie) == lastHitId)
            {
                continue;
            }

            float distance = Math.Abs((entry.Left + entry.Right) / 2f - x);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = entry;
            }
        }

        return best;
    }

    private void Hit(Zombie zombie, int lane, Projectile projectile)
    {
        zombie.TakeDamage(Damage(), DamageFlags.HitsShieldAndBody);

        var customDef = ProjectileDefinition.TryCast<CustomProjectileDefinition>();
        if (customDef?.m_hitSfx != null)
        {
            PlayAudio(customDef.m_hitSfx);
        }

        hits++;
        lastHitId = Board.ZombieGetID(zombie);
        row = lane;
        targetRow = -1;

        // Ricochet into the lane above or below: the one with a zombie ahead of the bulb (nearest first), else a random one that exists.
        int rows = Board.GetNumRows();
        int best = -1;
        float bestDistance = float.MaxValue;
        foreach (var direction in new[] { -1, 1 })
        {
            int candidate = lane + direction;
            if (candidate < 0 || candidate >= rows)
            {
                continue;
            }

            foreach (var entry in ZombieSnapshot.Get(Board))
            {
                if (!entry.Targetable || entry.Row != candidate || entry.Right < projectile.mPosX)
                {
                    continue;
                }

                float distance = Math.Max(0f, entry.Left - projectile.mPosX);
                if (distance <= BounceReach && distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
        }

        if (best < 0)
        {
            best = lane + (UnityEngine.Random.value < 0.5f ? -1 : 1);
            if (best < 0)
            {
                best = lane + 1;
            }

            if (best >= rows)
            {
                best = lane - 1;
            }
        }

        targetRow = best;
        targetY = LaneY(best);
    }

    public override void Reset()
    {
        base.Reset();

        row = -1;
        hits = 0;
        lastHitId = -1;
        ticks = 0;
        targetRow = -1;
        targetY = 0f;
        laneOffsetY = float.NaN;
        startColumn = -1;
    }

    #endregion
}
