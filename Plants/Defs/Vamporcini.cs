using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Vamporcini - PvZ2 plant (10.0.1), checked against https://plantsvszombies.wiki.gg/wiki/Vamporcini and PLANTPROPERTIES.json
// (VamporciniDefault) + the ripped PAM (VAMPORCINI).
//
// Wiki vs code:
//  * 100 sun, recharge 20 s, family Ail-mint; data Hitpoints 2700, MaxHealthCap 4000 ("the same amount of health as Wall-nut")
//                                                                              -> same (Cost 100, PacketCooldown 20, 2700 HP, cap 4000).
//  * "absorb HP from surrounding zombies in a 3x3 area for 6 seconds and add it to its own health", "Time Between Health Drain 2 seconds",
//    data DamageRate 20 / GainHealthTick 2 / GainHealthDuration 6 / GainHealthTargetRect {-120, -110, 200, 200}
//                                                                              -> DONE: an AttackDelay of 1 s after the first zombie enters her
//    3x3, then 6 s of draining: every 2 s each zombie in her area (her lane and the two next to it, 120 px behind to 80 px ahead of her
//    middle) loses 20 HP and she gains what was taken, never above 4000 (the cap also raises her maximum, so she shows as healed).
//    The wiki's strategy text confirms the rate: "5 HP per zombie per second" with the Plant Food (DamageRate 10), i.e. 20 per 2 s.
//  * "After absorbing health, Vamporcini will momentarily sleep, acting as a barrier and waking up after a certain amount of time" -> DONE:
//    attack_end -> full_sleep -> sleep_end (about 4 s, the clips run on their own Animator exits), during which she drains nothing.
//  * Boss and scenery zombies are not drained (data DrainExcludelist); zombies she cannot hurt anyway (mind controlled) are left alone.
//
// Not ported: Plant Food (a permanent, cooldown-free drain), the Ail-mint boost, level-ups, Mastery, the Chinese version's bat swarm.
//
// Plant Food (planting it on itself): wiki: keeps attacking for good with no rest (Chinese version: armour). Built as
// said, plus full health when fed.
[RegisterTypeInIl2Cpp]
public class VamporciniDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public VamporciniDefinition(IntPtr pointer) : base(pointer)
    {
        // A wall that drains: no launch counter, the controller runs everything from its own update.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Vamporcini", false);
        SetDescription("Vamporcini is a wall with a thirst. Zombies near it are drained for a few seconds and their health becomes its own, up to the toughness of a Wall-nut.", false);
        SetTooltip("A tough wall that drains health from the zombies around it, then naps.", false);

        // PvZ2 VamporciniDefault: Cost 100, Hitpoints 2700, PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec).
        m_seedCost = 100;
        m_versusCost = 100;
        m_health = 2700;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        m_mintFamily = MintFamily.AilMint;

        SetSeedPacketImage(CompleteCollectionMod.VamporciniBundleId, "assets/plantrip/vamporcini/spr_seedpacket_vamporcini.png");
        SetPreviewImage(CompleteCollectionMod.VamporciniBundleId, "assets/plantrip/vamporcini/spr_seedpacket_vamporcini.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Vamporcini_Default",
            AssetBundleId = CompleteCollectionMod.VamporciniBundleId,
            SkinPrefabId = "assets/plantrip/vamporcini/models/default/plant/vamporcini.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<VamporciniBehaviorController>();
    }
}

// Clips (30 fps): idle (default, loops), attack_start (30 frames, exits into attack_loop), attack_loop (30 frames, loops while the drain lasts;
// the controller ends it), attack_end (54 frames, exits into full_sleep), full_sleep (39 frames, exits into sleep_end), sleep_end (29 frames, exits
// into idle). The drain's pulses are timed by the controller, not by events (the PAM has no use_action).
[RegisterTypeInIl2Cpp]
public class VamporciniBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2: AttackDelay 1 s, drain for 6 s, a pulse every 2 s of 20 HP per zombie, health cap 4000 (~100 ticks/sec).
    private const int DelayTicks = 100;
    private const int DrainTicks = 600;
    private const int PulseTicks = 200;
    private const int PulseDamage = 20;
    private const int HealthCap = 4000;

    // The data's GainHealthTargetRect {-120, -110, 200, 200}: 120 px behind to 80 px ahead of the plant's middle, a lane either side.
    private const float ReachBehind = 120f;
    private const float ReachAhead = 80f;
    private const int ReachLanes = 1;

    private const int CheckInterval = 5;

    // attack_start 30 frames = 100 ticks; attack_end 54 frames + full_sleep 39 + sleep_end 29 = 122 frames = ~407 ticks, all on Animator exits.
    private const int StartClipTicks = 100;
    private const int RestTicks = 410;

    private const int PoseCheckInterval = 50;

    private enum Phase
    {
        Idle,
        Waiting,
        Draining,
        Resting,
    }

    private Phase phase = Phase.Idle;
    private int phaseTicks;
    private int tick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public VamporciniBehaviorController(IntPtr pointer) : base(pointer)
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
                if (tick % CheckInterval == 0 && Drain(false) > 0)
                {
                    phase = Phase.Waiting;
                    phaseTicks = 0;
                }

                break;

            case Phase.Waiting:
                // PvZ2 AttackDelay: a second after the first zombie came near.
                if (phaseTicks >= DelayTicks)
                {
                    phase = Phase.Draining;
                    phaseTicks = 0;
                    PlayAnimation("attack_start");
                }

                break;

            case Phase.Draining:
                if (phaseTicks % PulseTicks == 0 && phaseTicks > 0)
                {
                    Drain(true);
                }

                if (phaseTicks >= DrainTicks && Plant.mTargetX != PlantFoods.SpecialPlantFoods.FedMarker)
                {
                    phase = Phase.Resting;
                    phaseTicks = 0;
                    PlayAnimation("attack_end");
                }
                else if (phaseTicks > StartClipTicks && tick % PoseCheckInterval < 1 && !IsCustomAnimationActive("attack_loop"))
                {
                    // The Animator can be knocked off the draining loop (the game's own idle calls): put it back.
                    PlayAnimation("attack_loop");
                }

                break;

            case Phase.Resting:
                if (phaseTicks >= RestTicks)
                {
                    phase = Phase.Idle;
                    phaseTicks = 0;
                }

                break;
        }
    }

    // Counts the zombies in her 3x3 and, when 'apply', takes 20 HP from each and adds it to her own health (cap 4000). Returns how many were in reach.
    private int Drain(bool apply)
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX - ReachBehind;
        float right = centerX + ReachAhead;
        int row = Plant.mRow;
        int count = 0;
        int gained = 0;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || Math.Abs(entry.Row - row) > ReachLanes
                || entry.Left >= right
                || entry.Right <= left)
            {
                continue;
            }

            var zombie = entry.Zombie;
            if (zombie.mZombieType == ZombieType.Boss)
            {
                continue;
            }

            count++;
            if (apply && !zombie.IsDeadOrDying())
            {
                zombie.TakeDamage(PulseDamage, DamageFlags.HitsShieldAndBody);
                gained += PulseDamage;
            }
        }

        if (gained > 0)
        {
            // Never above the cap; the cap also lifts her maximum so the health shows as healed rather than as over-full.
            int health = Math.Min(HealthCap, Plant.mPlantHealth + gained);
            if (health > Plant.mPlantMaxHealth)
            {
                Plant.mPlantMaxHealth = health;
            }

            Plant.mPlantHealth = health;
        }

        return count;
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Idle;
        phaseTicks = 0;
        tick = 0;
        skinApplied = false;
    }

    #endregion
}
