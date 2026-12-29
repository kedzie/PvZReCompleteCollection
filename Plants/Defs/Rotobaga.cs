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

// Rotobaga - PvZ2 plant (Appease-mint), checked against https://plantsvszombies.wiki.gg/wiki/Rotobaga, PLANTPROPERTIES.json
// (XShotDefault) and the ripped PAMs (ROTORUTABAGA, ROTORUTABAGA_PROJECTILE1 / _HIT).
//
// Wiki vs code:
//  * 150 sun, recharge 5 s, 300 toughness                                             -> same.
//  * "Fires rutabagas diagonally in four directions, only where there is a target, 10 damage each, at a Peashooter's rate" -> same,
//    every 1.35-1.5 s.
// The shots are flown here (the engine has no diagonal shot), so the roof's slope does not stop them.
// Plant Food (wiki: 15 huge rutabagas of 70) -> four volleys of four, 70 each. Not ported: Appease-mint boost, level-ups, hovering over water (it needs a Lily Pad like any plant).
[RegisterTypeInIl2Cpp]
public class RotobagaDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject ShotPrefab;
    public static GameObject HitPrefab;

    public RotobagaDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Rotobaga", false);
        SetDescription("Rotobaga hovers and fires rutabagas along all four diagonals. Never straight ahead. That would be too easy.", false);
        SetTooltip("Shoots diagonally in four directions.", false);

        PlantSetup.Stats(this, 150, 300, 500, MintFamily.AppeaseMint);

        string bundle = CompleteCollectionMod.RotobagaBundleId;
        PlantSetup.Art(this, bundle, "rotorutabaga", "Rotobaga_Default");
        PlantSetup.Shot(bundle, "rotorutabaga", "projectile", p => ShotPrefab = p);
        PlantSetup.Shot(bundle, "rotorutabaga", "projectile_hit", p => HitPrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<RotobagaBehaviorController>();
    }
}

// Clips: idle (default) and "attack" (exits into idle); the shots leave on its marker.
[RegisterTypeInIl2Cpp]
public class RotobagaBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int CooldownMin = 135;
    private const int CooldownMax = 150;
    private const int FailsafeTicks = 100;
    private const int Damage = 10;

    // Board pixels a tick, the same across and up: 45 degrees.
    private const float Speed = 2.4f;

    // Where the shots leave: board px right of and below the tile's corner.
    private const float MuzzleX = 40f;
    private const float MuzzleY = 35f;

    private static readonly (int X, int Y)[] Directions = { (1, -1), (1, 1), (-1, -1), (-1, 1) };

    private sealed class Shot
    {
        public GameObject Art;
        public float X;
        public float Y;
        public int DirX;
        public int DirY;
        public int Damage = RotobagaBehaviorController.Damage;
    }

    private readonly List<Shot> shots = new();
    private int cooldown = 100;
    private int cast;
    private bool released;
    private int volleys;
    private int volleyClock;

    #endregion

    public RotobagaBehaviorController(IntPtr pointer) : base(pointer)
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

        FlyShots();
        Volley();

        if (cast > 0 && ++cast >= FailsafeTicks)
        {
            Release();
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        if (!Directions.Any(d => HasTarget(d.X, d.Y)))
        {
            cooldown = 10;
            return;
        }

        cooldown = UnityEngine.Random.Range(CooldownMin, CooldownMax + 1);
        cast = 1;
        released = false;
        PlayAnimation("attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (cast > 0)
        {
            Release();
        }
    }

    // A zombie close to where a shot going that way would cross its lane.
    private bool HasTarget(int dirX, int dirY)
    {
        float startX = Plant.mX + MuzzleX;
        float startY = Plant.mY + MuzzleY;
        int column = Plant.mPlantCol;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable || (entry.Row - Plant.mRow) * dirY <= 0 || entry.Left > 800f)
            {
                continue;
            }

            float rise = Mathf.Abs(Board.GridToPixelY(column, entry.Row) + MuzzleY - startY);
            float crossing = startX + dirX * rise;
            if (entry.Right > crossing - 40f && entry.Left < crossing + 80f)
            {
                return true;
            }
        }

        return false;
    }

    private void Release()
    {
        if (released || Board == null)
        {
            return;
        }

        released = true;
        cast = 0;
        foreach (var (dirX, dirY) in Directions)
        {
            if (!HasTarget(dirX, dirY))
            {
                continue;
            }

            var shot = new Shot { X = Plant.mX + MuzzleX, Y = Plant.mY + MuzzleY, DirX = dirX, DirY = dirY };
            shot.Art = PlantArt.Create(RotobagaDefinition.ShotPrefab, Plant, PlantArt.Order(Board, Plant.mRow));
            shots.Add(shot);
        }
    }

    private void FlyShots()
    {
        if (shots.Count == 0 || !PlantEffectSpawner.TryGetAnchor(Plant, out var anchor, out _))
        {
            return;
        }

        float pixel = PlantArt.BoardPixel(Plant);
        // The anchor is the middle of the tile's floor: board px (mX + 40, mY + 80).
        float originX = Plant.mX + 40f;
        float originY = Plant.mY + 80f;

        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var shot = shots[i];
            shot.X += shot.DirX * Speed;
            shot.Y += shot.DirY * Speed;

            if (shot.Art != null)
            {
                shot.Art.transform.position = anchor + new Vector3((shot.X - originX) * pixel, -(shot.Y - originY) * pixel, 0f);
            }

            bool gone = shot.X < -60f || shot.X > 860f || shot.Y < 0f || shot.Y > 620f;
            if (!gone)
            {
                var hit = ZombieAt(shot.X, shot.Y);
                if (hit != null)
                {
                    hit.TakeDamage(shot.Damage, default);
                    ZombieClipEffect.SpawnHit(hit, RotobagaDefinition.HitPrefab, 0.8f);
                    gone = true;
                }
            }

            if (gone)
            {
                if (shot.Art != null)
                {
                    UnityEngine.Object.Destroy(shot.Art);
                }

                shots.RemoveAt(i);
            }
        }
    }

    // The zombie the shot is inside: in the lane whose muzzle height is nearest, overlapping it across.
    private Zombie ZombieAt(float x, float y)
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && x >= entry.Left && x <= entry.Right
                && Mathf.Abs(Board.GridToPixelY(Plant.mPlantCol, entry.Row) + MuzzleY - y) < 35f
                && !entry.Zombie.IsDeadOrDying())
            {
                return entry.Zombie;
            }
        }

        return null;
    }

    private void DropShots()
    {
        foreach (var shot in shots)
        {
            if (shot.Art != null)
            {
                UnityEngine.Object.Destroy(shot.Art);
            }
        }

        shots.Clear();
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        DropShots();
    }

    // Plant Food (wiki): a volley of big rutabagas, 70 damage each, in all four directions.
    internal void Feed() => volleys = 4;

    private void Volley()
    {
        if (volleys <= 0 || ++volleyClock % 15 != 0)
        {
            return;
        }

        volleys--;
        foreach (var (dirX, dirY) in Directions)
        {
            var shot = new Shot { X = Plant.mX + MuzzleX, Y = Plant.mY + MuzzleY, DirX = dirX, DirY = dirY, Damage = 70 };
            shot.Art = PlantArt.Create(RotobagaDefinition.ShotPrefab, Plant, PlantArt.Order(Board, Plant.mRow), 1.8f);
            shots.Add(shot);
        }
    }

    public override void Reset()
    {
        base.Reset();
        DropShots();
        cooldown = 100;
        cast = 0;
        released = false;
    }

    #endregion
}
