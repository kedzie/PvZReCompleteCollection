using HarmonyLib;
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

[RegisterTypeInIl2Cpp]
public class InfinutDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // PvZ2 InfinutDefault Hitpoints 2000: ordinary health, nothing special. What makes the plant unkillable is that
    // being chewed down to 0 sends it to its spent state instead of removing it: see InfinutBehaviorController and the
    // Plant.Die patch below. A smash or a flatten still kills it, like any other nut.
    public const int HitPoints = 2000;

    public InfinutDefinition(IntPtr pointer) : base(pointer)
    {
        // A pure wall: no projectile, no action. Everything is in the controller below.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Infi-nut", false);
        SetDescription("Infi-nut is a hologram of a wall-nut, and holograms do not stay broken. When zombies chew through it, it flickers out and leaves only its projector, which stays safe on the lawn. Fifteen seconds later it switches back on, good as new.", false);
        SetTooltip("A wall that cannot be killed for good: when it is chewed through it leaves its projector, then comes back at full health after 15 seconds.", false);

        // PvZ2 InfinutDefault: Cost 75, Hitpoints 2000, PacketCooldown 15 (StartingCooldown 10),
        // DelayBeforeRecoverFromDeath 15 seconds. PacketCooldown 15 -> m_refreshTime 1500 (~100 ticks/sec, same mapping as every other port here).
        // Nut: enemy Ladder Zombies place their ladder on it like on a Wall-nut (see CustomPlantDefinition.m_countsAsNut).
        m_countsAsNut = true;

        // Wall-nut first aid: plant it again on a damaged one of its own kind to heal that one to full (see CustomPlantDefinition.m_healsOnReplant).
        m_healsOnReplant = true;

        m_seedCost = 75;
        m_versusCost = 75;
        m_health = HitPoints;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        // PvZ2 family: Reinforce-mint (nut family, same as Replanted's own Wall-nut/Tall-nut).
        m_mintFamily = MintFamily.ReinforceMint;

        SetSeedPacketImage(CompleteCollectionMod.InfinutBundleId, "assets/plantrip/infinut/spr_seedpacket_infinut.png");
        SetPreviewImage(CompleteCollectionMod.InfinutBundleId, "assets/plantrip/infinut/spr_seedpacket_infinut.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Infinut_Default",
            AssetBundleId = CompleteCollectionMod.InfinutBundleId,
            SkinPrefabId = "assets/plantrip/infinut/models/default/plant/infinut.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code: the spawn sounds are PlaySound Animation Events baked into the clips from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<InfinutBehaviorController>();
    }
}

