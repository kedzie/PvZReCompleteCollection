using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Plants;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Endurian's Plant Food.
// Wiki (plantsvszombies.wiki.gg/wiki/Endurian): metallic armour with bigger spikes that absorbs up to 6000 damage or one
// Gargantuar smash. PvZ2 data: PlantFoodShieldHitpoints 6000, spikes 30 (normal 20), Play_Plant_Endurian_Plantfood.
// Instant and permanent: the plant is topped up and given the 6000 on top; everything about the armour itself lives in
// EndurianBehaviorController (health above the maximum IS the armour, so it is saved with the board).
public class EndurianPlantFood : PlantFoodEffect
{
    public override void Preload()
    {
        PlantFoodSet.Preload("endurian");
    }

    public override void Begin()
    {
        Owner.TryCast<EndurianBehaviorController>()?.PutOnArmor();
    }

    public override bool Update()
    {
        return false;
    }
}
