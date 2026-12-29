using Il2CppInterop.Runtime;
using Il2CppReloaded;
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

// Ghost Pepper - PvZ2 Lawn of Doom plant, checked against https://plantsvszombies.wiki.gg/wiki/Ghost_Pepper and PLANTPROPERTIES.json
// (GhostPepperDefault) + the ripped PAM (GHOSTPEPPER).
//
// Wiki vs code:
//  * Cost / recharge / toughness: the wiki page lists none; the data says Cost 75, PacketCooldown 15, Hitpoints 300 (StartingCooldown 10 is
//    not ported)                                                            -> Cost 75, PacketCooldown 15, Hitpoints 300 (the data's).
//  * "She haunts zombies around her. Her timer starts when she haunts her first zombie."  -> DONE: while no zombie is near she idles; when
//    one is in her reach (the data's trigger rect: x -75 .. +150 around her middle, her own lane only: "frontback", the wiki's "4x1 area
//    around her") she plays attack_start (the use_action at +12 is the moment the haunt takes hold), then attack_loop, and the timer starts.
//  * "30 damage every 0.5 seconds to each zombie in a 4x1 area around her"     -> DONE: every 0.5 s (50 game ticks) every living zombie in that
//    area takes 30 (the data's first action says 30 per 1.85 - 2 s, its "RateOfDamagePulsing 0.5" and the wiki say 0.5 s: the wiki wins).
//    When the area is empty she plays attack_end and waits (the timer keeps running); the next zombie starts the haunt again.
//  * "10 seconds after her first haunt, she explodes for 450 damage to all enemies in a 3x3 area" (data: Lifetime 10,
//    DeathExplosionDamage 450, DeathExplosionRadius 2.0736 = 1.44 tiles) -> DONE: after 10 s (1000 ticks) she plays Fade_out and on its
//    death_explosion marker (+32) every zombie in a 3x3 area (+-1 lane, 1.5 tiles to each side of her middle) takes 450; an OwnerDie event
//    on the clip's end removes her. Her face gets more worried as the timer runs: the PAM's idle / idle_fade1 / idle_fade2 (and attack_start /
//    attack_end the same) - PvZ2 does not say when; GUESS: fade1 after 5 s, fade2 after 8 s.
//  * "She is immune to most zombie attacks, including transformations that make plants passive. She levitates" -> DONE as far as this game
//    has the attacks: zombies cannot target her (CanBeTargetedBy false: nothing eats her, vaulters and ladders pass, a Zomboni drives over)
//    and a smash / crush cannot flatten her (CanBeSquished false). Planting her on water without a Lily Pad is not ported (the planting rules
//    are not something a plant definition can change here).
//  * "In the Chinese version she can damage Nether Zombies", "can be planted in Sky City's open air / on Memory Lane's Modern Roof" -> not in
//    Replanted.
//
// Not ported: Plant Food (haunts the whole 4x3 area and resets her timer), the Pepper-mint boost (+60 per pulse, +200 per Plant Food tick),
// level-ups, Mastery, the data's ghost OVERLAY effect (GHOSTPEPPER_OVERLAY). The swirling ghosts of GHOSTPEPPER_ATTACK_GHOSTS ARE drawn over each
// zombie her pulse hits (ZombieClipEffect.SpawnHit on every pulse; size/position are untested). The idle2 fidgets, the Plant Food and tube clips are not imported.
//
// Plant Food (planting it on itself): wiki: haunts 4x3, 1120 over 3.5 s, and resets its time on the lawn. Built as
// said.
[RegisterTypeInIl2Cpp]
public class GhostPepperDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The swirling ghosts drawn over a haunted zombie (PvZ2 GHOSTPEPPER_ATTACK_GHOSTS, ripped into the plant's bundle as an animated prefab).
    // Loaded once here, instantiated on the zombie by GhostPepperBehaviorController on every pulse; null when the bundle has no such prefab.
    public static GameObject GhostsPrefab;

    public GhostPepperDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (haunt area, 10 s fuse, death blast).
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Ghost Pepper", false);
        SetDescription("Ghost Pepper floats where she is planted and haunts every zombie close to her, in front and behind. Ten seconds after her first haunt she bursts in a blinding blast.", false);
        SetTooltip("Haunts nearby zombies in her lane for 30 damage every half second. Explodes for 450 damage in 3x3, 10 seconds after her first haunt.", false);

        // PvZ2 GhostPepperDefault: Cost 75, Hitpoints 300, PacketCooldown 15 -> m_refreshTime 1500 (~100 ticks/sec).
        m_seedCost = 75;
        m_versusCost = 75;
        m_health = 300;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        // PvZ2 family: Pepper-mint.
        m_mintFamily = MintFamily.PepperMint;

        SetSeedPacketImage(CompleteCollectionMod.GhostPepperBundleId, "assets/plantrip/ghostpepper/spr_seedpacket_ghostpepper.png");
        SetPreviewImage(CompleteCollectionMod.GhostPepperBundleId, "assets/plantrip/ghostpepper/spr_seedpacket_ghostpepper.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "GhostPepper_Default",
            AssetBundleId = CompleteCollectionMod.GhostPepperBundleId,
            SkinPrefabId = "assets/plantrip/ghostpepper/models/default/plant/ghostpepper.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The haunting / fade-out sounds are PlaySound Animation Events baked into the clips from the PAM.

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(CompleteCollectionMod.GhostPepperBundleId,
                "assets/plantrip/ghostpepper/models/default/effects/ghosts/ghosts.prefab", prefab => GhostsPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[GhostPepper] ghosts effect not loaded, the haunt plays without it: {e.Message}");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GhostPepperBehaviorController>();
    }
}

// Clips (30 fps): idle / idle_fade1 / idle_fade2 (loop; the default is "idle", which code never plays), attack_start (24 frames, use_action at
// +12 = the haunt takes hold; exits into attack_loop), attack_loop (30 frames, loops: the haunt, the controller ends it), attack_end (33
// frames, exits into the idle of its fade level) - each of the three also as _fade1 / _fade2 - and Fade_out (59 frames: the burst, a
// death_explosion marker at +32 baked as an ExecuteAttack event, an OwnerDie event near its end).
[RegisterTypeInIl2Cpp]
public class GhostPepperBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2 GhostPepperDefault: Lifetime 10 s after the first haunt (~100 ticks a second); the faces are a GUESS (see the header).
    private const int LifetimeTicks = 1000;
    private const int Fade1Ticks = 500;
    private const int Fade2Ticks = 800;

    // Wiki: 30 damage every 0.5 s; the data's trigger rect {mX -75, mWidth 225} around the plant's middle, in her own lane.
    private const int PulseTicks = 50;
    private const int PulseDamage = 30;
    private const float ReachBehind = 75f;
    private const float ReachAhead = 150f;

    // Wiki / data: 450 damage in a 3x3 area (radius 2.0736 = 1.44 tiles: one lane either side, a tile and a half each way).
    private const int BlastDamage = 450;
    private const float BlastReach = 120f;
    private const int BlastLanes = 1;

    private const int CheckInterval = 5;

    // attack_start is 24 frames = 80 ticks; its marker (+12) is 40 ticks in. attack_end is 33 frames = 110 ticks.
    private const int StartClipTicks = 80;
    private const int StartMarkerFailsafeTicks = 45;
    private const int EndClipTicks = 110;

    // Fade_out is 59 frames = 197 ticks; the failsafes only matter if its events never arrive.
    private const int BlastFailsafeTicks = 150;
    private const int LeaveFailsafeTicks = 330;

    private const int PoseCheckInterval = 50;

    // The ghosts clip is 26 frames at 30 fps.
    private const float GhostsSeconds = 0.9f;

    private enum Phase
    {
        Idle,
        Starting,
        Haunting,
        Ending,
        Dying,
    }

    private Phase phase = Phase.Idle;
    private int phaseTicks;
    private int tick;
    private int lifeTicks = -1;
    private int pulseTicks;
    private int fadeLevel;
    private bool blasted;
    private bool skinApplied;

    #endregion

    #region Constructors

    public GhostPepperBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // "Immune to most zombie attacks": nothing targets her, nothing flattens her.
    public override bool CanBeTargetedBy(ZombieAttackType attackType)
    {
        return false;
    }

    public override bool CanBeSquished()
    {
        return false;
    }

    // The time on the lawn starts over (Plant Food).
    internal void RefreshLife()
    {
        if (lifeTicks >= 0)
        {
            lifeTicks = 0;
            fadeLevel = 0;
        }
    }

    private static string Suffix(int level)
    {
        return level == 0 ? "" : level == 1 ? "_fade1" : "_fade2";
    }

    private string Clip(string baseName)
    {
        return baseName + Suffix(fadeLevel);
    }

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

        // The fuse runs from the first haunt, whatever she is doing.
        if (lifeTicks >= 0 && phase != Phase.Dying)
        {
            lifeTicks++;
            if (lifeTicks >= LifetimeTicks)
            {
                StartDying();
                return;
            }

            int level = lifeTicks >= Fade2Ticks ? 2 : lifeTicks >= Fade1Ticks ? 1 : 0;
            if (level != fadeLevel)
            {
                fadeLevel = level;
                if (phase == Phase.Idle)
                {
                    // The worried idle of the new level (the fresh "idle" is the Animator's default and is never played from code).
                    PlayAnimation(Clip("idle"));
                }
            }
        }

        switch (phase)
        {
            case Phase.Idle:
                if (tick % CheckInterval == 0 && AnyZombieInReach())
                {
                    phase = Phase.Starting;
                    phaseTicks = 0;
                    pulseTicks = 0;
                    if (lifeTicks < 0)
                    {
                        lifeTicks = 0;
                    }

                    PlayAnimation(Clip("attack_start"));
                }

                break;

            case Phase.Starting:
                // The haunt takes hold on the clip's use_action marker (OnAnimationAttackEvent); the clip then exits into attack_loop.
                if (phaseTicks >= StartMarkerFailsafeTicks)
                {
                    BeginHaunting();
                }

                break;

            case Phase.Haunting:
                pulseTicks++;
                if (pulseTicks >= PulseTicks)
                {
                    pulseTicks = 0;
                    if (!Pulse())
                    {
                        phase = Phase.Ending;
                        phaseTicks = 0;
                        PlayAnimation(Clip("attack_end"));
                    }
                }
                else if (phaseTicks > StartClipTicks && tick % PoseCheckInterval < 1 && !IsCustomAnimationActive("attack_loop"))
                {
                    // The Animator can be knocked off the haunting loop (the game's own idle calls): put it back.
                    PlayAnimation("attack_loop");
                }

                break;

            case Phase.Ending:
                if (phaseTicks >= EndClipTicks)
                {
                    phase = Phase.Idle;
                    phaseTicks = 0;
                }

                break;

            case Phase.Dying:
                if (!blasted && phaseTicks >= BlastFailsafeTicks)
                {
                    Blast();
                }

                if (phaseTicks >= LeaveFailsafeTicks)
                {
                    phaseTicks = int.MinValue;
                    Plant.Die();
                }

                break;
        }
    }

    // ExecuteAttack event: the use_action of attack_start (the haunt takes hold) or the death_explosion marker of Fade_out (the blast).
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (phase == Phase.Starting)
        {
            BeginHaunting();
        }
        else if (phase == Phase.Dying)
        {
            Blast();
        }
    }

    private void BeginHaunting()
    {
        phase = Phase.Haunting;
        phaseTicks = 0;

        // The first pulse lands at once, the rest every half second.
        pulseTicks = PulseTicks - 1;
    }

    private void StartDying()
    {
        phase = Phase.Dying;
        phaseTicks = 0;
        PlayAnimation("Fade_out");
    }

    private bool AnyZombieInReach()
    {
        return ZombiesInReach(null);
    }

    // The living zombies of her lane whose body overlaps her haunt area; true when there was at least one (they all take 30 if 'hit').
    private bool Pulse()
    {
        return ZombiesInReach(PulseDamage);
    }

    private bool ZombiesInReach(int? damage)
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX - ReachBehind;
        float right = centerX + ReachAhead;
        int row = Plant.mRow;
        bool any = false;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row || entry.Left >= right || entry.Right <= left)
            {
                continue;
            }

            any = true;
            if (damage.HasValue && !entry.Zombie.IsDeadOrDying())
            {
                entry.Zombie.TakeDamage(damage.Value, DamageFlags.HitsShieldAndBody);
                if (GhostPepperDefinition.GhostsPrefab != null)
                {
                    ZombieClipEffect.SpawnHitOnce(entry.Zombie, GhostPepperDefinition.GhostsPrefab, GhostsSeconds, "animation");
                }
            }
        }

        return any;
    }

    private void Blast()
    {
        if (blasted)
        {
            return;
        }

        blasted = true;

        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        int row = Plant.mRow;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || Math.Abs(entry.Row - row) > BlastLanes)
            {
                continue;
            }

            float zombieCenter = (entry.Left + entry.Right) / 2f;
            if (Math.Abs(zombieCenter - centerX) <= BlastReach && !entry.Zombie.IsDeadOrDying())
            {
                entry.Zombie.TakeDamage(BlastDamage, DamageFlags.HitsShieldAndBody);
            }
        }
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Idle;
        phaseTicks = 0;
        tick = 0;
        lifeTicks = -1;
        pulseTicks = 0;
        fadeLevel = 0;
        blasted = false;
        skinApplied = false;
    }

    #endregion
}
