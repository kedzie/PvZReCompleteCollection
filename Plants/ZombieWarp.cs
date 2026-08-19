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
            if (zombie == null
                || zombie.IsDeadOrDying()
                || zombie.mMindControlled
                || !CanBeWarped(zombie)
                || IsWarping(zombie)
                || zombie.mPosX > board.GridToPixelX(LastColumnIndex, zombie.mRow) + 80f + RightEdgeSlack)
            {
                continue;
            }

            ZombieEffects.Attach(zombie, new WarpEffect(
                zombie.mPosX,
                board.GridToPixelX(LastColumnIndex, zombie.mRow) + 80f + WarpInInset), ZombieEffectAttach.KeepExisting);
        }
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
    private readonly List<Renderer> hidden = new List<Renderer>();

    public WarpEffect(float holdX, float warpInX)
    {
        this.holdX = holdX;
        this.warpInX = warpInX;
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
                if (ticks >= ZombieWarp.DelayTicks)
                {
                    phase = Phase.Out;
                    ticks = 0;
                    ZombiePushBack.Cancel(zombie);
                    ZombieWarp.Rings(zombie, "warp_out");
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

                if (ticks >= ZombieWarp.OutTicks)
                {
                    phase = Phase.Gone;
                    ticks = 0;
                    Cleanse(zombie);
                    holdX = warpInX + ZombieWarp.ParkDistance;
                    zombie.mPosX = holdX;
                    Hide(zombie);
                }

                break;

            case Phase.Gone:
                zombie.mPosX = holdX;
                if (ticks >= ZombieWarp.GoneTicks)
                {
                    phase = Phase.In;
                    ticks = 0;
                    holdX = warpInX;
                    zombie.mPosX = holdX;
                    Show();
                    ZombieWarp.Rings(zombie, "warp_in");
                }

                break;

            case Phase.In:
                zombie.mPosX = holdX;
                if (ticks >= ZombieWarp.InTicks)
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

        zombie.RemoveButter();
        zombie.RemoveColdEffects();
        zombie.mChilledCounter = 0;
        if (zombie.mIceTrapCounter > 0)
        {
            zombie.RemoveIceTrap();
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
