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

// Magnifying Grass - PvZ2 plant, checked against https://plantsvszombies.wiki.gg/wiki/Magnifying_Grass_(PvZ2) and PLANTPROPERTIES.json
// (MagnifyingGrassDefault) + PROJECTILETYPES.json (MagnifyingGrassPoweredShot) + the ripped PAM (MAGNIFYING_GRASS, _BLAST, _HIT).
//
// Wiki vs code:
//  * 50 sun, recharge 5 s, 300 toughness, family Fila-mint                       -> same (data Cost 50, PacketCooldown 5, Hitpoints 300).
//  * "Tap to use: each tap fires one bolt at a single zombie for 550 damage, and costs 50 sun per shot" -> DONE: tapping it takes 50 sun and
//    fires a scorching bolt (the attack clip's marker lands it) at the first zombie ahead of it in its lane for 550 damage (the data's
//    PoweredShot). No sun, no zombie in the lane, or a shot still in progress: the tap does nothing. Replanted has tap-to-act (the Cob
//    Cannon), so this uses the same tap hook (CoreLib TapAimPatches, OnPlantTapped).
//
// Not ported: Plant Food (the rainbow beam that burns zombies one by one at 300 a second, longer with more sun producers on the lawn), the
// Fila-mint boost (+800 damage), level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: a rainbow burns zombies ahead one by one, 300 a second, 3 s plus 0.15 s per
// sun plant. Built as said.
[RegisterTypeInIl2Cpp]
public class MagnifyingGrassDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The bolt (MAGNIFYING_GRASS_BLAST) and the burn on the zombie (MAGNIFYING_GRASS_HIT).
    public static GameObject BoltPrefab;
    public static GameObject HitPrefab;

    public MagnifyingGrassDefinition(IntPtr pointer) : base(pointer)
    {
        // Fires on the player's tap; its own update runs the clips.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        // Spends sun, and a Vasebreaker level has none: never in a vase.
        m_notInVase = true;

        SetName("Magnifying Grass", false);
        SetDescription("Magnifying Grass turns sunlight into a scorching bolt, if you feed it 50 sun and give it a tap.", false);
        SetTooltip("Tap it: for 50 sun it burns the first zombie in its lane for 550 damage.", false);

        // Wiki: 50 sun, recharge 5 s, 300 toughness. PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec).
        m_seedCost = 50;
        m_versusCost = 50;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.FilaMint;

        SetSeedPacketImage(CompleteCollectionMod.MagnifyingGrassBundleId, "assets/plantrip/magnifying_grass/spr_seedpacket_magnifying_grass.png");
        SetPreviewImage(CompleteCollectionMod.MagnifyingGrassBundleId, "assets/plantrip/magnifying_grass/spr_seedpacket_magnifying_grass.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "MagnifyingGrass_Default",
            AssetBundleId = CompleteCollectionMod.MagnifyingGrassBundleId,
            SkinPrefabId = "assets/plantrip/magnifying_grass/models/default/plant/magnifying_grass.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.MagnifyingGrassBundleId,
                "assets/plantrip/magnifying_grass/models/default/projectile/projectile.prefab",
                prefab => BoltPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.MagnifyingGrassBundleId,
                "assets/plantrip/magnifying_grass/models/default/projectile_hit/projectile_hit.prefab",
                prefab => HitPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Magnifying Grass: effect prefabs not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<MagnifyingGrassBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 / idle3 (default, loop), attack and attack2 (each with a use_action marker = the bolt leaves; exit into idle).
[RegisterTypeInIl2Cpp]
public class MagnifyingGrassBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 50 sun a shot, 550 damage.
    private const int SunCost = 50;
    private const int Damage = 550;

    // Only zombies on the lawn count (they spawn off-screen to the right).
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 60f;

    // Where the bolt leaves the plant (the data's SpawnOffset {35, -32}), in board pixels from the plant's feet-centre.
    // Where it leaves the plant: the glow in front of the crystal, measured on the attack frames (art pixels from the plant's anchor).
    private const float MouthX = 80f;
    private const float MouthUp = 79f;

    private const int FailsafeTicks = 60;

    private int castTicks;
    private bool fired;
    private bool second;
    private bool skinApplied;

    #endregion

    #region Constructors

    public MagnifyingGrassBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (castTicks > 0)
        {
            castTicks++;
            if (!fired && castTicks >= FailsafeTicks)
            {
                Fire();
            }

            if (castTicks >= 2 * FailsafeTicks)
            {
                castTicks = 0;
            }
        }
    }

    // The player taps it: 50 sun for a bolt at the first zombie of its lane.
    // Able to shoot now: a controller press with its own seed in hand fires, not feeds (CoreLib TapAimPatches). Otherwise (still
    // casting, no target, not enough sun) that press is free for Plant Food.
    public override bool IsTapAimReady() =>
        Board != null && IsSkinApplied && castTicks <= 0 && FindTarget() != null && Board.CanTakeSunMoney(SunCost, 0);

    public override void OnPlantTapped(int x, int y)
    {
        if (Board == null || !IsSkinApplied || castTicks > 0)
        {
            return;
        }

        if (FindTarget() == null || !Board.CanTakeSunMoney(SunCost, 0))
        {
            return;
        }

        Board.TakeSunMoney(SunCost, 0);

        castTicks = 1;
        fired = false;
        second = !second;
        PlayAnimation(second ? "attack2" : "attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castTicks > 0)
        {
            Fire();
        }
    }

    private void Fire()
    {
        if (fired)
        {
            return;
        }

        fired = true;

        var target = FindTarget();
        if (target == null)
        {
            return;
        }

        if (MagnifyingGrassDefinition.BoltPrefab != null)
        {
            ZombieClipEffect.Spawn(target, MagnifyingGrassDefinition.BoltPrefab, "animation", 1f, MouthWorldPosition(), 1f, null, ZombieClipEffect.TorsoHeight);
        }

        target.TakeDamage(Damage, DamageFlags.HitsShieldAndBody);

        if (MagnifyingGrassDefinition.HitPrefab != null && !target.IsDeadOrDying() && target.mController != null)
        {
            ZombieClipEffect.SpawnHit(target, MagnifyingGrassDefinition.HitPrefab, 1f);
        }
    }

    // The first (leftmost) zombie ahead of the plant in its lane, on the lawn.
    private Zombie FindTarget()
    {
        if (Board == null)
        {
            return null;
        }

        float edge = Board.GridToPixelX(LastColumnIndex, Plant.mRow) + RightEdgeSlack;
        Zombie best = null;
        float bestLeft = float.MaxValue;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != Plant.mRow || entry.Right <= Plant.mX || entry.Left > edge)
            {
                continue;
            }

            if (entry.Left < bestLeft)
            {
                best = entry.Zombie;
                bestLeft = entry.Left;
            }
        }

        return best;
    }

    private Vector3? MouthWorldPosition() => PlantEffectSpawner.ArtPoint(Plant, MouthX, MouthUp);

    public override void Reset()
    {
        base.Reset();

        castTicks = 0;
        fired = false;
        second = false;
        skinApplied = false;
    }

    #endregion
}
