using Il2CppReloaded.Gameplay;
using Il2CppReloaded.Data;
using Il2CppReloaded.Services;
using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Plants;
using Il2CppSource.Utils;
using PvZReCoreLib.Util;
using UnityEngine;
using static PvZCompleteCollection2.Plants.PlantFoods.BurstPlantFood;
using Shot = PvZCompleteCollection2.Plants.PlantFoods.PlantFoodShot;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Plant Food of the plants that fire things. What the wiki says and what was built is recorded in each plant's own file header.
public static class ShooterPlantFoods
{
    public static void Register()
    {
        PlantFood.Register("PeapodBehaviorController", Peapod);
        PlantFood.Register("UltomatoBehaviorController", Ultomato);
        PlantFood.Register("PrimalPeashooterBehaviorController", PrimalPeashooter);
        PlantFood.Register("ElectricPeashooterBehaviorController", ElectricPeashooter);
        PlantFood.Register("SourshotBehaviorController", Sourshot);
        PlantFood.Register("FirePeashooterBehaviorController", FirePeashooter);
        PlantFood.Register("HomingThistleBehaviorController", HomingThistle);
        PlantFood.Register("DartichokeBehaviorController", Dartichoke);
        PlantFood.Register("SlingPeaBehaviorController", SlingPea);
        PlantFood.Register("CitronBehaviorController", Citron);
        PlantFood.Register("AkeeBehaviorController", Akee);
        PlantFood.Register("PepperpultBehaviorController", Pepperpult);
        PlantFood.Register("CoconutCannonBehaviorController", CoconutCannon);
        PlantFood.Register("BananaLauncherBehaviorController", BananaLauncher);
        PlantFood.Register("MissileToeBehaviorController", MissileToe);
        PlantFood.Register("DuskLobberBehaviorController", DuskLobber);
        PlantFood.Register("AppleMortarBehaviorController", AppleMortar);
        PlantFood.Register("DandelionBehaviorController", Dandelion);
        PlantFood.Register("BoomberryBehaviorController", Boomberry);
        PlantFood.Register("SakuraBehaviorController", Sakura);
        PlantFood.Register("BowlingBulbBehaviorController", () => new BowlingBulbPlantFood());
        PlantFood.Register("LightningReedBehaviorController", LightningReed);
        PlantFood.Register("ElectricBlueberryBehaviorController", ElectricBlueberry);
    }

    private static T Definition<T>(ProjectileType type) where T : ProjectileDefinition
    {
        return ReloadedUtils.DataService.GetProjectileDefinition(type)?.TryCast<T>();
    }

    private static void Hit(Zombie zombie, GameObject prefab, float seconds = 1f)
    {
        if (zombie != null && prefab != null && zombie.mController != null)
        {
            ZombieClipEffect.SpawnHit(zombie, prefab, seconds);
        }
    }

    private static Vector2 Muzzle(Plant plant, float fx, float fy)
    {
        var rect = plant.GetPlantRect();
        return new Vector2(rect.x + rect.width * fx, rect.y + rect.height * fy);
    }

    // Only with all five heads (a planting before that grows a head). Five giant peas of 400 damage down the lane, however
    // many heads there are; they leave on the clip's use_action frames (60, 92, ... counted from the start of "on").
    private static PlantFoodEffect Peapod()
    {
        return new BurstPlantFood
        {
            Art = "peapod",
            Duration = Frame(227),
            Strikes = Repeat(Frame(60), Frame(32), 5),
            Strike = (fx, _) =>
            {
                var type = MegaGatlingGiantPeaDefinition.GiantPeaProjectileType;
                var plant = fx.Plant;
                Shot.Along(fx, type, plant.mX + 30f, plant.mY + 56f, 3.33f, 1f, (zombie, _) =>
                {
                    Hit(zombie, Definition<MegaGatlingGiantPeaDefinition>(type)?.HitEffectPrefab);
                    Shot.Hurt(zombie, 400);
                    return false;
                });
            },
        };
    }

