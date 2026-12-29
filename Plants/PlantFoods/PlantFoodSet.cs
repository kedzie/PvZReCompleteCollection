using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Util;
using UnityEngine;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Which plants have Plant Food (planting the plant on itself, see CoreLib PlantFood.cs) and the shared art bundle.
//
// The Plant Food clips are not in the plants' own bundles: they are separate skin-shaped prefabs in pvzplantfoodbundle
// (PvZRipTools PvZPlantFoodBuilder), drawn over the plant while the burst runs (PlantSkinOverlay). Their sounds and attack
// frames are Animation Events baked into those clips. The four original Complete Collection plants have no Plant Food: it
// would conflict with that mod.
public static class PlantFoodSet
{
    private static readonly Dictionary<string, GameObject> prefabs = new();

    private const string BundlePath = "Mods/CompleteCollection/pvzplantfoodbundle";

    public static void Register()
    {
        try
        {
            RegistryBridge.RegisterAssetBundle(CompleteCollectionMod.PlantFoodBundleId, BundlePath);
        }
        catch (Exception e)
        {
            // Never let a missing file stop the other bundles from loading; the bursts then run without their art.
            MelonLogger.Error($"[PlantFood] {BundlePath} not loaded: {e.Message}");
        }

        PlantFood.Register("MegaGatlingBehaviorController", () => new MegaGatlingPlantFood());
        PlantFood.Register("SnapdragonBehaviorController", () => new SnapdragonPlantFood());
        PlantFood.Register("LaserBeanBehaviorController", () => new LaserBeanPlantFood());
        PlantFood.Register("EndurianBehaviorController", () => new EndurianPlantFood());
        ShooterPlantFoods.Register();
        AreaPlantFoods.Register();
        WallPlantFoods.Register();
        SpecialPlantFoods.Register();
        BatchElevenPlantFoods.Register();
    }

    // A prefab of the Plant Food bundle, loaded on first use. Null (and a warning) when the bundle is missing: the burst then
    // still does its damage, without the art.
    public static GameObject Prefab(string name)
    {
        if (prefabs.TryGetValue(name, out var cached) && cached != null)
        {
            return cached;
        }

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.PlantFoodBundleId,
                $"assets/plantrip/plantfood/{name}/{name}.prefab",
                prefab => prefabs[name] = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[PlantFood] art '{name}' not loaded: {e.Message}");
        }

        return prefabs.TryGetValue(name, out var loaded) ? loaded : null;
    }

    public static void Preload(params string[] names)
    {
        foreach (var name in names)
        {
            Prefab(name);
        }
    }

    // Deals 'damage' to every zombie that 'hit' accepts and a ground attack may hurt.
    public static void DamageZombies(Board board, int damage, Func<Zombie, bool> hit, DamageFlags flags = (DamageFlags)0)
    {
        var victims = new List<Zombie>();
        foreach (var entry in ZombieSnapshot.Items(board))
        {
            var zombie = entry.mItem;
            if (zombie != null && IsTarget(zombie) && hit(zombie))
            {
                victims.Add(zombie);
            }
        }

        // Damage after the scan: a death can change the board's list.
        foreach (var zombie in victims)
        {
            zombie.TakeDamage(damage, flags);
        }
    }

    public static bool IsTarget(Zombie zombie)
    {
        return !zombie.IsDeadOrDying()
               && !zombie.mMindControlled
               && zombie.mZombieType != ZombieType.Gravestone
               && zombie.EffectedByDamage(DamageRangeFlags.Ground);
    }
}
