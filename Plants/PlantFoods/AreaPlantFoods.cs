using Il2CppReloaded.Gameplay;
using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Plants;
using UnityEngine;
using static PvZCompleteCollection2.Plants.PlantFoods.BurstPlantFood;
using Shot = PvZCompleteCollection2.Plants.PlantFoods.PlantFoodShot;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Plant Food of the plants that hit an area. What the wiki says and what was built is recorded in each plant's own file header.
public static class AreaPlantFoods
{
    private const float Tile = 80f;

    public static void Register()
    {
        PlantFood.Register("SpringBeanBehaviorController", SpringBean);
        PlantFood.Register("StalliaBehaviorController", Stallia);
        PlantFood.Register("StunionBehaviorController", Stunion);
        PlantFood.Register("ColdSnapdragonBehaviorController", ColdSnapdragon);
        PlantFood.Register("VoltSnapdragonBehaviorController", VoltSnapdragon);
        PlantFood.Register("PhatBeetBehaviorController", PhatBeet);
        PlantFood.Register("WasabiWhipBehaviorController", WasabiWhip);
        PlantFood.Register("ThornWhipBehaviorController", ThornWhip);
        PlantFood.Register("CornfettiPopperBehaviorController", CornfettiPopper);
        PlantFood.Register("BambooSpartanBehaviorController", BambooSpartan);
        PlantFood.Register("ChardGuardBehaviorController", () => new ChardGuardPlantFood());
        PlantFood.Register("NightshadeBehaviorController", Nightshade);
        PlantFood.Register("GhostPepperBehaviorController", () => new GhostPepperPlantFood());
        PlantFood.Register("HammeruitBehaviorController", Hammeruit);
        PlantFood.Register("ScorchoakBehaviorController", Scorchoak);
        PlantFood.Register("MagnifyingGrassBehaviorController", MagnifyingGrass);
        PlantFood.Register("JackOLanternBehaviorController", () => new JackOLanternPlantFood());
        PlantFood.Register("GrimroseBehaviorController", Grimrose);
        PlantFood.Register("ButtercupBehaviorController", Buttercup);
        PlantFood.Register("HeadbutterLettuceBehaviorController", HeadbutterLettuce);
        PlantFood.Register("HocusCrocusBehaviorController", HocusCrocus);
        PlantFood.Register("KiwiBeastBehaviorController", KiwiBeast);
    }

    // Zombies 'rows' lanes to each side whose middle is between 'left' and 'right' board pixels of the plant's cell.
    private static List<Zombie> Zone(PlantFoodEffect fx, int rows, float left, float right)
    {
        var plant = fx.Plant;
        float x = plant.mX;
        int row = plant.mRow;
        return Shot.Zombies(fx.Board, z =>
        {
            var rect = z.GetZombieRect();
            float middle = rect.x + rect.width / 2f - x;
            return Math.Abs(z.mRow - row) <= rows && middle >= left && middle <= right;
        });
    }

    private static void Push(PlantFoodEffect fx, Zombie zombie, float distance, float hop = 30f)
    {
        if (!zombie.IsDeadOrDying() && !Shot.IsBig(zombie))
        {
            ZombiePushBack.Push(zombie, fx.Board, distance, 25, hop);
        }
    }

    private static void Butter(Zombie zombie, int ticks)
    {
        if (zombie.IsDeadOrDying())
        {
            return;
        }

        zombie.ApplyButter();
        if (zombie.mButteredCounter > 0)
        {
            zombie.mButteredCounter = Math.Max(zombie.mButteredCounter, ticks);
        }
    }

    private static BurstPlantFood Once(string art, int clipFrames, int strikeFrame, Action<BurstPlantFood> strike)
    {
        return new BurstPlantFood
        {
            Art = art,
            Duration = Frame(clipFrames),
            Strikes = new[] { Frame(strikeFrame) },
            Strike = (fx, _) => strike(fx),
        };
    }

    // Every zombie on screen is bounced back 1.25 tiles.
    private static PlantFoodEffect SpringBean()
    {
        return Once("springbean", 95, 58, fx =>
        {
            foreach (var zombie in Shot.Zombies(fx.Board, z => z.mZombieType != ZombieType.Boss))
            {
                Push(fx, zombie, 1.25f * Tile, 70f);
            }

            fx.Board.ShakeBoard(3, -4);
        });
    }