    // Only at full size (stage three). He blows himself up: 1800 damage to every zombie on the lawn, and he is gone.
    private static PlantFoodEffect Ultomato()
    {
        bool blown = false;
        return new BurstPlantFood
        {
            Art = "ultomato",
            Duration = Frame(69),
            Strikes = new[] { Frame(25) },
            Strike = (fx, _) =>
            {
                blown = true;
                foreach (var zombie in Shot.Zombies(fx.Board))
                {
                    Shot.Hurt(zombie, 1800);
                }
            },
            Ended = fx =>
            {
                if (blown && !fx.Plant.mDead)
                {
                    fx.Plant.Die();
                }
            },
        };
    }

    // Five rock peas of 100 damage that always push back.
    private static PlantFoodEffect PrimalPeashooter()
    {
        return new BurstPlantFood
        {
            Art = "primal_peashooter",
            Duration = Frame(13) * 5,
            Strikes = Repeat(Frame(2), Frame(13), 5),
            Strike = (fx, _) =>
            {
                var type = PrimalPeaProjectileDefinition.PrimalPeaProjectileType;
                var plant = fx.Plant;
                var board = fx.Board;
                float y = plant.mY + PrimalPeashooterBehaviorController.MouthHeightOffset
                                   + PrimalPeashooterBehaviorController.RockPeaAnchorDrop;
                Shot.Along(fx, type, plant.mX + 30f, y, 3.33f, 1f, (zombie, _) =>
                {
                    Hit(zombie, Definition<PrimalPeaProjectileDefinition>(type)?.HitEffectPrefab);
                    Shot.Hurt(zombie, 100);
                    if (PrimalPeaBehaviorController.CanBeShoved(zombie))
                    {
                        ZombiePushBack.Push(zombie, board, 64f, 15, 25f);
                    }

                    return false;
                });
            },
        };
    }

    // Three big electric peas at the closest zombies; each bursts over its neighbours.
    private static PlantFoodEffect ElectricPeashooter()
    {
        var props = new PlantFoodProps();
        return props.Attach(new BurstPlantFood
        {
            Art = "electric_peashooter",
            Also = new[] { "fx_electroball_small" },
            Duration = Frame(79),
            Strikes = new[] { Frame(40) },
            Strike = (fx, _) =>
            {
                var type = ElectricPeaProjectileDefinition.ElectricPeaProjectileType;
                var plant = fx.Plant;
                var board = fx.Board;
                float hang = ElectricPeashooterBehaviorController.BallAnchorDrop;
                float y = plant.mY + 23f + hang;
                var targets = AimedFlight.ClosestToHouse(board, 3, true);
                for (int i = 0; i < targets.Count; i++)
                {
                    Shot.At(fx, type, targets[i], plant.mX + 30f, y, hang, 50 + i * 12, 0f, 2f, (target, x, row) =>
                    {
                        Shot.Hurt(target, 300);
                        var effect = Definition<ElectricPeaProjectileDefinition>(type)?.HitEffectPrefab;
                        foreach (var zombie in Shot.Zombies(board, z => Shot.Near(z, x, row, 1, 120f)))
                        {
                            Shot.Hurt(zombie, 60);
                            Hit(zombie, effect);
                        }

                        Burst(props, fx, x, row);
                    });
                }
            },
        });
    }

