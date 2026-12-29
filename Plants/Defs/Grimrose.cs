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

// Plant Food (planting it on itself): wiki: drags the strongest grounded zombie on the lawn under (only 600 against
// Gargantuar / machines), keeps its stamens. Built as said.
[RegisterTypeInIl2Cpp]
public class GrimroseDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // PvZ2's GRIMROSE_UNDERZOMBIE_EFFECT (the thorns that rise under the victim), ripped into the plant's own bundle as
    // its own animated prefab (PvZRipTools plants.json "effects"). Loaded once here, instantiated on the victim by
    // GrimroseBehaviorController. Stays null if the bundle is an older one without it (no thorns, no error).
    public static GameObject UnderZombiePrefab;
    private const string UnderZombiePrefabPath = "assets/plantrip/grimrose/models/default/effects/underzombie/underzombie.prefab";

    public GrimroseDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller, like Nightshade.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Grimrose", false);
        SetDescription("Grimrose picks the toughest zombie in its lane, grows a thorny vine under its feet and drags it down for good. Gargantuars are too big to drag and only get hurt. Then it withers away.", false);
        SetTooltip("Drags the toughest zombie in its lane under the ground (1800 damage, 600 to a Gargantuar), then is spent.", false);

        // PvZ2 GrimroseDefault: Cost 75, Hitpoints 300, PacketCooldown 20 (StartingCooldown 15), IsConsumable,
        // one "special" action, Damage 1800, trigger rect_grid 20 squares wide and 1 high (the whole lane).
        // PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec, same mapping as every other port here).
        m_seedCost = 75;
        m_versusCost = 75;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        // PvZ2 family: Conceal-mint.
        m_mintFamily = MintFamily.ConcealMint;

        SetSeedPacketImage(CompleteCollectionMod.GrimroseBundleId, "assets/plantrip/grimrose/spr_seedpacket_grimrose.png");
        SetPreviewImage(CompleteCollectionMod.GrimroseBundleId, "assets/plantrip/grimrose/spr_seedpacket_grimrose.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Grimrose_Default",
            AssetBundleId = CompleteCollectionMod.GrimroseBundleId,
            SkinPrefabId = "assets/plantrip/grimrose/models/default/plant/grimrose.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code: they are PlaySound Animation Events baked into the clips from the PAM.

        LoadUnderZombiePrefab();

        PlantSeedType = m_seedType;
    }

    private static void LoadUnderZombiePrefab()
    {
        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.GrimroseBundleId, UnderZombiePrefabPath, prefab => UnderZombiePrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[Grimrose] underzombie prefab not loaded, the thorns are skipped: {e.Message}");
        }
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GrimroseBehaviorController>();
    }
}

