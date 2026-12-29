using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Puffball - PvZ2 premium plant (Ail-mint family), checked against https://plantsvszombies.wiki.gg/wiki/Puffball and PLANTPROPERTIES.json
// (PuffballDefault) + the ripped PAMs (PUFFBALL, PUFFBALL_EXPLOSION, PUFFBALL_EXPLOSION_CONFETTI).
//
// Wiki vs code:
//  * 150 sun, instant, single use, recharge 20 s (the wiki's stats table; its almanac text says 10 and the data file 35: GUESS = the stats
//    table's 20)                                                            -> Cost 150, PacketCooldown 20, Hitpoints 300 (the data's).
//  * "It explodes as soon as it is planted. It poisons and stuns zombies in three columns" (data: ExplodeType column_gridwide, radius 1: the
//    column she is in and the one either side, in EVERY lane; StunDuration 3) -> DONE: her attack clip (17 frames) plays at once, on its 12th
//    frame the cloud bursts and every zombie (not mind-controlled) whose body middle is within a column and a half of her middle, in any lane,
//    is stunned for 3 s (the game's butter immobiliser, ZombieStun) and poisoned.
//  * "Poison: 50 damage ... poison can be stacked indefinitely and can't expire" (data: DecayPoisonDPS 50; the Ail-mint boost adds 275)
//    -> DONE as damage over time: each Puffball adds one poison stack to the zombie, and each stack does 50 damage per second
//    (5 every tenth of a second) to the zombie's BODY, for ever, until it dies. "It counters armored zombies by bypassing their armor":
//    the damage goes to the body health directly (Zombie.TakeBodyDamage), past helmets and shields. A poison stack is an effect on the
//    zombie itself (the shared CoreLib ZombieEffects platform): it dies with the zombie, and nothing static is kept.
//  * "Zombies damaged by its poison are stunned" (a wiki remark under Targeting; the 3 s stun above is what the data has) -> only the 3 s stun
//    of the burst is ported.
//  * "It can't hit grid objects" (gravestones), "Healer Zombie / Zombie Medusa are immune, Healer removes poison" -> gravestones are skipped;
//    those two zombies are not in Replanted. Dr. Zomboss is not poisoned (no sensible way to apply it to the boss).
//  * "Because it is instant-use it should not be brought into plant-loss-limit levels" -> n/a.
//
// Not ported: Plant Food, the Ail-mint boost (+275 poison damage, +10 s stun), level-ups, Mastery (Damage Pierce). The poison has NO green
// tint / bubbles on the zombie (only the cloud art of the plant's own clip and the ripped burst effects). The idle2 fidget and the tube
// pose are not imported.
[RegisterTypeInIl2Cpp]
public class PuffballDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The cloud that bursts over the three columns, and the confetti-like spores (PvZ2 PUFFBALL_EXPLOSION / _CONFETTI), ripped into the
    // plant's own bundle as animated prefabs. Loaded once here and instantiated by PuffballBehaviorController; null when the bundle has no
    // such prefab (the plant still works, without them).
    public static GameObject ExplosionPrefab;
    public static GameObject ConfettiPrefab;

    public PuffballDefinition(IntPtr pointer) : base(pointer)
    {
        // Instant plant: no launch counter, the controller drives everything from its own Update and from the Animation Event baked into
        // its "attack" clip (same shape as Chilly Pepper).
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Puffball", false);
        SetDescription("Puffball bursts the moment she is planted, poisoning and stunning every zombie in three columns. The poison never wears off, and every Puffball adds to it.", false);
        SetTooltip("Poisons (50 damage a second, stacking, past armor) and stuns for 3 seconds every zombie in 3 columns.", false);

        // PvZ2 PuffballDefault: Cost 150, Hitpoints 300; the wiki's PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        // PvZ2 lists the Ail-mint family, but she is gone within a second, so there is nothing for a mint to buff (m_mintFamily stays None,
        // like Chilly Pepper).

        SetSeedPacketImage(CompleteCollectionMod.PuffballBundleId, "assets/plantrip/puffball/spr_seedpacket_puffball.png");
        SetPreviewImage(CompleteCollectionMod.PuffballBundleId, "assets/plantrip/puffball/spr_seedpacket_puffball.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Puffball_Default",
            AssetBundleId = CompleteCollectionMod.PuffballBundleId,
            SkinPrefabId = "assets/plantrip/puffball/models/default/plant/puffball.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The burst sound is a PlaySound Animation Event baked into the "attack" clip from the PAM.

        LoadEffect("assets/plantrip/puffball/models/default/effects/explosion/explosion.prefab", prefab => ExplosionPrefab = prefab);
        LoadEffect("assets/plantrip/puffball/models/default/effects/confetti/confetti.prefab", prefab => ConfettiPrefab = prefab);

        PlantSeedType = m_seedType;
    }

    private static void LoadEffect(string path, Action<GameObject> assign)
    {
        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(CompleteCollectionMod.PuffballBundleId, path, assign);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[Puffball] effect prefab not loaded, the burst plays without it: {e.Message}");
        }
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<PuffballBehaviorController>();
    }
}

