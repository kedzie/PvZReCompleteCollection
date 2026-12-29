using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Imp Pear - PvZ2 plant (Ail-mint), checked against https://plantsvszombies.wiki.gg/wiki/Imp_Pear, PLANTPROPERTIES.json (ImpPearDefault)
// and the ripped PAM (IMPEAR).
//
// Wiki vs code:
//  * 0 sun, recharge 5 s, 300 toughness                                               -> same.
//  * "The zombie that eats it turns into an Imp"                                      -> DONE: at the first bite the eater is swapped for an
//    ordinary Imp on the same spot and the pear is gone.
//  * "An Imp that eats it is destroyed, and its gas stuns the zombies behind for 7 s"  -> DONE (the lane behind, three tiles. GUESS: reach).
//  * Machines and the like are immune                                                  -> same: they just run the pear over.
// Plant Food (wiki: five zombies become Imps) -> same.
// Not ported: Ail-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class ImpPearDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public ImpPearDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Imp Pear", false);
        SetDescription("Whoever takes a bite of Imp Pear shrinks into an Imp. It is not a very nice pear.", false);
        SetTooltip("Free. The zombie that bites it becomes an Imp.", false);

        PlantSetup.Stats(this, 0, 300, 500, MintFamily.AilMint);

        PlantSetup.Art(this, CompleteCollectionMod.ImpPearBundleId, "impear", "ImpPear_Default");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ImpPearBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class ImpPearBehaviorController : CustomPlantBehaviorController
{
    private const int GasStunTicks = 700;
    private const float GasReach = 3f * 80f;

    private int tick;
    private bool used;

    public ImpPearBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || used || ++tick % 5 != 0)
        {
            return;
        }

        var eater = FindEater();
        if (eater != null)
        {
            Bite(eater);
        }
    }

    private Zombie FindEater()
    {
        Rect rect = default;
        bool haveRect = false;
        foreach (var item in ZombieSnapshot.Items(Board))
        {
            var zombie = item.mItem;
            if (zombie == null || zombie.mRow != Plant.mRow || !zombie.mIsEating || zombie.mMindControlled
                || PlantSetup.IsBig(zombie.mZombieType) || zombie.IsDeadOrDying())
            {
                continue;
            }

            if (!haveRect)
            {
                rect = Plant.GetPlantRect();
                haveRect = true;
            }

            if (rect.Overlaps(zombie.GetZombieAttackRect()))
            {
                return zombie;
            }
        }

        return null;
    }

    private void Bite(Zombie eater)
    {
        used = true;
        float x = eater.mPosX;
        int row = eater.mRow;

        if (eater.mZombieType == ZombieType.Imp)
        {
            foreach (var entry in ZombieSnapshot.Get(Board))
            {
                if (entry.Targetable && entry.Row == row && entry.Zombie.Pointer != eater.Pointer
                    && entry.Left > x && entry.Left < x + GasReach)
                {
                    ZombieStun.Apply(entry.Zombie, GasStunTicks);
                }
            }

            eater.DieNoLoot();
        }
        else
        {
            Shrink(eater);
        }

        Plant.Die();
    }

    // Plant Food (wiki): five random zombies become Imps.
    internal void Feed()
    {
        var picked = ZombieSnapshot.Get(Board)
            .Where(e => e.Targetable && e.Left < 800f && !PlantSetup.IsBig(e.Zombie.mZombieType) && e.Zombie.mZombieType != ZombieType.Imp)
            .OrderBy(_ => UnityEngine.Random.value)
            .Take(5)
            .Select(e => e.Zombie)
            .ToList();
        foreach (var zombie in picked)
        {
            Shrink(zombie);
        }
    }

    // The zombie is swapped for an ordinary Imp on the same spot.
    private void Shrink(Zombie zombie)
    {
        float x = zombie.mPosX;
        int row = zombie.mRow;
        zombie.DieNoLoot();
        var imp = Board.AddZombieInRow(ZombieType.Imp, row, 0, false);
        if (imp != null)
        {
            imp.mPosX = x;
            imp.mPosY = imp.GetPosYBasedOnRow(row);
        }
    }

    public override void Reset()
    {
        base.Reset();
        tick = 0;
        used = false;
    }
}
