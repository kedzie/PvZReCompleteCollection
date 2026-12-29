using HarmonyLib;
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

// Lava Guava - PvZ2 premium plant, checked against https://plantsvszombies.wiki.gg/wiki/Lava_Guava and PLANTPROPERTIES.json (LavaGuavaDefault),
// GRIDITEMPROPS.json (GridItemLavaDefault) + the ripped PAMs (LAVAGUAVA, LAVAGUAVA_LAVA).
//
// Wiki vs code:
//  * 75 sun, recharge 15 s, 300 toughness (the Chinese version's figure; the wiki gives none), single use -> same (Cost 75, PacketCooldown 15,
//    Hitpoints 300, IsConsumable).
//  * "Erupts upon contact with a zombie ... 200 damage to all enemies in a 3x3 area" (data: trigger rect {mX -25, mWidth 75, mHeight 60},
//    ExplosionDamage 200)                                                     -> DONE: a zombie of his lane whose body reaches 25 px behind to
//    50 px in front of his middle (or that is already eating him) starts his attack clip (131 frames at 30 fps = 4.4 s); on the clip's
//    eruption marker (use_special at +66, 2.2 s later) every zombie on his tile and the eight around it (columns and lanes +/- 1) takes
//    200 damage. "If a zombie gets immobilized before triggering him, he will not activate" -> a stunned / frozen zombie does not trigger
//    him. While the clip runs he cannot be eaten away (his health is lifted: the 2.2 s of PvZ2 in which a zombie would chew through him are
//    not part of its design).
//  * "Creates a burning lava pool in its tile ... lasts 12 seconds ... plants can't be planted there until it disappears" (GridItemLava:
//    DamagePerSecond 100, Lifetime 12) -> DONE, and since 2026-12-04 (second version) the pool is NOT an effect or a static list but the
//    Lava Guava itself, in a "lava state", the same pattern as Bombegranate's seeds:
//      - the spawn_lava marker (+91) of the attack clip marks the plant (Plant.mTargetX = LavaMarker, saved by the game; Plant.mTargetY
//        counts the lava's game ticks, also saved). The art is the plant's OWN skin: the tail of its attack clip has the pool composited
//        under the eruption (PvZRipTools merge_effect_into_plant.py, from LAVAGUAVA_LAVA), the attack clip's exit leads into the looping
//        lava_loop, and lava_end (the pool dying down, 50 frames) ends in an OwnerDie event.
//      - for 12 s of game ticks (PostPlantUpdate, so the game speed and the pause are followed) every ground zombie whose middle is on
//        the tile takes 25 damage every 25 ticks (100 a second); lava_end starts 167 ticks before the end; then OwnerDie / Plant.Die
//        frees the tile.
//      - no planting on the tile: it is an ordinary plant occupying it (NOT a layer plant), so the game's own rule refuses a second plant
//        (no CanPlantAt patch, no static pool list, no Board.UpdateGame patch). Not shown: nothing static is kept, so a board that ends
//        or resets takes its lava with it, and a saved game keeps the marker + tick count (a plant restored mid-lava plays lava_loop /
//        lava_end from its saved tick).
//      - zombies walk over it, as in PvZ2 (they do not eat grid items): CanBeTargetedBy answers false while the plant is in lava
//        state, which Zombie.CanTargetPlant (CoreLib patch, native FindPlantTarget goes through it) turns into "no plant here": a zombie
//        that was chewing the guava stops and walks on, vaulters / dolphins / ladders / Zomboni ignore the tile. The plant's health is
//        lifted (100000) while it erupts and burns, so nothing else (chewing before the eruption, a stray hit) can remove it early.
//        Plant.Squish (a Gargantuar smash / Zomboni crush / Zombot stomp on that tile) is blocked while the plant is in lava state
//        (CanBeSquished below, CoreLib's one Plant.Squish hook): wiki: "zombies cannot remove it"; only the 12 s, the shovel and the level's end do.
//      - the shovel is left native: it removes the plant (and so the lava), harmless and simple. In Versus nothing differs.
//    The Animator may be knocked off lava_loop (the game's own idle calls are dropped by CoreLib, but still): while in lava state it is
//    put back every 10 ticks.
//  * Imp Dragon immunity, the water tiles of Big Wave Beach, minecarts, "thaws frozen or chilled plants nearby" / immune to freezing, Sap-fling's
//    puddles not working on lava -> not in Replanted / not ported.
//
// Not ported: Plant Food (a crack of lava across the lane), the Pepper-mint boost (+60 per tick), Ragefire Eruption (level 2: secondary lava
// tiles), level-ups, Mastery. The idle2 fidget and the Plant Food / tube clips are not imported. All his sounds are baked from the PAM.
[RegisterTypeInIl2Cpp]
public class LavaGuavaDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public LavaGuavaDefinition(IntPtr pointer) : base(pointer)
    {
        // Trigger plant: idles until a zombie touches him, behaviour entirely from the controller.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        // The lava pool needs real ground: not on water / a lilypad.
        m_requiresGround = true;

        SetName("Lava Guava", false);
        SetDescription("Lava Guava erupts the moment a zombie touches him, blasting everything around him, and melts into a pool of lava that keeps burning zombies for twelve seconds. Nothing can be planted on the lava until it cools.", false);
        SetTooltip("Erupts when touched: 200 damage in a 3x3 area, then a lava pool (100 damage a second) for 12 seconds.", false);

        // PvZ2 LavaGuavaDefault: Cost 75, Hitpoints 300, PacketCooldown 15, IsInstant/IsConsumable.
        // PacketCooldown 15 -> m_refreshTime 1500 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 75;
        m_versusCost = 75;
        m_health = 300;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        // PvZ2 family: Pepper-mint.
        m_mintFamily = MintFamily.PepperMint;

        SetSeedPacketImage(CompleteCollectionMod.LavaGuavaBundleId, "assets/plantrip/lavaguava/spr_seedpacket_lavaguava.png");
        SetPreviewImage(CompleteCollectionMod.LavaGuavaBundleId, "assets/plantrip/lavaguava/spr_seedpacket_lavaguava.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "LavaGuava_Default",
            AssetBundleId = CompleteCollectionMod.LavaGuavaBundleId,
            SkinPrefabId = "assets/plantrip/lavaguava/models/default/plant/lavaguava.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<LavaGuavaBehaviorController>();
    }
}