// The "attack" clip (30 fps, 17 frames) has the PlaySound event on its first frame, a launch event baked on its 12th frame (frame 11) (the cloud
// bursts, PvZBundleBuilder.ExtraLaunchFrames: the PAM has no marker) and an OwnerDie event near its end that removes the plant.
[RegisterTypeInIl2Cpp]
public class PuffballBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki / data: three columns (hers and one either side); a column is 80 px wide, so a body middle within a column and a half of her middle.
    private const float ReachX = 120f;

    // Data: StunDuration 3 (~100 ticks a second).
    private const int StunTicks = 300;

    // Let the skin finish applying before asking it to play a clip.
    private const float StartDelaySeconds = 0.1f;

    // If the marker's event has not fired this long after the clip started, the burst happens anyway (the clip is 0.57 s).
    private const float FallbackSeconds = 1.2f;

    // Safety net only: if the OwnerDie event never fires, remove the plant anyway.
    private const float GiveUpSeconds = 8f;

    // The effect clips are 30 and 35 frames at 30 fps.
    private const float EffectSeconds = 1.3f;

    // Where the cloud goes, the way PvZ2 does it (PvZRipTools README "Where does an effect go?"): the effect's PAM origin is the plant's, so
    // it sits at (effect anchor - plant anchor) from the plant's art anchor, in art pixels, read from the two manifest.json files:
    // explosion anchor (998.5, 1467) - plant anchor (1017.5, 1071) = (-19, +396 down). Its first frame then overlaps her head and it grows
    // into the three-column cloud around her.
    private const float ExplosionDx = -19f;
    private const float ExplosionDyDown = 396f;

    private float elapsed;
    private float startedAt = -1f;
    private bool started;
    private bool burst;

    #endregion

    #region Constructors

    public PuffballBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void Update()
    {
        base.Update();

        elapsed += Time.deltaTime;

        if (!started && elapsed >= StartDelaySeconds && IsSkinApplied)
        {
            started = true;
            startedAt = elapsed;
            PlayAnimation("attack");
        }

        if (started && !burst && elapsed - startedAt >= FallbackSeconds)
        {
            Burst();
        }

        if (elapsed >= GiveUpSeconds)
        {
            elapsed = float.MinValue;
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
        if (burst || Board == null)
        {
            return;
        }

        burst = true;

        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Zombie.mZombieType == ZombieType.Boss)
            {
                continue;
            }

            float zombieCenter = (entry.Left + entry.Right) / 2f;
            if (Math.Abs(zombieCenter - centerX) > ReachX)
            {
                continue;
            }

            var zombie = entry.Zombie;
            ZombieStun.Apply(zombie, StunTicks);
            PoisonEffect.Add(zombie);

            // A small spore puff at the feet of every poisoned zombie.
            if (PuffballDefinition.ConfettiPrefab != null)
            {
                ZombieClipEffect.SpawnHit(zombie, PuffballDefinition.ConfettiPrefab, EffectSeconds, "animation");
            }
        }

        SpawnBurstEffects();
    }

    // The ripped cloud over the three columns (PvZ2 PUFFBALL_EXPLOSION), placed from her art anchor like every other ripped effect.
    // Cosmetic, only if the bundle has it.
    private void SpawnBurstEffects()
    {
        if (PuffballDefinition.ExplosionPrefab == null)
        {
            return;
        }

        int sortingOrder = EffectSorting.For(Plant.mRow, RenderLayer.Top, 0);
        PlantEffectSpawner.SpawnAtPlant(PuffballDefinition.ExplosionPrefab, Plant, ExplosionDx, ExplosionDyDown, sortingOrder, EffectSeconds);
    }

    public override void Reset()
    {
        base.Reset();

        elapsed = 0f;
        startedAt = -1f;
        started = false;
        burst = false;
    }

    #endregion
}

// One or more poison stacks on a zombie: 50 damage a second per stack (PvZ2 DecayPoisonDPS 50), as 5 per stack every 10 game ticks, straight
// to the body health (past helmets and shields). Never expires; ends with the zombie (ZombieEffects ends it as soon as the zombie is dying).
internal sealed class PoisonEffect : ZombieEffect
{
    private const int TickInterval = 10;
    private const int DamagePerStackPerInterval = 5;

    public int Stacks = 1;
    private int ticks;

    public override string Kind => "poison";

    // A new Puffball adds a stack to the poison already on the zombie, or starts it.
    public static void Add(Zombie zombie)
    {
        if (ZombieEffects.TryGet<PoisonEffect>(zombie, out var existing))
        {
            existing.Stacks++;
            return;
        }

        ZombieEffects.Attach(zombie, new PoisonEffect());
    }

    public override void OnTick(Zombie zombie)
    {
        if (++ticks < TickInterval)
        {
            return;
        }

        ticks = 0;
        zombie.TakeBodyDamage(Stacks * DamagePerStackPerInterval, DamageFlags.DoesntCauseFlash);
    }
}
