using Il2CppReloaded.Gameplay;
using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Plants;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Laser Bean's Plant Food.
// Wiki (plantsvszombies.wiki.gg/wiki/Laser_Bean): a powerful laser blast from its mouth, 1800 damage to every zombie caught
// (the whole row). PvZ2: clips plantfood_on (25 frames), plantfood (55), plantfood_off (25) at 30 fps; Play_LaserBean_Food
// (baked on the first frame) and one ExecuteAttack event on the blast frame. The "plantfood" clip itself draws PvZ2's
// sweeping beam far down the lane.
public class LaserBeanPlantFood : PlantFoodEffect
{
    private const int Damage = 1800;
    private const float RightEdgeSlack = 60f;
    private const int LastColumnIndex = 8;

    // (25 + 55 + 25) frames at 30 fps in ticks, and the blast when the art is missing.
    private const int ClipTicks = 350;
    private const int FallbackBlastTick = 185;

    private bool blasted;

    public override void Preload()
    {
        PlantFoodSet.Preload("laserbean");
    }

    public override void Begin()
    {
        Overlay = PlantSkinOverlay.Create(Owner, PlantFoodSet.Prefab("laserbean"));
    }

    public override bool Update()
    {
        if (Overlay == null && Ticks == FallbackBlastTick)
        {
            OnAttackEvent();
        }

        if (Ticks < ClipTicks)
        {
            return true;
        }

        if (!blasted)
        {
            OnAttackEvent();
        }

        return false;
    }

    public override void OnAttackEvent()
    {
        if (blasted || Board == null)
        {
            return;
        }

        blasted = true;

        float edge = Board.GridToPixelX(LastColumnIndex, Plant.mRow) + RightEdgeSlack;
        float plantX = Plant.mX;

        var victims = new List<Zombie>();
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == Plant.mRow && entry.Right > plantX && entry.Left <= edge)
            {
                victims.Add(entry.Zombie);
            }
        }

        foreach (var zombie in victims)
        {
            if (zombie.IsDeadOrDying())
            {
                continue;
            }

            if (LaserBeanDefinition.BeamHitPrefab != null)
            {
                ZombieClipEffect.Spawn(zombie, LaserBeanDefinition.BeamHitPrefab, "animation", 1f);
            }

            zombie.TakeDamage(Damage, DamageFlags.HitsShieldAndBody);
        }
    }
}
