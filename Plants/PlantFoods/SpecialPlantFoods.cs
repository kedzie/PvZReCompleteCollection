using Il2CppReloaded.Gameplay;
using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using UnityEngine;
using static PvZCompleteCollection2.Plants.PlantFoods.BurstPlantFood;
using Shot = PvZCompleteCollection2.Plants.PlantFoods.PlantFoodShot;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Plant Food that does something of its own: more plants, sun, healing, hypnosis, a lasting change.
public static class SpecialPlantFoods
{
    // In Plant.mTargetX (saved with the game): this plant keeps what the Plant Food gave it.
    internal const int FedMarker = 4242;

    private const float Tile = 80f;

    public static void Register()
    {
        PlantFood.Register("CelerystalkerBehaviorController", Celerystalker);
        PlantFood.Register("ChiliBeanBehaviorController", ChiliBean);
        PlantFood.Register("PrimalPotatoMineBehaviorController", PrimalPotatoMine);
        PlantFood.Register("PrimalSunflowerBehaviorController", PrimalSunflower);
        PlantFood.Register("SunBeanBehaviorController", SunBean, Fed);
        PlantFood.Register("VamporciniBehaviorController", Vamporcini);
        PlantFood.Register("AloeBehaviorController", Aloe);
        PlantFood.Register("LemonaidBehaviorController", Lemonaid);
        PlantFood.Register("ZnakeLilyBehaviorController", ZnakeLily);
        PlantFood.Register("SweetheartSnareBehaviorController", SweetheartSnare);
        PlantFood.Register("DevourBloomBehaviorController", DevourBloom);
        PlantFood.Register("SnapPeaBehaviorController", SnapPea);
        PlantFood.Register("IceweedBehaviorController", Iceweed);
        PlantFood.Register("GuacodileBehaviorController", Guacodile);
    }

    private static bool Fed(CustomPlantBehaviorController controller)
    {
        return controller.Plant != null && controller.Plant.mTargetX == FedMarker;
    }

    // New plants of 'seed' on up to 'count' random free tiles.
    private static void SpawnPlants(PlantFoodEffect fx, SeedType seed, int count, Action<Plant> spawned = null)
    {
        var board = fx.Board;
        // Free tiles only: CanPlantAt also says yes on top of the same plant (that would feed it, and so on).
        var free = new List<(int Column, int Row)>();
        for (int row = 0; row < board.GetNumRows(); row++)
        {
            for (int column = 0; column < 9; column++)
            {
                if (PlantTiles.IsFree(board, column, row) && board.CanPlantAt(column, row, seed) == PlantingReason.Ok)
                {
                    free.Add((column, row));
                }
            }
        }

        for (int i = 0; i < count && free.Count > 0; i++)
        {
            int index = UnityEngine.Random.Range(0, free.Count);
            var (column, row) = free[index];
            free.RemoveAt(index);
            PlantTiles.Spawn(board, column, row, seed, spawned);
        }
    }

    // Three more Celery Stalkers.
    private static PlantFoodEffect Celerystalker()
    {
        return new BurstPlantFood
        {
            Art = "celerystalker",
            Duration = Frame(14 + 7 + 16),
            Strikes = new[] { Frame(14) },
            Strike = (fx, _) => SpawnPlants(fx, CelerystalkerDefinition.PlantSeedType, 3),
        };
    }

    // Up to three more Chili Beans.
    private static PlantFoodEffect ChiliBean()
    {
        return new BurstPlantFood
        {
            Art = "chilibean",
            Duration = Frame(89),
            Strikes = new[] { Frame(59) },
            Strike = (fx, _) => SpawnPlants(fx, ChiliBeanDefinition.PlantSeedType, 3),
        };
    }

    // Arms at once and two armed copies appear.
    private static PlantFoodEffect PrimalPotatoMine()
    {
        return new BurstPlantFood
        {
            Art = "primal_potatomine",
            Duration = Frame(16 + 15 + 16),
            Strikes = new[] { Frame(20) },
            Strike = (fx, _) =>
            {
                fx.Owner.TryCast<PrimalPotatoMineBehaviorController>()?.ArmNow();
                SpawnPlants(fx, PrimalPotatoMineDefinition.PlantSeedType, 2, plant =>
                {
                    CustomPlantBehaviorController.GetFor(plant)?.TryCast<PrimalPotatoMineBehaviorController>()?.ArmNow();
                });
            },
        };
    }