    // Six small electric peas fly out of a big one where it lands (to be seen only: the damage is the big pea's).
    private static void Burst(PlantFoodProps props, BurstPlantFood fx, float x, int row)
    {
        var plant = fx.Plant;
        if (!PlantFoodProps.TryPoint(plant, x, row, 45f, out var from))
        {
            return;
        }

        float reach = 110f * PlantFoodProps.Pixel(plant);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI / 3f;
            var to = from + new Vector3(Mathf.Cos(angle) * reach, Mathf.Sin(angle) * reach, 0f);
            props.Fly(plant, "fx_electroball_small", from, () => to, row, 24);
        }
    }

    // 3.1 s of rapid lemons, each its normal shot (damage and knock-back).
    private static PlantFoodEffect Sourshot()
    {
        return new BurstPlantFood
        {
            Art = "sourshot",
            Duration = Frame(90),
            Strikes = Repeat(Frame(17), 11, 20),
            Strike = (fx, _) =>
            {
                var shot = fx.Owner.SpawnProjectile(SourshotProjectileDefinition.SourshotProjectileType);
                shot.mPosY += SourshotBehaviorController.MouthHeightOffset + SourshotBehaviorController.LemonAnchorDrop;
            },
        };
    }

    // About 3 s of flame down the lane, eight hits of 225.
    private static PlantFoodEffect FirePeashooter()
    {
        int loopStart = Frame(21);
        return new BurstPlantFood
        {
            Art = "firepeashooter",
            OffAt = loopStart + 300,
            Duration = loopStart + 300 + Frame(17),
            Strikes = Repeat(loopStart, 40, 8),
            Strike = (fx, _) =>
            {
                var plant = fx.Plant;
                var board = fx.Board;
                for (float forward = 20f; plant.mX + forward < 780f; forward += 90f)
                {
                    SnapdragonBehaviorController.SpawnFire(board, plant, forward, 0);
                }

                int row = plant.mRow;
                float from = plant.mX;
                ScorchoakBehaviorController.LightArea(board, row, row, from, 860f);
                BossBalls.MeltIceBall(board, row);
                foreach (var zombie in Shot.Zombies(board, z => z.mRow == row && z.mPosX > from - 20f))
                {
                    zombie.RemoveColdEffects();
                    Shot.Hurt(zombie, 225);
                }
            },
        };
    }

    // Ten needles of 240 at random zombies over 2 s.
    private static PlantFoodEffect HomingThistle()
    {
        int loopStart = Frame(25);
        return new BurstPlantFood
        {
            Art = "homingthistle",
            OffAt = loopStart + 200,
            Duration = loopStart + 200 + Frame(28),
            Strikes = Repeat(loopStart, 20, 10),
            Strike = (fx, _) =>
            {
                var type = HomingThistleProjectileDefinition.ThistleProjectileType;
                var from = Muzzle(fx.Plant, 0.75f, 0.2f);
                foreach (var target in Shot.Random(fx.Board, 1))
                {
                    Shot.At(fx, type, target, from.x, from.y, 0f, 60, UnityEngine.Random.Range(-60f, 90f), 1f,
                        (zombie, _, _) =>
                        {
                            Hit(zombie, Definition<HomingThistleProjectileDefinition>(type)?.HitEffectPrefab);
                            Shot.Hurt(zombie, 240);
                        });
                }
            },
        };
    }

    // Six critical darts at random zombies.
    private static PlantFoodEffect Dartichoke()
    {
        int loopStart = Frame(17);
        return new BurstPlantFood
        {
            Art = "dartichoke",
            OffAt = loopStart + Frame(15) * 3,
            Duration = loopStart + Frame(15) * 3 + Frame(49),
            Strikes = Repeat(loopStart + 8, 22, 6),
            Strike = (fx, _) =>
            {
                var type = DartichokeCritProjectileDefinition.CritProjectileType;
                var plant = fx.Plant;
                foreach (var target in Shot.Random(fx.Board, 1))
                {
                    Shot.At(fx, type, target, plant.mX + 35f, plant.mY + 55f, 20f, 45, 40f, 1.2f, (zombie, _, _) =>
                    {
                        var effect = Definition<DartichokeCritProjectileDefinition>(type)?.HitEffectPrefab;
                        if (zombie != null && effect != null && zombie.mController != null)
                        {
                            ZombieClipEffect.Spawn(zombie, effect, "animation", 1.3f);
                        }

                        Shot.Hurt(zombie, 225);
                    });
                }
            },
        };
    }

    // Three volleys; each drops five massive peas on the zombie closest to the house in every lane (75 peas).
    private static PlantFoodEffect SlingPea()
    {
        return new BurstPlantFood
        {
            Art = "slingpea",
            Duration = Frame(111),
            Strikes = new[] { Frame(26), Frame(44), Frame(62) },
            Strike = (fx, _) =>
            {
                var type = SlingPeaProjectileDefinition.SlingPeaProjectileType;
                var board = fx.Board;
                var from = Muzzle(fx.Plant, 0.55f, 0.64f);
                for (int row = 0; row < board.GetNumRows(); row++)
                {
                    var target = Shot.First(board, row);
                    for (int pea = 0; target != null && pea < 5; pea++)
                    {
                        Shot.At(fx, type, target, from.x, from.y, 0f, 90 + pea * 7, 200f, 1.4f,
                            (zombie, _, _) => Shot.Hurt(zombie, 40));
                    }
                }
            },
        };
    }

    // One giant plasma ball: kills what it touches, stops on a big or mechanical zombie for 2500.
    private static PlantFoodEffect Citron()
    {
        return new BurstPlantFood
        {
            Art = "citron",
            Duration = Frame(41),
            Strikes = new[] { Frame(24) },
            Strike = (fx, _) =>
            {
                var plant = fx.Plant;
                Shot.Along(fx, CitronProjectileDefinition.CitronProjectileType, plant.mX + 40f,
                    plant.mY + CitronBehaviorController.MouthHeightOffset, 3f, 2.2f, (zombie, _) =>
                    {
                        if (Shot.IsBig(zombie))
                        {
                            Shot.Hurt(zombie, 2500);
                            return false;
                        }

                        Shot.Hurt(zombie, 10000);
                        return true;
                    });
            },
        };
    }

    // A big seed for the first zombie of every lane: 450, then three bounces losing 50 each.
    private static PlantFoodEffect Akee()
    {
        return new BurstPlantFood
        {
            Art = "akee",
            Duration = Frame(105),
            Strikes = new[] { Frame(49) },
            Strike = (fx, _) =>
            {
                var from = Muzzle(fx.Plant, 0.6f, 0.1f);
                for (int row = 0; row < fx.Board.GetNumRows(); row++)
                {
                    AkeeSeed(fx, Shot.First(fx.Board, row, fx.Plant.mX), from.x, from.y, 90, 190f, 450, 3);
                }
            },
        };
    }

    private static void AkeeSeed(PlantFoodEffect fx, Zombie target, float x0, float y0, int ticks, float arc, int damage,
        int bounces)
    {
        if (target == null)
        {
            return;
        }

        float y = target.GetZombieRect().y + 20f;
        Shot.At(fx, AkeeProjectileDefinition.SeedProjectileType, target, x0, y0, 0f, ticks, arc, 1.6f, (zombie, x, row) =>
        {
            Shot.Hurt(zombie, damage);
            if (bounces > 0 && fx.Plant != null && !fx.Plant.mDead)
            {
                AkeeSeed(fx, Shot.First(fx.Board, row, x + 10f, zombie), x, y, 50, 100f, damage - 50, bounces - 1);
            }
        });
    }

    // Three giant flaming peppers at random zombies: 300 + 50 over 3x3, 10 more on the one hit.
    private static PlantFoodEffect Pepperpult()
    {
        return new BurstPlantFood
        {
            Art = "pepperpult",
            Duration = Frame(109),
            Strikes = new[] { Frame(35), Frame(50), Frame(67) },
            Strike = (fx, _) =>
            {
                var type = PepperpultProjectileDefinition.PepperpultProjectileType;
                var plant = fx.Plant;
                var board = fx.Board;
                const float hang = 57f;
                foreach (var target in Shot.Random(board, 1))
                {
                    Shot.At(fx, type, target, plant.mX + 20f, plant.mY + hang, hang, 100, 230f, 2.2f, (hit, x, row) =>
                    {
                        var effect = Definition<PepperpultProjectileDefinition>(type)?.HitEffectPrefab;
                        Hit(hit, effect);
                        Shot.Hurt(hit, 10);
                        ScorchoakBehaviorController.LightArea(board, row - 1, row + 1, x - 120f, x + 120f);
                        foreach (var zombie in Shot.Zombies(board, z => Shot.Near(z, x, row, 1, 120f)))
                        {
                            Shot.Hurt(zombie, 350);
                        }
                    });
                }
            },
        };
    }

    // A giant coconut rolls down the lane pushing everything ahead of it to the far end, then bursts: 1200 over 3x3.
    private static PlantFoodEffect CoconutCannon()
    {
        return new BurstPlantFood
        {
            Art = "coconutcannon",
            Duration = Frame(50),
            Strikes = new[] { Frame(22) },
            Strike = (fx, _) =>
            {
                var plant = fx.Plant;
                var board = fx.Board;
                int row = plant.mRow;
                var pushed = new List<Zombie>();

                void Explode(float x)
                {
                    foreach (var zombie in Shot.Zombies(board, z => Shot.Near(z, x, row, 1, 120f)))
                    {
                        Shot.Hurt(zombie, 1200);
                    }

                    board.ShakeBoard(3, -4);
                }

                float y = plant.mY + CoconutCannonBehaviorController.MuzzleHeightOffset
                                   + CoconutCannonBehaviorController.CoconutAnchorDrop;
                Shot.Along(fx, CoconutCannonProjectileDefinition.CoconutProjectileType, plant.mX + 30f, y, 2.2f, 1.8f,
                    (zombie, x) =>
                    {
                        if (!Shot.IsBig(zombie))
                        {
                            pushed.Add(zombie);
                            return true;
                        }

                        Explode(x);
                        return false;
                    },
                    x =>
                    {
                        foreach (var zombie in pushed)
                        {
                            if (!zombie.IsDeadOrDying())
                            {
                                zombie.mPosX = Math.Max(zombie.mPosX, x);
                            }
                        }
                    },
                    Explode, 760f);
            },
        };
    }

    // Four bananas on random targets (the clip is the plant's own launch, then it rests).
    private static PlantFoodEffect BananaLauncher()
    {
        return new BurstPlantFood
        {
            Art = "banana",
            Duration = 180,
            Strikes = Repeat(Frame(12), 25, 4),
            Strike = (fx, _) =>
            {
                var controller = fx.Owner.TryCast<BananaLauncherBehaviorController>();
                foreach (var target in Shot.Random(fx.Board, 1))
                {
                    var rect = target.GetZombieRect();
                    float x = rect.x + rect.width / 2f;
                    controller?.LaunchAt(x, fx.Board.GridToPixelY(0, target.mRow) + 75f, target.mRow);
                }
            },
        };
    }

    // Four cold blasts on random targets.
    private static PlantFoodEffect MissileToe()
    {
        return new BurstPlantFood
        {
            Art = "missile_toe",
            Duration = Frame(99),
            Strikes = Repeat(Frame(35), 25, 4),
            Strike = (fx, _) =>
            {
                var controller = fx.Owner.TryCast<MissileToeBehaviorController>();
                foreach (var target in Shot.Random(fx.Board, 1))
                {
                    var rect = target.GetZombieRect();
                    float x = rect.x + rect.width / 2f;
                    controller?.LaunchAt(x, fx.Board.GridToPixelY(0, target.mRow) + 60f, target.mRow);
                }
            },
        };
    }

    // Four large buds on random zombies: 10 direct, 300 over 3x3.
    private static PlantFoodEffect DuskLobber()
    {
        return new BurstPlantFood
        {
            Art = "dusklobber",
            Duration = Frame(66),
            Strikes = new[] { Frame(21) },
            Strike = (fx, _) =>
            {
                var type = DuskLobberProjectileDefinition.DuskLobberProjectileType;
                var plant = fx.Plant;
                var board = fx.Board;
                var targets = Shot.Random(board, 4);
                for (int i = 0; i < targets.Count; i++)
                {
                    Shot.At(fx, type, targets[i], plant.mX + 20f, plant.mY + 33f, 34f, 100 + i * 12, 240f, 1.8f,
                        (hit, x, row) =>
                        {
                            Hit(hit, Definition<DuskLobberProjectileDefinition>(type)?.HitEffectPrefab, 1.5f);
                            Shot.Hurt(hit, 10);
                            foreach (var zombie in Shot.Zombies(board, z => Shot.Near(z, x, row, 1, 120f)))
                            {
                                Shot.Hurt(zombie, 300);
                            }
                        });
                }
            },
        };
    }

    // A big apple on every zombie: 50 to its tile and half a second of stun.
    private static PlantFoodEffect AppleMortar()
    {
        return new BurstPlantFood
        {
            Art = "applemortar",
            Duration = Frame(72),
            Strikes = new[] { Frame(50) },
            Strike = (fx, _) =>
            {
                var type = AppleMortarProjectileDefinition.AppleMortarProjectileType;
                var board = fx.Board;
                var from = Muzzle(fx.Plant, 0.5f, 0.1f);
                var targets = Shot.Zombies(board);
                for (int i = 0; i < targets.Count && i < 20; i++)
                {
                    Shot.At(fx, type, targets[i], from.x, from.y, 0f, 110 + i % 5 * 9, 280f, 1.7f, (hit, x, row) =>
                    {
                        Hit(hit, Definition<AppleMortarProjectileDefinition>(type)?.HitEffectPrefab);
                        foreach (var zombie in Shot.Zombies(board, z => Shot.Near(z, x, row, 0, 40f)))
                        {
                            Shot.Hurt(zombie, 50);
                            if (!zombie.IsDeadOrDying())
                            {
                                ZombieStun.Apply(zombie, 50);
                            }
                        }
                    });
                }
            },
        };
    }

    // Three volleys of berries over the column of the farthest zombie.
    private static PlantFoodEffect Boomberry()
    {
        return new BurstPlantFood
        {
            Art = "boomberry",
            Duration = Frame(118),
            Strikes = new[] { Frame(35), Frame(55), Frame(75) },
            Strike = (fx, _) =>
            {
                var type = BoomberryProjectileDefinition.BerryProjectileType;
                var board = fx.Board;
                var from = Muzzle(fx.Plant, 0.5f, 0.15f);
                var all = Shot.Zombies(board);
                if (all.Count == 0)
                {
                    return;
                }

                float column = all.Max(z => z.mPosX);
                foreach (var target in all.FindAll(z => z.mPosX > column - 80f))
                {
                    Shot.At(fx, type, target, from.x, from.y, 0f, 60, 220f, 1f, (hit, x, row) =>
                    {
                        Hit(hit, Definition<BoomberryProjectileDefinition>(type)?.HitEffectPrefab);
                        Shot.Hurt(hit, BoomberryProjectileDefinition.BaseDamage);
                        foreach (var zombie in Shot.Zombies(board, z => Shot.Near(z, x, row, 1, 80f)))
                        {
                            Shot.Hurt(zombie, BoomberryProjectileDefinition.SplashDamage);
                            if (!zombie.IsDeadOrDying())
                            {
                                ZombieStun.Apply(zombie, BoomberryProjectileDefinition.StunTicks);
                            }
                        }
                    });
                }
            },
        };
    }

    // Ten large seeds float down on random zombies, 350 to the tile each.
    private static PlantFoodEffect Dandelion()
    {
        return new BurstPlantFood
        {
            Art = "dandelion",
            Duration = Frame(58 + 51 + 11),
            Strikes = new[] { Frame(42) },
            Strike = (fx, _) =>
            {
                var type = DandelionProjectileDefinition.SeedProjectileType;
                var board = fx.Board;
                var targets = Shot.Random(board, 10);
                for (int i = 0; i < targets.Count; i++)
                {
                    var target = targets[i];
                    float x0 = target.mPosX - 80f + UnityEngine.Random.Range(-40f, 40f);
                    Shot.At(fx, type, target, x0, -60f, 80f, 170 + i * 18, 0f, 1.6f, (_, x, row) =>
                    {
                        var effect = Definition<DandelionProjectileDefinition>(type)?.HitEffectPrefab;
                        foreach (var zombie in Shot.Zombies(board, z => Shot.Near(z, x, row, 0, 60f)))
                        {
                            Shot.Hurt(zombie, 350);
                            Hit(zombie, effect);
                        }
                    });
                }
            },
        };
    }

    // Petals fall on up to five zombies.
    private static PlantFoodEffect Sakura()
    {
        return new BurstPlantFood
        {
            Art = "sakura",
            Duration = Frame(80),
            Strikes = new[] { Frame(45) },
            Strike = (fx, _) =>
            {
                var targets = Shot.Random(fx.Board, 5);
                var done = new HashSet<IntPtr>();
                foreach (var zombie in targets)
                {
                    if (!done.Add(zombie.Pointer))
                    {
                        continue;
                    }

                    if (zombie.mController != null && SakuraDefinition.LeafPrefab != null)
                    {
                        ZombieClipEffect.Spawn(zombie, SakuraDefinition.LeafPrefab, "animation", 0.8f, null, 1.5f, null,
                            ZombieClipEffect.TorsoHeight);
                        Hit(zombie, SakuraDefinition.SlashPrefab);
                    }

                    Shot.Hurt(zombie, 600);
                }
            },
        };
    }

    // A small storm cloud that stays 15 s on one random zombie after another, 160 damage a second.
    private static PlantFoodEffect LightningReed()
    {
        int target = -1;
        var props = new PlantFoodProps();
        GameObject cloud = null;
        Vector3 over = default;
        return props.Attach(new BurstPlantFood
        {
            Art = "lightningreed",
            Also = new[] { "fx_cloud" },
            HoldTicks = Frame(30),
            Duration = 1500,
            Each = fx =>
            {
                // The storm cloud: it drifts over whoever it is striking, and breaks up at the end.
                if (fx.Ticks == Frame(4)
                    && PlantFoodProps.TryPoint(fx.Plant, fx.Plant.mX + 40f, fx.Plant.mRow, 110f, out var start))
                {
                    over = start;
                    var last = start;
                    cloud = props.Spawn(fx.Plant, "fx_cloud", start, fx.Plant.mRow, 1500 - Frame(4),
                        _ => last = Vector3.Lerp(last, over, 0.05f), scale: 1.2f);
                }

                if (fx.Ticks == 1500 - 63 && cloud != null)
                {
                    UnityUtil.PlayAnimatorState(cloud, "off");
                }

                if (cloud != null && target >= 0 && fx.Board.ZombieTryToGet(target) is { } under
                    && under.mController != null)
                {
                    over = under.mController.transform.position + new Vector3(0f, 1.9f * ZombieLift(under), 0f);
                }

                if (fx.Ticks < Frame(4) || fx.Ticks % 25 != 0)
                {
                    return;
                }

                var zombie = target >= 0 ? fx.Board.ZombieTryToGet(target) : null;
                if (zombie == null || zombie.IsDeadOrDying())
                {
                    var picked = Shot.Random(fx.Board, 1);
                    if (picked.Count == 0)
                    {
                        return;
                    }

                    zombie = picked[0];
                    target = fx.Board.ZombieGetID(zombie);
                }

                if (zombie.mController != null)
                {
                    if (LightningReedDefinition.BoltPrefab != null)
                    {
                        ZombieClipEffect.Spawn(zombie, LightningReedDefinition.BoltPrefab, "animation", 0.25f,
                            zombie.mController.transform.position + new Vector3(0f, 1.6f * ZombieLift(zombie), 0f), 1f, null,
                            ZombieClipEffect.TorsoHeight);
                    }

                    if (LightningReedDefinition.HitPrefab != null)
                    {
                        ZombieClipEffect.Spawn(zombie, LightningReedDefinition.HitPrefab, "idle", 0.25f);
                    }
                }

                Shot.Hurt(zombie, 40);
            },
        });
    }

    // World units of about a tile, for the height of the cloud above a zombie.
    private static float ZombieLift(Zombie zombie)
    {
        var parent = zombie.mController.transform.parent;
        return 80f * 2.82f * (parent != null ? parent.lossyScale.x : 1f);
    }

    // A much stronger thundercloud: three strikes of 5000 (500 against the toughest).
    private static PlantFoodEffect ElectricBlueberry()
    {
        var struck = new HashSet<IntPtr>();
        return new BurstPlantFood
        {
            Art = "electricblueberry",
            HoldTicks = Frame(60),
            Duration = 420,
            Strikes = new[] { Frame(16), Frame(16) + 110, Frame(16) + 220 },
            Strike = (fx, _) =>
            {
                var choices = Shot.Zombies(fx.Board, z => !struck.Contains(z.Pointer) && z.mZombieType != ZombieType.Boss);
                if (choices.Count == 0)
                {
                    return;
                }

                var zombie = choices[UnityEngine.Random.Range(0, choices.Count)];
                struck.Add(zombie.Pointer);
                if (zombie.mController != null && ElectricBlueberryDefinition.CloudPrefab != null)
                {
                    ZombieClipEffect.Spawn(zombie, ElectricBlueberryDefinition.CloudPrefab, "attack", 1f, null, 1f, null, 1f, 1.5f);
                }

                Shot.Hurt(zombie, Shot.IsBig(zombie) ? 500 : 5000);
            },
        };
    }

    // Three plasma bulbs down the lane (only with someone to hit), 600 each and one bounce; then fully regrown.
    private class BowlingBulbPlantFood : BurstPlantFood
    {
        public BowlingBulbPlantFood()
        {
            Art = "bowlingbulb";
            Duration = Frame(37 + 24 + 23 + 27);
            Strikes = new[] { Frame(37 + 12), Frame(37 + 24 + 11), Frame(37 + 24 + 23 + 14) };
            Strike = Throw;
        }

        private static void Throw(BurstPlantFood fx, int shot)
        {
            var plant = fx.Plant;
            var board = fx.Board;
            if (Shot.First(board, plant.mRow, plant.mX) == null)
            {
                return;
            }

            var type = BowlingBulbLargeProjectileDefinition.LargeProjectileType;
            var from = Muzzle(plant, 0.7f, 0.7f);
            Shot.Along(fx, type, from.x, from.y, 3.33f, 1.3f, (zombie, x) =>
            {
                Shot.Hurt(zombie, 600);
                var next = Shot.Zombies(board, z => z.Pointer != zombie.Pointer && Math.Abs(z.mRow - zombie.mRow) <= 1
                                                    && z.mPosX > x - 40f && z.mPosX < x + 240f);
                if (next.Count > 0)
                {
                    Shot.At(fx, type, next[0], x, from.y, 0f, 60, 70f, 1.3f, (second, _, _) => Shot.Hurt(second, 600));
                }

                return false;
            });
        }

        public override void End()
        {
            Owner.TryCast<BowlingBulbBehaviorController>()?.ReloadAll();
        }
    }
}
