using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Kiwi Beast - PvZ2 premium plant (Jurassic Marsh), checked against https://plantsvszombies.wiki.gg/wiki/Kiwibeast and PLANTPROPERTIES.json
// (KiwiBeastDefault) + the ripped PAMs (KIWIBEAST, KIWIBEAST_ATTACK_PULSE, KIWIBEAST_TILE_HIT).
//
// Wiki vs code:
//  * 175 sun, recharge 15 s, toughness 2000                                -> same (Cost 175, PacketCooldown 15, Hitpoints 2000). (The wiki's
//    starting recharge of 10 s is not ported.)
//  * "It creates shockwaves by bouncing every two seconds, damaging every zombie around it" (data: Action CooldownTimeMax 2) -> DONE: whenever a
//    zombie is inside her area and two seconds have passed since her last bounce she plays her attack clip (43 - 46 frames at 30 fps)
//    and on its marker (use_action, ~frame 24) every living zombie (not mind-controlled, no gravestones) inside the area takes the stage's
//    damage. She does not bounce while nothing is in reach (PvZ2 does the same: its bounce is the plant's attack).
//  * "As it grows, its damage and shockwave radius increase. The stage areas are 1x1 (small), 3x3 (medium), 5x5 (large), with damage of
//    40, 50 and 70 at level 1" -> DONE: stage 1 = her own tile (her lane, 40 px each side of her middle), stage 2 = 3x3 (one lane above and
//    below, 120 px each side), stage 3 = 5x5 (two lanes, 200 px each side); damage 40 / 50 / 70.
//  * "It absorbs 2000 damage in total. Its appearance changes at 300 and 1000 damage" (the data says 350 and 1000) -> DONE (wiki numbers): the
//    stage is decided by the damage she has taken (2000 - health), and never goes back (healing does not shrink her, PvZ2 neither).
//    She grows with the PAM's own growth clips: growth_stage1 (small -> medium), growth_stage2 (medium -> large) and growth_stage1_2 (small ->
//    large, when one bite takes her over both limits).
//  * "When it advances to a new stage while a zombie is eating it, that zombie is knocked back one tile" -> DONE (the shared ZombiePushBack,
//    one tile, for every eating zombie whose body is over her tile).
//  * "Stiltwalker Zombies cannot knock it back while on stilts", "Mecha-Football / Punk Zombies can move it without damaging it",
//    "Zombie Chickens and Ice Weasels are killed in one hit", Octo / Wizard Zombie, Explorer-type zombies that destroy it before it
//    retaliates -> PvZ2-only zombies, not ported.
//
// Not ported: Plant Food (grows to the last stage at once and three 350 damage shockwaves), the Enforce-mint boost (+175 damage), level-ups,
// Mastery. The idle fidgets (idle_stageN_2 / _3), the Plant Food clip and the tube pose are not imported. The pulse ring is the PAM's
// KIWIBEAST_ATTACK_PULSE (scale 0.4 / 1 / 1.33 by stage, as the data's PopAnimScaleX) drawn over her tile at the marker, and the zombies
// that are hit get the PAM's KIWIBEAST_TILE_HIT clip at their feet. All sounds (the bounce, the impact, the growth cries) are PlaySound events
// baked from the PAM; the data's "PulsePropagationTime 0.5 s" (the damage reaches the far zombies later) is NOT ported: every zombie in the
// area is hit at once on the impact marker.
//
// Plant Food (planting it on itself): wiki: grows to the last stage, then three shockwaves of 350 over 3x3. Built as
// said.
[RegisterTypeInIl2Cpp]
public class KiwiBeastDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The pulse ring and the per-zombie hit burst (PvZ2 KIWIBEAST_ATTACK_PULSE / KIWIBEAST_TILE_HIT), ripped into the plant's own bundle as
    // animated prefabs (one clip each, "animation"). Loaded once here; null when the bundle has none (the plant still works, without them).
    public static GameObject PulsePrefab;
    public static GameObject TileHitPrefab;

    public KiwiBeastDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (area check, stages), like Blockoli.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Kiwi Beast", false);
        SetDescription("Kiwi Beast is a tough little bruiser that stomps the ground and shakes every zombie around him. The more damage he soaks up, the bigger he grows, and the bigger and harder his stomps get.", false);
        SetTooltip("Stomps every zombie around him every 2 seconds. Grows (bigger area, more damage) as he takes damage.", false);

        // PvZ2 KiwiBeastDefault: Cost 175, Hitpoints 2000, PacketCooldown 15. PacketCooldown 15 -> m_refreshTime 1500 (~100 ticks/sec).
        m_seedCost = 175;
        m_versusCost = 175;
        m_health = 2000;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        // PvZ2 family: Enforce-mint.
        m_mintFamily = MintFamily.EnforceMint;

        SetSeedPacketImage(CompleteCollectionMod.KiwiBeastBundleId, "assets/plantrip/kiwibeast/spr_seedpacket_kiwibeast.png");
        SetPreviewImage(CompleteCollectionMod.KiwiBeastBundleId, "assets/plantrip/kiwibeast/spr_seedpacket_kiwibeast.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "KiwiBeast_Default",
            AssetBundleId = CompleteCollectionMod.KiwiBeastBundleId,
            SkinPrefabId = "assets/plantrip/kiwibeast/models/default/plant/kiwibeast.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        LoadEffect("assets/plantrip/kiwibeast/models/default/effects/pulse/pulse.prefab", prefab => PulsePrefab = prefab);
        LoadEffect("assets/plantrip/kiwibeast/models/default/effects/tile_hit/tile_hit.prefab", prefab => TileHitPrefab = prefab);

        PlantSeedType = m_seedType;
    }

    private static void LoadEffect(string path, Action<GameObject> assign)
    {
        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(CompleteCollectionMod.KiwiBeastBundleId, path, assign);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[KiwiBeast] effect prefab not loaded, the stomp plays without it: {e.Message}");
        }
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<KiwiBeastBehaviorController>();
    }
}

