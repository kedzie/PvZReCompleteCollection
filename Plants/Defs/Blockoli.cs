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

// Blockoli - PvZ2 premium plant, checked against https://plantsvszombies.wiki.gg/wiki/Blockoli and PLANTPROPERTIES.json (BlockoliDefault)
// + the ripped PAM (BLOCKOLI).
//
// Wiki vs code:
//  * 150 sun, recharge 15 s, 6000 toughness, 95 damage, 3 s stun (data: Cost 150, PacketCooldown 15, Hitpoints 6000, ShieldSmashStunDuration 3,
//    Damage 95)                                                            -> same.
//  * "He slams his floret shields when zombies enter his range ... Afterward he enters a cooling state and can't attack until it ends. He
//    recovers immediately if no zombies remain in range" (data: ShieldSmashCooldown 13, trigger rect {10, -120, 100, 210}, damage rect
//    {10, -120, 115, 210})                                                  -> DONE: while a zombie is in his area (from 10 px in front of his
//    middle to 125 px, his own lane and the lane above and below - "reach similar to Snapdragon and Cold Snapdragon", 3 lanes) he plays
//    attack_start (57 frames at 30 fps = 1.9 s); on its marker (use_action at +35, the slam, with the dust cloud drawn in the clip itself)
//    every zombie in the area takes 95 damage and is stunned 3 s (the game's butter immobiliser, Zombie.ApplyButter, as Stunion /
//    Stallia). Then he waits in attack_loop (the florets stay shut) for the 13 s cooldown: if zombies are still in range when it is over he
//    slams again; if the area is empty at any moment of it he plays attack_end at once and is ready again (the wiki's "recovers
//    immediately").
//  * "He is immune to the special abilities of Fisherman Zombie and Excavator Zombie. He can still be moved by ..." -> not in Replanted.
//
// Not ported: Plant Food (the shield-wide shockwave, the BLOCKOLI_SHOCKWAVE_FX art is Plant Food's), the Reinforce-mint boost, the clips of
// his "shield" look (idle_with_shield / attack_shield_*: a Reinforce-mint / Plant Food state), First Aid (heals plants by the wall-nut rule is
// not wired), level-ups, Mastery. The idle2 fidget and the Plant Food / tube clips are not imported. Blockoli is "currently unavailable"
// in PvZ2 itself (event-only), which does not matter here.
//
// Plant Food (planting it on itself): wiki: swings for 285 and a stun over 3x3, then two shields of 8000 that change
// looks at 4000. Built as said (3 s stun guessed); the half-worn shield look is not ported.
[RegisterTypeInIl2Cpp]
public class BlockoliDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public BlockoliDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (reach test, slam, cooldown), like Hammeruit.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Blockoli", false);
        SetDescription("Blockoli is a very big wall with a very bad attitude. When zombies come into reach he slams his floret shields down on them, hurting and stunning everything in front of him, then rests behind his shields before the next slam.", false);
        SetTooltip("6000 health. Slams zombies in 3 lanes for 95 damage and a 3 second stun, then cools down for 13 seconds.", false);

        // PvZ2 BlockoliDefault: Cost 150, Hitpoints 6000, PacketCooldown 15 -> m_refreshTime 1500 (~100 ticks/sec).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 6000;

        m_refreshTime = 1500;
        m_versusBaseRefreshTime = 1500;
        m_versusSuddenDeathRefreshTime = 375;

        // PvZ2 family: Reinforce-mint.
        m_mintFamily = MintFamily.ReinforceMint;

        SetSeedPacketImage(CompleteCollectionMod.BlockoliBundleId, "assets/plantrip/blockoli/spr_seedpacket_blockoli.png");
        SetPreviewImage(CompleteCollectionMod.BlockoliBundleId, "assets/plantrip/blockoli/spr_seedpacket_blockoli.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Blockoli_Default",
            AssetBundleId = CompleteCollectionMod.BlockoliBundleId,
            SkinPrefabId = "assets/plantrip/blockoli/models/default/plant/blockoli.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The slam sounds are PlaySound Animation Events baked into the attack clips from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<BlockoliBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class BlockoliBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    public const int SlamDamage = 95;

    // PvZ2: ShieldSmashStunDuration 3 s, ShieldSmashCooldown 13 s (~100 ticks a second).
    private const int StunTicks = 300;
    private const int CooldownTicks = 1300;

    // attack_start is 57 frames at 30 fps = 190 ticks; after it the clip exits into attack_loop.
    private const int SlamClipTicks = 190;

    // The area, relative to the plant's middle: the trigger rect {mX 10, mWidth 100} and the damage rect {mX 10, mWidth 115}, and the lane
    // above and below his own (mY -120, mHeight 210 = three 100 px lanes).
    private const float TriggerLeft = 10f;
    private const float TriggerRight = 110f;
    private const float DamageRight = 125f;
    private const int LaneSpread = 1;

    private const int CheckInterval = 5;

    // How often the shut-florets pose is checked while he cools down.
    private const int PoseCheckInterval = 50;

    private enum Phase
    {
        Ready,
        Slamming,
        Cooling,
    }

    private Phase phase = Phase.Ready;
    private int tick;
    private int ticksSinceSlam;
    private bool skinApplied;

    #endregion

    #region Constructors

    public BlockoliBehaviorController(IntPtr pointer) : base(pointer)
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

        tick++;

        if (phase != Phase.Ready)
        {
            ticksSinceSlam++;
        }

        if (phase == Phase.Slamming && ticksSinceSlam >= SlamClipTicks)
        {
            // attack_start has played out and exited into attack_loop.
            phase = Phase.Cooling;
        }

        if (tick % CheckInterval != 0 || Board == null || phase == Phase.Slamming)
        {
            return;
        }

        bool zombieInReach = AnyZombieInArea(TriggerRight);

        if (phase == Phase.Ready)
        {
            if (zombieInReach)
            {
                Slam();
            }

            return;
        }

        // Cooling.
        if (!zombieInReach)
        {
            // "He recovers immediately if no zombies remain in range."
            phase = Phase.Ready;
            PlayAnimation("attack_end");
            return;
        }

        if (ticksSinceSlam >= CooldownTicks)
        {
            Slam();
            return;
        }

        // The Animator can be knocked off the shut-florets loop (the game's own idle calls): put it back.
        if (tick % PoseCheckInterval < CheckInterval && !IsCustomAnimationActive("attack_loop"))
        {
            PlayAnimation("attack_loop");
        }
    }

    private void Slam()
    {
        phase = Phase.Slamming;
        ticksSinceSlam = 0;
        PlayAnimation("attack_start");
    }

    // ExecuteAttack event on the clip's use_action frame (+35): the slam lands.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (Board == null || phase != Phase.Slamming)
        {
            return;
        }

        foreach (var zombie in ZombiesInArea(DamageRight))
        {
            if (zombie.IsDeadOrDying())
            {
                continue;
            }

            zombie.TakeDamage(SlamDamage, DamageFlags.HitsShieldAndBody);
            ZombieStun.Apply(zombie, StunTicks);
        }
    }

    private bool AnyZombieInArea(float right)
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX + TriggerLeft;
        float rightEdge = centerX + right;
        int row = Plant.mRow;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && Math.Abs(entry.Row - row) <= LaneSpread && entry.Left < rightEdge && entry.Right > left)
            {
                return true;
            }
        }

        return false;
    }

    private List<Zombie> ZombiesInArea(float right)
    {
        var result = new List<Zombie>();
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        float left = centerX + TriggerLeft;
        float rightEdge = centerX + right;
        int row = Plant.mRow;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && Math.Abs(entry.Row - row) <= LaneSpread && entry.Left < rightEdge && entry.Right > left)
            {
                result.Add(entry.Zombie);
            }
        }

        return result;
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Ready;
        tick = 0;
        ticksSinceSlam = 0;
        skinApplied = false;
    }

    #endregion
}
