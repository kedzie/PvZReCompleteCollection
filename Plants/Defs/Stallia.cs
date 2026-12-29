using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Plant Food (planting it on itself): wiki: perfume over the whole screen slows everyone for 18 s. Built as said, with PvZ2's puff and the vapour that clings to the slowed (no purple tint on the
// zombies themselves).
[RegisterTypeInIl2Cpp]
public class StalliaDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public StalliaDefinition(IntPtr pointer) : base(pointer)
    {
        // Trigger plant: idles until a zombie bites it, then the controller starts the clip, an Animation
        // Event on the clip does the action, another one removes the plant.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Stallia", false);
        SetDescription("When a zombie bites into her, Stallia puffs out a cloud of purple spores that slows every zombie in a 3x3 area down for twelve seconds. The slowing does not stack with other slowing effects.", false);
        SetTooltip("Goes off when a zombie bites her: slows every zombie in a 3x3 area for 12 seconds.", false);

        // PvZ2 StalliaDefault: Cost 0 (free), Hitpoints 300, PacketCooldown 20, IsInstant/IsConsumable.
        // PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 0;
        m_versusCost = 0;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        // PvZ2 lists the Containmint family, but the plant is gone within about two seconds, so
        // there is nothing for a mint to buff (m_mintFamily stays None, like Gold Bloom).

        SetSeedPacketImage(CompleteCollectionMod.StalliaBundleId, "assets/plantrip/stallia/spr_seedpacket_stallia.png");
        SetPreviewImage(CompleteCollectionMod.StalliaBundleId, "assets/plantrip/stallia/spr_seedpacket_stallia.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Stallia_Default",
            AssetBundleId = CompleteCollectionMod.StalliaBundleId,
            SkinPrefabId = "assets/plantrip/stallia/models/default/plant/stallia.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code: the puff sound is a PlaySound Animation Event
        // baked into the "attack" clip from the PAM (see PvZRipTools plant_sounds.py), and the
        // spore cloud is part of that clip's art.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<StalliaBehaviorController>();
    }
}

// The "attack" clip (30 fps, 48 frames) has the PlaySound event on +1, a PAM "freeze" marker on +12 (the
// moment the stall takes hold; the bundle build bakes an ExecuteAttack event there, see
// PvZBundleBuilder.ExtraLaunchCommands) and an OwnerDie event near its end that removes the plant.
[RegisterTypeInIl2Cpp]
public class StalliaBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2 StalliaDefault: StallDuration 12 (seconds). Replanted runs ~100 ticks a second.
    private const int StallTicks = 12 * 100;

    // "3by3" (PvZ2 stat): the plant's own lane and the one either side, one and a half tiles to each
    // side of the plant's centre (approximate lawn column width 80, like Tumbleweed and ZombiePushBack).
    private const float StallRadius = 1.5f * 80f;

    // PvZ2 StalliaDefault also has "Knockback": 0, so, unlike a bowling-style push, nothing is pushed back.

    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 120f;

    // Safety net only, counted from the bite: if the OwnerDie event never fires, remove the plant anyway.
    private const float GiveUpSeconds = 12f;

    private float elapsed;
    private bool started;
    private bool stalled;

    #endregion

    #region Constructors

    public StalliaBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // PvZ2: Stallia sits there like a wall and goes off the moment a zombie walks up to her to eat her.
    // That is a zombie in her lane whose bite rect reaches her own rect (the same overlap the game
    // uses to start a zombie eating); the first loss of health is the fallback.
    public override void Update()
    {
        base.Update();

        if (!started)
        {
            if (IsSkinApplied && (Plant.mPlantHealth < Plant.mPlantMaxHealth || ZombieAtPlant()))
            {
                started = true;
                elapsed = 0f;
                PlayAnimation("attack");
            }

            return;
        }

        elapsed += Time.deltaTime;

        if (elapsed >= GiveUpSeconds)
        {
            elapsed = float.MinValue;
            Plant.Die();
        }
    }

    private bool ZombieAtPlant()
    {
        var plantRect = Plant.GetPlantRect();

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie.mRow != Plant.mRow
                || zombie.IsDeadOrDying()
                || zombie.mMindControlled
                || zombie.mZombieType == ZombieType.Gravestone)
            {
                continue;
            }

            if (zombie.mIsEating || plantRect.Overlaps(zombie.GetZombieAttackRect()))
            {
                return true;
            }
        }

        return false;
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (stalled)
        {
            return;
        }

        stalled = true;
        StallZombies();
    }

    // "Stall" = the game's own chill slow (what a Snow Pea's hit does): PvZ2 wiki says Stallia SLOWS zombies ("does not stack with
    // other slowing effects"), it does not stop them (the first port used butter, a full stop). ApplyChill() is the native entry
    // point; once it has taken hold the counter is stretched to the 12 s of PvZ2's StallDuration.
    private void StallZombies()
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie.IsDeadOrDying()
                || zombie.mMindControlled
                || zombie.mZombieType == ZombieType.Gravestone)
            {
                continue;
            }

            if (Math.Abs(zombie.mRow - Plant.mRow) > 1
                || zombie.mPosX > Board.GridToPixelX(LastColumnIndex, zombie.mRow) + RightEdgeSlack)
            {
                continue;
            }

            var zombieRect = zombie.GetZombieRect();
            float zombieCenterX = zombieRect.x + zombieRect.width / 2f;
            if (Mathf.Abs(zombieCenterX - centerX) > StallRadius)
            {
                continue;
            }

            zombie.ApplyChill(false);
            if (zombie.mChilledCounter > 0)
            {
                zombie.mChilledCounter = Math.Max(zombie.mChilledCounter, StallTicks);
            }
        }
    }

    public override void Reset()
    {
        base.Reset();

        elapsed = 0f;
        started = false;
        stalled = false;
    }

    #endregion
}
