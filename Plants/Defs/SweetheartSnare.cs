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

// Sweetheart Snare - PvZ2 plant (12.0.1), checked against https://plantsvszombies.wiki.gg/wiki/Sweetheart_Snare and PLANTPROPERTIES.json
// (SweetheartSnareDefault) + the ripped PAM (SWEETHEARTSNARE, SWEETHEARTSNARE_BACK).
//
// Wiki vs code:
//  * 175 sun, recharge 15 s, family Spear-mint                                  -> same (the data's Cost 100 / PacketCooldown 10 is an older pass).
//    300 HP (data Hitpoints 300).
//  * "able to damage and slow zombies walking over her, and can receive stacking bonuses for each additional copy present on the lawn. Her slow
//    effect is stackable with other types of slowing effects, such as the chill from any ice-based plant" - data: Damage 15 every
//    TimeBetweenDamagePulses 1 s, trigger rect {-32, -40, 64, 60} (a 64 px wide patch around her middle), DamageMultiplier 0.25 per other copy
//    (capped at a multiplier of 2), InitialSlow 0.5, SlowMultiplier 0.1 per other copy (capped at 0.9)
//                                                                              -> PARTLY: every second each zombie standing on her takes 15 x
//    (1 + 0.25 per other Snare on the lawn, at most x2); the slow is the game's own chill (half speed) refreshed for 1.5 s while the zombie
//    is on her, which stacks with the real chill by being the same effect. The extra slow per further copy (0.1 each) is NOT ported (the game's
//    chill is a fixed half speed); the zombie shows the chill tint while it is slowed - PvZ2's snare has none.
//  * "cannot be eaten by zombies - they just walk through her", "cannot be crushed by crashing zombies", "not pulled by Fisherman Zombie"
//                                                                              -> nothing targets her (CanBeTargetedBy false) and nothing
//    flattens her (CanBeSquished false). The Zombot-type exceptions (ice blocks, speakers) have no counterpart in Replanted.
//
// Not ported: Plant Food (thorns forwards and backwards, which also set off the other Snares), the Spear-mint boost, level-ups, Mastery.
//
// Plant Food (planting it on itself): wiki: every Sweetheart Snare throws thorns forwards and backwards. Built: each
// snare's lane takes 3 x 100 (guess); only the fed one plays the clip. A thorn flies each way from every snare with
// each volley (to be seen only; the damage lands with the volley).
[RegisterTypeInIl2Cpp]
public class SweetheartSnareDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // Her back layer (SWEETHEARTSNARE_BACK): the part of the vines drawn behind the plant, played in step with her clips.
    public static GameObject BackPrefab;

    public SweetheartSnareDefinition(IntPtr pointer) : base(pointer)
    {
        // Pulses from her own update, no launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Sweetheart Snare", false);
        SetDescription("Sweetheart Snare slows and pricks the zombies that step through her, and zombies can neither eat nor flatten her. Plant a few and she pricks harder.", false);
        SetTooltip("Zombies that walk over her are slowed and hurt. More Snares on the lawn hurt more.", false);

        // Wiki: 175 sun, recharge 15 s -> m_refreshTime 1500 (~100 ticks/sec, same mapping as every other port).
        m_seedCost = 175;
        m_versusCost = 175;
        m_health = 300;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        m_mintFamily = MintFamily.SpearMint;

        SetSeedPacketImage(CompleteCollectionMod.SweetheartSnareBundleId, "assets/plantrip/sweetheartsnare/spr_seedpacket_sweetheartsnare.png");
        SetPreviewImage(CompleteCollectionMod.SweetheartSnareBundleId, "assets/plantrip/sweetheartsnare/spr_seedpacket_sweetheartsnare.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "SweetheartSnare_Default",
            AssetBundleId = CompleteCollectionMod.SweetheartSnareBundleId,
            SkinPrefabId = "assets/plantrip/sweetheartsnare/models/default/plant/sweetheartsnare.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.SweetheartSnareBundleId,
                "assets/plantrip/sweetheartsnare/models/default/effects/back/back.prefab",
                prefab => BackPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Sweetheart Snare: back layer not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<SweetheartSnareBehaviorController>();
    }
}

