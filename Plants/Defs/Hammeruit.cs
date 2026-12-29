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

// Hammeruit - PvZ2 premium plant (12.0.1), checked against https://plantsvszombies.wiki.gg/wiki/Hammeruit and PLANTPROPERTIES.json
// (HammeruitDefault) + the ripped PAM (HAMMERUIT).
//
// Wiki vs code:
//  * 200 sun, recharge 10 s, 150 damage, hammer charge time 3 s, "3x1 AoE melee" -> same (Cost 200, PacketCooldown 10, Damage 150,
//    ChargeTime 3, AttackMultiplier [1, 1.5, 2]). Hitpoints: the data says 400 (the wiki infobox has no toughness line) -> 400.
//  * "Hammeruit charges its hammer the longer it waits to attack. The hammer attack can charge up to 2 times to deal increased
//    damage": "able to charge if there is no zombie in his attack area, dealing more damage next time he attacks"  -> DONE: while
//    nothing is in his attack area he charges; every 3 s of that the hammer is one charge higher (up to 2, the plant shows it: the
//    idle clips idle1_1 / idle1_2 / idle1_3 are the three charge levels) and his next blow does 150 x [1, 1.5, 2] = 150 / 225 /
//    300. A blow spends the charge (back to idle1_1); while zombies keep standing in the area he does not charge.
//  * Attack area: data RectTriggerRange {mX 10, mY -125, mWidth 85, mHeight 220} = "3x1": the plant's own lane and the one above
//    and below it, from 10 px in front of the plant's centre to 95 px (the same raw-pixel reading Nightshade uses) -> the blow
//    starts when a zombie is in that area and, when the hammer lands (use_action at +28 of the attackN clip), hits every zombie in it.
//  * The three attack clips attack1 / attack2 / attack3 (60 / 65 / 70 frames at 30 fps = 2.0 / 2.2 / 2.3 s) are the blows at charge
//    0 / 1 / 2 (each with its own sound, baked into the clip); the data's TimeBetweenAttacks 1 s is shorter than the clip, so the
//    next blow may start once the clip has played out.
//
// Not ported: Plant Food (the three-blow combo, 500 damage, and the shockwaves in three directions), the "instantly destroys grid
// items, barrels and stones" rule (the grid items here are not the ones he is meant to smash), the Enforce-mint boost, level-ups,
// Mastery, and the data's separate hit-rect for each shockwave. The idle2 fidget and the Plant Food / tube clips are not imported.
//
// Plant Food (planting it on itself): wiki: three slams of rising damage, shockwaves in three directions on the last
// (no numbers). Built: 300 / 600 / 900 and a 300 shockwave down three lanes (guesses).
[RegisterTypeInIl2Cpp]
public class HammeruitDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public HammeruitDefinition(IntPtr pointer) : base(pointer)
    {
        // Behaviour entirely from the controller (reach test, charge, blow), like Nightshade.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Hammeruit", false);
        SetDescription("Hammeruit smashes everything in front of it, in its own lane and the ones either side. The longer it waits without a zombie to hit, the harder the next blow: up to double damage after six seconds.", false);
        SetTooltip("Smashes zombies in a 3-lane area for 150 damage; the longer it waits, the harder it hits (up to 300).", false);

        // PvZ2 HammeruitDefault: Cost 200, Hitpoints 400, PacketCooldown 10 -> m_refreshTime 1000 (~100 ticks/sec).
        m_seedCost = 200;
        m_versusCost = 200;
        m_health = 400;

        m_refreshTime = 1000;
        m_versusBaseRefreshTime = 1000;
        m_versusSuddenDeathRefreshTime = 250;

        // PvZ2 family: Enforce-mint.
        m_mintFamily = MintFamily.EnforceMint;

        SetSeedPacketImage(CompleteCollectionMod.HammeruitBundleId, "assets/plantrip/hammeruit/spr_seedpacket_hammeruit.png");
        SetPreviewImage(CompleteCollectionMod.HammeruitBundleId, "assets/plantrip/hammeruit/spr_seedpacket_hammeruit.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Hammeruit_Default",
            AssetBundleId = CompleteCollectionMod.HammeruitBundleId,
            SkinPrefabId = "assets/plantrip/hammeruit/models/default/plant/hammeruit.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // The blow sounds are PlaySound Animation Events baked into the attackN clips from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<HammeruitBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class HammeruitBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    public const int BaseDamage = 150;

    // PvZ2 AttackMultiplier [1, 1.5, 2], ChargeTime 3 s (~100 ticks a second).
    private static readonly float[] ChargeMultipliers = { 1f, 1.5f, 2f };
    private const int MaxCharge = 2;
    private const int ChargeTicks = 300;

    // attack1 / attack2 / attack3 are 60 / 65 / 70 frames at 30 fps: the next blow may start once the clip is over.
    private static readonly int[] AttackClipTicks = { 200, 217, 233 };

    // The attack area, relative to the plant's centre (RectTriggerRange mX 10, mWidth 85), and lanes either side of its own.
    private const float ReachLeft = 10f;
    private const float ReachRight = 95f;
    private const int LaneSpread = 1;

    private const int CheckInterval = 5;

    // How often a charged hammer checks that the Animator is still showing its charged pose.
    private const int PoseCheckInterval = 50;

    private int tick;
    private int chargeTicks;
    private int charge;

    // Counts up from the start of a blow; the area is not examined while the blow's clip is playing.
    private int blowTicks = int.MaxValue;
    private int blowCharge;

    private bool skinApplied;
    private bool reachKnown;
    private float reachLeft;
    private float reachRight;

    #endregion

    #region Constructors

    public HammeruitBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // Many plants on a lawn must stay cheap (see Nightshade): the zombie scan is the board's shared per-frame ZombieSnapshot and the
    // area is only looked at every few ticks.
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

        // A blow is playing: nothing to decide until its clip has played out.
        if (blowTicks < AttackClipTicks[blowCharge])
        {
            blowTicks++;
            return;
        }

        if (tick % CheckInterval != 0 || Board == null)
        {
            return;
        }

        bool zombieInArea = HasZombieInArea();

        if (zombieInArea)
        {
            blowCharge = charge;
            blowTicks = 0;
            chargeTicks = 0;
            charge = 0;
            PlayAnimation($"attack{blowCharge + 1}");
            return;
        }

        // Nothing to hit: the hammer charges (every CheckInterval ticks counts CheckInterval).
        if (charge < MaxCharge)
        {
            chargeTicks += CheckInterval;
            if (chargeTicks >= ChargeTicks)
            {
                chargeTicks = 0;
                charge++;
                PlayAnimation($"idle1_{charge + 1}");
            }
        }

        // The game's own idle calls and its transitions can knock the charged pose back to the plain idle: put it back.
        if (charge > 0 && tick % PoseCheckInterval < CheckInterval && !IsCustomAnimationActive($"idle1_{charge + 1}"))
        {
            PlayAnimation($"idle1_{charge + 1}");
        }
    }

    // ExecuteAttack event on the clip's use_action frame (+28): the hammer lands.
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (Board == null || blowTicks >= AttackClipTicks[blowCharge])
        {
            return;
        }

        int damage = (int)(BaseDamage * ChargeMultipliers[blowCharge]);
        foreach (var zombie in ZombiesInArea())
        {
            if (!zombie.IsDeadOrDying())
            {
                zombie.TakeDamage(damage, DamageFlags.HitsShieldAndBody);
            }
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
        reachLeft = centerX + ReachLeft;
        reachRight = centerX + ReachRight;
        reachKnown = true;
    }

    private bool HasZombieInArea()
    {
        EnsureReach();
        int row = Plant.mRow;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && Math.Abs(entry.Row - row) <= LaneSpread && entry.Left < reachRight && entry.Right > reachLeft)
            {
                return true;
            }
        }

        return false;
    }

    private List<Zombie> ZombiesInArea()
    {
        var result = new List<Zombie>();
        EnsureReach();
        int row = Plant.mRow;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && Math.Abs(entry.Row - row) <= LaneSpread && entry.Left < reachRight && entry.Right > reachLeft)
            {
                result.Add(entry.Zombie);
            }
        }

        return result;
    }

    public override void Reset()
    {
        base.Reset();

        tick = 0;
        chargeTicks = 0;
        charge = 0;
        blowTicks = int.MaxValue;
        blowCharge = 0;
        skinApplied = false;
        reachKnown = false;
    }

    #endregion
}