    // Perfume over the whole lawn: everyone slowed for 18 s.
    private static PlantFoodEffect Stallia()
    {
        const int Slowed = 1800;
        var props = new PlantFoodProps();
        var burst = Once("stallia", 39, 18, fx =>
        {
            var plant = fx.Plant;
            var board = fx.Board;
            if (PlantFoodProps.TryPoint(plant, plant.mX + 40f, plant.mRow, 40f, out var at))
            {
                props.Spawn(plant, "fx_stallia", at, plant.mRow, Frame(40), scale: 1.8f);
            }

            foreach (var zombie in Shot.Zombies(board))
            {
                zombie.ApplyChill(false);
                if (zombie.mChilledCounter > 0)
                {
                    zombie.mChilledCounter = Math.Max(zombie.mChilledCounter, Slowed);
                    Vapour(props, fx, zombie, Slowed);
                }
            }
        });
        burst.HoldTicks = burst.Duration;
        burst.Duration += Slowed;
        burst.Also = new[] { "fx_stallia", "fx_stallia_zombie" };
        return props.Attach(burst);
    }

    // Purple vapour that stays on a slowed zombie.
    private static void Vapour(PlantFoodProps props, BurstPlantFood fx, Zombie zombie, int ticks)
    {
        if (zombie.mController == null)
        {
            return;
        }

        var board = fx.Board;
        int id = board.ZombieGetID(zombie);
        var controller = zombie.mController.transform;
        var offset = PlantFoodProps.On(zombie, 0f) - controller.position;
        var last = controller.position + offset;
        GameObject art = null;
        art = props.Spawn(fx.Plant, "fx_stallia_zombie", last, zombie.mRow, ticks, _ =>
        {
            var target = board.ZombieTryToGet(id);
            if (target?.mController != null && !target.IsDeadOrDying())
            {
                last = target.mController.transform.position + offset;
            }
            else if (art != null)
            {
                art.SetActive(false);
            }

            return last;
        });
    }

    // A burst of gas over 3 lanes x 4 tiles: stunned 18 s.
    private static PlantFoodEffect Stunion()
    {
        return Once("stunion", 26 + 58 + 20, 29, fx =>
        {
            foreach (var zombie in Zone(fx, 1, 0f, 4.5f * Tile))
            {
                ZombieStun.Apply(zombie, 1800);
            }
        });
    }

    // Ice over 3x3 ahead: 1200, survivors frozen 10 s.
    private static PlantFoodEffect ColdSnapdragon()
    {
        return Once("cold_snapdragon", 81, 30, fx =>
        {
            var controller = fx.Owner.TryCast<ColdSnapdragonBehaviorController>();
            for (int tile = 1; tile <= 3; tile++)
            {
                controller?.SpawnIceArt(tile);
            }

            foreach (var zombie in Zone(fx, 1, Tile * 0.5f, Tile * 3.5f))
            {
                Shot.Hurt(zombie, 1200);
                if (!zombie.IsDeadOrDying())
                {
                    zombie.HitIceTrap();
                    if (zombie.mIceTrapCounter > 0)
                    {
                        zombie.mIceTrapCounter = 1000;
                    }
                }
            }
        });
    }

    // Lightning over 3x3 ahead.
    private static PlantFoodEffect VoltSnapdragon()
    {
        return Once("voltsnapdragon", 100, 45, fx =>
        {
            foreach (var zombie in Zone(fx, 1, Tile * 0.5f, Tile * 3.5f))
            {
                if (zombie.mController != null && VoltSnapdragonDefinition.HitPrefab != null)
                {
                    ZombieClipEffect.SpawnHit(zombie, VoltSnapdragonDefinition.HitPrefab, 1.2f, "idle", 1.5f);
                }

                Shot.Hurt(zombie, 1800);
            }

            fx.Board.ShakeBoard(3, -4);
        });
    }

