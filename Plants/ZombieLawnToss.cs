using Il2CppReloaded.Gameplay;
using PvZReCoreLib.Content.Common.Behavior;
using UnityEngine;

namespace PvZCompleteCollection2.Plants;

// Throws a zombie in a high arc off the right edge of the lawn and removes it (Tumbleweed: PvZ2's "flip them off the lawn").
// Same shape as ZombieWaterLaunch: the arc is driven in game ticks (so it follows the game speed) by a ZombieEffect (TossEffect) on
// the shared CoreLib ZombieEffects dispatcher - no Zombie.Update patch, no dictionary of its own; the zombie's own walking is simply
// overwritten each tick while it is in the air. The zombie is gone for good once it
// lands off the board: Zombie.DieNoLoot, the game's own removal for a zombie that has to disappear without loot (so a tossed
// zombie drops nothing and leaves no body). A zombie that dies in the air (other damage) keeps flying and is left to its own
// death animation.
public static class ZombieLawnToss
{
    private const int LastColumnIndex = 8;
    private const float TileWidth = 80f;

    // How far past the last tile the zombie lands (clear of the screen), the longest/shortest flight in game ticks (~100 a
    // second) and the height of the arc's peak above the straight line, in board pixels.
    internal const float OffLawnMargin = 320f;
    private const int MinTicks = 55;
    private const int MaxTicks = 110;
    private const float TicksPerPixel = 0.1f;
    private const float Hop = 260f;

    public static bool IsTossed(Zombie zombie)
    {
        return ZombieEffects.Has<TossEffect>(zombie);
    }

    // PvZ2's TossChance buckets, by zombie type (wiki: Tumbleweed, "Toss Chance" table; the data's TossChanceBuckets list
    // matches it). The wiki names PvZ2 zombies, so each Replanted zombie takes the bucket of its closest PvZ2 relative:
    //   30 %  the ordinary human-sized walkers: Basic (and its cone / bucket variants, which are one PvZ2 type), Newspaper,
    //         Balloon, Snorkel, Dodo/Camel/Surfer-style riders and runners (Dolphin Rider, Polevaulter, Pogo), Breakdancer /
    //         MC Zom-B (Dancer, Backup Dancer), Imp, Prospector (Digger).
    //   15 %  the sturdier, armoured or shield-carrying ones: Shield Zombie (Door), Ladder (Imp Porter / Shield class),
    //         Jack-in-the-Box (Arcade Zombie class), Yeti (Jurassic Bully class).
    //    5 %  the big machines: Football (Mecha-Football), Zomboni, Bobsled, Catapult (Mecha / Piano / Bull class).
    //    0 %  everything the wiki does not list: Gargantuars, Zombot, Bungee, the plant heads, gravestones, ...
    public static float TossChance(ZombieType type)
    {
        switch (type)
        {
            case ZombieType.Normal:
            case ZombieType.Flag:
            case ZombieType.TrafficCone:
            case ZombieType.Pail:
            case ZombieType.Newspaper:
            case ZombieType.Balloon:
            case ZombieType.Snorkel:
            case ZombieType.DuckyTube:
            case ZombieType.DolphinRider:
            case ZombieType.Polevaulter:
            case ZombieType.Pogo:
            case ZombieType.Dancer:
            case ZombieType.BackupDancer:
            case ZombieType.Imp:
            case ZombieType.Digger:
                return 0.30f;

            case ZombieType.Door:
            case ZombieType.Ladder:
            case ZombieType.JackInTheBox:
            case ZombieType.Yeti:
                return 0.15f;

            case ZombieType.Football:
            case ZombieType.Zamboni:
            case ZombieType.Bobsled:
            case ZombieType.Catapult:
                return 0.05f;

            default:
                return 0f;
        }
    }

    // Start the throw. The arc ends beyond the right edge of the lawn in the zombie's own row.
    public static void Launch(Board board, Zombie zombie)
    {
        if (zombie == null || board == null || IsTossed(zombie))
        {
            return;
        }

        // Whatever knockback was running must not fight the throw over the zombie's position.
        ZombiePushBack.Cancel(zombie);

        float rightEdge = board.GridToPixelX(LastColumnIndex, zombie.mRow) + TileWidth;
        float targetX = Math.Max(zombie.mPosX, rightEdge) + OffLawnMargin;
        int ticks = Mathf.Clamp((int)((targetX - zombie.mPosX) * TicksPerPixel), MinTicks, MaxTicks);

        ZombieEffects.Attach(zombie, new TossEffect
        {
            StartX = zombie.mPosX,
            TargetX = targetX,
            BaseY = zombie.mPosY,
            ElapsedTicks = 0,
            TotalTicks = ticks,
        }, ZombieEffectAttach.KeepExisting);
    }

    internal const float HopHeight = Hop;
}

// The arc, once per game tick. A zombie that dies in the air (other damage) keeps flying and is left to its own death animation, so
// the effect does not end on death (EndsOnDeath = false); it removes the zombie when it lands, if it is still alive.
internal sealed class TossEffect : ZombieEffect
{
    public float StartX;
    public float TargetX;
    public float BaseY;
    public int ElapsedTicks;
    public int TotalTicks;

    public override bool IsBlocking => true;
    public override string Kind => "mover";
    public override bool EndsOnDeath => false;

    public override void OnTick(Zombie zombie)
    {
        ElapsedTicks++;
        float t = Mathf.Clamp01((float)ElapsedTicks / TotalTicks);

        zombie.mPosX = Mathf.Lerp(StartX, TargetX, t);
        // This engine's Y grows downward, so the hop is a negative offset (same as ZombiePushBack).
        zombie.mPosY = BaseY - 4f * ZombieLawnToss.HopHeight * t * (1f - t);

        if (t < 1f)
        {
            return;
        }

        Done = true;
        if (!zombie.IsDeadOrDying())
        {
            zombie.DieNoLoot();
        }
    }
}
