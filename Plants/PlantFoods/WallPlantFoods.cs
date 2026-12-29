using Il2CppReloaded.Gameplay;
using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using static PvZCompleteCollection2.Plants.PlantFoods.BurstPlantFood;
using Shot = PvZCompleteCollection2.Plants.PlantFoods.PlantFoodShot;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Plant Food of the walls (CoreLib only feeds a nut that is healthy; a damaged one is healed instead) and the lures. Armour is
// health above the maximum, which the game saves.
public static class WallPlantFoods
{
    private const float Tile = 80f;

    public static void Register()
    {
        PlantFood.Register("PrimalWallnutBehaviorController", PrimalWallnut, Armored);
        PlantFood.Register("ExplodeONutBehaviorController", ExplodeONut, Armored);
        PlantFood.Register("PeanutBehaviorController", () => new PeanutPlantFood(), Armored);
        PlantFood.Register("BlockoliBehaviorController", Blockoli, Armored);
        PlantFood.Register("InfinutBehaviorController", Infinut);
        PlantFood.Register("SweetPotatoBehaviorController", () => Lure("sweetpotato", Frame(37), Frame(12)));
        PlantFood.Register("HotDateBehaviorController", () => Lure("hotdate", Frame(7 + 32 + 15), Frame(7 + 8)));
    }

    private static bool Armored(CustomPlantBehaviorController controller)
    {
        var plant = controller.Plant;
        return plant != null && plant.mPlantHealth > plant.mPlantMaxHealth;
    }

    // Armour that soaks 'armor' damage (or one squish) on top of full health.
    private static LastingPlantFood Armor(string art, int clip, int armor)
    {
        return new LastingPlantFood
        {
            Art = art,
            Clip = clip,
            Apply = fx => fx.Plant.mPlantHealth = fx.Plant.mPlantMaxHealth + armor,
            Still = fx => Armored(fx.Owner),
            Squish = fx =>
            {
                if (!Armored(fx.Owner))
                {
                    return false;
                }

                fx.Plant.mPlantHealth = fx.Plant.mPlantMaxHealth;
                return true;
            },
        };
    }

    // How much of the armour is left, as the armoured idle poses.
    private static Func<LastingPlantFood, string> Worn(int armor)
    {
        return fx => fx.Plant.mPlantHealth - fx.Plant.mPlantMaxHealth > armor / 2 ? "loop" : "worn";
    }

    // Rock armour of 8000; it does not turn away instant kills.
    private static PlantFoodEffect PrimalWallnut()
    {
        var armor = Armor("primal_wallnut", Frame(20), 8000);
        armor.Look = Worn(8000);
        armor.Squish = null;
        return armor;
    }

    // Armour of 3000 (or one smash), and an extra explosion when it is gone.
    private static PlantFoodEffect ExplodeONut()
    {
        var armor = Armor("explodeonut", Frame(20), 3000);
        armor.Look = Worn(3000);
        armor.Lost = fx => fx.Owner.TryCast<ExplodeONutBehaviorController>()?.Blast();
        return armor;
    }

    // Sixty peas in two seconds, full health and a 4000 helmet.
    private class PeanutPlantFood : LastingPlantFood
    {
        private const int Peas = 60;
        private const int Start = 60;        // the "on" clip
        private const int Spray = 200;

        private int fired;

        public PeanutPlantFood()
        {
            Art = "peanut";
            Clip = Start + Spray + 56;
            Apply = fx => fx.Plant.mPlantHealth = fx.Plant.mPlantMaxHealth + 4000;
            Still = fx => Armored(fx.Owner);
            Squish = fx =>
            {
                if (!Armored(fx.Owner))
                {
                    return false;
                }

                fx.Plant.mPlantHealth = fx.Plant.mPlantMaxHealth;
                return true;
            };
        }

        public override bool Update()
        {
            if (!Resumed)
            {
                while (fired < Peas && Ticks >= Start + fired * Spray / Peas)
                {
                    var pea = Owner.SpawnProjectile(ProjectileType.PeashooterPea);
                    pea.mPosX += fired % 2 * 20f;
                    pea.mPosY += 19f + fired % 2 * 16f;
                    fired++;
                }

                if (Ticks == Start + Spray)
                {
                    Overlay?.Play("off");
                }
            }

            return base.Update();
        }
    }

    // A swing around itself (285 damage and a stun), then two shields that take 8000.
    private static PlantFoodEffect Blockoli()
    {
        var armor = Armor("blockoli", Frame(22 + 27 + 26), 8000);
        armor.Strike = fx =>
        {
            var plant = fx.Plant;
            foreach (var zombie in Shot.Zombies(fx.Board, z => Shot.Near(z, plant.mX + Tile / 2f, plant.mRow, 1, 1.5f * Tile)))
            {
                Shot.Hurt(zombie, 285);
                if (!zombie.IsDeadOrDying())
                {
                    ZombieStun.Apply(zombie, 300);
                }
            }
        };
        armor.StrikeAt = Frame(22);
        armor.Look = fx =>
        {
            foreach (var attack in new[] { "attack_start", "attack_loop", "attack_end" })
            {
                if (fx.Owner.IsCustomAnimationActive(attack))
                {
                    return attack;
                }
            }

            return "loop";
        };
        return armor;
    }

    // Full health, then the force field over every lane of its column (see Defs/Infinut.cs).
    private static PlantFoodEffect Infinut()
    {
        return new LastingPlantFood
        {
            Art = "infinut",
            Also = new[] { "infinut_shield" },
            Clip = Frame(38),
            Apply = fx => fx.Owner.TryCast<InfinutBehaviorController>()?.Restore(),
            StrikeAt = Frame(15),
            Strike = fx => fx.Owner.TryCast<InfinutBehaviorController>()?.RaiseField(),
        };
    }

    // Full health, and everyone in the neighbouring lanes up to four tiles ahead is drawn over.
    private static PlantFoodEffect Lure(string art, int clip, int strike)
    {
        return new LastingPlantFood
        {
            Art = art,
            Clip = clip,
            Apply = fx => fx.Plant.mPlantHealth = fx.Plant.mPlantMaxHealth,
            StrikeAt = strike,
            Strike = fx =>
            {
                var plant = fx.Plant;
                var board = fx.Board;
                foreach (var zombie in Shot.Zombies(board, z => Math.Abs(z.mRow - plant.mRow) == 1
                                                                && z.mPosX > plant.mX - Tile / 2f
                                                                && z.mPosX < plant.mX + 4f * Tile))
                {
                    if (ZombieLaneLure.CanBeMoved(zombie) && !ZombieLaneLure.CrossesWater(board, zombie, plant.mRow))
                    {
                        ZombieLaneLure.Start(zombie, plant.mRow);
                    }
                }
            },
        };
    }
}