    // A slam: 400 to the 3x3 around it, 200 to the ring out to 5x5.
    private static PlantFoodEffect PhatBeet()
    {
        return Once("phatbeets", 60, 36, fx =>
        {
            var plantObject = fx.Plant.mController?.gameObject;
            if (plantObject != null && PhatBeetDefinition.PulsePrefab != null)
            {
                ZombieClipEffect.SpawnAtWorld(PhatBeetDefinition.PulsePrefab, plantObject.transform.position, 1f, null, 1.8f);
            }

            foreach (var zombie in Zone(fx, 2, -2f * Tile, 2f * Tile))
            {
                var rect = zombie.GetZombieRect();
                bool close = Math.Abs(zombie.mRow - fx.Plant.mRow) <= 1
                             && Math.Abs(rect.x + rect.width / 2f - (fx.Plant.mX + Tile / 2f)) <= 1.5f * Tile;
                if (zombie.mController != null && PhatBeetDefinition.TileHitPrefab != null)
                {
                    ZombieClipEffect.SpawnHit(zombie, PhatBeetDefinition.TileHitPrefab, 0.6f);
                }

                Shot.Hurt(zombie, close ? 400 : 200);
            }

            fx.Board.ShakeBoard(3, -4);
        });
    }

    // The flaming whip spins over the 3x3 around it: 1500 in six cuts.
    private static PlantFoodEffect WasabiWhip()
    {
        int loopStart = Frame(11);
        return new BurstPlantFood
        {
            Art = "wasabiwhip",
            OffAt = loopStart + 200,
            Duration = loopStart + 200 + Frame(33),
            Strikes = Repeat(loopStart, 33, 6),
            Strike = (fx, _) =>
            {
                foreach (var zombie in Zone(fx, 1, -1.1f * Tile, 2.1f * Tile))
                {
                    zombie.RemoveColdEffects();
                    Shot.Hurt(zombie, 250);
                }
            },
        };
    }

    // A flurry down the lane; survivors are thrown into a neighbouring lane.
    private static PlantFoodEffect ThornWhip()
    {
        return Once("thornwhip", 60, 28, fx =>
        {
            var board = fx.Board;
            foreach (var zombie in Zone(fx, 0, -0.2f * Tile, 3.5f * Tile))
            {
                Shot.Hurt(zombie, 600);
                if (zombie.IsDeadOrDying() || !ZombieLaneLure.CanBeMoved(zombie))
                {
                    continue;
                }

                int row = zombie.mRow + (UnityEngine.Random.value < 0.5f ? -1 : 1);
                if (row < 0 || row >= board.GetNumRows())
                {
                    row = zombie.mRow * 2 - row;
                }

                if (!ZombieLaneLure.CrossesWater(board, zombie, row))
                {
                    ZombieLaneLure.Start(zombie, row);
                }
            }
        });
    }

    // A huge blast of corn over three lanes: damage and knock-back.
    private static PlantFoodEffect CornfettiPopper()
    {
        return Once("cornfettipopper", 65, 31, fx =>
        {
            foreach (var zombie in Zone(fx, 1, 0f, 10f * Tile))
            {
                Shot.Hurt(zombie, 500);
                Push(fx, zombie, Tile);
            }
        });
    }

    // Three spear slams, each knocking everything just ahead back a tile.
    private static PlantFoodEffect BambooSpartan()
    {
        return new BurstPlantFood
        {
            Art = "bamboospartan",
            Duration = Frame(40) * 3,
            Strikes = Repeat(Frame(13), Frame(40), 3),
            Strike = (fx, _) =>
            {
                foreach (var zombie in Zone(fx, 0, -0.2f * Tile, 3f * Tile))
                {
                    Shot.Hurt(zombie, 100);
                    Push(fx, zombie, Tile, 20f);
                }
            },
        };
    }

    // Everything in the 2x3 ahead is hurled back (60 damage) and all leaves grow back.
    private class ChardGuardPlantFood : BurstPlantFood
    {
        public ChardGuardPlantFood()
        {
            Art = "chardguard";
            Duration = Frame(73);
            Strikes = new[] { Frame(18) };
            Strike = (fx, _) =>
            {
                foreach (var zombie in Zone(fx, 1, -0.2f * Tile, 2.5f * Tile))
                {
                    Shot.Hurt(zombie, 60);
                    Push(fx, zombie, 2f * Tile, 60f);
                }
            };
        }

        public override void End()
        {
            Owner.TryCast<ChardGuardBehaviorController>()?.RestoreLeaves();
        }
    }

