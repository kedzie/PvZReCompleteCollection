using PvZReCoreLib.Content.Common.Skins.SkinDataTypes;
using Il2CppReloaded.Gameplay;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Projectiles;
using UnityEngine;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Plant Food shots and target picking. A shot is the plant's own projectile art flown by code
// (CustomProjectileBehaviorController.MotionOverride): it has no native collision, what it does on arrival is the caller's.
public static class PlantFoodShot
{
    private const float RightEdge = 860f;
    private const float LawnSlack = 120f;    // right of the last column's left edge: still on the lawn
    private const float AimHeight = 0.4f;
    private const int MaxAgeTicks = 1500;
    private const float LostOverrideSpeed = 3.33f;   // should the override be lost (a restored save), it flies off

    private static Projectile Spawn(PlantFoodEffect fx, ProjectileType type, float x, float y, float scale,
        out CustomProjectileBehaviorController controller)
    {
        controller = null;
        var projectile = fx.Owner.SpawnProjectile(type);
        if (projectile?.mController == null
            || !projectile.mController.gameObject.TryGetComponent(out controller))
        {
            return null;
        }

        projectile.mDamageRangeFlags = (DamageRangeFlags)0;
        projectile.mMotionType = ProjectileMotion.Straight;
        projectile.mVelX = LostOverrideSpeed;
        projectile.mVelY = 0f;
        projectile.mVelZ = 0f;
        projectile.mAccZ = 0f;
        projectile.mPosX = x;
        projectile.mPosY = y;

        if (scale != 1f)
        {
            var skin = projectile.mController.transform.Find("SpriteRendererSkin");
            if (skin != null)
            {
                SpriteRendererSkin.ScaleAboutArt(skin, skin.localScale * scale);
            }
        }

        return projectile;
    }

    // Flies to 'target' (following it) over 'ticks', on an arc 'arc' board pixels high; then arrive(zombie or null if it died
    // on the way, x, row). 'hang' is how far the art is drawn above its pivot.
    public static void At(PlantFoodEffect fx, ProjectileType type, Zombie target, float x0, float y0, float hang, int ticks,
        float arc, float scale, Action<Zombie, float, int> arrive)
    {
        if (target == null)
        {
            return;
        }

        var board = fx.Board;
        var projectile = Spawn(fx, type, x0, y0, scale, out var controller);
        if (projectile == null)
        {
            return;
        }

        int id = board.ZombieGetID(target);
        int row = target.mRow;
        int fromRow = fx.Plant.mRow;
        AimedFlight.AimPoint(target, AimHeight, out float aimX, out float aimY);
        aimY += hang;
        var pointer = projectile.Pointer;
        int age = 0;

        controller.MotionOverride = () =>
        {
            var shot = controller.Projectile;
            if (shot == null || shot.Pointer != pointer || shot.mDead)
            {
                controller.MotionOverride = null;
                return true;
            }

            var zombie = board.ZombieTryToGet(id);
            if (zombie != null && !zombie.IsDeadOrDying())
            {
                AimedFlight.AimPoint(zombie, AimHeight, out aimX, out aimY);
                aimY += hang;
                row = zombie.mRow;
            }
            else
            {
                zombie = null;
            }

            float t = ++age / (float)ticks;
            AimedFlight.Place(shot, x0, y0, aimX, aimY, t, arc);
            shot.mRow = t < 0.5f ? fromRow : row;
            AimedFlight.RaiseToRow(shot, Math.Max(fromRow, row));

            if (age >= ticks)
            {
                controller.MotionOverride = null;
                PlayHit(controller);
                shot.Die();
                arrive(zombie, aimX, row);
            }

            return false;
        };
    }

