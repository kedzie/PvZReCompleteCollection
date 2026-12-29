using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;

namespace PvZCompleteCollection2.Plants;

// What every ripped plant's definition does the same way: its numbers, its art, its effect prefabs.
public static class PlantSetup
{
    // Cost, health, packet recharge (game ticks, ~100 a second) and mint family.
    public static void Stats(CustomPlantDefinition plant, int cost, int health, int refreshTicks, MintFamily family)
    {
        plant.m_seedCost = cost;
        plant.m_versusCost = cost;
        plant.m_health = health;
        plant.m_refreshTime = refreshTicks;
        plant.m_versusBaseRefreshTime = refreshTicks;
        plant.m_versusSuddenDeathRefreshTime = refreshTicks / 4;
        plant.m_mintFamily = family;
    }

    // Seed packet, skin and almanac background of the ripped plant in 'folder' (assets/plantrip/<folder>).
    public static void Art(CustomPlantDefinition plant, string bundle, string folder, string skinId)
    {
        string packet = $"assets/plantrip/{folder}/spr_seedpacket_{folder}.png";
        plant.SetSeedPacketImage(bundle, packet);
        plant.SetPreviewImage(bundle, packet);
        plant.RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = skinId,
            AssetBundleId = bundle,
            SkinPrefabId = $"assets/plantrip/{folder}/models/default/plant/{folder}.prefab",
        });
        plant.SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");
    }

    // An effect prefab of the plant's bundle; it stays null (that picture is not drawn) when the bundle has none.
    public static void Effect(string bundle, string folder, string effect, Action<GameObject> loaded)
    {
        Load(bundle, $"assets/plantrip/{folder}/models/default/effects/{effect}/{effect}.prefab", loaded);
    }

    // The prefab of the plant's shot ("projectile") or of its burst ("projectile_hit").
    public static void Shot(string bundle, string folder, string kind, Action<GameObject> loaded)
    {
        Load(bundle, $"assets/plantrip/{folder}/models/default/{kind}/{kind}.prefab", loaded);
    }

    private static void Load(string bundle, string path, Action<GameObject> loaded)
    {
        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(bundle, path, loaded);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[PlantSetup] '{path}' not loaded: {e.Message}");
        }
    }

    // The zombies that are too big or too mechanical to be picked up, swallowed or turned.
    public static bool IsBig(ZombieType type)
    {
        switch (type)
        {
            case ZombieType.Gargantuar:
            case ZombieType.RedeyeGargantuar:
            case ZombieType.Boss:
            case ZombieType.Zamboni:
            case ZombieType.Catapult:
            case ZombieType.Bobsled:
                return true;
            default:
                return false;
        }
    }
}
