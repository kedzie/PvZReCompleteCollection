using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Plant Food (planting it on itself): wiki: spins the flaming whip over 3x3, 1500 over a few seconds. Built as said,
// six cuts of 250.
[RegisterTypeInIl2Cpp]
public class WasabiWhipDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public WasabiWhipDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (reach test, whip), like Nightshade.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Wasabi Whip", false);
        SetDescription($"Wasabi Whip cracks her whip at one zombie within about two tiles of her, behind her first and then in front, for {WasabiWhipBehaviorController.WhipDamage} damage a lash, lash after lash, for as long as she lives.", false);
        SetTooltip($"Whips one zombie within two tiles (behind her first) for {WasabiWhipBehaviorController.WhipDamage} damage, again and again.", false);

        // PvZ2 WasabiWhipDefault: Cost 150, Hitpoints 300, PacketCooldown 5, TargetCount 1; its melee is the first
        // "special" action, Damage 40, rect trigger {mX -155, mY -50, mWidth 317, mHeight 60}. The warming pulses
        // (thawing frozen plants of PvZ2's Frostbite Caves) are not done.
        // PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        // PvZ2 family: Enforce-mint.
        m_mintFamily = MintFamily.EnforceMint;

        SetSeedPacketImage(CompleteCollectionMod.WasabiWhipBundleId, "assets/plantrip/wasabiwhip/spr_seedpacket_wasabiwhip.png");
        SetPreviewImage(CompleteCollectionMod.WasabiWhipBundleId, "assets/plantrip/wasabiwhip/spr_seedpacket_wasabiwhip.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "WasabiWhip_Default",
            AssetBundleId = CompleteCollectionMod.WasabiWhipBundleId,
            SkinPrefabId = "assets/plantrip/wasabiwhip/models/default/plant/wasabiwhip.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code: the whip sounds are PlaySound Animation Events baked into the
        // "attack" clips from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<WasabiWhipBehaviorController>();
    }
}

// The PAM's own clips: "idle" (loops, the Animator default) and five whip clips, "attack".."attack5" (17-25 frames at
// 30 fps), each with one use_special marker at +4 ("attack3" has a second at +9): the lash, baked as an ExecuteAttack
// event. PvZ2 plays them in turn; so does this, back to back for as long as a zombie is in reach. Every lash hits the
// one nearest zombie in reach (PvZ2 TargetCount 1) for 40. Every delay is counted in game ticks, so it follows the
// game speed.
[RegisterTypeInIl2Cpp]
public class WasabiWhipBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    public const int WhipDamage = 40;

    // PvZ2 RectTriggerRange {mX -155, mWidth 317} around the plant's origin (its centre): [centre - 155, centre + 162].
    private const float ReachLeft = 155f;
    private const float ReachRight = 162f;

    private static readonly string[] Clips = { "attack", "attack2", "attack3", "attack4", "attack5" };

    // The clips are 20, 17, 25, 20 and 20 frames at 30 fps (~3.33 ticks a frame), plus a few ticks so the Animator has
    // finished before the next one is started.
    private static readonly int[] ClipTicks = { 70, 60, 87, 70, 70 };

    private const int CheckInterval = 5;

    private int clipIndex;
    private int currentClipTicks;
    private int ticksSinceStart = int.MaxValue / 2;

    // A plant never moves: its reach is worked out once, and the skin check stops once it has passed.
    private bool skinApplied;
    private bool reachKnown;
    private float reachLeft;
    private float reachRight;

    #endregion

    #region Constructors

    public WasabiWhipBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (!skinApplied)
        {
            if (!IsSkinApplied)
            {
                return;
            }

            skinApplied = true;
        }

        ticksSinceStart++;
        if (ticksSinceStart < currentClipTicks || ticksSinceStart % CheckInterval != 0)
        {
            return;
        }

        if (FindNearestInReach() != null)
        {
            ticksSinceStart = 0;
            currentClipTicks = ClipTicks[clipIndex];
            PlayAnimation(Clips[clipIndex]);
            clipIndex = (clipIndex + 1) % Clips.Length;
        }
    }

    // ExecuteAttack event on each use_special frame.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (ticksSinceStart >= currentClipTicks)
        {
            return;
        }

        var zombie = FindNearestInReach();
        if (zombie != null && !zombie.IsDeadOrDying())
        {
            zombie.TakeDamage(WhipDamage, DamageFlags.HitsShieldAndBody);
        }
    }

    private void EnsureReach()
    {
        if (reachKnown)
        {
            return;
        }

        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        reachLeft = centerX - ReachLeft;
        reachRight = centerX + ReachRight;
        reachKnown = true;
    }

    // PvZ2 wiki: she "attacks zombies two squares behind her every 0.6 s and two squares ahead every 0.7 s, preferring
    // targets behind". So the zombie of her lane in reach that is BEHIND her wins (nearest first), else the nearest one ahead.
    private Zombie FindNearestInReach()
    {
        if (Board == null)
        {
            return null;
        }

        EnsureReach();
        float centre = reachLeft + ReachLeft;
        Zombie best = null;
        float bestScore = float.MaxValue;
        int row = Plant.mRow;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != row || entry.Left >= reachRight || entry.Right <= reachLeft)
            {
                continue;
            }

            float offset = (entry.Left + entry.Right) / 2f - centre;
            // Behind her (offset < 0) always beats ahead of her: ahead is pushed out of the running by a full lane.
            float score = System.Math.Abs(offset) + (offset < 0f ? 0f : 10000f);
            if (score < bestScore)
            {
                bestScore = score;
                best = entry.Zombie;
            }
        }

        return best;
    }

    public override void Reset()
    {
        base.Reset();

        clipIndex = 0;
        currentClipTicks = 0;
        ticksSinceStart = int.MaxValue / 2;
        skinApplied = false;
        reachKnown = false;
    }

    #endregion
}
