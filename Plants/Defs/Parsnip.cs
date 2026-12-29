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

// Parsnip - PvZ2 plant (Enforce-mint), checked against https://plantsvszombies.wiki.gg/wiki/Parsnip, PLANTPROPERTIES.json
// (ParsnipDefault) and the ripped PAM (PARSNIP).
//
// Wiki vs code:
//  * 150 sun, recharge 5 s, 300 toughness, 80 damage once a second to the zombie in front -> same.
//  * "When it has taken all it can, it rushes down the lane snipping each zombie" (300 a snip, 2-3 snips) -> DONE: nearly eaten through,
//    it stops taking damage, runs to the right edge doing 600 to every zombie it passes, and is gone.
// Plant Food (wiki: knockback) -> 300 and a shove to everything in the three tiles ahead (GUESS: numbers).
// Not ported: Enforce-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class ParsnipDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public ParsnipDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Parsnip", false);
        SetDescription("Parsnip snips at whatever stands in front. Chew through him and he takes it personally, all the way down the lane.", false);
        SetTooltip("Snips the zombie in front. When nearly eaten, charges down the lane.", false);

        PlantSetup.Stats(this, 150, 300, 500, MintFamily.EnforceMint);

        PlantSetup.Art(this, CompleteCollectionMod.ParsnipBundleId, "parsnip", "Parsnip_Default");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ParsnipBehaviorController>();
    }
}

// Clips: idle (default), "attack" (the snip, on its marker; exits into idle), "attack_run" (the charge; held).
[RegisterTypeInIl2Cpp]
public class ParsnipBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int SnipDamage = 80;
    private const int CooldownTicks = 100;
    private const int FailsafeTicks = 95;

    // Health left at which he charges.
    private const int LastStand = 60;
    private const int RushDamage = 600;
    private const float RushSpeed = 5f;      // board px a tick

    private int cooldown = 30;
    private int cast;
    private bool snipped;
    private float rushed = -1f;              // board px run so far; -1 = not charging
    private Transform art;
    private Vector3 artHome;
    private readonly HashSet<IntPtr> passed = new();

    #endregion

    public ParsnipBehaviorController(IntPtr pointer) : base(pointer)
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

        if (rushed >= 0f)
        {
            Run();
            return;
        }

        if (Plant.mPlantHealth <= LastStand)
        {
            StartRush();
            return;
        }

        if (cast > 0 && ++cast >= FailsafeTicks)
        {
            Snip();
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        if (InFront() != null)
        {
            cooldown = CooldownTicks;
            cast = 1;
            snipped = false;
            PlayAnimation("attack");
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (cast > 0)
        {
            Snip();
        }
    }

    private Zombie InFront()
    {
        float left = Plant.mX;
        Zombie nearest = null;
        float nearestLeft = float.MaxValue;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == Plant.mRow && entry.Right > left && entry.Left < left + 110f && entry.Left < nearestLeft)
            {
                nearest = entry.Zombie;
                nearestLeft = entry.Left;
            }
        }

        return nearest;
    }

    private void Snip()
    {
        cast = 0;
        if (snipped || Board == null)
        {
            return;
        }

        snipped = true;
        var zombie = InFront();
        if (zombie != null && !zombie.IsDeadOrDying())
        {
            zombie.TakeDamage(SnipDamage, DamageFlags.HitsShieldAndBody);
        }
    }

    private void StartRush()
    {
        rushed = 0f;
        var anim = PlantEffectSpawner.FindAnim(Plant);
        art = anim != null ? anim.parent : null;
        artHome = art != null ? art.localPosition : default;
        PlayAnimation("attack_run");
    }

    private void Run()
    {
        // Nothing stops him now.
        Plant.mPlantHealth = Plant.mPlantMaxHealth;
        rushed += RushSpeed;

        if (art != null)
        {
            art.localPosition = artHome;
            art.position += new Vector3(rushed * PlantArt.BoardPixel(Plant), 0f, 0f);
        }

        float front = Plant.mX + 60f + rushed;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == Plant.mRow && entry.Left <= front && entry.Right > Plant.mX
                && passed.Add(entry.Zombie.Pointer) && !entry.Zombie.IsDeadOrDying())
            {
                entry.Zombie.TakeDamage(RushDamage, DamageFlags.HitsShieldAndBody);
            }
        }

        if (front > 860f)
        {
            Home();
            Plant.Die();
        }
    }

    private void Home()
    {
        if (art != null)
        {
            art.localPosition = artHome;
            art = null;
        }
    }

    // Plant Food (wiki: knockback): everything in the three tiles ahead is cut for 300 and thrown back.
    internal void Feed()
    {
        PlayAnimation("attack");
        var caught = ZombieSnapshot.Get(Board)
            .Where(e => e.Targetable && e.Row == Plant.mRow && e.Right > Plant.mX && e.Left < Plant.mX + 320f)
            .Select(e => e.Zombie)
            .ToList();
        foreach (var zombie in caught)
        {
            zombie.TakeDamage(300, DamageFlags.HitsShieldAndBody);
            if (!zombie.IsDeadOrDying() && !PlantSetup.IsBig(zombie.mZombieType))
            {
                ZombiePushBack.Push(zombie, Board, 160f, 30, 20f);
            }
        }
    }

    public override void Reset()
    {
        base.Reset();
        Home();
        cooldown = 30;
        cast = 0;
        rushed = -1f;
        passed.Clear();
    }

    #endregion
}
