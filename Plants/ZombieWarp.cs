using Il2CppReloaded.Gameplay;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Plants;
using UnityEngine;

namespace PvZCompleteCollection2.Plants;

// Thyme Warp's rewind: every zombie on the lawn is taken out of time and put back at the start of the lawn (the ninth column), with
// its health restored. Driven tick by tick (game ticks, so it follows the game speed) by a ZombieEffect (WarpEffect) on the shared
// CoreLib ZombieEffects dispatcher - no Zombie.Update patch and no dictionary of its own; the zombie's own walking is simply
// overwritten each tick while it is held.
//
// PvZ2 data (ThymeWarpDefault): TimeBeforeWarpStart 0.1 s, TimeOfWarpOut 2.5 s, TimeZombieIsGone 3 s, TimeOfWarpIn 2.5 s, so a
// rewound zombie loses 8.1 s in all; WarpZombieHP 1 (full health); ConditionsRemovedByWarping (chill, freeze, stun, butter, ...).
// Here, per zombie, from the moment the plant's marker fires:
//   Delay    0.1 s   nothing yet (TimeBeforeWarpStart)
//   Out      0.5 s   the zombie stands where it is, held still (butter stops it chewing a plant), the warp-out light rings play
//                    on it; at the end it vanishes
//   Gone     5.0 s   hidden, healed and cleansed, parked off the right edge of the lawn where no plant looks for it (the rest of the
//                    2.5 s warp-out and the 3 s the zombie is gone: seen from outside, nothing is there)
//   In       2.5 s   it appears in the ninth column with the warp-in rings and stays put until they are over (TimeOfWarpIn)
// then it walks on.
public static class ZombieWarp
{
    internal const int DelayTicks = 10;
    internal const int OutTicks = 50;
    internal const int GoneTicks = 500;
    internal const int InTicks = 250;

    private const int LastColumnIndex = 8;

    // The ninth column: zombies come back just inside the right edge of the last tile.
    private const float WarpInInset = 20f;

    // Where a hidden zombie waits: well off the right edge, out of every plant's reach.
    internal const float ParkDistance = 200f;

    // Zombies queued beyond the right edge (not on the lawn yet) are left alone.
    private const float RightEdgeSlack = 40f;

    private const float RingsSeconds = 1.2f;

    // The warp-out / warp-in light rings (the bundle's "zombie_warp" effect: clips warp_out and warp_in).
    public static GameObject RingsPrefab;

    public static bool IsWarping(Zombie zombie)
    {
        return ZombieEffects.Has<WarpEffect>(zombie);
    }

    // Everything that cannot sensibly be rewound: scenery, the boss, vehicles (their riders belong to them; the Bobsled Team IS warped now -
    // the wiki lists no exception for it and the user asked for it),
    // things that arrive from above or from underground.
    internal static bool CanBeWarped(Zombie zombie)
    {
        switch (zombie.mZombieType)
        {
            case ZombieType.Gravestone:
            case ZombieType.Boss:
            case ZombieType.Bungee:
            case ZombieType.Zamboni:
            case ZombieType.Catapult:
            case ZombieType.Digger:
            case ZombieType.Target:
            case ZombieType.TrashCan:
            case ZombieType.Zombatar:
                return false;
            default:
                return true;
        }
    }

    // True for a zombie that is on the lawn and may be taken out of time (not scenery, not mind controlled, not already warping).
    internal static bool CanBeWarpedNow(Board board, Zombie zombie)
    {
        return zombie != null
               && !zombie.IsDeadOrDying()
               && !zombie.mMindControlled
               && CanBeWarped(zombie)
               && !IsWarping(zombie)
               && zombie.mPosX <= board.GridToPixelX(LastColumnIndex, zombie.mRow) + 80f + RightEdgeSlack;
    }

    // The plant's marker fired: every zombie on the lawn starts its rewind.
    public static void Begin(Board board)
    {
        if (board == null)
        {
            return;
        }

        foreach (var entry in ZombieSnapshot.Items(board))
        {
            var zombie = entry.mItem;
            if (!CanBeWarpedNow(board, zombie))
            {
                continue;
            }

            ZombieEffects.Attach(zombie, new WarpEffect(
                zombie.mPosX,
                board.GridToPixelX(LastColumnIndex, zombie.mRow) + 80f + WarpInInset), ZombieEffectAttach.KeepExisting);
        }
    }

    // Hocus Crocus: one zombie is magicked to the ninth column. 'goneTicks' it is hidden, then it appears in the ninth column
    // and walks on at once; it is not healed. The 'damage' is dealt when it vanishes.
    public static void Teleport(Board board, Zombie zombie, int outTicks, int goneTicks, int damage)
    {
        if (board == null || !CanBeWarpedNow(board, zombie))
        {
            return;
        }

        ZombieEffects.Attach(zombie, new WarpEffect(
            zombie.mPosX,
            board.GridToPixelX(LastColumnIndex, zombie.mRow) + 80f + WarpInInset,
            new WarpTimings(0, outTicks, goneTicks, 0, false, damage, false)), ZombieEffectAttach.KeepExisting);
    }

    // The leftmost zombie on the lawn that can be teleported (the one closest to the house), or null.
    public static Zombie FindLeftmost(Board board)
    {
        Zombie best = null;
        foreach (var entry in ZombieSnapshot.Items(board))
        {
            var zombie = entry.mItem;
            if (!CanBeWarpedNow(board, zombie) || (best != null && zombie.mPosX >= best.mPosX))
            {
                continue;
            }

            best = zombie;
        }

        return best;
    }

    public static void Rings(Zombie zombie, string clip)
    {
        var obj = zombie.mController?.gameObject;
        if (obj != null && RingsPrefab != null)
        {
            ZombieClipEffect.SpawnAtWorld(RingsPrefab, obj.transform.position, RingsSeconds + 0.1f, clip);
        }
    }
}

