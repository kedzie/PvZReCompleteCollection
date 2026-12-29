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

// Plant Food: not ported - planting it on itself already stacks it (PvZ2's Plant Food would grow it to full size and burst it).
[RegisterTypeInIl2Cpp]
public class UltomatoDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // PvZ2's ULTOMATO_PROJECTILE_LASER (the beam), _LASER_START (the flash at its mouth), _HIT_FX (the burst on the zombie it
    // burns) and _TRANSITION_FX (the growth flash), ripped into the plant's own bundle as animated prefabs (PvZRipTools
    // plants.json "effects"). The first three have one clip per stage (animation1..3: green, yellow, red); the transition has
    // one, "animation". They stay null if the bundle is an older one without them (no art, the damage still happens).
    public static GameObject BeamPrefab;
    public static GameObject BeamStartPrefab;
    public static GameObject BeamHitPrefab;
    public static GameObject TransitionPrefab;

    private const string EffectsRoot = "assets/plantrip/ultomato/models/default/effects/";

    public UltomatoDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Ultomato", false);
        SetDescription("Ultomato charges up, then fires a devastating laser down its lane for two seconds, burning the first zombie and carrying on to the next. Plant another Ultomato on top of it to grow it, up to three times: each stage hits much harder and is tougher.", false);
        SetTooltip("Charges, then a 2-second laser burns the first zombie in its lane (350 / 750 / 1600 damage by stage). Plant it again on itself to grow it.", false);

        // The PvZ2 wiki (international version): Cost 250, recharge 6.5 s (level 1), toughness 300 / 400 / 500 by stage. The data
        // file's PacketCooldown 7 and Hitpoints 300 are the Chinese version's. The data's CostPerExistingPlant 50 (the wiki: "costs
        // more sun the more Ultomatoes are on the board") is not done: every planting costs 250.
        // 6.5 s -> m_refreshTime 650 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 250;
        m_versusCost = 250;
        m_health = 300;

        m_refreshTime = 650;
        m_versusBaseRefreshTime = 650;
        m_versusSuddenDeathRefreshTime = 160;

        // PvZ2 data: the shot cools down 4.5-4.7 s (the wiki's "attack rest 4.5 s") -> 460, counted from the start of the charge.
        m_launchRate = 460;

        // PvZ2 "CanPlantAgainToUpgrade": plant it on itself twice more (stages 2 and 3), like Peapod's heads.
        m_maxStack = 3;

        // The wiki: Fila-mint.
        m_mintFamily = MintFamily.FilaMint;

        SetSeedPacketImage(CompleteCollectionMod.UltomatoBundleId, "assets/plantrip/ultomato/spr_seedpacket_ultomato.png");
        SetPreviewImage(CompleteCollectionMod.UltomatoBundleId, "assets/plantrip/ultomato/spr_seedpacket_ultomato.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Ultomato_Default",
            AssetBundleId = CompleteCollectionMod.UltomatoBundleId,
            SkinPrefabId = "assets/plantrip/ultomato/models/default/plant/ultomato.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code: the charge and release sounds are PlaySound Animation Events baked into
        // the attackN_start / attackN_end clips from the PAM.

        LoadEffectPrefabs();

        PlantSeedType = m_seedType;
    }

    private static void LoadEffectPrefabs()
    {
        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.UltomatoBundleId, EffectsRoot + "projectile_laser/projectile_laser.prefab", prefab => BeamPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.UltomatoBundleId, EffectsRoot + "projectile_laser_start/projectile_laser_start.prefab", prefab => BeamStartPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.UltomatoBundleId, EffectsRoot + "hit_fx/hit_fx.prefab", prefab => BeamHitPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.UltomatoBundleId, EffectsRoot + "transition_fx/transition_fx.prefab", prefab => TransitionPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[Ultomato] effect prefabs not loaded, the beam is not drawn: {e.Message}");
        }
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<UltomatoBehaviorController>();
    }
}

