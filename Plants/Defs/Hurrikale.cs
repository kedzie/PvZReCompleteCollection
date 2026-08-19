using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

[RegisterTypeInIl2Cpp]
public class HurrikaleDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public HurrikaleDefinition(IntPtr pointer) : base(pointer)
    {
        // Instant plant: no launch counter, the controller drives everything from its own Update and from the Animation
        // Event baked into its "attack" clip (same shape as Chilly Pepper).
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Hurrikale", false);
        SetDescription("Hurrikale kicks up a gale that blows every zombie in its lane five tiles back, and leaves them chilled by the wind.", false);
        SetTooltip("Blows every zombie in its lane about five tiles back and chills them.", false);

        // PvZ2 HurrikaleDefault: Cost 100, Hitpoints 1000, PacketCooldown 15, IsInstant / IsConsumable.
        // PacketCooldown 15 -> m_refreshTime 1500 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 100;
        m_versusCost = 100;
        m_health = 1000;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        // PvZ2 family: Contain-mint (it lengthens the blow and the chill).
        m_mintFamily = MintFamily.ContainMint;

        SetSeedPacketImage(CompleteCollectionMod.HurrikaleBundleId, "assets/plantrip/hurrikale/spr_seedpacket_hurrikale.png");
        SetPreviewImage(CompleteCollectionMod.HurrikaleBundleId, "assets/plantrip/hurrikale/spr_seedpacket_hurrikale.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Hurrikale_Default",
            AssetBundleId = CompleteCollectionMod.HurrikaleBundleId,
            SkinPrefabId = "assets/plantrip/hurrikale/models/default/plant/hurrikale.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code: the gust sound is a PlaySound Animation Event baked into the
        // "attack" clip from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<HurrikaleBehaviorController>();
    }
}

// The "attack" clip (30 fps, 84 frames) has one PAM use_action marker at +13 (the gust; the bundle build bakes an
// ExecuteAttack event there) and an OwnerDie event near its end that removes the plant. PvZ2 (data + wiki):
// BlowDuration 3 s, ChillDuration 8 s, "pushes all zombies in its lane back about 5 tiles and chills them". Here every
// zombie of the plant's lane on the lawn slides 5 tiles back over 3 seconds (ZombiePushBack, which stops at the right
// edge) and is chilled (Replanted's chill, 10 s). Permanently airborne zombies (balloons) are blown clean away like the
// native Blover does it (mBlowingAway = true), not pushed. Zombies that walk into the lane during the three seconds are not caught.
[RegisterTypeInIl2Cpp]
public class HurrikaleBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // The blow lasts 3 s: ~100 ticks a second. "About 5 tiles" back; a tile is 80 board px.
    private const int BlowTicks = 300;
    private const float BlowDistance = 5f * 80f;

    // Zombies are only blown once they are on the lawn: ignore anything further right than the last column plus this slack.
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 120f;

    // Let the skin finish applying before asking it to play a clip.
    private const float StartDelaySeconds = 0.1f;

    // Safety net only: if the OwnerDie event never fires, remove the plant anyway (the clip is 2.8 s).
    private const float GiveUpSeconds = 12f;

    private float elapsed;
    private bool started;
    private bool blown;

    #endregion

    #region Constructors

    public HurrikaleBehaviorController(IntPtr pointer) : base(pointer)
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
            PlayAnimation("attack");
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

        if (blown)
        {
            return;
        }

        blown = true;
        Blow();
    }

    private void Blow()
    {
        if (Board == null)
        {
            return;
        }

        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie.IsDeadOrDying()
                || zombie.mMindControlled
                || zombie.mRow != Plant.mRow
                || !CanBeBlown(zombie)
                || zombie.mPosX > Board.GridToPixelX(LastColumnIndex, zombie.mRow) + RightEdgeSlack)
            {
                continue;
            }

            // Permanently airborne zombies (balloons) are blown clean away, exactly as the native Blover does it
            // (Plant.BlowAwayFliers sets this flag on every flier; the zombie then drifts off by itself).
            if (zombie.IsFlying() || zombie.mZombieType == ZombieType.Balloon)
            {
                zombie.mBlowingAway = true;
                continue;
            }

            // ZombiePushBack stops the slide at the right edge.
            ZombiePushBack.Push(zombie, Board, BlowDistance, BlowTicks, 0f);
            zombie.ApplyChill(false);
        }
    }

    // Everything on the lawn goes (PvZ2's wind has no weight limit) except what is scenery or a vehicle on rails.
    private static bool CanBeBlown(Zombie zombie)
    {
        switch (zombie.mZombieType)
        {
            case ZombieType.Gravestone:
            case ZombieType.Zamboni:
            case ZombieType.Bobsled:
            case ZombieType.Boss:
            case ZombieType.Catapult:
                return false;
            default:
                return true;
        }
    }

    public override void Reset()
    {
        base.Reset();

        elapsed = 0f;
        started = false;
        blown = false;
    }

    #endregion
}