// Clips (30 fps): "idle" (loops, the Animator default) -> [a zombie in the lane] "attack_start" (18 frames) ->
// "attack_loop" (6 frames, loops while the vine travels) -> "attack_end" (42 frames; the PAM's use_action at +17 is the kill,
// baked as an ExecuteAttack event) -> "disappear" (31 frames; the plant is removed at its end, an OwnerDie event). The
// Animator does attack_start -> attack_loop and attack_end -> disappear by itself (PvZBundleBuilder, case "grimrose");
// the code starts the clips that have to wait: attack_start when a zombie is in the lane, attack_end after the vine
// has had its time. PvZ2's beam that stretches from the plant to the zombie (GRIMROSE_CONNECT_BEAM) is not done.
// Every delay is counted in game ticks, so it follows the game speed.
[RegisterTypeInIl2Cpp]
public class GrimroseBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // PvZ2 Damage 1800; the wiki: Gargantuars and mechanical zombies are not dragged, they take 600 (level 1) instead.
    private const int KillDamage = 1800;
    private const int BigZombieDamage = 600;

    // attack_start is 18 frames (~60 ticks); the vine then loops for as long as the beam takes at PvZ2's StretchSpeed
    // 1200 px/s (12 board px a tick), at least this long.
    private const int StartTicks = 63;
    private const int MinLoopTicks = 30;

    private const int CheckInterval = 10;

    // Safety net: if the OwnerDie event never comes, remove the plant after this long.
    private const int GiveUpTicks = 1000;

    // Only zombies on the lawn count (they spawn off-screen to the right).
    private const int LastColumnIndex = 8;
    private const float RightEdgeSlack = 60f;

    private enum State
    {
        Idle,
        Winding,
        Striking,
    }

    private State state = State.Idle;
    private int stateTicks;
    private int ticks;
    private int windTicks;
    private bool skinApplied;

    #endregion

    #region Constructors

    public GrimroseBehaviorController(IntPtr pointer) : base(pointer)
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

        ticks++;
        stateTicks++;

        switch (state)
        {
            case State.Idle:
                if (ticks % CheckInterval != 0)
                {
                    return;
                }

                var target = FindTarget();
                if (target != null)
                {
                    float distance = System.Math.Max(0f, target.mPosX - Plant.mX);
                    windTicks = StartTicks + System.Math.Max(MinLoopTicks, (int)(distance / 12f));
                    state = State.Winding;
                    stateTicks = 0;
                    PlayAnimation("attack_start");
                }

                break;

            case State.Winding:
                if (stateTicks >= windTicks)
                {
                    state = State.Striking;
                    stateTicks = 0;
                    PlayAnimation("attack_end");
                }

                break;

            case State.Striking:
                if (stateTicks >= GiveUpTicks)
                {
                    stateTicks = int.MinValue;
                    Plant.Die();
                }

                break;
        }
    }

    // ExecuteAttack event on attack_end's use_action frame: the vine takes the nearest zombie of the lane.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (state != State.Striking)
        {
            return;
        }

        var victim = FindTarget();
        if (victim == null)
        {
            return;
        }

        bool big = victim.mZombieType == ZombieType.Gargantuar || victim.mZombieType == ZombieType.RedeyeGargantuar;
        victim.TakeDamage(big ? BigZombieDamage : KillDamage, DamageFlags.HitsShieldAndBody);

        var prefab = GrimroseDefinition.UnderZombiePrefab;
        if (prefab != null && victim.mController != null)
        {
            // The thorns' rise is "animation" (16 frames at 30 fps).
            ZombieClipEffect.SpawnHit(victim, prefab, 1.2f, "animation");
        }
    }

    // PvZ2 wiki: "drags the strongest grounded zombie in the lane". The living zombie of its lane on the lawn with the most
    // health (body + helmet + shield), ties to the one closest to the plant; not balloons (airborne), vehicles on rails,
    // scenery or bosses.
    private Zombie FindTarget()
    {
        if (Board == null)
        {
            return null;
        }

        float edge = Board.GridToPixelX(LastColumnIndex, Plant.mRow) + RightEdgeSlack;
        float plantRight = Plant.mX;
        Zombie best = null;
        float bestHealth = -1f;
        float bestX = float.MaxValue;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || entry.Row != Plant.mRow || entry.Right <= plantRight || entry.Left > edge)
            {
                continue;
            }

            var type = entry.Zombie.mZombieType;
            if (type == ZombieType.Zamboni || type == ZombieType.Bobsled || type == ZombieType.Boss
                || type == ZombieType.Catapult || type == ZombieType.Gravestone || type == ZombieType.Balloon)
            {
                continue;
            }

            float health = entry.Zombie.mBodyHealth + entry.Zombie.mHelmHealth + entry.Zombie.mShieldHealth;
            if (health > bestHealth || (health == bestHealth && entry.Left < bestX))
            {
                bestHealth = health;
                bestX = entry.Left;
                best = entry.Zombie;
            }
        }

        return best;
    }

    public override void Reset()
    {
        base.Reset();

        state = State.Idle;
        stateTicks = 0;
        ticks = 0;
        windTicks = 0;
        skinApplied = false;
    }

    #endregion
}
