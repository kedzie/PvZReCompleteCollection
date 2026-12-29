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

// Lightning Reed - PvZ2 plant (Wild West), checked against https://plantsvszombies.wiki.gg/wiki/Lightning_Reed and PLANTPROPERTIES.json
// (LightningReedDefault) + the ripped PAM (LIGHTNINGREED, LIGHTNINGREED_BOLT, LIGHTNINGREED_BOLT_DEFAULT, LIGHTNINGREED_HIT).
//
// Wiki vs code:
//  * 125 sun, recharge 5 s, 300 HP, family Fila-mint                            -> same (data Cost 125, PacketCooldown 5, Hitpoints 300).
//  * "strikes the closest zombie or obstacle, such as a tombstone, within three lanes from where he is planted, similarly to Threepeater. The
//    lightning will arc to another zombie or tombstone if close enough. He attacks every 1.35-1.5 seconds, with direct hits dealing ten damage
//    and the arcs of electricity dealing another ten damage"; data: trigger rect_grid (his lane and the one above and below), NumShotBounces 3,
//    BounceDamagePercent 1, BounceDelay 0.1 s, Damage 5 in the action (the wiki's 10 is used)
//                                                                              -> DONE: every 1.35 - 1.5 s, while a zombie of his lane or the lane
//    either side is on the lawn ahead of him, the attack clip's marker sends a bolt at the zombie nearest to him; it takes 10, and the
//    lightning arcs on to up to 3 more zombies, each the nearest not-yet-struck zombie within 2 tiles (the lane either side of the last one
//    too), 0.1 s after the one before, each taking the same 10. A zombie is struck once per bolt.
//  * Tombstones ("obstacle") do not draw the lightning -> not ported (the arcs and the target are zombies only).
//
// Not ported: Plant Food (a storm cloud that hunts random targets for 160 damage a second), the Fila-mint boost (+60 damage and ten more bounces),
// level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: a small storm cloud tracks a random zombie, 160 damage a second, moves on
// when it dies, lasts 15 s. Built as said (40 every quarter second), with PvZ2's cloud drifting over the one it strikes.
// The plant goes back to work while it lasts.
[RegisterTypeInIl2Cpp]
public class LightningReedDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The bolt (a beam between two points) and its spark on the zombie.
    public static GameObject BoltPrefab;
    public static GameObject HitPrefab;

    public LightningReedDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update (three-lane trigger, bolt and arcs), not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Lightning Reed", false);
        SetDescription("Lightning Reed zaps the nearest zombie in his lane and the lanes beside it, and the lightning arcs on to the zombies close to it.", false);
        SetTooltip("Zaps the nearest zombie in three lanes for 10 damage; the lightning arcs to 3 more zombies nearby.", false);

        // PvZ2 LightningReedDefault: Cost 125, Hitpoints 300, PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec).
        m_seedCost = 125;
        m_versusCost = 125;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_mintFamily = MintFamily.FilaMint;

        SetSeedPacketImage(CompleteCollectionMod.LightningReedBundleId, "assets/plantrip/lightningreed/spr_seedpacket_lightningreed.png");
        SetPreviewImage(CompleteCollectionMod.LightningReedBundleId, "assets/plantrip/lightningreed/spr_seedpacket_lightningreed.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "LightningReed_Default",
            AssetBundleId = CompleteCollectionMod.LightningReedBundleId,
            SkinPrefabId = "assets/plantrip/lightningreed/models/default/plant/lightningreed.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.LightningReedBundleId,
                "assets/plantrip/lightningreed/models/default/effects/bolt_default/bolt_default.prefab",
                prefab => BoltPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.LightningReedBundleId,
                "assets/plantrip/lightningreed/models/default/effects/hit/hit.prefab",
                prefab => HitPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Lightning Reed: effect prefabs not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<LightningReedBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 / idle3 / idle4 (default, loop), attack (30 frames = 100 ticks, a use_action marker at its frame 4 = the bolt leaves;
// exits into idle).
[RegisterTypeInIl2Cpp]
public class LightningReedBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2: every 1.35 - 1.5 s, 10 damage a strike, 3 arcs, each 0.1 s after the one before (~100 ticks/sec). The attack clip is 100 ticks, so
    // the pace is the clip's, which sets in after this much.
    private const int CooldownMinTicks = 135;
    private const int CooldownExtraTicks = 15;
    private const int Damage = 10;
    private const int Arcs = 3;
    private const int ArcDelayTicks = 10;

    // The arc reaches the nearest unstruck zombie within 2 tiles (160 px) of the last, the lane either side of it too.
    private const float ArcReach = 160f;
    private const int ArcRows = 1;

    // Failsafe for the marker (it is at +13 ticks).
    private const int FailsafeTicks = 40;

    private const int CheckInterval = 5;
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 40f;
    private const int TriggerRows = 1;

    // The bolt leaves the reed's tip (data SpawnOffset {35, -32}).
    private const float MouthDx = 40f;
    private const float MouthDy = 47f;   // was 55; the art's ground line was re-pinned to the reed's resting pose (22 art px = 8 board px lower)
    private const float WorldPerBoardPixel = 2.82f;
    private const float EffectSeconds = 0.6f;

    private int cooldown;
    private int castTicks;
    private bool struck;
    private int tick;
    private bool skinApplied;

    // The arcs: how many are still to come, ticks to the next, the zombies struck so far (ids) and the last one.
    private int arcsLeft;
    private int arcTicks;
    private int struckCount;
    private readonly int[] struckIds = new int[Arcs + 1];

    #endregion

    #region Constructors

    public LightningReedBehaviorController(IntPtr pointer) : base(pointer)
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

        if (arcsLeft > 0 && --arcTicks <= 0)
        {
            Arc();
        }

        if (cooldown > 0)
        {
            cooldown--;
        }

        if (castTicks > 0)
        {
            castTicks++;
            if (!struck && castTicks >= FailsafeTicks)
            {
                Strike();
            }

            // The clip is 100 ticks.
            if (castTicks >= 105)
            {
                castTicks = 0;
            }

            return;
        }

        if (cooldown <= 0 && tick % CheckInterval == 0 && FindFirst() != null)
        {
            castTicks = 1;
            struck = false;
            cooldown = CooldownMinTicks + UnityEngine.Random.Range(0, CooldownExtraTicks + 1);
            PlayAnimation("attack");
        }
    }

    // The zombie nearest to the reed in his lane or the lane either side, ahead of him and on the lawn.
    private Zombie FindFirst()
    {
        Zombie best = null;
        float bestLeft = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || Math.Abs(entry.Row - Plant.mRow) > TriggerRows
                || entry.Right <= Plant.mX
                || entry.Zombie.mPosX > Board.GridToPixelX(LastColumnIndex, entry.Row) + 80f + RightEdgeSlack)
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

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (castTicks > 0)
        {
            Strike();
        }
    }

    private void Strike()
    {
        if (struck)
        {
            return;
        }

        struck = true;

        var target = FindFirst();
        if (target == null)
        {
            return;
        }

        struckCount = 0;
        Zap(target, MouthWorldPosition());
        arcsLeft = Arcs;
        arcTicks = ArcDelayTicks;
    }

    // One bounce: the nearest not-yet-struck zombie to the last one struck, within reach.
    private void Arc()
    {
        var last = struckCount > 0 ? Board.ZombieTryToGet(struckIds[struckCount - 1]) : null;
        if (last == null)
        {
            arcsLeft = 0;
            return;
        }

        var lastRect = last.GetZombieRect();
        float lastX = lastRect.x + lastRect.width / 2f;
        int lastRow = last.mRow;

        Zombie best = null;
        float bestDistance = float.MaxValue;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || Math.Abs(entry.Row - lastRow) > ArcRows || AlreadyStruck(entry.Zombie))
            {
                continue;
            }

            float distance = Math.Abs((entry.Left + entry.Right) / 2f - lastX) + Math.Abs(entry.Row - lastRow) * 40f;
            if (distance <= ArcReach && distance < bestDistance)
            {
                best = entry.Zombie;
                bestDistance = distance;
            }
        }

        if (best == null)
        {
            arcsLeft = 0;
            return;
        }

        Vector3? from = null;
        if (last.mController != null && ZombieClipEffect.TryGetDrawnPoint(last.mController.gameObject, ZombieClipEffect.TorsoHeight, out var center))
        {
            from = center;
        }

        Zap(best, from);
        if (--arcsLeft > 0)
        {
            arcTicks = ArcDelayTicks;
        }
    }

    private bool AlreadyStruck(Zombie zombie)
    {
        int id = Board.ZombieGetID(zombie);
        for (int i = 0; i < struckCount; i++)
        {
            if (struckIds[i] == id)
            {
                return true;
            }
        }

        return false;
    }

    private void Zap(Zombie zombie, Vector3? from)
    {
        if (struckCount < struckIds.Length)
        {
            struckIds[struckCount++] = Board.ZombieGetID(zombie);
        }

        if (LightningReedDefinition.BoltPrefab != null && zombie.mController != null)
        {
            ZombieClipEffect.Spawn(zombie, LightningReedDefinition.BoltPrefab, "animation", EffectSeconds, from, 1f, null, ZombieClipEffect.TorsoHeight);
        }

        zombie.TakeDamage(Damage, DamageFlags.DoesntCauseFlash | DamageFlags.HitsShieldAndBody);

        if (LightningReedDefinition.HitPrefab != null && zombie.mController != null && !zombie.IsDeadOrDying())
        {
            ZombieClipEffect.Spawn(zombie, LightningReedDefinition.HitPrefab, "idle", EffectSeconds);
        }
    }

    // The reed's tip in world space: the plant's controller object sits at the plant's feet-centre.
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

    public override void Reset()
    {
        base.Reset();

        cooldown = 0;
        castTicks = 0;
        struck = false;
        tick = 0;
        skinApplied = false;
        arcsLeft = 0;
        arcTicks = 0;
        struckCount = 0;
    }

    #endregion
}