// Clips (30 fps): idle (default, loops), attack (70 frames, the snare closing on a zombie; exits into idle). The pulses are timed by the
// controller, not by events.
[RegisterTypeInIl2Cpp]
public class SweetheartSnareBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2: Damage 15 every 1 s (~100 ticks/sec), x(1 + 0.25 per other copy) capped at x2.
    private const int PulseTicks = 100;
    private const int PulseDamage = 15;
    private const float DamagePerCopy = 0.25f;
    private const float DamageCap = 2f;

    // The data's trigger rect: 64 px wide around her middle.
    private const float HalfWidth = 32f;

    // The game's chill is refreshed this long (ticks) while a zombie is on her.
    private const int SlowTicks = 150;

    // attack is 70 frames = 233 ticks.
    private const int AttackClipTicks = 235;

    private const int CheckInterval = 10;

    private int tick;
    private int pulseTicks;
    private int clipTicks;
    private bool skinApplied;
    private GameObject backObject;

    // Back layer offset from the plant's art anchor, in art pixels (dx right, dy DOWN): back anchor (996.5, 1031) - plant anchor (1010, 1080).
    private const float BackDx = -13.5f;
    private const float BackDyDown = -49f;

    #endregion

    #region Constructors

    public SweetheartSnareBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // "They just walk through her": nothing eats her, nothing flattens her.
    public override bool CanBeTargetedBy(ZombieAttackType attackType)
    {
        return false;
    }

    public override bool CanBeSquished()
    {
        return false;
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
            SpawnBack();
        }

        tick++;
        if (clipTicks > 0 && --clipTicks == 0)
        {
            PlayBack("idle");
        }

        if (tick % CheckInterval != 0)
        {
            return;
        }

        pulseTicks += CheckInterval;
        bool pulse = pulseTicks >= PulseTicks;
        if (pulse)
        {
            pulseTicks = 0;
        }

        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX - HalfWidth;
        float right = centerX + HalfWidth;
        int row = Plant.mRow;
        int damage = pulse ? (int)Math.Round(PulseDamage * Math.Min(DamageCap, 1f + DamagePerCopy * CountOtherSnares())) : 0;
        bool any = false;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row || entry.Left >= right || entry.Right <= left)
            {
                continue;
            }

            var zombie = entry.Zombie;
            if (zombie.mZombieType == ZombieType.Boss)
            {
                continue;
            }

            any = true;

            // The game's chill (half speed), refreshed while the zombie stands on her; never shortening a longer real chill.
            if (zombie.mChilledCounter < SlowTicks)
            {
                zombie.ApplyChill(false);
                zombie.mChilledCounter = SlowTicks;
            }

            if (pulse && !zombie.IsDeadOrDying())
            {
                zombie.TakeDamage(damage, DamageFlags.DoesntCauseFlash | DamageFlags.HitsShieldAndBody);
            }
        }

        if (any && clipTicks <= 0)
        {
            clipTicks = AttackClipTicks;
            PlayAnimation("attack");
            PlayBack("attack");
        }
    }

    // The back layer sits under the plant (a child of her object, drawn just behind her pieces) and plays the same clips.
    private void SpawnBack()
    {
        var plantObject = Plant?.mController?.gameObject;
        if (SweetheartSnareDefinition.BackPrefab == null || plantObject == null)
        {
            return;
        }

        // Where PvZ2 puts it: the back PAM's origin is the plant PAM's origin, so it sits at (back anchor - plant anchor) from the plant's art
        // anchor (both fixed per clip set, from the two manifest.json files: plant (1010, 1080), back (996.5, 1031) -> 13.5 px left, 49 px UP).
        // It is a child of the skin's "anim" (the art anchor, local units = art pixels), so it follows the plant and cannot drift off it.
        var anim = PlantEffectSpawner.FindAnim(Plant);
        if (anim != null)
        {
            backObject = UnityEngine.Object.Instantiate(SweetheartSnareDefinition.BackPrefab, anim, false);
            backObject.transform.localPosition = new Vector3(BackDx, -BackDyDown, 0f);
            backObject.transform.localScale = Vector3.one;
        }
        else
        {
            backObject = UnityEngine.Object.Instantiate(SweetheartSnareDefinition.BackPrefab, plantObject.transform, false);
            backObject.transform.localPosition = Vector3.zero;
        }

        backObject.SetActive(true);

        var plantRenderers = plantObject.GetComponentsInChildren<Renderer>(true);
        int plantLowest = int.MaxValue;
        foreach (var renderer in plantRenderers)
        {
            if (!renderer.transform.IsChildOf(backObject.transform))
            {
                plantLowest = Math.Min(plantLowest, renderer.sortingOrder);
            }
        }

        var backRenderers = backObject.GetComponentsInChildren<Renderer>(true);
        int backLowest = int.MaxValue;
        foreach (var renderer in backRenderers)
        {
            backLowest = Math.Min(backLowest, renderer.sortingOrder);
        }

        // Directly behind the plant's own pieces, keeping the back layer's order within itself.
        int shift = plantLowest == int.MaxValue ? 0 : plantLowest - 1 - (backLowest + backRenderers.Length);
        foreach (var renderer in backRenderers)
        {
            renderer.sortingOrder += shift;
        }

        PlayBack("idle");
    }

    private void PlayBack(string clip)
    {
        if (backObject != null)
        {
            UnityUtil.PlayAnimatorState(backObject, clip);
        }
    }

    private int CountOtherSnares()
    {
        int count = 0;
        if (Board?.m_plants?.m_list == null)
        {
            return 0;
        }

        foreach (var item in Board.m_plants.m_list)
        {
            var plant = item.mItem;
            if (plant != null && !plant.mDead && plant.mSeedType == SweetheartSnareDefinition.PlantSeedType && plant.Pointer != Plant.Pointer)
            {
                count++;
            }
        }

        return count;
    }

    public override void Reset()
    {
        base.Reset();

        tick = 0;
        pulseTicks = 0;
        clipTicks = 0;
        skinApplied = false;
        if (backObject != null)
        {
            UnityEngine.Object.Destroy(backObject);
            backObject = null;
        }
    }

    #endregion
}
