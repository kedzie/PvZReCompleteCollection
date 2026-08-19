using PvZReCoreLib.Content.Common.Behavior;
using Il2CppReloaded.Gameplay;
using UnityEngine;

namespace PvZCompleteCollection2.Plants;

// Sweet Potato's lure: a zombie walking past in a neighbouring lane is pulled over into his lane.
//
// PvZ2 data (SweetPotatoDefault): NormalAttractRect {x 0, y -110, w 80, h 200} relative to the plant - his own tile
// column and the lane above and below - LaneChangeTime 0.6 s, TimeBetweenLaneChanges 5 s. (PlantfoodAttractRect,
// 240 wide, is not ported: custom plants have no Plant Food power here.)
//
// Moving a zombie to another lane is Zombie.SetRow(row) plus its Y (Zombie.GetPosYBasedOnRow), the same thing
// ZombieWaterLaunch does for Spring Bean. The slide is driven in game ticks (so it follows the game speed) by a ZombieEffect
// (LureEffect) on the shared CoreLib ZombieEffects dispatcher; the lane itself (what the zombie targets and chews) switches
// half-way through.
public static class ZombieLaneLure
{
    // 0.6 s at ~100 ticks/sec.
    public const int SlideTicks = 60;

    public static bool IsSliding(Zombie zombie)
    {
        return ZombieEffects.Has<LureEffect>(zombie);
    }

    // Zombies PvZ2's Sweet Potato cannot move (its MovableZombies exclude list: vehicles, barrel/ballista riders...),
    // matched to this game's types, plus the ones with their own lane logic.
    public static bool CanBeMoved(Zombie zombie)
    {
        if (zombie.IsDeadOrDying()
            || zombie.mMindControlled
            || zombie.mInPool
            || zombie.mIsEating
            || zombie.mBlowingAway
            || zombie.mZombiePhase != ZombiePhase.ZombieNormal
            || zombie.IsFlying()
            || IsSliding(zombie)
            || ZombieWaterLaunch.IsLaunched(zombie))
        {
            return false;
        }

        switch (zombie.mZombieType)
        {
            case ZombieType.Zamboni:
            case ZombieType.Bobsled:
            case ZombieType.Catapult:
            case ZombieType.Boss:
            case ZombieType.Gravestone:
            case ZombieType.Digger:
            case ZombieType.Bungee:
            case ZombieType.Balloon:
            case ZombieType.Snorkel:
            case ZombieType.DolphinRider:
                return false;
            default:
                return true;
        }
    }

    // Would the zombie's body stand on water in 'row' but not in its own lane (or the other way round)? Then it is
    // left alone - a land zombie dropped into a pool lane would have to drown.
    public static bool CrossesWater(Board board, Zombie zombie, int targetRow)
    {
        if (!board.StageHasPool())
        {
            return false;
        }

        var rect = zombie.GetZombieRect();
        foreach (float x in new[] { rect.x, rect.x + rect.width })
        {
            int column = board.PixelToGridXKeepOnBoard(x, zombie.mPosY);
            if (board.IsPoolSquare(column, targetRow) != board.IsPoolSquare(column, zombie.mRow))
            {
                return true;
            }
        }

        return false;
    }

    public static void Start(Zombie zombie, int targetRow)
    {
        ZombieEffects.Attach(zombie, new LureEffect
        {
            StartY = zombie.mPosY,
            TargetRow = targetRow,
        });
    }
}

// The slide, once per game tick. A zombie that dies or is mind-controlled drops out of it (EndsOnDeath for the first, the check in
// OnTick for the second).
internal sealed class LureEffect : ZombieEffect
{
    public float StartY;
    public int TargetRow;
    private int elapsedTicks;
    private bool rowSwitched;

    public override bool IsBlocking => true;
    public override string Kind => "mover";

    public override void OnTick(Zombie zombie)
    {
        if (zombie.mMindControlled)
        {
            Done = true;
            return;
        }

        elapsedTicks++;
        float t = Mathf.Clamp01((float)elapsedTicks / ZombieLaneLure.SlideTicks);
        float eased = t * t * (3f - 2f * t);

        if (!rowSwitched && t >= 0.5f)
        {
            rowSwitched = true;
            zombie.SetRow(TargetRow);
        }

        zombie.mPosY = Mathf.Lerp(StartY, zombie.GetPosYBasedOnRow(TargetRow), eased);

        if (t >= 1f)
        {
            Done = true;
            zombie.mPosY = zombie.GetPosYBasedOnRow(TargetRow);
        }
    }
}
