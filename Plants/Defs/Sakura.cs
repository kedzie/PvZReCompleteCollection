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

// Sakura - PvZ2 plant (13.0.1), checked against https://plantsvszombies.wiki.gg/wiki/Sakura and the ripped PAM (SAKURA, SAKURA_PROJECTILE,
// SAKURA_FX). The PLANTPROPERTIES data has no entry for her, so the numbers are the wiki's.
//
// Wiki vs code:
//  * 175 sun, recharge 16 s, 300 toughness, 30 damage, family Spear-mint        -> same.
//  * "releases a leaf to continuously attack a zombie in a 3x3 area, dealing 30 damage every 0.5 seconds and ignoring armor", "Armor Pierce:
//    ignores zombie armor when dealing damage", "Focused Strike: continues attacking a target until it is defeated"
//                                                                              -> DONE: when a zombie is in her 3x3 (the lane either side, 1.5
//    tiles either way of her middle) she plays attack_start into attack_loop and her leaf works on ONE zombie, the nearest to her, until it
//    dies or leaves the 3x3: 30 damage to its BODY (the damage flag that skips helmets, cones, buckets and screens) every 0.5 s. Then she picks
//    the next zombie of the 3x3, or ends the attack (attack_end) and rests.
//  * "Sakura can also sway with Blover, Hurrikale, or Draftodil, releasing three piercing ranged leafs" -> the wind is not ported.
//
// Not ported: the wind attack, Plant Food (razor petals fall on the whole lawn, 250 damage), the Spear-mint boost (+10 damage), level-ups,
// Mastery.
//
// Plant Food (planting it on itself): wiki: petals into the sky that fall on several zombies (no number given). Built:
// up to 5 random zombies, 600 each (both guessed), with its leaf and slash art.
[RegisterTypeInIl2Cpp]
public class SakuraDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The leaf and its slash on the zombie.
    public static GameObject LeafPrefab;
    public static GameObject SlashPrefab;

    public SakuraDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update (focus, pulses), not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Sakura", false);
        SetDescription("Sakura does not rush. Each petal is deliberate, each strike precise. Armor that stops others is little more than decoration to her blades.", false);
        SetTooltip("Slices one zombie in her 3x3 at a time for 30 damage every half second, ignoring its armor.", false);

        // Wiki: 175 sun, recharge 16 s -> m_refreshTime 1600 (~100 ticks/sec).
        m_seedCost = 175;
        m_versusCost = 175;
        m_health = 300;

        m_refreshTime = 1600;
        m_versusBaseRefreshTime = 1600;
        m_versusSuddenDeathRefreshTime = 400;

        m_mintFamily = MintFamily.SpearMint;

        SetSeedPacketImage(CompleteCollectionMod.SakuraBundleId, "assets/plantrip/sakura/spr_seedpacket_sakura.png");
        SetPreviewImage(CompleteCollectionMod.SakuraBundleId, "assets/plantrip/sakura/spr_seedpacket_sakura.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Sakura_Default",
            AssetBundleId = CompleteCollectionMod.SakuraBundleId,
            SkinPrefabId = "assets/plantrip/sakura/models/default/plant/sakura.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.SakuraBundleId,
                "assets/plantrip/sakura/models/default/projectile/projectile.prefab",
                prefab => LeafPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.SakuraBundleId,
                "assets/plantrip/sakura/models/default/projectile_hit/projectile_hit.prefab",
                prefab => SlashPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Sakura: effect prefabs not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<SakuraBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loops), attack_start (20 frames = 67 ticks, exits into attack_loop), attack_loop (30 frames, loops while
// she attacks: the controller ends it), attack_end (30 frames, exits into idle). The pulses are timed by the controller (the PAM's use_action
// marks the start of the attack only).
[RegisterTypeInIl2Cpp]
public class SakuraBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: 30 damage every 0.5 s (~100 ticks/sec).
    private const int PulseTicks = 50;
    private const int Damage = 30;

    // Her 3x3: the lane either side, 1.5 tiles either way of her middle.
    private const float ReachX = 120f;
    private const int ReachRows = 1;

    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 40f;
    private const int CheckInterval = 5;
    private const int PoseCheckInterval = 50;

    // attack_start 20 frames = 67 ticks; attack_end 30 frames = 100 ticks.
    private const int StartClipTicks = 70;
    private const int EndClipTicks = 105;

    // Without a target for this long (ticks) she ends the attack.
    private const int GiveUpTicks = 30;

    private enum Phase
    {
        Idle,
        Attacking,
        Ending,
    }

    private Phase phase = Phase.Idle;
    private int phaseTicks;
    private int pulseTicks;
    private int noTargetTicks;
    private int targetId = -1;
    private int tick;
    private bool skinApplied;

    #endregion

    #region Constructors

    public SakuraBehaviorController(IntPtr pointer) : base(pointer)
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
                if (tick % CheckInterval == 0 && PickTarget() != null)
                {
                    phase = Phase.Attacking;
                    phaseTicks = 0;
                    pulseTicks = 0;
                    noTargetTicks = 0;
                    PlayAnimation("attack_start");
                }

                break;

            case Phase.Attacking:
                // The pulses start once the leaf is out (attack_start has played).
                if (phaseTicks < StartClipTicks)
                {
                    break;
                }

                if (phaseTicks % PoseCheckInterval == 0 && !IsCustomAnimationActive("attack_loop"))
                {
                    // The loop the code holds can be knocked off by the game's own idle calls: put it back.
                    PlayAnimation("attack_loop");
                }

                if (++pulseTicks < PulseTicks)
                {
                    break;
                }

                pulseTicks = 0;
                var target = PickTarget();
                if (target == null)
                {
                    noTargetTicks += PulseTicks;
                    if (noTargetTicks >= GiveUpTicks)
                    {
                        phase = Phase.Ending;
                        phaseTicks = 0;
                        PlayAnimation("attack_end");
                    }

                    break;
                }

                noTargetTicks = 0;
                Slash(target);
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

    // The zombie she is working on while it lives and stays in the 3x3 (Focused Strike), else the nearest zombie of the 3x3.
    private Zombie PickTarget()
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX - ReachX;
        float right = centerX + ReachX;

        Zombie best = null;
        float bestDistance = float.MaxValue;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || Math.Abs(entry.Row - Plant.mRow) > ReachRows
                || entry.Left >= right
                || entry.Right <= left
                || entry.Zombie.mPosX > Board.GridToPixelX(LastColumnIndex, entry.Row) + 80f + RightEdgeSlack)
            {
                continue;
            }

            // The zombie already being sliced stays the target.
            if (targetId >= 0 && Board.ZombieGetID(entry.Zombie) == targetId)
            {
                return entry.Zombie;
            }

            float distance = Math.Abs((entry.Left + entry.Right) / 2f - centerX) + Math.Abs(entry.Row - Plant.mRow) * 40f;
            if (distance < bestDistance)
            {
                best = entry.Zombie;
                bestDistance = distance;
            }
        }

        if (best != null)
        {
            targetId = Board.ZombieGetID(best);
        }

        return best;
    }

    private void Slash(Zombie target)
    {
        // Armor pierce: only the body takes it.
        target.TakeDamage(Damage, DamageFlags.BypassesShield | DamageFlags.DoesntCauseFlash);

        if (target.mController == null || target.IsDeadOrDying())
        {
            return;
        }

        if (SakuraDefinition.LeafPrefab != null)
        {
            ZombieClipEffect.Spawn(target, SakuraDefinition.LeafPrefab, "animation", 0.5f, null, 1f, null, ZombieClipEffect.TorsoHeight);
        }

        if (SakuraDefinition.SlashPrefab != null)
        {
            ZombieClipEffect.SpawnHit(target, SakuraDefinition.SlashPrefab, 0.5f);
        }
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Idle;
        phaseTicks = 0;
        pulseTicks = 0;
        noTargetTicks = 0;
        targetId = -1;
        tick = 0;
        skinApplied = false;
    }

    #endregion
}