    // Three big suns: 225.
    private static PlantFoodEffect PrimalSunflower()
    {
        return new BurstPlantFood
        {
            Art = "primal_sunflower",
            Duration = Frame(18 + 22 + 19),
            Strikes = Repeat(Frame(24), 10, 5),
            Strike = (fx, coin) =>
            {
                fx.Board.AddCoin(fx.Plant.mX + coin * 8f, fx.Plant.mY, coin < 4 ? CoinType.LargeSun : CoinType.Sun,
                    CoinMotion.FromPlant);
            },
        };
    }

    // Turns golden: whoever eats it now pays 0.75 sun a point of damage.
    private static PlantFoodEffect SunBean()
    {
        return new LastingPlantFood
        {
            Art = "sunbean",
            Also = new[] { "fx_sunburst" },
            Clip = Frame(31),
            Apply = fx =>
            {
                fx.Plant.mTargetX = FedMarker;
                if (PlantFoodProps.TryPoint(fx.Plant, fx.Plant.mX + 40f, fx.Plant.mRow, 35f, out var at))
                {
                    PlantFoodProps.Flash(fx.Plant, "fx_sunburst", at, fx.Plant.mRow, 3.3f, 0.45f);
                }
            },
            Still = fx => !fx.Plant.mDead,
            Look = _ => "loop",
        };
    }

    // Never rests again.
    private static PlantFoodEffect Vamporcini()
    {
        return new LastingPlantFood
        {
            Art = "vamporcini",
            Clip = Frame(30 + 30 + 54),
            Apply = fx =>
            {
                fx.Plant.mTargetX = FedMarker;
                fx.Plant.mPlantHealth = fx.Plant.mPlantMaxHealth;
            },
        };
    }

    // The 3x3 around it: full health and a tenth on top.
    private static PlantFoodEffect Aloe()
    {
        int loopStart = Frame(39);
        return new BurstPlantFood
        {
            Art = "aloe",
            OffAt = loopStart + 120,
            Duration = loopStart + 120 + Frame(39),
            Strikes = new[] { loopStart },
            Strike = (fx, _) =>
            {
                var self = fx.Plant;
                foreach (var item in fx.Board.m_plants.m_list)
                {
                    var plant = item.mItem;
                    if (plant != null && !plant.mDead && plant.mPlantMaxHealth > 0
                        && Math.Abs(plant.mPlantCol - self.mPlantCol) <= 1 && Math.Abs(plant.mRow - self.mRow) <= 1)
                    {
                        plant.mPlantHealth = Math.Max(plant.mPlantHealth, plant.mPlantMaxHealth * 11 / 10);
                    }
                }
            },
        };
    }

    // The eight plants around it work three times as fast for 8 s.
    private static PlantFoodEffect Lemonaid()
    {
        return new BurstPlantFood
        {
            Art = "lemonaid",
            HoldTicks = Frame(85),
            Duration = 800,
            Each = fx =>
            {
                if (fx.Ticks % 5 != 0)
                {
                    return;
                }

                var self = fx.Plant;
                foreach (var item in fx.Board.m_plants.m_list)
                {
                    var plant = item.mItem;
                    if (plant != null && !plant.mDead && plant.Pointer != self.Pointer
                        && Math.Abs(plant.mPlantCol - self.mPlantCol) <= 1 && Math.Abs(plant.mRow - self.mRow) <= 1
                        && plant.mLaunchCounter > 11)
                    {
                        plant.mLaunchCounter -= 10;
                    }
                }
            },
        };
    }

    // Tornadoes on five zombies anywhere.
    private static PlantFoodEffect ZnakeLily()
    {
        return new BurstPlantFood
        {
            Art = "znakelily",
            Duration = Frame(120),
            Strikes = new[] { Frame(60) },
            Strike = (fx, _) =>
            {
                var controller = fx.Owner.TryCast<ZnakeLilyBehaviorController>();
                var done = new HashSet<IntPtr>();
                foreach (var zombie in Shot.Random(fx.Board, 5))
                {
                    if (done.Add(zombie.Pointer))
                    {
                        controller?.Transform(zombie);
                    }
                }
            },
        };
    }

