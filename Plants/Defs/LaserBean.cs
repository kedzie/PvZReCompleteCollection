using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Plant Food (planting it on itself): wiki: a powerful laser from its mouth, 1800 to every zombie caught in the row.
// Built as said (PlantFoods/LaserBeanPlantFood.cs).
[RegisterTypeInIl2Cpp]
public class LaserBeanDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // PvZ2's LASERBEAN_LASER (the beam) and LASERBEAN_LASER_HIT (the burst on a zombie it hits), ripped into the plant's own
    // bundle as animated prefabs (PvZRipTools plants.json "effects"). Instantiated per shot by LaserBeanBehaviorController;
    // they stay null if the bundle is an older one without them (no beam art, the damage still happens).
    public static GameObject BeamPrefab;
    public static GameObject BeamHitPrefab;

    private const string BeamPrefabPath = "assets/plantrip/laserbean/models/default/effects/beam/beam.prefab";
    private const string BeamHitPrefabPath = "assets/plantrip/laserbean/models/default/effects/beam_hit/beam_hit.prefab";

    public LaserBeanDefinition(IntPtr pointer) : base(pointer)
    {
        // The shot rhythm comes from the launch counter, the beam itself from the controller.
        m_subClass = PlantSubClass.Shooter;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Laser Bean", false);
        SetDescription("Laser Bean fires a beam down its whole lane that burns every zombie it passes through.", false);
        SetTooltip("Fires a laser through every zombie in its lane (40 damage each).", false);

        // PvZ2 LaserBeanDefault: Cost 200, Hitpoints 300, PacketCooldown 5, one "projectile" action of Damage 40 with
        // an InitialMinCooldownTime of 1.5 s and then a shot every 2.7-3 s (wiki: "every 2.7-3 seconds", every zombie in
        // the lane). PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec, same mapping as every other port here);
        // 2.7-3 s -> 285 (the middle).
        m_seedCost = 200;
        m_versusCost = 200;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_launchRate = 285;

        // PvZ2 family: Spear-mint.
        m_mintFamily = MintFamily.SpearMint;

        SetSeedPacketImage(CompleteCollectionMod.LaserBeanBundleId, "assets/plantrip/laserbean/spr_seedpacket_laserbean.png");
        SetPreviewImage(CompleteCollectionMod.LaserBeanBundleId, "assets/plantrip/laserbean/spr_seedpacket_laserbean.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "LaserBean_Default",
            AssetBundleId = CompleteCollectionMod.LaserBeanBundleId,
            SkinPrefabId = "assets/plantrip/laserbean/models/default/plant/laserbean.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code: the shot sound is a PlaySound Animation Event baked into the "attack" clip.

        LoadEffectPrefabs();

        PlantSeedType = m_seedType;
    }

    private static void LoadEffectPrefabs()
    {
        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.LaserBeanBundleId, BeamPrefabPath, prefab => BeamPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.LaserBeanBundleId, BeamHitPrefabPath, prefab => BeamHitPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[LaserBean] beam prefabs not loaded, the beam is not drawn: {e.Message}");
        }
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<LaserBeanBehaviorController>();
    }
}

// Two animation states: the Animator default (idle) and "attack" (20 frames at 30 fps). The PAM marks the shot (use_action
// on +5); the bundle build bakes an ExecuteAttack event there, so the beam leaves on the clip's own keyframe and follows the
// game speed, no timers in code. The beam is drawn the way Electric Peashooter's zaps are: one copy of the beam art
// (ZombieClipEffect.Spawn with an origin) rotated and stretched from the plant's mouth to the farthest zombie it hits, and a
// burst of the hit art on every zombie it passes through.
[RegisterTypeInIl2Cpp]
public class LaserBeanBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2 Damage 40, to every zombie in the lane.
    private const int BeamDamage = 40;

    // Only zombies on the lawn count (they spawn off-screen to the right).
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 60f;

    // Where the beam leaves the plant, in board pixels from the plant's origin (its feet-centre): the mouth is a little
    // to the right of the middle and about 45 px up. Tune by eye in game.
    private const float MouthDx = 40f;
    private const float MouthDy = 45f;

    // World units per board pixel at unit board scale (same GameAssembly constant ZombieClipEffect uses).
    private const float WorldPerBoardPixel = 2.82f;

    // Seconds the effect copies are kept when their clip's length is unknown.
    private const float EffectFallbackSeconds = 1f;

    #endregion

    #region Constructors

    public LaserBeanBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (!AnyTargetInLane())
        {
            return;
        }

        PlayAnimation("attack");
    }

    // ExecuteAttack event on the attack clip's use_action frame: the beam.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (Board == null)
        {
            return;
        }

        float edge = Board.GridToPixelX(LastColumnIndex, Plant.mRow) + RightEdgeSlack;
        float plantX = Plant.mX;

        var victims = new List<Zombie>();
        Zombie farthest = null;
        float farthestX = float.MinValue;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != Plant.mRow || entry.Right <= plantX || entry.Left > edge)
            {
                continue;
            }

            victims.Add(entry.Zombie);
            if (entry.Right > farthestX)
            {
                farthestX = entry.Right;
                farthest = entry.Zombie;
            }
        }

        if (victims.Count == 0)
        {
            return;
        }

        // The beam first (it is the art that links the mouth to the last zombie), then the damage and the bursts.
        if (LaserBeanDefinition.BeamPrefab != null && farthest != null)
        {
            ZombieClipEffect.Spawn(farthest, LaserBeanDefinition.BeamPrefab, "animation", EffectFallbackSeconds, MouthWorldPosition(), 1f, null, ZombieClipEffect.TorsoHeight);
        }

        foreach (var zombie in victims)
        {
            if (zombie.IsDeadOrDying())
            {
                continue;
            }

            zombie.TakeDamage(BeamDamage, DamageFlags.HitsShieldAndBody);

            if (LaserBeanDefinition.BeamHitPrefab != null)
            {
                ZombieClipEffect.Spawn(zombie, LaserBeanDefinition.BeamHitPrefab, "animation", EffectFallbackSeconds);
            }
        }
    }

    // Any living zombie ahead of the plant, on the lawn, in its lane.
    private bool AnyTargetInLane()
    {
        if (Board == null)
        {
            return false;
        }

        float edge = Board.GridToPixelX(LastColumnIndex, Plant.mRow) + RightEdgeSlack;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == Plant.mRow && entry.Right > Plant.mX && entry.Left <= edge)
            {
                return true;
            }
        }

        return false;
    }

    // The mouth in world space: the plant's controller object sits at the plant's feet-centre.
    private Vector3? MouthWorldPosition()
    {
        var controllerObject = Plant?.mController?.gameObject;
        if (controllerObject == null)
        {
            return null;
        }

        float boardScale = controllerObject.transform.parent != null ? controllerObject.transform.parent.lossyScale.x : 1f;
        float world = WorldPerBoardPixel * boardScale;
        return controllerObject.transform.position + new Vector3(MouthDx * world, MouthDy * world, 0f);
    }

    #endregion
}