// Clips (30 fps): "plant" (the projector lands, then the hologram switches on) -> "idle" (healthy, loops) ->
// "damage" -> "damage2" (loop, picked by health in thirds, like the other nuts). When the hologram is spent: "die"
// (flickers out) -> "projector_idle" (loops: only the projector is left) -> [after PvZ2's 15 s] "recover" (switches
// back on) -> "idle". The Animator chains do the exits (PvZBundleBuilder, case "infinut"); the code only starts the
// clips that have to wait.
//
// While spent the plant is still alive on the board with full health, but zombies cannot target it (CanBeTargetedBy,
// as for the hidden Celery Stalker), so they walk past the projector; a Zomboni can still break it. Every delay is counted in game ticks (this
// controller's own updates), so it follows the game's speed setting.
[RegisterTypeInIl2Cpp]
public class InfinutBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private enum State
    {
        Whole,
        Spent,
        Recovering,
    }

    private static readonly string[] TierClips = { "idle", "damage", "damage2" };

    // Replanted runs ~100 ticks a second at normal speed.
    // PvZ2 DelayBeforeRecoverFromDeath 15 s: how long only the projector is there.
    private const int SpentTicks = 15 * 100;

    // "plant" is 30 frames = 1 s, "die" 19 frames, "recover" 30 frames. A little more than the clip so the Animator
    // has finished it before anything is checked or played.
    private const int IntroTicks = 130;
    private const int DieTicks = 90;
    private const int RecoverTicks = 130;

    private const int CheckInterval = 10;

    // PvZ2 wiki: he "will regenerate his health after 15 seconds of not taking any damage" (a hurt one that has not been
    // destroyed too, not only the spent one coming back).
    private const int RegenAfterTicks = 15 * 100;

    private const int FullHealth = InfinutDefinition.HitPoints;

    private State state = State.Whole;
    private int stateTicks;
    private int ticks;
    private int shownTier;
    private int lastHealth = -1;
    private int lastDamageTick;

    #endregion

    #region Constructors

    public InfinutBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    private int CurrentTier
    {
        get
        {
            int health = Plant.mPlantHealth;
            int max = InfinutDefinition.HitPoints;
            return health * 3 > max * 2 ? 0 : health * 3 > max ? 1 : 2;
        }
    }

    // Zombies walk past the projector (the same hook Celery Stalker uses while hidden), except a Zomboni, which still
    // runs over it and breaks it (the plant dies for real then; the Squish is not intercepted).
    public override bool CanBeTargetedBy(ZombieAttackType attackType)
    {
        return state == State.Whole || attackType == ZombieAttackType.DriveOver;
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (!IsSkinApplied)
        {
            return;
        }

        ticks++;
        stateTicks++;

        switch (state)
        {
            case State.Whole:
                UpdateWhole();
                break;

            case State.Spent:
                UpdateSpent();
                break;

            case State.Recovering:
                if (stateTicks >= RecoverTicks)
                {
                    state = State.Whole;
                    stateTicks = 0;
                    shownTier = 0;
                    lastHealth = -1;
                }
                break;
        }
    }

    private void UpdateWhole()
    {
        // Normally the Plant.Die patch catches the destruction first; this is for when health hit 0 and nothing called Die yet.
        if (Plant.mPlantHealth <= 0)
        {
            Spend();
            return;
        }

        // Passive regeneration: a hurt nut that has taken no damage for 15 s is whole again.
        int health = Plant.mPlantHealth;
        if (lastHealth < 0 || health < lastHealth)
        {
            lastDamageTick = ticks;
        }
        else if (health < FullHealth && ticks - lastDamageTick >= RegenAfterTicks)
        {
            Plant.mPlantHealth = FullHealth;
            health = FullHealth;
        }

        lastHealth = health;

        if (ticks % CheckInterval != 0)
        {
            return;
        }

        int tier = CurrentTier;
        if (tier != shownTier)
        {
            shownTier = tier;
            PlayAnimation(TierClips[tier]);
            return;
        }

        // The game's own idle calls and other state changes can knock the Animator off the pose; put it back.
        // Not while the intro or the recovery clip is still on its way to idle.
        if (ticks > IntroTicks && stateTicks > RecoverTicks && !IsCustomAnimationActive(TierClips[shownTier]))
        {
            PlayAnimation(TierClips[shownTier]);
        }
    }

    // The plant was chewed down to 0 (from the Plant.Die patch below). It does not leave the board: a whole one goes to
    // the projector, a spent one just stays so.
    public void OnDestroyed()
    {
        if (state == State.Whole)
        {
            Spend();
        }
        else
        {
            Plant.mPlantHealth = FullHealth;
        }
    }

    private void Spend()
    {
        state = State.Spent;
        stateTicks = 0;

        // Back to full: it is not "dead", and a second zombie in mid-chew must not push it under 0 again.
        Plant.mPlantHealth = FullHealth;

        PlayAnimation("die");
    }

    private void UpdateSpent()
    {
        // A zombie that was already in mid-chew may land one more hit.
        Plant.mPlantHealth = FullHealth;

        if (stateTicks >= SpentTicks)
        {
            state = State.Recovering;
            stateTicks = 0;
            shownTier = 0;
            PlayAnimation("recover");
            return;
        }

        // "die" exits to "projector_idle" by itself; if the Animator is anywhere else after that, put it back.
        if (stateTicks > DieTicks && ticks % (CheckInterval * 3) == 0 && !IsCustomAnimationActive("projector_idle"))
        {
            PlayAnimation("projector_idle");
        }
    }

    public override void Reset()
    {
        base.Reset();

        state = State.Whole;
        stateTicks = 0;
        ticks = 0;
        shownTier = 0;
        lastHealth = -1;
        lastDamageTick = 0;
    }

    #endregion
}

// Plant.Die is the one way a plant leaves the board; a health of 0 or less means it was chewed down (a shovelled plant
// still has its health and goes quietly, as for every other plant). An Infi-nut does not go: it is healed to full and
// sent to its projector state (the same test Explode-o-nut uses for "destroyed"). Being smashed or flattened is NOT
// survived: Plant.Squish does not touch the health, so it reaches Die with the health left and the plant goes, like
// any other nut.
[HarmonyPatch(typeof(Plant), nameof(Plant.Die))]
public class Infinut_PlantDie_Patch
{
    public static bool Prefix(ref Plant __instance)
    {
        if (__instance == null || __instance.mDead || __instance.mPlantHealth > 0)
        {
            return true;
        }

        var controller = CustomPlantBehaviorController.GetFor(__instance)?.TryCast<InfinutBehaviorController>();
        if (controller == null)
        {
            return true;
        }

        controller.OnDestroyed();
        return false;
    }
}
