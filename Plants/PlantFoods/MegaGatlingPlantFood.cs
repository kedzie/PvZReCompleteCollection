using Il2CppReloaded.Gameplay;
using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Plants;
using UnityEngine;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Mega Gatling Pea's Plant Food.
// Wiki (plantsvszombies.wiki.gg/wiki/Mega_Gatling_Pea): "150 peas in two seconds" (3000 damage, 20 each), then 5 peas per
// volley for good and three stars on the helmet. PvZ2 data: PlantFoodProjectileCount 150, PlantFoodDurationSeconds 3.5,
// Play_Peashooter_Food. Here: 150 native peas over 200 ticks (the wiki's two seconds) after a short wind-up, then the
// upgraded look (idle_stage2 / attack_stage2) and 5 peas (MegaGatlingBehaviorController.Upgraded, saved with the board).
public class MegaGatlingPlantFood : PlantFoodEffect
{
    private const int PeaCount = 150;
    private const int WindUpTicks = 15;
    private const int BarrageTicks = 200;

    // The peas leave the same mouth as a normal volley; a little vertical scatter makes the stream read as a storm.
    private const float MouthHeightOffset = 23f;
    private const float Scatter = 7f;

    private int fired;

    public override void Preload()
    {
        PlantFoodSet.Preload("megagatling", "megagatling_stage2");
    }

    public override void Begin()
    {
        // The upgraded look, if it is already on, is put away for the burst (the controller puts it back).
        (Owner.TryCast<MegaGatlingBehaviorController>())?.DropUpgradedLook();
        Overlay = PlantSkinOverlay.Create(Owner, PlantFoodSet.Prefab("megagatling"));
    }

    public override bool Update()
    {
        if (Ticks < WindUpTicks)
        {
            return true;
        }

        int due = Math.Min(PeaCount, (Ticks - WindUpTicks) * PeaCount / BarrageTicks);
        for (; fired < due; fired++)
        {
            var pea = Owner.SpawnProjectile(ProjectileType.PeashooterPea);
            pea.mPosY += MouthHeightOffset + UnityEngine.Random.Range(-Scatter, Scatter);
            pea.mDamageRangeFlags = DamageRangeFlags.Ground;
        }

        return fired < PeaCount;
    }

    // Also when the round ends in mid-barrage: the upgrade is paid for.
    public override void End()
    {
        if (!Plant.mDead)
        {
            Plant.mTargetX = MegaGatlingBehaviorController.UpgradedMarker;
        }
    }
}