// How long each phase of a warp lasts (game ticks), whether the zombie is made whole when it vanishes, and the damage it takes then.
internal readonly struct WarpTimings
{
    public readonly int Delay;
    public readonly int Out;
    public readonly int Gone;
    public readonly int In;
    public readonly bool Heal;
    public readonly int Damage;
    public readonly bool Rings;

    public WarpTimings(int delay, int outTicks, int gone, int inTicks, bool heal, int damage, bool rings)
    {
        Delay = delay;
        Out = outTicks;
        Gone = gone;
        In = inTicks;
        Heal = heal;
        Damage = damage;
        Rings = rings;
    }

    // Thyme Warp's rewind (PvZ2 ThymeWarpDefault, see the header comment of ZombieWarp).
    public static readonly WarpTimings Rewind = new WarpTimings(ZombieWarp.DelayTicks, ZombieWarp.OutTicks, ZombieWarp.GoneTicks, ZombieWarp.InTicks, true, 0, true);
}

// One zombie's rewind: Delay -> Out -> Gone -> In (see the header comment), one step per game tick.
internal sealed class WarpEffect : ZombieEffect
{
    private enum Phase
    {
        Delay,
        Out,
        Gone,
        In,
    }

    private Phase phase = Phase.Delay;
    private int ticks;
    private float holdX;
    private readonly float warpInX;
    private readonly WarpTimings timings;
    private readonly List<Renderer> hidden = new List<Renderer>();

    public WarpEffect(float holdX, float warpInX) : this(holdX, warpInX, WarpTimings.Rewind)
    {
    }

    public WarpEffect(float holdX, float warpInX, WarpTimings timings)
    {
        this.holdX = holdX;
        this.warpInX = warpInX;
        this.timings = timings;
    }

    public override bool IsBlocking => true;
    public override string Kind => "mover";

    // A zombie that dies mid-warp ends the effect (EndsOnDeath, default): the renderers are shown again in OnEnd.
    public override void OnEnd(Zombie zombie, bool died)
    {
        Show();
    }

    public override void OnDiscard()
    {
        Show();
    }

    public override void OnTick(Zombie zombie)
    {
        ticks++;

        switch (phase)
        {
            case Phase.Delay:
                if (ticks >= timings.Delay)
                {
                    phase = Phase.Out;
                    ticks = 0;
                    ZombiePushBack.Cancel(zombie);
                    if (timings.Rings)
                    {
                        ZombieWarp.Rings(zombie, "warp_out");
                    }
                }

                break;

            case Phase.Out:
                // Held where it stands; the game's butter immobiliser also keeps it from chewing a plant meanwhile.
                zombie.mPosX = holdX;
                zombie.ApplyButter();
                if (zombie.mButteredCounter > 0)
                {
                    zombie.mButteredCounter = Math.Max(zombie.mButteredCounter, ZombieWarp.OutTicks + 5);
                }

                if (ticks >= timings.Out)
                {
                    phase = Phase.Gone;
                    ticks = 0;
                    Cleanse(zombie);
                    if (timings.Damage > 0 && !zombie.IsDeadOrDying())
                    {
                        zombie.TakeDamage(timings.Damage, DamageFlags.HitsShieldAndBody);
                    }

                    holdX = warpInX + ZombieWarp.ParkDistance;
                    zombie.mPosX = holdX;
                    Hide(zombie);
                }

                break;

            case Phase.Gone:
                zombie.mPosX = holdX;
                if (ticks >= timings.Gone)
                {
                    phase = Phase.In;
                    ticks = 0;
                    holdX = warpInX;
                    zombie.mPosX = holdX;
                    Show();
                    if (timings.Rings)
                    {
                        ZombieWarp.Rings(zombie, "warp_in");
                    }
                }

                break;

            case Phase.In:
                zombie.mPosX = holdX;
                if (ticks >= timings.In)
                {
                    Done = true;
                }

                break;
        }
    }

    // PvZ2's WarpZombieHP 1: full health. Armour that is still there is restored too; armour that was already lost stays lost
    // (the wiki: "will not restore armor if a zombie already lost it"). ConditionsRemovedByWarping: the slows, stalls and stuns go.
    private void Cleanse(Zombie zombie)
    {
        if (timings.Heal)
        {
            Heal(zombie);
        }

        zombie.RemoveButter();
        zombie.RemoveColdEffects();
        zombie.mChilledCounter = 0;
        if (zombie.mIceTrapCounter > 0)
        {
            zombie.RemoveIceTrap();
        }
    }

    private static void Heal(Zombie zombie)
    {
        zombie.mBodyHealth = zombie.mBodyMaxHealth;
        if (zombie.mHelmHealth > 0)
        {
            zombie.mHelmHealth = zombie.mHelmMaxHealth;
        }

        if (zombie.mShieldHealth > 0)
        {
            zombie.mShieldHealth = zombie.mShieldMaxHealth;
        }

        if (zombie.mFlyingHealth > 0)
        {
            zombie.mFlyingHealth = zombie.mFlyingMaxHealth;
        }
    }

    private void Hide(Zombie zombie)
    {
        hidden.Clear();
        var obj = zombie.mController?.gameObject;
        if (obj == null)
        {
            return;
        }

        foreach (var renderer in obj.GetComponentsInChildren<Renderer>(false))
        {
            if (renderer != null && renderer.enabled)
            {
                renderer.enabled = false;
                hidden.Add(renderer);
            }
        }
    }

    private void Show()
    {
        foreach (var renderer in hidden)
        {
            if (renderer != null)
            {
                renderer.enabled = true;
            }
        }

        hidden.Clear();
    }
}
