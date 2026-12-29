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

// Missile Toe - PvZ2 premium plant (Feastivus 2016), checked against https://plantsvszombies.wiki.gg/wiki/Missile_Toe and PLANTPROPERTIES.json
// (MissileToeDefault) + the ripped PAM (MISSILE_TOE, projectile + impact effects).
//
// Wiki vs code:
//  * 500 sun, recharge 5 s, 300 HP, family Winter-mint, 1200 damage; "After firing she will reload for 20 seconds"
//                                                                              -> same (data Cost 500, PacketCooldown 5, Hitpoints 300,
//    Actions CooldownTime 20 s).
//  * "acts like a Banana Launcher but she can slow down Zombies in a 3x3 radius as an added effect", "Tap to arm, tap on target tile to fire,
//    anywhere on lawn", data FireTime 1 s, SpawnOffset y -600 (the missile comes down from the sky), ChillDuration 10 s
//                                                                              -> DONE with the game's own Cob Cannon tap flow (CoreLib
//    TapAimPatches): tap her while she is ready, the target cursor appears, tap any tile of the lawn. The missile falls from the sky onto
//    that tile in 1 s; every zombie of the 3x3 around it takes 1200 and is chilled for 10 s (the game's own chill: half speed, blue tint).
//    Then she reloads for 20 s (reload -> reload_idle loop -> reload_end -> idle) and cannot be armed until then.
//  * "immune to the chilling effect in Frostbite Caves" -> there is no such effect here.
//
// GUESS: the 1200 damage reaches the whole 3x3 (the data has no separate splash number; the wiki says Banana-like and the almanac says "causes a
// small explosion around the impact area"). Check in game.
// Not ported: Plant Food (four cold blasts at random targets), the Winter-mint boost (+2000 damage, +7 s freeze), tap targeting, level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: four cold blasts at random targets. Built as said with its own missile and
// blast.
[RegisterTypeInIl2Cpp]
public class MissileToeDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public MissileToeDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Missile Toe", false);
        SetDescription("Missile Toe drops ice missiles anywhere on the lawn: tap her, then tap the tile. She is a bit careless, though, and has to reload for a long while.", false);
        SetTooltip("Tap her, then tap a tile: 1200 damage and a long chill in a 3x3 area. Reloads for 20 seconds.", false);

        // PvZ2 MissileToeDefault: Cost 500, Hitpoints 300, PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec).
        m_seedCost = 500;
        m_versusCost = 500;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.WinterMint;

        SetSeedPacketImage(CompleteCollectionMod.MissileToeBundleId, "assets/plantrip/missile_toe/spr_seedpacket_missile_toe.png");
        SetPreviewImage(CompleteCollectionMod.MissileToeBundleId, "assets/plantrip/missile_toe/spr_seedpacket_missile_toe.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "MissileToe_Default",
            AssetBundleId = CompleteCollectionMod.MissileToeBundleId,
            SkinPrefabId = "assets/plantrip/missile_toe/models/default/plant/missile_toe.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<MissileToeBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loops), special (36 frames: the launch), reload (39 frames, exits into reload_idle), reload_idle (39
// frames, loops while she reloads: the controller ends it), reload_end (79 frames, exits into idle).
[RegisterTypeInIl2Cpp]
public class MissileToeBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // special = 36 frames = 120 ticks, the missile leaves about a third in (~100 ticks/sec). reload 39 frames = 130 ticks.
    private const int LaunchAtTicks = 40;
    private const int SpecialTicks = 120;
    private const int ReloadClipTicks = 130;

    // PvZ2: reload 20 s. reload_end = 79 frames = 263 ticks is part of the 20 s.
    private const int ReloadTicks = 2000;
    private const int ReloadEndTicks = 265;

    // 3x3: the row either side, 1.5 tiles (120 px) either side of the impact.
    private const float AreaHalfWidth = 120f;
    private const int AreaRows = 1;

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
    private float aimX;
    private float aimY;
    private int aimRow;
    private bool endPlayed;
    private bool skinApplied;

    #endregion

    #region Constructors

    public MissileToeBehaviorController(IntPtr pointer) : base(pointer)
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
        phaseTicks++;

        switch (phase)
        {
            case Phase.Ready:
                // Waits for the player's tap (OnTapAimFired).
                break;

            case Phase.Firing:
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

                break;

            case Phase.Reloading:
                if (!endPlayed && phaseTicks >= ReloadTicks - ReloadEndTicks)
                {
                    endPlayed = true;
                    PlayAnimation("reload_end");
                }
                else if (!endPlayed && phaseTicks > ReloadClipTicks && tick % PoseCheckInterval == 0 && !IsCustomAnimationActive("reload_idle"))
                {
                    // The loop the code holds can be knocked off by the game's own idle calls: put it back.
                    PlayAnimation("reload_idle");
                }

                if (phaseTicks >= ReloadTicks)
                {
                    phase = Phase.Ready;
                    phaseTicks = 0;
                }

                break;
        }
    }

    public override bool UsesTapAim()
    {
        return true;
    }

    public override bool IsTapAimReady()
    {
        return skinApplied && phase == Phase.Ready;
    }

    // The player tapped a spot of the lawn: the missile goes for the middle of that tile.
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
        aimY = Board.GridToPixelY(column, aimRow) + 60f;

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
        var projectile = SpawnProjectile(MissileToeProjectileDefinition.MissileProjectileType);
        projectile.mRow = aimRow;
        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
        projectile.mMotionType = ProjectileMotion.Straight;

        // The target rides on the unused native velocities (read once by the missile's own controller).
        projectile.mVelX = aimX;
        projectile.mVelY = aimY;
        projectile.mVelZ = 0f;
        projectile.mAccZ = 0f;
        projectile.mPosX = aimX;
        projectile.mPosY = aimY - MissileToeProjectileBehaviorController.StartHeight;
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Ready;
        phaseTicks = 0;
        tick = 0;
        launched = false;
        endPlayed = false;
        skinApplied = false;
    }

    #endregion
}