    // Flies right down the plant's lane (or 'row') at 'speed' board pixels a tick. pass(zombie, x) is called once for every
    // zombie it reaches and returns false to stop the shot there; step(x) every tick; end(x) when it leaves the lawn.
    public static void Along(PlantFoodEffect fx, ProjectileType type, float x0, float y0, float speed, float scale,
        Func<Zombie, float, bool> pass, Action<float> step = null, Action<float> end = null, float edge = RightEdge)
    {
        var board = fx.Board;
        var projectile = Spawn(fx, type, x0, y0, scale, out var controller);
        if (projectile == null)
        {
            return;
        }

        int row = fx.Plant.mRow;
        var pointer = projectile.Pointer;
        var passed = new HashSet<int>();
        int age = 0;

        controller.MotionOverride = () =>
        {
            var shot = controller.Projectile;
            if (shot == null || shot.Pointer != pointer || shot.mDead)
            {
                controller.MotionOverride = null;
                return true;
            }

            shot.mPosX += speed;
            float x = shot.mPosX;
            step?.Invoke(x);

            Zombie hit = null;
            foreach (var entry in ZombieSnapshot.Get(board))
            {
                if (entry.Targetable && entry.Row == row && entry.Left <= x + 40f && entry.Right >= x + 10f
                    && !passed.Contains(board.ZombieGetID(entry.Zombie)))
                {
                    hit = entry.Zombie;
                    break;
                }
            }

            bool stop = false;
            if (hit != null)
            {
                passed.Add(board.ZombieGetID(hit));
                PlayHit(controller);
                stop = !pass(hit, x);
            }

            if (!stop && (x > edge || ++age > MaxAgeTicks))
            {
                stop = true;
                end?.Invoke(x);
            }

            if (stop)
            {
                controller.MotionOverride = null;
                shot.Die();
            }

            return false;
        };
    }

    private static void PlayHit(CustomProjectileBehaviorController controller)
    {
        var definition = controller.ProjectileDefinition?.TryCast<CustomProjectileDefinition>();
        if (definition?.m_hitSfx != null)
        {
            controller.PlayAudio(definition.m_hitSfx);
        }
    }

    // --- targets --------------------------------------------------------------------------------------------------------

    public static bool OnLawn(Board board, Zombie zombie)
    {
        return PlantFoodSet.IsTarget(zombie) && zombie.mPosX <= board.GridToPixelX(8, zombie.mRow) + LawnSlack;
    }

    public static List<Zombie> Zombies(Board board, Func<Zombie, bool> filter = null)
    {
        var result = new List<Zombie>();
        foreach (var entry in ZombieSnapshot.Items(board))
        {
            var zombie = entry.mItem;
            if (zombie != null && OnLawn(board, zombie) && (filter == null || filter(zombie)))
            {
                result.Add(zombie);
            }
        }

        return result;
    }

    // 'count' random zombies, each once before any of them twice. Empty when the lawn is.
    public static List<Zombie> Random(Board board, int count)
    {
        var all = Zombies(board);
        var picked = new List<Zombie>();
        var pool = new List<Zombie>();
        while (all.Count > 0 && picked.Count < count)
        {
            if (pool.Count == 0)
            {
                pool.AddRange(all);
            }

            int index = UnityEngine.Random.Range(0, pool.Count);
            picked.Add(pool[index]);
            pool.RemoveAt(index);
        }

        return picked;
    }

    // The leftmost zombie of 'row' that is at or right of 'fromX', or null.
    public static Zombie First(Board board, int row, float fromX = float.MinValue, Zombie except = null)
    {
        Zombie best = null;
        foreach (var zombie in Zombies(board, z => z.mRow == row && z.mPosX >= fromX))
        {
            if ((except == null || zombie.Pointer != except.Pointer) && (best == null || zombie.mPosX < best.mPosX))
            {
                best = zombie;
            }
        }

        return best;
    }

    public static bool IsBig(Zombie zombie)
    {
        return zombie.mZombieType is ZombieType.Gargantuar or ZombieType.RedeyeGargantuar or ZombieType.Boss
            or ZombieType.Zamboni or ZombieType.Catapult or ZombieType.Bobsled;
    }

    // Zombies within 'rows' lanes of 'row' and 'halfWidth' board pixels of 'x'.
    public static bool Near(Zombie zombie, float x, int row, int rows, float halfWidth)
    {
        var rect = zombie.GetZombieRect();
        return Math.Abs(zombie.mRow - row) <= rows && Mathf.Abs(rect.x + rect.width / 2f - x) <= halfWidth;
    }

    public static void Hurt(Zombie zombie, int damage)
    {
        if (zombie != null && !zombie.IsDeadOrDying())
        {
            zombie.TakeDamage(damage, DamageFlags.HitsShieldAndBody);
        }
    }
}
