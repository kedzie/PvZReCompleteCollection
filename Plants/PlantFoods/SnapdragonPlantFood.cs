using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Plants;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Snapdragon's Plant Food.
// Wiki (plantsvszombies.wiki.gg/wiki/Snapdragon): grows wings, flies up a little and releases a burst of fire in a 3x3 square
// in front of him, 1800 damage to everything in it. PvZ2: the "plantfood" clip (101 frames at 30 fps) with play_sound at
// +3 (Nitro_Start), +20 (Nitro_Flap), +44 (Nitro_Fire), use_action at +44 and deal_damage at +65. The sounds and two
// ExecuteAttack events (+44 the flames, +65 the damage) are baked into the overlay clip.
// Not ported: PvZ2's own Plant Food fireball art (the normal breath's flames are drawn twice as far instead).
public class SnapdragonPlantFood : PlantFoodEffect
{
    private const int Damage = 1800;
    private const float TileWidth = 80f;

    // 101 frames at 30 fps, in ticks, and the event frames for when the art is missing.
    private const int ClipTicks = 337;
    private const int FlameTicks = 147;
    private const int DamageTicks = 217;

    private int events;

    public override void Preload()
    {
        PlantFoodSet.Preload("snapdragon");
    }

    public override void Begin()
    {
        Overlay = PlantSkinOverlay.Create(Owner, PlantFoodSet.Prefab("snapdragon"));
    }

    public override bool Update()
    {
        if (Overlay == null && (Ticks == FlameTicks || Ticks == DamageTicks))
        {
            OnAttackEvent();
        }

        if (Ticks < ClipTicks)
        {
            return true;
        }

        // The damage is never lost, even if its event did not arrive.
        while (events < 2)
        {
            OnAttackEvent();
        }

        return false;
    }

    public override void OnAttackEvent()
    {
        var controller = Owner.TryCast<SnapdragonBehaviorController>();
        if (controller == null)
        {
            events = 2;
            return;
        }

        var plantRect = Plant.GetPlantRect();
        float left = plantRect.x + plantRect.width / 2f;
        float right = left + 3f * TileWidth;

        events++;
        if (events == 1)
        {
            controller.SpawnFireArt(0f);
            controller.SpawnFireArt(TileWidth);
            ScorchoakBehaviorController.LightArea(Board, Plant.mRow - 1, Plant.mRow + 1, left, right);
            BossBalls.MeltIceBall(Board, Plant.mRow);
        }
        else if (events == 2)
        {
            PlantFoodSet.DamageZombies(Board, Damage, zombie =>
            {
                if (Math.Abs(zombie.mRow - Plant.mRow) > 1 && zombie.mZombieType != Il2CppReloaded.Gameplay.ZombieType.Boss)
                {
                    return false;
                }

                var rect = zombie.GetZombieRect();
                if (rect.x >= right || rect.x + rect.width <= left)
                {
                    return false;
                }

                zombie.mChilledCounter = 0;
                return true;
            });
        }
    }
}