    // Every Sweetheart Snare throws thorns both ways down its lane.
    private static PlantFoodEffect SweetheartSnare()
    {
        var props = new PlantFoodProps();
        return props.Attach(new BurstPlantFood
        {
            Art = "sweetheartsnare",
            Also = new[] { "fx_thorn" },
            HoldTicks = Frame(85),
            Duration = Frame(85) + 40,
            Strikes = new[] { Frame(22), Frame(44), Frame(66) },
            Strike = (fx, _) =>
            {
                var rows = new List<int>();
                foreach (var item in fx.Board.m_plants.m_list)
                {
                    var plant = item.mItem;
                    if (plant != null && !plant.mDead && plant.mSeedType == SweetheartSnareDefinition.PlantSeedType)
                    {
                        rows.Add(plant.mRow);
                        ThrowThorns(props, fx, plant);
                    }
                }

                foreach (var row in rows)
                {
                    foreach (var zombie in Shot.Zombies(fx.Board, z => z.mRow == row))
                    {
                        Shot.Hurt(zombie, 100);
                    }
                }
            },
        });
    }

    // One thorn forwards and one backwards from a Snare, as fast as the eye can follow.
    private static void ThrowThorns(PlantFoodProps props, BurstPlantFood fx, Plant snare)
    {
        const float Speed = 14f;    // board pixels a tick
        const float Height = 30f;
        int row = snare.mRow;
        float x = snare.mX + 40f;
        foreach (bool back in new[] { false, true })
        {
            float end = back ? -20f : fx.Board.GridToPixelX(8, row) + 120f;
            if (!PlantFoodProps.TryPoint(snare, x, row, Height, out var from)
                || !PlantFoodProps.TryPoint(snare, end, row, Height, out var to))
            {
                continue;
            }

            props.Fly(snare, "fx_thorn", from, () => to, row, (int)(Math.Abs(end - x) / Speed) + 1, mirrored: back);
        }
    }

    // Its clones lunge up under the first zombie of the lane: 400 over a large area.
    private static PlantFoodEffect DevourBloom()
    {
        return new BurstPlantFood
        {
            Art = "devourbloom",
            Duration = Frame(30 + 74 + 30),
            Strikes = new[] { Frame(30 + 40) },
            Strike = (fx, _) =>
            {
                var first = Shot.First(fx.Board, fx.Plant.mRow);
                if (first == null)
                {
                    return;
                }

                var rect = first.GetZombieRect();
                float x = rect.x + rect.width / 2f;
                int row = first.mRow;
                foreach (var zombie in Shot.Zombies(fx.Board, z => Shot.Near(z, x, row, 1, 1.5f * Tile)))
                {
                    Shot.Hurt(zombie, 400);
                }

                fx.Board.ShakeBoard(3, -4);
            },
        };
    }

    // Burrows, eats up to five zombies (six peas into any it cannot), then spits a head for each one eaten.
    private static PlantFoodEffect SnapPea()
    {
        int eaten = 0;
        int burrowed = Frame(21);
        int surfaced = burrowed + 200;
        return new BurstPlantFood
        {
            Art = "snappea",
            Cues = new[] { (surfaced, "fire"), (surfaced + 20 + 5 * 20, "end") },
            Duration = surfaced + 20 + 5 * 20 + Frame(26),
            Strikes = new[] { burrowed + 40, surfaced + 25, surfaced + 45, surfaced + 65, surfaced + 85, surfaced + 105 },
            Strike = (fx, hit) =>
            {
                var plant = fx.Plant;
                float y = plant.mY + 60f;
                if (hit == 0)
                {
                    var done = new HashSet<IntPtr>();
                    foreach (var zombie in Shot.Random(fx.Board, 5))
                    {
                        if (!done.Add(zombie.Pointer))
                        {
                            continue;
                        }

                        if (Shot.IsBig(zombie))
                        {
                            Shot.Hurt(zombie, 6 * 60);
                        }
                        else
                        {
                            zombie.DieNoLoot();
                            eaten++;
                        }
                    }

                    return;
                }

                if (hit <= eaten)
                {
                    Shot.Along(fx, SnapPeaHeadProjectileDefinition.SnapPeaHeadProjectileType, plant.mX + 40f, y, 3f, 1f,
                        (zombie, _) =>
                        {
                            Shot.Hurt(zombie, 400);
                            return false;
                        });
                }
            },
        };
    }

