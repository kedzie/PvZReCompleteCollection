using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Toadstool - PvZ2 plant (Enlighten-mint), checked against https://plantsvszombies.wiki.gg/wiki/Toadstool, PLANTPROPERTIES.json
// (ToadstoolDefault) and the ripped PAMs (TOADSTOOL, TOADSTOOL_TONGUE_*).
//
// Wiki vs code:
//  * 200 sun, recharge 5 s, 300 toughness, chews for 30 s, reach 3 tiles ahead       -> same.
//  * "Its tongue grabs the zombie in front, pulls it in and eats it; an eaten zombie gives 50 sun" -> DONE: the tongue stretches out to the
//    nearest zombie of its lane, drags it back to the mouth, swallows it (it is gone, no loot) and drops 50 sun; then he chews.
//  * "Gargantuars and the big machines are attacked but not eaten (50 damage)"        -> DONE: the tongue lashes them for 50, no pull, no chewing.
//    GUESS: once every 3 s.
// Plant Food (wiki: up to 4 random zombies of a 5x3 area, sun for each)                -> same, no chewing after.
// Not ported: Enlighten-mint boost, level-ups, Mastery.
//
// Plant Food: wiki: eats up to 4 random zombies in a 5x3 area, sun for each. Built as said (four tongues at once).
[RegisterTypeInIl2Cpp]
public class ToadstoolDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public static GameObject TongueTipPrefab;
    public static GameObject TongueBasePrefab;

    public ToadstoolDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Toadstool", false);
        SetDescription("Toadstool shoots out a tongue, drags a zombie in and swallows it whole. Then he needs a long sit down.", false);
        SetTooltip("Pulls a zombie in with his tongue and eats it for 50 sun. Chews for 30 seconds.", false);

        PlantSetup.Stats(this, 200, 300, 500, MintFamily.EnlightenMint);

        string bundle = CompleteCollectionMod.ToadstoolBundleId;
        PlantSetup.Art(this, bundle, "toadstool", "Toadstool_Default");
        PlantSetup.Effect(bundle, "toadstool", "tongue_tip", p => TongueTipPrefab = p);
        PlantSetup.Effect(bundle, "toadstool", "tongue_base", p => TongueBasePrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ToadstoolBehaviorController>();
    }
}

