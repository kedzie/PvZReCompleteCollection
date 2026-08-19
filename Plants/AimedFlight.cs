using Il2CppReloaded.Gameplay;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Util;
using UnityEngine;

namespace PvZCompleteCollection2.Plants;

// The flight of a shot that goes for ONE chosen zombie anywhere on the lawn, in any lane (Homing Thistle, Sling Pea), instead of
// travelling down its own lane. The native projectile motions all keep the projectile in its lane (Straight) or aim a lob at a
// point of its own lane (Lobbed, mVelY = 0), so these shots fly their own path: the projectile is spawned as a normal custom
// projectile (so it has its skin, definition and controller), its native collision is switched off (mDamageRangeFlags = none:
// CheckForCollision ignores every zombie then) and from the controller's PostUpdateNormalMotion the position is set every game
// tick (so it follows the game speed) on a line from the start to the target zombie's CURRENT position, optionally with an
// arc. Arriving (t = 1) is the impact; the controller then does the damage itself.
//
// The state lives in plain fields of the controller (the injected Il2Cpp classes keep to simple field types); the target is the
// projectile's own mTargetZombieID, resolved with Board.ZombieTryToGet each tick, so a zombie that died on the way is simply gone
// and the shot can pick the next one.
public static class AimedFlight
{
    // The zombie a shot is aimed at, or null when it is gone / dying.
    public static Zombie Target(Board board, Projectile projectile)
    {
        var zombie = board?.ZombieTryToGet(projectile.mTargetZombieID);
        if (zombie == null || zombie.IsDeadOrDying())
        {
            return null;
        }

        return zombie;
    }

    // Aims the shot at a zombie: its own target ID (Board.ZombieGetID, the real ID; the zombie's mRelatedZombieID that some older
    // ports store is something else).
    public static void SetTarget(Board board, Projectile projectile, Zombie zombie)
    {
        projectile.mTargetZombieID = board.ZombieGetID(zombie);
    }

    // The point of the target the shot flies to, in board pixels: the horizontal centre of its body, a fraction of the way
    // down it (0 = top, 1 = feet; 0.4 = the upper body, where a thorn or pea reads as hitting).
    public static void AimPoint(Zombie target, float heightFraction, out float x, out float y)
    {
        var rect = target.GetZombieRect();
        x = rect.x + rect.width / 2f;
        y = rect.y + rect.height * Mathf.Clamp01(heightFraction);
    }

    // One tick of the flight: places the projectile 't' of the way from (startX, startY) to (aimX, aimY) with the arc's
    // height above that line (this engine's Y grows downward, so the arc is subtracted).
    public static void Place(Projectile projectile, float startX, float startY, float aimX, float aimY, float t, float arcHeight)
    {
        t = Mathf.Clamp01(t);
        projectile.mPosX = Mathf.Lerp(startX, aimX, t);
        projectile.mPosY = Mathf.Lerp(startY, aimY, t) - 4f * arcHeight * t * (1f - t);
    }

    // Turns the shot to face the way it is going (art drawn pointing right). The projectile's controller sets the sprite's Z
    // rotation from mRotation every frame (the decompiled ProjectileController.Update passes it through as radians), and this
    // engine's Y grows downward, so the angle is atan2(-dy, dx).
    public static void Face(Projectile projectile, float dx, float dy)
    {
        if (Mathf.Abs(dx) + Mathf.Abs(dy) < 0.0001f)
        {
            return;
        }

        projectile.mRotation = Mathf.Atan2(-dy, dx);
    }

    // Draws the shot in the particle layer of a row (in front of that row's zombies), once its sprite exists: the shot is
    // spawned in its plant's row, and a shot that flies into a lower row would otherwise be drawn behind that row's zombies.
    // Returns true when it has been applied (the skin may not be there yet on the first ticks).
    public static bool RaiseToRow(Projectile projectile, int row)
    {
        var obj = projectile.mController?.gameObject;
        if (obj == null)
        {
            return false;
        }

        var renderers = obj.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            return false;
        }

        int baseOrder = EffectSorting.For(row);
        int lowest = int.MaxValue;
        foreach (var renderer in renderers)
        {
            lowest = Math.Min(lowest, renderer.sortingOrder);
        }

        foreach (var renderer in renderers)
        {
            renderer.sortingOrder = baseOrder + (renderer.sortingOrder - lowest);
        }

        return true;
    }

    private static readonly List<Zombie> Candidates = new List<Zombie>();

    // The nearest living, targetable zombies to the player's house (smallest X first), at most 'count', optionally only the
    // ones already on the lawn (not still queued off the right edge) and to the right of 'minX' (board pixels).
    public static List<Zombie> ClosestToHouse(Board board, int count, bool groundOnly, float minX = float.MinValue)
    {
        const int lastColumnIndex = 8;
        const float rightEdgeSlack = 40f;

        var result = new List<Zombie>();
        if (board?.m_zombies?.m_list == null)
        {
            return result;
        }

        // Called every few ticks by each plant and every tick by a shot that lost its target: field tests first, native calls
        // (death, damage flags, the edge position) only for what is left; the working list is reused.
        var candidates = Candidates;
        candidates.Clear();
        foreach (var entry in ZombieSnapshot.Items(board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie.mMindControlled
                || zombie.mZombieType == ZombieType.Gravestone
                || zombie.mPosX < minX
                || zombie.IsDeadOrDying()
                || zombie.mPosX > board.GridToPixelX(lastColumnIndex, zombie.mRow) + 80f + rightEdgeSlack
                || (groundOnly && !zombie.EffectedByDamage(DamageRangeFlags.Ground)))
            {
                continue;
            }

            candidates.Add(zombie);
        }

        candidates.Sort((a, b) => a.mPosX.CompareTo(b.mPosX));
        for (int i = 0; i < candidates.Count && result.Count < count; i++)
        {
            result.Add(candidates[i]);
        }

        return result;
    }
}