// Clips (30 fps): idle (loops) -> [a zombie touches him] attack (131 frames: use_special marker +66 = the eruption, spawn_lava marker
// +91 = the lava; the bundle build bakes an ExecuteAttack event on both, see PvZBundleBuilder.ExtraLaunchCommands) -> exits INTO
// lava_loop (loops: the pool burns) -> [code, 167 ticks before the end] lava_end (the pool dies down; an OwnerDie event removes the plant).
//
// States, kept in native Plant fields so that the game saves them: Plant.mTargetX = ErupMarker once the attack has started,
// LavaMarker from the spawn_lava marker on; Plant.mTargetY = game ticks the lava has burned (only meaningful in lava state).
[RegisterTypeInIl2Cpp]
public class LavaGuavaBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    public const int EruptionDamage = 200;

    // The values in Plant.mTargetX (PlantInitialize resets it to -1; a non-stackable plant has no other use for it).
    private const int ErupMarker = 9003;
    private const int LavaMarker = 9002;

    // The trigger: a zombie of his lane whose body reaches from 25 px behind his middle to 50 px in front of it (data RectTriggerRange).
    private const float TriggerLeft = -25f;
    private const float TriggerRight = 50f;

    // 3x3: his tile and the eight around it. The lawn column is 80 px wide.
    private const float TileWidth = 80f;

    private const int CheckInterval = 3;

    // His health is lifted while he erupts and burns, so that nothing removes him before the lava has run out (the attack clip is 4.4 s).
    private const int ProtectedHealth = 100000;

    // PvZ2 GridItemLavaDefault: Lifetime 12 s, DamagePerSecond 100 (~100 ticks a second): 25 damage every 25 ticks.
    private const int LifetimeTicks = 1200;
    private const int DamageInterval = 25;
    private const int DamagePerInterval = 25;

    // lava_end (50 frames at 30 fps = 1.67 s) is started this many ticks before the lava ends, so the pool dies down as it expires.
    private const int EndClipTicks = 167;

    // After the lava started the attack clip still has 40 frames (~133 ticks) to play before it exits into lava_loop: no pose checks until then.
    private const int AttackTailTicks = 200;
    private const int PoseCheckInterval = 10;

    // Failsafe only: lava_end's OwnerDie event removes the plant; if it never fires, remove it this many ticks after the lava ended.
    private const int GiveUpTicks = 150;

    private bool triggered;
    private int markers;
    private int tick;

    // Lava state: the lava started in this instance (the attack clip plays on into lava_loop by itself) / the clip was started after a restore.
    private bool lavaStartedHere;
    private bool lavaClipStarted;
    private bool endStarted;

    #endregion

    #region Constructors

    public LavaGuavaBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    internal bool IsLavaState => Plant != null && Plant.mTargetX == LavaMarker;

    // The wiki: "the lava pool can only disappear after its duration has expired and zombies cannot remove it": a Gargantuar's smash,
    // a Zomboni or a Zombot's stomp on the tile does nothing while the plant is in lava state.
    public override bool CanBeSquished()
    {
        return !IsLavaState;
    }

    // Zombies walk over the lava like over any grid item (see the header): while the plant is in lava state nothing may target it.
    public override bool CanBeTargetedBy(ZombieAttackType attackType)
    {
        return !IsLavaState;
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        if (IsLavaState)
        {
            UpdateLava();
            return;
        }

        // Restored from a save in the middle of the eruption (the marker is saved, the clip is not): start the eruption over.
        if (!triggered && Plant.mTargetX == ErupMarker)
        {
            Begin();
            return;
        }

        if (triggered || ++tick % CheckInterval != 0)
        {
            return;
        }

        if (!ZombieTouches())
        {
            return;
        }

        Begin();
    }

    private void Begin()
    {
        triggered = true;
        markers = 0;
        Plant.mTargetX = ErupMarker;
        Plant.mPlantMaxHealth = ProtectedHealth;
        Plant.mPlantHealth = ProtectedHealth;
        PlayAnimation("attack");
    }

    // A walking zombie of his lane that reaches him, or one that is already eating him. A zombie that is immobilised (stunned, frozen)
    // does not trigger him.
    private bool ZombieTouches()
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX + TriggerLeft;
        float right = centerX + TriggerRight;
        int row = Plant.mRow;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row)
            {
                continue;
            }

            if (entry.Zombie.IsImmobilizied())
            {
                continue;
            }

            if ((entry.Left < right && entry.Right > left) || (entry.Zombie.mIsEating && plantRect.Overlaps(entry.Zombie.GetZombieAttackRect())))
            {
                return true;
            }
        }

        return false;
    }

    // ExecuteAttack events: the first is the eruption (use_special, +66), the second the lava (spawn_lava, +91).
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (!triggered || Board == null || IsLavaState)
        {
            return;
        }

        markers++;
        if (markers == 1)
        {
            Erupt();
        }
        else if (markers == 2)
        {
            // From here on the plant IS the lava (saved with the game): its attack clip plays out the tail with the pool under the
            // eruption and exits into lava_loop.
            Plant.mTargetX = LavaMarker;
            Plant.mTargetY = 0;
            lavaStartedHere = true;
        }
    }

    // 200 damage to every zombie on his tile and the eight around it.
    private void Erupt()
    {
        int column = Plant.mPlantCol;
        int row = Plant.mRow;
        float left = Board.GridToPixelX(column, row) - TileWidth;
        float right = left + 3f * TileWidth;

        ScorchoakBehaviorController.LightArea(Board, row - 1, row + 1, left, right);

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || Math.Abs(entry.Row - row) > 1 || entry.Left >= right || entry.Right <= left)
            {
                continue;
            }

            if (!entry.Zombie.IsDeadOrDying())
            {
                entry.Zombie.TakeDamage(EruptionDamage, DamageFlags.HitsShieldAndBody);
            }
        }
    }

    // Lava state, one game tick (Plant.mTargetY counts them).
    private void UpdateLava()
    {
        int ticks = Plant.mTargetY;

        // Restored from a save: nothing is playing the lava yet.
        if (!lavaStartedHere && !lavaClipStarted)
        {
            lavaClipStarted = true;
            endStarted = ticks >= LifetimeTicks - EndClipTicks;
            PlayAnimation(endStarted ? "lava_end" : "lava_loop");
        }

        // Health stays lifted (a restored plant, or damage that landed anyway).
        if (Plant.mPlantHealth < ProtectedHealth)
        {
            Plant.mPlantMaxHealth = ProtectedHealth;
            Plant.mPlantHealth = ProtectedHealth;
        }

        ticks++;
        Plant.mTargetY = ticks;

        if (!endStarted && ticks >= LifetimeTicks - EndClipTicks)
        {
            endStarted = true;
            PlayAnimation("lava_end");
        }
        else if (ticks % PoseCheckInterval == 0 && (lavaClipStarted || ticks > AttackTailTicks))
        {
            // The Animator can be knocked off the pose: put it back (never "idle", see CLAUDE.md).
            string pose = endStarted ? "lava_end" : "lava_loop";
            if (!IsCustomAnimationActive(pose))
            {
                PlayAnimation(pose);
            }
        }

        if (ticks % DamageInterval == 0)
        {
            Burn();
        }

        if (ticks >= LifetimeTicks + GiveUpTicks)
        {
            Plant.mTargetY = int.MinValue;
            Plant.Die();
        }
    }

    // 25 damage to every ground zombie of the lane whose middle is over the tile.
    private void Burn()
    {
        float left = Board.GridToPixelX(Plant.mPlantCol, Plant.mRow);
        float right = left + TileWidth;
        int row = Plant.mRow;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row)
            {
                continue;
            }

            float middle = (entry.Left + entry.Right) / 2f;
            if (middle < left || middle >= right)
            {
                continue;
            }

            if (!entry.Zombie.IsDeadOrDying())
            {
                entry.Zombie.TakeDamage(DamagePerInterval, (DamageFlags)0);
            }
        }
    }

    public override void Reset()
    {
        base.Reset();

        triggered = false;
        markers = 0;
        tick = 0;
        lavaStartedHere = false;
        lavaClipStarted = false;
        endStarted = false;
    }

    #endregion
}