// Clips: idle (default); attack_open_loop (mouth open, the tongue out; held), attack_swallow (the gulp), "attack_loop chew" (chewing; held).
[RegisterTypeInIl2Cpp]
public class ToadstoolBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int ReachOut = 15;        // ticks for the tongue to reach the zombie
    private const int PullTicks = 45;       // ticks to drag it back
    private const int ChewTicks = 3000;
    private const int LashRecover = 300;    // after lashing a zombie he cannot eat
    private const int LashDamage = 50;
    private const float Reach = 3.2f * 80f;

    // Where the mouth is, in art pixels (x right, up) from the plant's anchor. Tune by eye.
    private const float MouthX = 25f;
    private const float MouthUp = 75f;

    private sealed class Tongue
    {
        public Zombie Zombie;
        public LinkArt Link;
        public GameObject Tip;
        public float StartX;
        public bool Swallows;
    }

    private readonly List<Tongue> tongues = new();
    private int tick;
    private int busy;       // > 0: the tongues are out, counts up
    private int rest;       // chewing or recovering
    private bool chewing;

    #endregion

    public ToadstoolBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        tick++;

        if (busy > 0)
        {
            StepTongues();
            return;
        }

        if (rest > 0)
        {
            rest--;
            if (rest == 0)
            {
                EndChewing();
            }
            else if (chewing && tick % 20 == 0 && !IsCustomAnimationActive("attack_loop chew") && !IsCustomAnimationActive("attack_swallow"))
            {
                PlayAnimation("attack_loop chew");
            }

            return;
        }

        if (tick % 10 != 0)
        {
            return;
        }

        var target = Nearest();
        if (target != null)
        {
            Grab(target);
            PlayAnimation("attack_open_loop");
        }
    }

    // The nearest zombie ahead in the lane, within reach.
    private Zombie Nearest()
    {
        float plantX = Plant.mX;
        Zombie best = null;
        float bestLeft = float.MaxValue;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == Plant.mRow && entry.Right > plantX + 30f && entry.Left < plantX + 80f + Reach
                && entry.Left < bestLeft)
            {
                best = entry.Zombie;
                bestLeft = entry.Left;
            }
        }

        return best;
    }

    // One tongue out to 'zombie'.
    private void Grab(Zombie zombie)
    {
        bool swallows = !PlantSetup.IsBig(zombie.mZombieType);
        int order = PlantArt.Order(Board, zombie.mRow);
        tongues.Add(new Tongue
        {
            Zombie = zombie,
            Swallows = swallows,
            StartX = zombie.mPosX,
            Link = LinkArt.Create(ToadstoolDefinition.TongueBasePrefab, Plant, order),
            Tip = PlantArt.Create(ToadstoolDefinition.TongueTipPrefab, Plant, order + 1),
        });
        busy = Math.Max(busy, 1);
    }

    private void StepTongues()
    {
        var mouth = PlantEffectSpawner.ArtPoint(Plant, MouthX, MouthUp);
        busy++;

        if (busy == ReachOut)
        {
            foreach (var tongue in tongues)
            {
                if (tongue.Zombie.IsDeadOrDying())
                {
                    continue;
                }

                tongue.StartX = tongue.Zombie.mPosX;
                if (tongue.Swallows)
                {
                    ZombieEffects.Attach(tongue.Zombie, new TonguePull(tongue.Zombie.mPosX, Plant.mX + 10f, PullTicks));
                }
                else
                {
                    tongue.Zombie.TakeDamage(LashDamage, DamageFlags.HitsShieldAndBody);
                }
            }
        }

        if (mouth != null)
        {
            float out01 = Mathf.Clamp01((float)busy / ReachOut);
            foreach (var tongue in tongues)
            {
                var end = PlantArt.ZombiePoint(tongue.Zombie);
                if (end != null && !tongue.Zombie.IsDeadOrDying())
                {
                    var reach = Vector3.Lerp(mouth.Value, end.Value, out01);
                    tongue.Link?.Set(mouth.Value, reach);
                    if (tongue.Tip != null)
                    {
                        var along = reach - mouth.Value;
                        tongue.Tip.transform.position = reach;
                        tongue.Tip.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
                    }
                }
                else
                {
                    Withdraw(tongue);
                }
            }
        }

        if (busy >= ReachOut + PullTicks)
        {
            Swallow();
        }
    }

    private void Swallow()
    {
        int eaten = 0;
        foreach (var tongue in tongues)
        {
            Drop(tongue);
            if (tongue.Swallows && tongue.Zombie != null && !tongue.Zombie.IsDeadOrDying())
            {
                tongue.Zombie.DieNoLoot();
                Board.AddCoin(Plant.mX, Plant.mY, CoinType.LargeSun, CoinMotion.FromPlant);
                eaten++;
            }
        }

        tongues.Clear();
        busy = 0;

        if (eaten > 0)
        {
            chewing = true;
            rest = ChewTicks;
            PlayAnimation("attack_swallow");
        }
        else
        {
            rest = LashRecover;
            ReturnToDefaultState();
        }
    }

    private void EndChewing()
    {
        if (chewing)
        {
            chewing = false;
            ReturnToDefaultState();
        }
    }

    // Plant Food: up to four zombies of the 5x3 area ahead, all at once; he chews for none of it.
    internal void Gobble(int count)
    {
        if (Board == null || busy > 0)
        {
            return;
        }

        float plantX = Plant.mX;
        var near = ZombieSnapshot.Get(Board)
            .Where(e => e.Targetable && Math.Abs(e.Row - Plant.mRow) <= 1 && !PlantSetup.IsBig(e.Zombie.mZombieType)
                        && e.Right > plantX - 40f && e.Left < plantX + 5 * 80f)
            .OrderBy(_ => UnityEngine.Random.value)
            .Take(count)
            .Select(e => e.Zombie)
            .ToList();
        if (near.Count == 0)
        {
            return;
        }

        chewing = false;
        rest = 0;
        foreach (var zombie in near)
        {
            Grab(zombie);
        }

        PlayAnimation("attack_open_loop");
    }

    // The tongue's art goes; the zombie stays as it is.
    private static void Withdraw(Tongue tongue)
    {
        tongue.Link?.Discard();
        if (tongue.Tip != null)
        {
            UnityEngine.Object.Destroy(tongue.Tip);
            tongue.Tip = null;
        }
    }

    private static void Drop(Tongue tongue)
    {
        Withdraw(tongue);
        if (tongue.Zombie != null && ZombieEffects.TryGet<TonguePull>(tongue.Zombie, out var pull))
        {
            pull.Release();
        }
    }

    private void DropAll()
    {
        foreach (var tongue in tongues)
        {
            Drop(tongue);
        }

        tongues.Clear();
        busy = 0;
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        DropAll();
    }

    public override void Reset()
    {
        base.Reset();
        DropAll();
        tick = 0;
        rest = 0;
        chewing = false;
    }

    #endregion
}

// A zombie on a tongue: dragged along its lane from where it was caught to the mouth. It neither walks nor chews meanwhile.
internal sealed class TonguePull : ZombieEffect
{
    private readonly float from;
    private readonly float to;
    private readonly int ticks;
    private int age;

    public TonguePull(float from, float to, int ticks)
    {
        this.from = from;
        this.to = to;
        this.ticks = ticks;
    }

    public override bool IsBlocking => true;

    public override string Kind => "mover";

    public void Release() => Done = true;

    public override void OnTick(Zombie zombie)
    {
        age++;
        zombie.mPosX = Mathf.Lerp(from, to, Mathf.Clamp01((float)age / ticks));

        // The plant lets go (or swallows) before this; a plant that is gone leaves the zombie where it is.
        if (age > ticks + 5)
        {
            Done = true;
        }
    }
}