// Clips (30 fps): idle_stage1_ / idle_stage2_ / idle_stage3_ (loop; stage 1 is the Animator's default), attack_stageN (the bounce, exits into the
// idle of its stage; use_action baked as an ExecuteAttack event), growth_stage1 (stage 1 -> 2, exits into idle_stage2_), growth_stage2 (2 -> 3) and
// growth_stage1_2 (1 -> 3), the last two exiting into idle_stage3_.
[RegisterTypeInIl2Cpp]
public class KiwiBeastBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: the look (and the stage) changes after 300 and 1000 damage taken (the data says 350 / 1000).
    private const int Stage2Damage = 300;
    private const int Stage3Damage = 1000;

    // Wiki level 1: 40 / 50 / 70 damage; areas 1x1 / 3x3 / 5x5 (board pixels each side of her middle, and lanes above and below).
    private static readonly int[] StageDamage = { 0, 40, 50, 70 };
    private static readonly float[] StageReachX = { 0f, 40f, 120f, 200f };
    private static readonly int[] StageLanes = { 0, 0, 1, 2 };

    // Data PopAnimScaleX / Y of the pulse ring by stage.
    private static readonly float[] PulseScale = { 0f, 0.4f, 1f, 1.33f };

    // A bounce every 2 s (~100 ticks a second), counted from the start of the attack clip. The attack clips are 43 / 44 / 46 frames long
    // (143 / 147 / 153 ticks) and growth_stage1 / 1_2 / 2 are 23 / 19 / 24 frames (77 / 64 / 80 ticks).
    private const int BounceCooldownTicks = 200;
    private static readonly int[] AttackClipTicks = { 0, 143, 147, 153 };
    private const int GrowthStage1Ticks = 77;
    private const int GrowthStage1To3Ticks = 64;
    private const int GrowthStage2Ticks = 80;

    // Knocked-back eaters: one tile (80 px) over 40 ticks.
    private const float KnockbackDistance = 80f;
    private const int KnockbackTicks = 40;

    private const int CheckInterval = 5;
    private const int PoseCheckInterval = 50;

    // The pulse ring's art: its centre is 273 art px above the effect's anchor (its largest frame is 546 px tall, anchored at the bottom);
    // 1 world unit is one art pixel and a board pixel is 2.82 of them (the same numbers Chilly Pepper's lane ice uses). Her controller sits
    // at the top edge of her tile; the ring is centred on the middle of the tile.
    private const float PulseCentreAboveAnchor = 273f;
    private const float BoardScale = 2.82f;
    private const float TileHalfHeightBoardPx = 50f;
    private const float PulseSeconds = 1.0f;
    private const float TileHitSeconds = 1.0f;

    private int stage = 1;
    private int shownStage = 1;
    private int tick;
    private int bounceCooldown;
    private int busyTicks;
    private bool skinApplied;

    #endregion

    #region Constructors

    public KiwiBeastBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    private static string IdleClip(int s) => $"idle_stage{s}_";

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
        if (bounceCooldown > 0)
        {
            bounceCooldown--;
        }

        if (busyTicks > 0)
        {
            busyTicks--;
            return;
        }

        if (tick % CheckInterval != 0)
        {
            return;
        }

        // The stage follows the damage taken, and only ever goes up.
        int damageTaken = Plant.mPlantMaxHealth - Plant.mPlantHealth;
        int wanted = damageTaken >= Stage3Damage ? 3 : damageTaken >= Stage2Damage ? 2 : 1;
        if (wanted > stage)
        {
            Grow(wanted);
            return;
        }

        if (bounceCooldown <= 0 && AnyZombieInArea())
        {
            bounceCooldown = BounceCooldownTicks;
            busyTicks = AttackClipTicks[shownStage];
            PlayAnimation($"attack_stage{shownStage}");
            return;
        }

        // The Animator can be knocked off her idle (the game's own idle calls): put it back.
        if (tick % PoseCheckInterval < CheckInterval && !IsCustomAnimationActive(IdleClip(shownStage)))
        {
            PlayAnimation(IdleClip(shownStage));
        }
    }

    // Grows to 'newStage' with the PAM's growth clip for the jump, and knocks the zombies that are eating her one tile back.
    // Straight to the last stage (Plant Food).
    internal void GrowFully()
    {
        if (stage < 3)
        {
            Grow(3);
        }
    }

    private void Grow(int newStage)
    {
        string clip;
        if (shownStage == 1 && newStage == 2)
        {
            clip = "growth_stage1";
            busyTicks = GrowthStage1Ticks;
        }
        else if (shownStage == 1)
        {
            clip = "growth_stage1_2";
            busyTicks = GrowthStage1To3Ticks;
        }
        else
        {
            clip = "growth_stage2";
            busyTicks = GrowthStage2Ticks;
        }

        stage = newStage;
        shownStage = newStage;
        PlayAnimation(clip);
        KnockBackEaters();
    }

    private void KnockBackEaters()
    {
        var plantRect = Plant.GetPlantRect();
        float left = plantRect.x;
        float right = plantRect.x + plantRect.width;
        int row = Plant.mRow;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row || entry.Left >= right || entry.Right <= left)
            {
                continue;
            }

            var zombie = entry.Zombie;
            if (zombie.mIsEating)
            {
                ZombiePushBack.Push(zombie, Board, KnockbackDistance, KnockbackTicks, 0f);
            }
        }
    }

    // ExecuteAttack event on the bounce's use_action frame: the shockwave hits.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (Board == null)
        {
            return;
        }

        Stomp();
    }

    private void Stomp()
    {
        int s = shownStage;
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX - StageReachX[s];
        float right = centerX + StageReachX[s];
        int row = Plant.mRow;
        int damage = StageDamage[s];

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || Math.Abs(entry.Row - row) > StageLanes[s] || entry.Left >= right || entry.Right <= left)
            {
                continue;
            }

            var zombie = entry.Zombie;
            if (zombie.IsDeadOrDying())
            {
                continue;
            }

            zombie.TakeDamage(damage, DamageFlags.HitsShieldAndBody);
            if (KiwiBeastDefinition.TileHitPrefab != null)
            {
                ZombieClipEffect.SpawnHit(zombie, KiwiBeastDefinition.TileHitPrefab, TileHitSeconds, "animation");
            }
        }

        SpawnPulse(s);
    }

    // The ring, centred on her tile, scaled by stage; the prefab's origin is the bottom of its largest frame, so it is lifted by the
    // ring's radius (scaled the same way) to put the ring's middle on the tile's middle.
    internal void SpawnPulse(int s)
    {
        var prefab = KiwiBeastDefinition.PulsePrefab;
        var plantObject = Plant.mController?.gameObject;
        if (prefab == null || plantObject == null)
        {
            return;
        }

        float scale = PulseScale[s];
        var plantTransform = plantObject.transform;
        float parentScale = plantTransform.parent != null ? plantTransform.parent.lossyScale.x : 1f;
        float down = TileHalfHeightBoardPx * BoardScale * parentScale;
        float lift = PulseCentreAboveAnchor * scale * parentScale;
        var position = plantTransform.position + new Vector3(0f, -down - lift, 0f);

        var instance = ZombieClipEffect.SpawnAtWorld(prefab, position, PulseSeconds, "animation", scale);
        if (instance == null)
        {
            return;
        }

        int order = EffectSorting.For(Plant.mRow, RenderLayer.Ground, 4);
        foreach (var renderer in instance.GetComponentsInChildren<SpriteRenderer>(true))
        {
            renderer.sortingOrder = order;
        }
    }

    private bool AnyZombieInArea()
    {
        int s = shownStage;
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX - StageReachX[s];
        float right = centerX + StageReachX[s];
        int row = Plant.mRow;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && Math.Abs(entry.Row - row) <= StageLanes[s] && entry.Left < right && entry.Right > left)
            {
                return true;
            }
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();

        stage = 1;
        shownStage = 1;
        tick = 0;
        bounceCooldown = 0;
        busyTicks = 0;
        skinApplied = false;
    }

    #endregion
}