// PvZ2 MissileToeDefault: falls from 600 px above the target in FireTime 1 s; art = the ripped projectile effect, the blast = projectile_hit.
[RegisterTypeInIl2Cpp]
public class MissileToeProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType MissileProjectileType;

    // Instantiated at the blast by MissileToeProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public MissileToeProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        MissileProjectileType = m_projectileType;

        m_damage = 1200;
        m_motionType = ProjectileMotion.Straight;
        m_crashesIntoRoofSlope = false;   // flies over: the rising roof must not stop it

        // The blast's sound (not in the PAM): Play_Plant_MissileToe_Impact; the build prints the ready-made line.
        SetHitSfx(CompleteCollectionMod.MissileToeBundleId, "assets/plantrip/missile_toe/sounds/247327551.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.MissileToeBundleId,
            "assets/plantrip/missile_toe/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "MissileToeProjectile_Default",
            AssetBundleId = CompleteCollectionMod.MissileToeBundleId,
            SkinPrefabId = "assets/plantrip/missile_toe/models/default/projectile/projectile.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<MissileToeProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class MissileToeProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // PvZ2: SpawnOffset y -600, FireTime 1 s (~100 ticks/sec).
    public const float StartHeight = 600f;
    private const int FallTicks = 100;

    // The missile art's origin sits ~242 art px (~86 board px) BELOW the flame ball (manifest pivot y ~ -1.59 of a 152 px sprite), so the ball
    // used to stop ~86 px above the target, over the zombies' heads. Lower the origin by that much so the ball lands on the tapped point.
    private const float MissileArtDrop = 85f;

    // The blast (the frost explosion, clips animation4..6 of the same PAM: ~2 s at 30 fps) is drawn 242 art px above its origin too, scaled
    // by HitScale: put it on the tapped point as well, i.e. lower its origin by (242 * HitScale / 2.82) - MissileArtDrop board px relative to
    // where the missile's own origin is at the end of the fall.
    private const float HitScale = 1.5f;
    private const float HitLift = 242f * HitScale / 2.82f;
    private const float HitSeconds = 2.2f;
    private const float BoardScale = 2.82f;

    private const int Damage = 1200;
    private const float AreaHalfWidth = 120f;
    private const int AreaRows = 1;

    // PvZ2 ChillDuration 10 s.
    private const int ChillTicks = 1000;

    private bool started;
    private float targetX;
    private float targetY;
    private int targetRow;
    private int ticks;

    #endregion

    #region Constructors

    public MissileToeProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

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

        ticks++;
        float t = Mathf.Clamp01(ticks / (float)FallTicks);
        projectile.mPosX = targetX;
        projectile.mPosY = targetY - StartHeight * (1f - t) + MissileArtDrop;
        AimedFlight.Face(projectile, 0f, 1f);
        AimedFlight.RaiseToRow(projectile, targetRow);

        if (t >= 1f)
        {
            Blast();
        }

        return false;
    }

    private void Blast()
    {
        var customDef = ProjectileDefinition.TryCast<MissileToeProjectileDefinition>();

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || Math.Abs(entry.Row - targetRow) > AreaRows
                || entry.Left > targetX + AreaHalfWidth
                || entry.Right < targetX - AreaHalfWidth)
            {
                continue;
            }

            var zombie = entry.Zombie;
            if (zombie.mZombieType == ZombieType.Boss)
            {
                continue;
            }

            zombie.TakeDamage(Damage, DamageFlags.HitsShieldAndBody);
            if (!zombie.IsDeadOrDying())
            {
                // The game's chill, cut to PvZ2's 10 s unless the zombie was already chilled for longer.
                int chilledBefore = zombie.mChilledCounter;
                zombie.ApplyChill(false);
                zombie.mChilledCounter = Math.Max(chilledBefore, ChillTicks);
            }

        }

        if (customDef?.HitEffectPrefab != null && Projectile.mController != null)
        {
            // The effect's origin goes where the missile's origin is, plus the extra drop that puts the explosion on the tapped point.
            var missileTransform = Projectile.mController.transform;
            float parentScale = missileTransform.parent != null ? missileTransform.parent.lossyScale.x : 1f;
            float worldPerPixel = BoardScale * parentScale;
            var spawnAt = missileTransform.position + new Vector3(0f, -(HitLift - MissileArtDrop) * worldPerPixel, 0f);
            ZombieClipEffect.SpawnAtWorld(customDef.HitEffectPrefab, spawnAt, HitSeconds, "animation4", HitScale);
        }

        if (customDef?.m_hitSfx != null)
        {
            PlayAudio(customDef.m_hitSfx);
        }

        Projectile.Die();
    }

    public override void Reset()
    {
        base.Reset();

        started = false;
        ticks = 0;
    }

    #endregion
}
