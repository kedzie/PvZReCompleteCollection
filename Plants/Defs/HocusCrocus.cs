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

// Hocus Crocus - PvZ2 plant (8.6.1), checked against https://plantsvszombies.wiki.gg/wiki/Hocus_Crocus and PLANTPROPERTIES.json
// (HocusCrocusDefault) + the ripped PAM (HOCUS_CROCUS, HOCUS_CROCUS_ATTACK, HOCUS_CROCUS_BOLT).
//
// Wiki vs code:
//  * 200 sun, recharge 20 s, 300 HP, family Enchant-mint                       -> same. (The data says Cost 75 / PacketCooldown 60: an
//    older balance pass; the wiki has the current numbers.)
//  * "teleports the leftmost zombie back to the beginning of the lawn in a similar manner to Thyme Warp, with each teleportation
//    also dealing damage" - Damage 100, "Magic Recharge 15 seconds"              -> DONE: every 15 s she picks the zombie closest to
//    the house (smallest x on the lawn), a bolt links her to it, it takes 100 damage, vanishes and re-appears in the ninth column
//    (the shared ZombieWarp / WarpEffect machinery of Thyme Warp, without the healing). Data: TeleportInitialDelay 0.5 s (the
//    attack clip's lead-in), TeleportBeamDecayDelay 0.3 s (the bolt's life), TimeZombieGone 1 s.
//  * "Hocus Crocus cannot teleport or even damage Healer Zombies, Zombie Medusas and Magician Zombies, and won't target them" and
//    "cannot teleport any animal zombie"                                       -> none of those zombies exist in Replanted. What the
//    Thyme Warp port leaves alone (gravestones, the boss, bungees, Zambonis, catapults, diggers, mind-controlled zombies, zombies
//    not on the lawn yet) she leaves alone too.
//  * "Do not plant more than two in Last Stand, they all target the same zombie" -> two of her can pick the same zombie in the same
//    tick; the second finds it already warping (IsWarping) and takes the next one.
//
// Not ported: Plant Food (up to three zombies at once), the Enchant-mint boost, level-ups, Mastery, her voice line ("Hocus!") unless
// it is in the PAM (it is baked from there, not played from code).
//
// Plant Food (planting it on itself): wiki: teleports several of the leftmost zombies back to the start (count by
// level). Built: 4 (guess).
[RegisterTypeInIl2Cpp]
public class HocusCrocusDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The bolt that links her to the zombie (HOCUS_CROCUS_BOLT, clip "animation") and the burst at her own feet (HOCUS_CROCUS_ATTACK).
    public static GameObject BoltPrefab;
    public static GameObject BurstPrefab;

    public HocusCrocusDefinition(IntPtr pointer) : base(pointer)
    {
        // Fires from a launch counter that only polls: the controller keeps the 15 s recharge itself.
        m_subClass = PlantSubClass.Shooter;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Hocus Crocus", false);
        SetDescription("Hocus Crocus magics the zombie closest to your house all the way back to the other end of the lawn - and it never feels a thing, except a little pain.", false);
        SetTooltip("Teleports the leftmost zombie back to the ninth column, hurting it on the way.", false);

        // Wiki: 200 sun, recharge 20 s. PacketCooldown 20 -> m_refreshTime 2000 (~100 ticks/sec, same mapping as every other port).
        m_seedCost = 200;
        m_versusCost = 200;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        // Polls twice a second; the controller's own timer is the 15 s magic recharge.
        m_launchRate = 50;

        m_mintFamily = MintFamily.EnchantMint;

        SetSeedPacketImage(CompleteCollectionMod.HocusCrocusBundleId, "assets/plantrip/hocus_crocus/spr_seedpacket_hocus_crocus.png");
        SetPreviewImage(CompleteCollectionMod.HocusCrocusBundleId, "assets/plantrip/hocus_crocus/spr_seedpacket_hocus_crocus.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "HocusCrocus_Default",
            AssetBundleId = CompleteCollectionMod.HocusCrocusBundleId,
            SkinPrefabId = "assets/plantrip/hocus_crocus/models/default/plant/hocus_crocus.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // Both effect copies are optional: a bundle without them just plays no art, the teleport still happens.
        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.HocusCrocusBundleId,
                "assets/plantrip/hocus_crocus/models/default/effects/bolt/bolt.prefab",
                prefab => BoltPrefab = prefab);
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.HocusCrocusBundleId,
                "assets/plantrip/hocus_crocus/models/default/effects/attack/attack.prefab",
                prefab => BurstPrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[HocusCrocus] effect prefabs not loaded, the bolt is not drawn: {e.Message}");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<HocusCrocusBehaviorController>();
    }
}