    // Full health again and three large leaves of 600.
    private static PlantFoodEffect Nightshade()
    {
        var props = new PlantFoodProps();
        var burst = Once("nightshade", 47, 30, fx =>
        {
            var plant = fx.Plant;
            var board = fx.Board;
            plant.mPlantHealth = plant.mPlantMaxHealth;
            var targets = AimedFlight.ClosestToHouse(board, 3, true);
            for (int i = 0; targets.Count > 0 && i < 3; i++)
            {
                var target = targets[i % targets.Count];
                if (target.mController == null
                    || !PlantFoodProps.TryPoint(plant, plant.mX + 40f, plant.mRow, 50f, out var from))
                {
                    Shot.Hurt(target, 600);
                    continue;
                }

                // One leaf after the other: 600 when it lands.
                int id = board.ZombieGetID(target);
                var controller = target.mController.transform;
                var offset = PlantFoodProps.On(target) - controller.position;
                var last = controller.position + offset;
                props.Fly(plant, "fx_leaf", from, () =>
                {
                    var zombie = board.ZombieTryToGet(id);
                    if (zombie?.mController != null && !zombie.IsDeadOrDying())
                    {
                        last = zombie.mController.transform.position + offset;
                    }

                    return last;
                }, target.mRow, 35 + i * 10, 40f * PlantFoodProps.Pixel(plant),
                    () => Shot.Hurt(board.ZombieTryToGet(id), 600), 14f);
            }
        });
        burst.HoldTicks = burst.Duration;
        burst.Duration += 80;
        burst.Also = new[] { "fx_leaf" };
        return props.Attach(burst);
    }

    // Haunts the 4x3 ahead: 1120 over 3.5 s, and the pepper's own time on the lawn starts over.
    private class GhostPepperPlantFood : BurstPlantFood
    {
        public GhostPepperPlantFood()
        {
            Art = "ghostpepper";
            OffAt = Frame(24) + 350;
            Duration = Frame(24) + 350 + Frame(33);
            Strikes = Repeat(Frame(24), 50, 7);
            Strike = (fx, _) =>
            {
                foreach (var zombie in Zone(fx, 1, -0.5f * Tile, 4f * Tile))
                {
                    if (zombie.mController != null && GhostPepperDefinition.GhostsPrefab != null)
                    {
                        ZombieClipEffect.SpawnHitOnce(zombie, GhostPepperDefinition.GhostsPrefab, 0.5f, "animation");
                    }

                    Shot.Hurt(zombie, 160);
                }
            };
        }

        public override void End()
        {
            Owner.TryCast<GhostPepperBehaviorController>()?.RefreshLife();
        }
    }

    // Three slams of rising strength, the last sending shockwaves down three lanes.
    private static PlantFoodEffect Hammeruit()
    {
        return new BurstPlantFood
        {
            Art = "hammeruit",
            Duration = Frame(135),
            Strikes = new[] { Frame(28), Frame(58), Frame(93) },
            Strike = (fx, hit) =>
            {
                foreach (var zombie in Zone(fx, 0, -0.2f * Tile, 2.2f * Tile))
                {
                    Shot.Hurt(zombie, 300 * (hit + 1));
                }

                if (hit == 2)
                {
                    foreach (var zombie in Zone(fx, 1, 2.2f * Tile, 10f * Tile))
                    {
                        Shot.Hurt(zombie, 300);
                    }
                }

                fx.Board.ShakeBoard(2, -3);
            },
        };
    }

    // Lava and boulders over 3x3 ahead, then the molten ground burns for 5 s.
    private static PlantFoodEffect Scorchoak()
    {
        return new BurstPlantFood
        {
            Art = "pyroak",
            HoldTicks = Frame(50),
            Duration = Frame(14) + 500,
            Strikes = Repeat(Frame(14), 50, 11),
            Strike = (fx, tick) =>
            {
                var plant = fx.Plant;
                int row = plant.mRow;
                ScorchoakBehaviorController.LightArea(fx.Board, Math.Max(0, row - 1),
                    Math.Min(fx.Board.GetNumRows() - 1, row + 1), plant.mX + Tile * 0.5f, plant.mX + Tile * 3.5f);
                foreach (var zombie in Zone(fx, 1, Tile * 0.5f, Tile * 3.5f))
                {
                    zombie.RemoveColdEffects();
                    if (zombie.mController != null && ScorchoakDefinition.FxPrefab != null)
                    {
                        ZombieClipEffect.SpawnHitOnce(zombie, ScorchoakDefinition.FxPrefab, 0.6f);
                    }

                    Shot.Hurt(zombie, tick == 0 ? 600 : 25);
                }
            },
        };
    }