    // A saw of ice down the lane: everyone on it goes back to the far end, chilled.
    // A saw of ice rolls down the lane: each zombie it reaches is chilled and sent to the back.
    private static PlantFoodEffect Iceweed()
    {
        const int SawTicks = 90;
        int loopStart = Frame(15);
        var props = new PlantFoodProps();
        return props.Attach(new BurstPlantFood
        {
            Art = "iceweed",
            Also = new[] { "fx_saw", "fx_sawhit" },
            OffAt = loopStart + 100,
            HoldTicks = loopStart + 100 + Frame(10),
            Duration = Math.Max(loopStart + 100 + Frame(10), loopStart + 30 + SawTicks + 30),
            Strikes = new[] { loopStart + 30 },
            Strike = (fx, _) =>
            {
                var plant = fx.Plant;
                var board = fx.Board;
                int row = plant.mRow;
                float start = plant.mX + 50f;
                float end = board.GridToPixelX(8, row) + 130f;
                ZombieWarp.Begin(board);

                // Where they stood when it was thrown, nearest first: the saw reaches each in turn.
                var waiting = Shot.Zombies(board, z => z.mRow == row)
                    .Select(z => (Id: board.ZombieGetID(z), At: Math.Max(start, z.GetZombieRect().x)))
                    .ToList();

                void Reach(float x)
                {
                    for (int i = waiting.Count - 1; i >= 0; i--)
                    {
                        if (waiting[i].At > x)
                        {
                            continue;
                        }

                        var zombie = board.ZombieTryToGet(waiting[i].Id);
                        waiting.RemoveAt(i);
                        if (zombie == null || zombie.IsDeadOrDying() || zombie.mController == null)
                        {
                            continue;
                        }

                        if (PlantFoodProps.TryPoint(plant, zombie.GetZombieRect().x + 30f, row, 0f, out var hit))
                        {
                            props.Spawn(plant, "fx_sawhit", hit, row, Frame(17));
                        }

                        zombie.ApplyChill(false);
                        if (ZombieWarp.CanBeWarped(zombie))
                        {
                            ZombieWarp.Teleport(board, zombie, 20, 40, 0);
                        }
                    }
                }

                if (!PlantFoodProps.TryPoint(plant, start, row, 0f, out var from))
                {
                    Reach(float.MaxValue);
                    return;
                }

                props.Spawn(plant, "fx_saw", from, row, SawTicks, t =>
                {
                    float x = Mathf.Lerp(start, end, t);
                    Reach(x);
                    return PlantFoodProps.TryPoint(plant, x, row, 0f, out var at) ? at : null;
                }, () => Reach(float.MaxValue));
            },
        });
    }

    // Knocks back what is near and sends two small Guacodiles down the lane.
    private static PlantFoodEffect Guacodile()
    {
        return new BurstPlantFood
        {
            Art = "guacodile",
            Duration = Frame(56),
            Strikes = new[] { Frame(38), Frame(38) + 25 },
            Strike = (fx, hit) =>
            {
                var plant = fx.Plant;
                var board = fx.Board;
                if (hit == 0)
                {
                    foreach (var zombie in Shot.Zombies(board,
                                 z => Shot.Near(z, plant.mX + Tile / 2f, plant.mRow, 1, 1.5f * Tile)))
                    {
                        if (!Shot.IsBig(zombie))
                        {
                            ZombiePushBack.Push(zombie, board, Tile, 25, 30f);
                        }
                    }
                }

                Shot.Along(fx, GuacodileProjectileDefinition.GuacodileProjectileType, plant.mX + 30f,
                    plant.mY + 29f, 3.33f, 0.7f, (zombie, _) =>
                    {
                        Shot.Hurt(zombie, 300);
                        return true;
                    });
            },
        };
    }
}