// The "attack" clip carries a PAM use_action marker (the bundle build bakes an ExecuteAttack event on that frame): the bolt leaves her
// then, so it follows the game speed. A plant the animation event never reaches still fires after FallbackTicks.
[RegisterTypeInIl2Cpp]
public class HocusCrocusBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki: "Magic Recharge 15 seconds" (~100 ticks/sec). The launch counter polls every m_launchRate ticks.
    private const int RechargeTicks = 1500;
    private const int PollTicks = 50;

    // Wiki: Damage 100 per teleportation.
    private const int TeleportDamage = 100;

    // PvZ2: TeleportBeamDecayDelay 0.3 s of beam, TimeZombieGone 1 s.
    private const int OutTicks = 30;
    private const int GoneTicks = 100;

    // The attack clip is 72 frames at 30 fps = 2.4 s; if its event has not fired this long after it started, fire anyway, and
    // do not start another cast before the clip has played out.
    private const int FallbackTicks = 150;
    private const int ClipTicks = 250;

    // Where the bolt leaves her, in board pixels from the plant's feet-centre. Tune by eye in game.
    private const float MouthDx = 20f;
    private const float MouthDy = 67f;   // was 70; the art's ground line was re-pinned to her resting pose (8 art px = 3 board px lower)

    // World units per board pixel at unit board scale (same GameAssembly constant ZombieClipEffect uses).
    private const float WorldPerBoardPixel = 2.82f;

    private int cooldown;
    private int castTicks;
    private Zombie pending;

    #endregion

    #region Constructors

    public HocusCrocusBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (cooldown > 0)
        {
            cooldown = Math.Max(0, cooldown - PollTicks);
        }

        if (cooldown > 0 || castTicks > 0)
        {
            return;
        }

        var target = ZombieWarp.FindLeftmost(Board);
        if (target == null)
        {
            return;
        }

        pending = target;
        castTicks = 1;
        PlayAnimation("attack");
    }

    // The clip's own marker: the bolt leaves her.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();
        Cast();
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (castTicks <= 0)
        {
            return;
        }

        castTicks++;
        if (pending != null && castTicks >= FallbackTicks)
        {
            Cast();
        }

        if (castTicks >= ClipTicks)
        {
            castTicks = 0;
            pending = null;
        }
    }

    private void Cast()
    {
        var target = pending;
        pending = null;
        if (target == null || target.IsDeadOrDying() || ZombieWarp.IsWarping(target))
        {
            // Gone while she was casting (or another Hocus Crocus got it): the spell fizzles; try again at the next poll.
            return;
        }

        // The bolt first (it links her to the zombie where it stands), then the zombie leaves.
        if (HocusCrocusDefinition.BoltPrefab != null)
        {
            ZombieClipEffect.Spawn(target, HocusCrocusDefinition.BoltPrefab, "animation", 1f, MouthWorldPosition(), 1f, null, ZombieClipEffect.TorsoHeight);
        }

        // The poof of smoke where the zombie stood (the PAM's fumeshroom_appear, 46 frames).
        if (HocusCrocusDefinition.BurstPrefab != null)
        {
            ZombieClipEffect.Spawn(target, HocusCrocusDefinition.BurstPrefab, "fumeshroom_appear", 1.6f);
        }

        ZombieWarp.Teleport(Board, target, OutTicks, GoneTicks, TeleportDamage);
        cooldown = RechargeTicks;
    }

    // The mouth in world space: the plant's controller object sits at the plant's feet-centre.
    private Vector3? MouthWorldPosition()
    {
        var controllerObject = Plant?.mController?.gameObject;
        if (controllerObject == null)
        {
            return null;
        }

        float boardScale = controllerObject.transform.parent != null ? controllerObject.transform.parent.lossyScale.x : 1f;
        float world = WorldPerBoardPixel * boardScale;
        return controllerObject.transform.position + new Vector3(MouthDx * world, MouthDy * world, 0f);
    }

    public override void Reset()
    {
        base.Reset();

        cooldown = 0;
        castTicks = 0;
        pending = null;
    }

    #endregion
}