    // A rainbow that burns the zombies ahead one by one, 300 a second; 3 s, longer with sun plants on the lawn.
    private static PlantFoodEffect MagnifyingGrass()
    {
        return new BurstPlantFood
        {
            Art = "magnifying_grass",
            Started = fx =>
            {
                int producers = 0;
                foreach (var entry in fx.Board.m_plants.m_list)
                {
                    var plant = entry.mItem;
                    if (plant != null && !plant.mDead
                        && (plant.mSeedType is SeedType.Sunflower or SeedType.Twinsunflower or SeedType.Sunshroom
                            || plant.mSeedType == PrimalSunflowerDefinition.PlantSeedType))
                    {
                        producers++;
                    }
                }

                fx.OffAt = Frame(11) + 300 + producers * 15;
                fx.Duration = fx.OffAt + Frame(11);
            },
            Duration = 400,
            Each = fx =>
            {
                if (fx.Ticks < Frame(11) || fx.Ticks > fx.OffAt || fx.Ticks % 10 != 0)
                {
                    return;
                }

                Shot.Hurt(Shot.First(fx.Board, fx.Plant.mRow, fx.Plant.mX - 20f), 30);
            },
        };
    }

    // Seven wisps on random zombies, 900 each, and a full tank.
    private class JackOLanternPlantFood : BurstPlantFood
    {
        public JackOLanternPlantFood()
        {
            Art = "jackolantern";
            Duration = Frame(52);
            Strikes = new[] { Frame(14) };
            Strike = (fx, _) =>
            {
                var struck = new HashSet<IntPtr>();
                foreach (var zombie in Shot.Random(fx.Board, 7))
                {
                    if (!struck.Add(zombie.Pointer))
                    {
                        continue;
                    }

                    if (zombie.mController != null && JackOLanternDefinition.FireTilePrefab != null)
                    {
                        ZombieClipEffect.SpawnAtWorld(JackOLanternDefinition.FireTilePrefab,
                            zombie.mController.transform.position, 1.5f);
                    }

                    zombie.RemoveColdEffects();
                    Shot.Hurt(zombie, 900);
                }
            };
        }

        public override void End()
        {
            Owner.TryCast<JackOLanternBehaviorController>()?.Refill();
        }
    }

    // Drags the strongest zombie on the lawn under; a Gargantuar or machine only takes 600.
    private static PlantFoodEffect Grimrose()
    {
        return new BurstPlantFood
        {
            Art = "grimrose",
            OffAt = Frame(24) + 100,
            Duration = Frame(24) + 100 + Frame(30),
            Strikes = new[] { Frame(24) + 30 },
            Strike = (fx, _) =>
            {
                Zombie strongest = null;
                int most = -1;
                foreach (var zombie in Shot.Zombies(fx.Board, z => z.mZombieType != ZombieType.Boss && !z.mInPool))
                {
                    int strength = zombie.mBodyHealth + zombie.mHelmHealth + zombie.mShieldHealth;
                    if (strength > most)
                    {
                        strongest = zombie;
                        most = strength;
                    }
                }

                if (strongest == null)
                {
                    return;
                }

                if (strongest.mController != null && GrimroseDefinition.UnderZombiePrefab != null)
                {
                    ZombieClipEffect.SpawnHit(strongest, GrimroseDefinition.UnderZombiePrefab, 1.2f, "animation");
                }

                if (Shot.IsBig(strongest))
                {
                    Shot.Hurt(strongest, 600);
                }
                else
                {
                    strongest.DieWithLoot();
                }
            },
        };
    }