// Clips, per stage N (1..3, = StackCount): idleN_1 (loops), attackN_start (the charge) -> attackN_loop (loops while the beam
// is on) -> attackN_end -> idleN_1. The Animator does start -> loop and end -> idleN_1 by itself (PvZBundleBuilder, case
// "ultomato"); the code starts attackN_start when a zombie is in the lane and attackN_end once the beam has run its two
// seconds. The beam is not an animation event: PvZ2's own beam is a stretched sprite that stays on the first zombie, so it is
// done here as a series of pulses (like Laser Bean / Electric Peashooter): every pulse the first zombie ahead in the lane
// takes one fifth of the stage's damage and gets the beam art drawn from the mouth to it (ZombieClipEffect, stretched) plus
// a burst of the hit art. When the first zombie dies, the next pulse simply picks the next one: the wiki's "leftover damage
// carries on to the next target". Every delay is counted in game ticks, so it follows the game speed.
//
// PvZ2 wiki (https://plantsvszombies.wiki.gg/wiki/Ultomato): "charge up slowly, then fire a devastating beam down the lane",
// "the laser lasts for 2 seconds", "target the first available zombie in its lane, repeatedly attacking it", damage by stage
// 350 / 750 / 1600 (the data's BeamDPSUpgrade1-3; the wiki's "almost as much as a Cherry Bomb" at stage 3 and "kills a
// Gargantuar in 3 hits" read those as the total of one beam, so that is what is used), stage health 300 / 400 / 500.
// Not done: costing more with every Ultomato on the board; shooting at gravestones and other obstacles when there is no
// zombie; the China-only splash upgrade; Plant Food and the powered version.
[RegisterTypeInIl2Cpp]
public class UltomatoBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // By stage 1..3.
    private static readonly int[] TotalDamage = { 350, 750, 1600 };
    private static readonly int[] StageHealth = { 300, 400, 500 };

    // attackN_start is 16 / 14 / 25 frames at 30 fps (~3.33 ticks a frame), plus a few ticks so the Animator has reached the loop.
    private static readonly int[] ChargeTicks = { 56, 50, 86 };

    // attackN_end is 30 / 37 / 43 frames: no new charge until it has finished.
    private static readonly int[] EndTicks = { 100, 123, 143 };

    // The laser lasts 2 s (~200 ticks): five pulses, each carrying a fifth of the damage.
    private const int PulseCount = 5;
    private const int PulseTicks = 40;

    // A pulse's beam art is cut short at this many seconds (its clip is a second long), so the next pulse starts a fresh one.
    private const float BeamArtSeconds = 0.45f;

    // Only zombies on the lawn count (they spawn off-screen to the right).
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 60f;

    // Where the beam leaves the plant, in board pixels from its origin (the feet-centre): a little to the right of the middle,
    // at the height of the tomato's face, which grows with the stage. Tune by eye in game.
    private const float MouthDx = 25f;
    private static readonly float[] MouthDy = { 4f, 9f, 14f };

    // World units per board pixel at unit board scale (same GameAssembly constant ZombieClipEffect uses).
    private const float WorldPerBoardPixel = 2.82f;

    private const float HitScale = 0.8f;
    private const float EffectFallbackSeconds = 1f;

    private enum State
    {
        Idle,
        Charging,
        Beaming,
        Ending,
    }

    private State state = State.Idle;
    private int stateTicks;
    private int pulses;
    private int attackStage = 1;
    private int shownStage = -1;
    private int tickCounter;

    #endregion

    #region Constructors

    public UltomatoBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    private int Stage => Math.Clamp(StackCount, 1, TotalDamage.Length);

    public override void OnStackedOn(int newCount)
    {
        base.OnStackedOn(newCount);

        // The growth flash at the plant.
        var controllerObject = Plant?.mController?.gameObject;
        if (UltomatoDefinition.TransitionPrefab != null && controllerObject != null)
        {
            ZombieClipEffect.SpawnAtWorld(UltomatoDefinition.TransitionPrefab, controllerObject.transform.position, 1.3f, "animation");
        }
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        tickCounter++;
        if (state != State.Idle)
        {
            stateTicks++;
            AdvanceAttack();
        }

        if (tickCounter % 5 != 0 || !IsSkinApplied)
        {
            return;
        }

        int stage = Stage;

        // Tougher with every stage; a plant that was already damaged keeps its damage. Idempotent (also right after a load).
        int wantedMax = StageHealth[stage - 1];
        if (Plant.mPlantMaxHealth < wantedMax)
        {
            int gain = wantedMax - Plant.mPlantMaxHealth;
            Plant.mPlantMaxHealth += gain;
            Plant.mPlantHealth += gain;
        }

        // Show the idle of the stage (also after a load, where the stage comes back with the plant). Never cuts an attack short:
        // its end clip hands over to the idle of the stage it was started at, and this picks up the new one afterwards.
        if (state == State.Idle && stage != shownStage)
        {
            shownStage = stage;
            PlayAnimation($"idle{stage}_1");
        }
    }

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (state != State.Idle || FindTarget() == null)
        {
            return;
        }

        attackStage = Stage;
        state = State.Charging;
        stateTicks = 0;
        pulses = 0;
        PlayAnimation($"attack{attackStage}_start");
    }

    private void AdvanceAttack()
    {
        int index = attackStage - 1;
        switch (state)
        {
            case State.Charging:
                if (stateTicks >= ChargeTicks[index])
                {
                    state = State.Beaming;
                    stateTicks = 0;
                    pulses = 0;
                    SpawnStartFlash();
                    Pulse();
                }

                break;

            case State.Beaming:
                if (stateTicks >= PulseTicks)
                {
                    stateTicks = 0;
                    if (pulses >= PulseCount || !Pulse())
                    {
                        state = State.Ending;
                        stateTicks = 0;
                        PlayAnimation($"attack{attackStage}_end");
                    }
                }

                break;

            case State.Ending:
                if (stateTicks >= EndTicks[index])
                {
                    state = State.Idle;
                    stateTicks = 0;

                    // The end clip leaves for the idle of the stage it was started at; show the current one if it grew meanwhile.
                    shownStage = attackStage;
                }

                break;
        }
    }

    // One fifth of the beam: the first zombie ahead in the lane takes it, and gets the beam and the burst drawn. False when
    // there was nobody left to burn (the beam ends early).
    private static bool loggedBeamState;

    private bool Pulse()
    {
        var target = FindTarget();
        if (target == null)
        {
            return false;
        }

        pulses++;

        int stage = attackStage;
        target.TakeDamage(TotalDamage[stage - 1] / PulseCount, DamageFlags.HitsShieldAndBody);

        string clip = $"animation{stage}";
        if (UltomatoDefinition.BeamPrefab != null)
        {
            var beam = ZombieClipEffect.Spawn(target, UltomatoDefinition.BeamPrefab, clip, EffectFallbackSeconds, MouthWorldPosition(stage), 1f, null, ZombieClipEffect.TorsoHeight);
            if (!loggedBeamState)
            {
                // Diagnostic (the beam was not seen in the first test): once per session, what the first pulse had.
                loggedBeamState = true;
                var mouth = MouthWorldPosition(stage);
                MelonLogger.Msg($"[Ultomato] first pulse: stage {stage}, beam prefab {(UltomatoDefinition.BeamPrefab != null ? "loaded" : "NULL")}, " +
                                $"hit prefab {(UltomatoDefinition.BeamHitPrefab != null ? "loaded" : "NULL")}, beam spawned {(beam != null)}, " +
                                $"mouth {(mouth.HasValue ? mouth.Value.ToString() : "none")}, beam at {(beam != null ? beam.transform.position.ToString() : "-")} " +
                                $"scale {(beam != null ? beam.transform.localScale.ToString() : "-")}");
            }

            if (beam != null)
            {
                UnityEngine.Object.Destroy(beam, BeamArtSeconds);
            }
        }
        else if (!loggedBeamState)
        {
            loggedBeamState = true;
            MelonLogger.Warning("[Ultomato] first pulse: the beam prefab is NULL (not loaded from the bundle), so no beam is drawn.");
        }

        if (UltomatoDefinition.BeamHitPrefab != null)
        {
            ZombieClipEffect.Spawn(target, UltomatoDefinition.BeamHitPrefab, clip, EffectFallbackSeconds, null, HitScale);
        }

        return true;
    }

    private void SpawnStartFlash()
    {
        if (UltomatoDefinition.BeamStartPrefab == null)
        {
            return;
        }

        var mouth = MouthWorldPosition(attackStage);
        if (mouth.HasValue)
        {
            ZombieClipEffect.SpawnAtWorld(UltomatoDefinition.BeamStartPrefab, mouth.Value, 1.2f, $"animation{attackStage}");
        }
    }

    // The first zombie ahead of the plant in its lane, on the lawn.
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
                bestLeft = entry.Left;
                best = entry.Zombie;
            }
        }

        return best;
    }

    // The mouth in world space: the plant's controller object sits at the plant's feet-centre.
    private Vector3? MouthWorldPosition(int stage)
    {
        var controllerObject = Plant?.mController?.gameObject;
        if (controllerObject == null)
        {
            return null;
        }

        float boardScale = controllerObject.transform.parent != null ? controllerObject.transform.parent.lossyScale.x : 1f;
        float world = WorldPerBoardPixel * boardScale;
        return controllerObject.transform.position + new Vector3(MouthDx * world, MouthDy[stage - 1] * world, 0f);
    }

    public override void Reset()
    {
        base.Reset();

        state = State.Idle;
        stateTicks = 0;
        pulses = 0;
        attackStage = 1;
        shownStage = -1;
        tickCounter = 0;
    }

    #endregion
}
