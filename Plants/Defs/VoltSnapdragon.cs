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

// Volt Snapdragon - PvZ2 plant (Fila-mint), checked against https://plantsvszombies.wiki.gg/wiki/Volt_Snapdragon and PLANTPROPERTIES.json
// (VoltSnapdragonDefault) + PROJECTILETYPES.json (VoltSnapdragonNormal) + the ripped PAM (VOLTSNAPDRAGON, _PROJECTILE, _EFFECTS).
//
// Wiki vs code:
//  * 200 sun, recharge 7 s, starting recharge 5 s, 500 toughness, family Fila-mint -> same wiki numbers (the data's Cost 150 / 300 HP / PacketCooldown 5
//    are an older balance pass; the wiki wins).
//  * "Thunder Beam locks onto the closest zombie in front (two tiles ahead) and deals continuous damage" -> DONE: it locks onto the nearest zombie of
//    its lane within two tiles (the data's trigger rect, 160 px) and zaps it once a second (the data's TimeBetweenAttack).
//  * "Rising Voltage: the damage ramps every 2 s up to stage four: 15, 33.75, 135, 1012.5 (100% / 225% / 900% / 6750% of base)" -> DONE: stage 1
//    (15) for the first two seconds, then 34, then 135, then 1012 from the sixth second on.
//  * "Power Reset: defeating the target resets the beam to stage one when a new target is acquired"  -> DONE (a lost or dead target resets the ramp).
//  * "Chain Lightning: arcs from the target to nearby zombies across lanes: 50% of the current beam damage, chain count 3" -> DONE: every 2 s the beam
//    arcs from its target to the three nearest other zombies within 160 px (either side, up to a lane above and below) for half the current damage.
//  * Damage bonuses do not apply to grid objects, insulated zombies resist                          -> n/a here (no such zombies).
//
// GUESS: the wiki's "12 ticks total" is read as no extra limit: the beam works for as long as the target lives and stays within two tiles.
//
// Not ported: Plant Food (the raging lightning storm), the Fila-mint boost, level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: a powerful lightning strike over 3x3 ahead (no number). Built: 1800, as
// Snapdragon (guess).
[RegisterTypeInIl2Cpp]
public class VoltSnapdragonDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The bolt (VOLTSNAPDRAGON_PROJECTILE) drawn mouth to target, the glow at the mouth, and the burst on the zapped zombies.
    public static GameObject BeamPrefab;
    public static GameObject GlowPrefab;
    public static GameObject HitPrefab;

    public VoltSnapdragonDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update, not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Volt Snapdragon", false);
        SetDescription("Volt Snapdragon locks his thunder on one zombie and just keeps turning the dial up, until nothing is left.", false);
        SetTooltip("Zaps the closest zombie within two tiles, hitting harder every 2 seconds, and arcs to three more.", false);

        // Wiki: 200 sun, recharge 7 s, 500 toughness. PacketCooldown 7 -> m_refreshTime 700 (~100 ticks/sec).
        m_seedCost = 200;
        m_versusCost = 200;
        m_health = 500;

        m_refreshTime = 700;
        m_versusBaseRefreshTime = 700;
        m_versusSuddenDeathRefreshTime = 175;

        m_mintFamily = MintFamily.FilaMint;

        SetSeedPacketImage(CompleteCollectionMod.VoltSnapdragonBundleId, "assets/plantrip/voltsnapdragon/spr_seedpacket_voltsnapdragon.png");
        SetPreviewImage(CompleteCollectionMod.VoltSnapdragonBundleId, "assets/plantrip/voltsnapdragon/spr_seedpacket_voltsnapdragon.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "VoltSnapdragon_Default",
            AssetBundleId = CompleteCollectionMod.VoltSnapdragonBundleId,
            SkinPrefabId = "assets/plantrip/voltsnapdragon/models/default/plant/voltsnapdragon.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.VoltSnapdragonBundleId,
                "assets/plantrip/voltsnapdragon/models/default/projectile/projectile.prefab",
                prefab => BeamPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.VoltSnapdragonBundleId,
                "assets/plantrip/voltsnapdragon/models/default/effects/effects/effects.prefab",
                prefab => GlowPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.VoltSnapdragonBundleId,
                "assets/plantrip/voltsnapdragon/models/default/effects/zap/zap.prefab",
                prefab => HitPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Volt Snapdragon: effect prefabs not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<VoltSnapdragonBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 / idle3 (default, loop), attack_start (20 frames = 67 ticks, a use_action marker at frame 15; exits into the
// attack_loop the bundle build holds), attack_end (16 frames, exits into idle). The beam is timed by the controller.
[RegisterTypeInIl2Cpp]
public class VoltSnapdragonBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: beam damage per stage 15 / 33.75 / 135 / 1012.5, stages 2 s apart; a zap every 1 s; chain 50% x 3 targets every 2 s (~100 ticks/sec).
    private static readonly int[] StageDamage = { 15, 34, 135, 1012 };
    private const int StageTicks = 200;
    private const int ZapTicks = 100;
    private const int ChainTicks = 200;
    private const int ChainCount = 3;
    private const float ChainRange = 160f;
    private const float ChainRowReach = 1;

    // Two tiles ahead of the plant (the data's trigger rect).
    private const float ReachAhead = 160f;

    // Where the beam leaves the mouth, in board pixels from the plant's feet-centre. Tune by eye in game.
    private const float MouthDx = 40f;
    private const float MouthDy = 40f;   // was 45: the art's ground line was re-pinned to the resting pose (13 art px = 4.6 board px lower)
    private const float WorldPerBoardPixel = 2.82f;

    private const int CheckInterval = 5;
    private const int StartClipTicks = 70;
    private const int EndClipTicks = 60;
    private const int PoseCheckInterval = 50;

    private enum Phase
    {
        Idle,
        Firing,
        Ending,
    }

    private Phase phase = Phase.Idle;
    private int phaseTicks;
    private int beamTicks;
    private int targetId = -1;
    private int tick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public VoltSnapdragonBehaviorController(IntPtr pointer) : base(pointer)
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
            case Phase.Idle:
                if (tick % CheckInterval == 0 && FindTarget() != null)
                {
                    phase = Phase.Firing;
                    phaseTicks = 0;
                    beamTicks = 0;
                    PlayAnimation("attack_start");
                }

                break;

            case Phase.Firing:
                // The beam starts once attack_start has played.
                if (phaseTicks < StartClipTicks)
                {
                    break;
                }

                if (phaseTicks % PoseCheckInterval == 0 && !IsCustomAnimationActive("attack_loop"))
                {
                    // The loop the code holds can be knocked off by the game's own idle calls: put it back.
                    PlayAnimation("attack_loop");
                }

                var target = FindTarget();
                if (target == null)
                {
                    // Power Reset: no target, back to stage one; the beam stops.
                    phase = Phase.Ending;
                    phaseTicks = 0;
                    beamTicks = 0;
                    targetId = -1;
                    PlayAnimation("attack_end");
                    break;
                }

                if (beamTicks % ZapTicks == 0)
                {
                    Zap(target);
                }

                beamTicks++;
                break;

            case Phase.Ending:
                if (phaseTicks >= EndClipTicks)
                {
                    phase = Phase.Idle;
                    phaseTicks = 0;
                }

                break;
        }
    }

    // The zombie it is locked on while it lives and stays within two tiles, else the nearest zombie of the lane within two tiles.
    private Zombie FindTarget()
    {
        var plantRect = Plant.GetPlantRect();
        float plantRight = plantRect.x + plantRect.width / 2f;

        Zombie best = null;
        float bestLeft = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || entry.Row != Plant.mRow
                || entry.Right <= plantRect.x
                || entry.Left >= plantRight + ReachAhead)
            {
                continue;
            }

            if (targetId >= 0 && Board.ZombieGetID(entry.Zombie) == targetId)
            {
                return entry.Zombie;
            }

            if (entry.Left < bestLeft)
            {
                best = entry.Zombie;
                bestLeft = entry.Left;
            }
        }

        if (best != null)
        {
            if (targetId >= 0)
            {
                // A new target: Power Reset.
                beamTicks = 0;
            }

            targetId = Board.ZombieGetID(best);
        }

        return best;
    }

    private void Zap(Zombie target)
    {
        int stage = Math.Min(StageDamage.Length - 1, beamTicks / StageTicks);
        int damage = StageDamage[stage];

        if (VoltSnapdragonDefinition.BeamPrefab != null)
        {
            ZombieClipEffect.Spawn(target, VoltSnapdragonDefinition.BeamPrefab, "projectile" + (Math.Min(stage, 3) + 1), 1f, MouthWorldPosition(), 1f, null, ZombieClipEffect.TorsoHeight);
        }

        target.TakeDamage(damage, DamageFlags.HitsShieldAndBody);

        if (VoltSnapdragonDefinition.HitPrefab != null && !target.IsDeadOrDying() && target.mController != null)
        {
            ZombieClipEffect.SpawnHit(target, VoltSnapdragonDefinition.HitPrefab, 0.8f, "idle");
        }

        bool died = target.IsDeadOrDying();

        // Chain lightning every 2 s: the nearest others within range, half the current damage.
        if (beamTicks % ChainTicks == 0)
        {
            Chain(target, damage / 2);
        }

        if (died)
        {
            // Power Reset: the ramp starts over on the next target.
            beamTicks = -1;
            targetId = -1;
        }
    }

    private void Chain(Zombie origin, int damage)
    {
        var originRect = origin.GetZombieRect();
        float originX = originRect.x + originRect.width / 2f;

        var candidates = new List<(Zombie zombie, float distance)>();
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || entry.Zombie.Pointer == origin.Pointer
                || Math.Abs(entry.Row - origin.mRow) > ChainRowReach)
            {
                continue;
            }

            float distance = Math.Abs((entry.Left + entry.Right) / 2f - originX) + Math.Abs(entry.Row - origin.mRow) * 40f;
            if (distance <= ChainRange)
            {
                candidates.Add((entry.Zombie, distance));
            }
        }

        candidates.Sort((a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < candidates.Count && i < ChainCount; i++)
        {
            var zombie = candidates[i].zombie;
            zombie.TakeDamage(Math.Max(1, damage), DamageFlags.HitsShieldAndBody);

            if (VoltSnapdragonDefinition.HitPrefab != null && !zombie.IsDeadOrDying() && zombie.mController != null)
            {
                ZombieClipEffect.SpawnHit(zombie, VoltSnapdragonDefinition.HitPrefab, 0.8f, "idle");
            }
        }
    }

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

        phase = Phase.Idle;
        phaseTicks = 0;
        beamTicks = 0;
        targetId = -1;
        tick = 0;
        skinApplied = false;
    }

    #endregion
}