    // Butter right in front: 150, 12 s stuck, and a puddle stays.
    private static PlantFoodEffect Buttercup()
    {
        return Once("buttercup", 61, 43, fx =>
        {
            foreach (var zombie in Zone(fx, 0, 0f, 2.5f * Tile))
            {
                Shot.Hurt(zombie, 150);
                Butter(zombie, 1200);
            }

            fx.Owner.TryCast<ButtercupBehaviorController>()?.PlacePuddle(fx.Plant.mX + 1.5f * Tile);
        });
    }

    // Headbutts everything near it on the lane, then nine butters around the lawn.
    private static PlantFoodEffect HeadbutterLettuce()
    {
        int loopStart = Frame(7);
        var props = new PlantFoodProps();
        return props.Attach(new BurstPlantFood
        {
            Art = "headbutter_lettuce",
            Also = new[] { "fx_butter" },
            OffAt = loopStart + 110,
            Duration = loopStart + 110 + Frame(17),
            Strikes = Repeat(loopStart, 11, 10),
            Strike = (fx, hit) =>
            {
                if (hit == 0)
                {
                    foreach (var zombie in Zone(fx, 0, -3f * Tile, 3.5f * Tile))
                    {
                        Shot.Hurt(zombie, 300);
                    }

                    return;
                }

                foreach (var zombie in Shot.Random(fx.Board, 1))
                {
                    ThrowButter(props, fx, zombie);
                }
            },
        });
    }

    // A pat of butter lobbed onto a zombie: it lands, and he is buttered.
    private static void ThrowButter(PlantFoodProps props, BurstPlantFood fx, Zombie zombie)
    {
        var plant = fx.Plant;
        var board = fx.Board;
        int id = board.ZombieGetID(zombie);

        void Land()
        {
            var hit = board.ZombieTryToGet(id);
            if (hit == null || hit.IsDeadOrDying())
            {
                return;
            }

            if (hit.mController != null && HeadbutterLettuceDefinition.HitPrefab != null)
            {
                ZombieClipEffect.Spawn(hit, HeadbutterLettuceDefinition.HitPrefab, "animation", 1f);
            }

            Butter(hit, 800);
        }

        if (zombie.mController == null || !PlantFoodProps.TryPoint(plant, plant.mX + 40f, plant.mRow, 70f, out var from))
        {
            Land();
            return;
        }

        var controller = zombie.mController.transform;
        var offset = PlantFoodProps.On(zombie, 0.8f) - controller.position;
        var last = controller.position + offset;
        props.Fly(plant, "fx_butter", from, () =>
        {
            var target = board.ZombieTryToGet(id);
            if (target?.mController != null)
            {
                last = target.mController.transform.position + offset;
            }

            return last;
        }, zombie.mRow, 30, 90f * PlantFoodProps.Pixel(plant), Land, 9f);
    }

    // The four zombies closest to the house are sent back to the start of the lawn.
    private static PlantFoodEffect HocusCrocus()
    {
        int loopStart = Frame(27);
        return new BurstPlantFood
        {
            Art = "hocus_crocus",
            OffAt = loopStart + 50,
            Duration = loopStart + 50 + Frame(39),
            Strikes = new[] { loopStart },
            Strike = (fx, _) =>
            {
                ZombieWarp.Begin(fx.Board);
                var targets = Shot.Zombies(fx.Board).FindAll(ZombieWarp.CanBeWarped);
                targets.Sort((a, b) => a.mPosX.CompareTo(b.mPosX));
                for (int i = 0; i < targets.Count && i < 4; i++)
                {
                    ZombieWarp.Teleport(fx.Board, targets[i], 30, 100, 100);
                }
            },
        };
    }

    // Fully grown at once, then three shockwaves of 350 around it.
    private static PlantFoodEffect KiwiBeast()
    {
        return new BurstPlantFood
        {
            Art = "kiwibeast",
            Duration = Frame(87),
            Started = fx => fx.Owner.TryCast<KiwiBeastBehaviorController>()?.GrowFully(),
            Strikes = new[] { Frame(15), Frame(36), Frame(66) },
            Strike = (fx, _) =>
            {
                fx.Owner.TryCast<KiwiBeastBehaviorController>()?.SpawnPulse(3);
                foreach (var zombie in Zone(fx, 1, -1.1f * Tile, 2.1f * Tile))
                {
                    Shot.Hurt(zombie, 350);
                }

                fx.Board.ShakeBoard(2, -3);
            },
        };
    }
}
