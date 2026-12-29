using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Jack O' Lantern - PvZ2, checked against https://plantsvszombies.wiki.gg/wiki/Jack_O%27_Lantern and PLANTPROPERTIES.json + the
// ripped PAM (JACKOLANTERN, fire and burning tiles).
//
// Wiki vs code:
//  * 225 sun, recharge 20 s, 300 HP, family Pepper-mint, a flame three tiles long while zombies are in it     -> same.
//  * 300 damage a second, 34% more after a second of burning                                               -> 30 every 0.1 s, then 40.
//  * fuel tank 100: 20 to light up (data; the wiki says 10), 20 a second while burning, +5 a second at rest, 25 needed to start -> same
//    (data numbers); out of fuel he smoulders until he has 25 again.
//  * the flames hit flying zombies too and thaw chilled ones                                               -> same.
// Not ported: warming frozen plants and freeze immunity (no plant freezing here), Plant Food, the Pepper-mint boost.
//
// Plant Food (planting it on itself): wiki: five to nine wisps on random tiles, up to 900 damage each; cooldown reset.
// Built: 900 to 7 random zombies with its fire-tile art, tank refilled.
[RegisterTypeInIl2Cpp]
public class JackOLanternDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject FireTilePrefab;

    public JackOLanternDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Jack O' Lantern", false);
        SetDescription("Jack O' Lantern breathes a long flame while zombies are in reach, until his fuel runs low.", false);
        SetTooltip("Breathes fire three tiles ahead (hits flying zombies, thaws chill). Needs to refuel.", false);

        m_seedCost = 225;
        m_versusCost = 225;
        m_health = 300;

        m_refreshTime = 2000;
        m_versusBaseRefreshTime = 2000;
        m_versusSuddenDeathRefreshTime = 500;

        m_mintFamily = MintFamily.PepperMint;

        SetSeedPacketImage(CompleteCollectionMod.JackOLanternBundleId, "assets/plantrip/jackolantern/spr_seedpacket_jackolantern.png");
        SetPreviewImage(CompleteCollectionMod.JackOLanternBundleId, "assets/plantrip/jackolantern/spr_seedpacket_jackolantern.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "JackOLantern_Default",
            AssetBundleId = CompleteCollectionMod.JackOLanternBundleId,
            SkinPrefabId = "assets/plantrip/jackolantern/models/default/plant/jackolantern.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(CompleteCollectionMod.JackOLanternBundleId,
                "assets/plantrip/jackolantern/models/default/effects/fire_tile/fire_tile.prefab", prefab => FireTilePrefab = prefab);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[JackOLantern] fire effect not loaded: {e.Message}");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<JackOLanternBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (loop), attack_start (20, exits into attack_loop, which holds), attack_end (22, into idle),
// empty_state_start (22, into empty_state_loop, which holds), empty_state_end (50, into idle).
[RegisterTypeInIl2Cpp]
public class JackOLanternBehaviorController : CustomPlantBehaviorController
{
    // Fuel is counted in hundredths so that whole numbers do (~100 ticks a second).
    private const int Tank = 10000;
    private const int IgniteCost = 2000;
    private const int NeededToStart = 2500;
    private const int BurnPerTick = 20;
    private const int RefuelPerTick = 5;

    private const int DamageInterval = 10;
    private const int Damage = 30;
    private const int HotDamage = 40;
    private const int HotAfterTicks = 100;
    private const int WindUpTicks = 66;            // attack_start
    private const int PoseCheckInterval = 50;
    private const int FlameInterval = 40;
    private const float FlameSeconds = 0.5f;
    private const int FlameTiles = 3;
    private const float TileWidth = 80f;
    private const float TileArtWidth = 226f;       // effect offsets are in art pixels (2.82 to a board pixel)

    private enum Phase
    {
        Idle,
        Burning,
        Empty,
    }

    private Phase phase = Phase.Idle;
    private int fuel = Tank;
    private int phaseTicks;

    public JackOLanternBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        phaseTicks++;

        if (phase == Phase.Burning)
        {
            Burn();
            return;
        }

        fuel = Math.Min(Tank, fuel + RefuelPerTick);

        if (phase == Phase.Empty)
        {
            if (fuel >= NeededToStart)
            {
                Enter(Phase.Idle, "empty_state_end");
            }
            else if (phaseTicks % PoseCheckInterval == 0 && !IsCustomAnimationActive("empty_state_loop")
                     && !IsCustomAnimationActive("empty_state_start"))
            {
                PlayAnimation("empty_state_loop");
            }

            return;
        }

        if (fuel >= NeededToStart && phaseTicks % DamageInterval == 0 && AnyInReach())
        {
            fuel -= IgniteCost;
            Enter(Phase.Burning, "attack_start");
        }
    }

    private void Burn()
    {
        if (phaseTicks < WindUpTicks)
        {
            return;
        }

        fuel -= BurnPerTick;
        if (fuel <= 0)
        {
            fuel = 0;
            Enter(Phase.Empty, "empty_state_start");
            return;
        }

        int burning = phaseTicks - WindUpTicks;

        if (burning % PoseCheckInterval == PoseCheckInterval - 1 && !IsCustomAnimationActive("attack_loop"))
        {
            PlayAnimation("attack_loop");
        }

        if (burning % FlameInterval == 0)
        {
            SpawnFlames();
        }

        if (burning % DamageInterval != 0)
        {
            return;
        }

        ScorchoakBehaviorController.LightArea(Board, Plant.mRow, Plant.mRow, Plant.mX + 40f, Plant.mX + 40f + 3f * 80f);

        if (!Scorch(burning >= HotAfterTicks ? HotDamage : Damage))
        {
            Enter(Phase.Idle, "attack_end");
        }
    }

    // Full again (Plant Food).
    internal void Refill()
    {
        fuel = Tank;
    }

    private void Enter(Phase next, string clip)
    {
        phase = next;
        phaseTicks = 0;
        PlayAnimation(clip);
    }

    private void SpawnFlames()
    {
        var prefab = JackOLanternDefinition.FireTilePrefab;
        if (prefab == null)
        {
            return;
        }

        for (int tile = 1; tile <= FlameTiles; tile++)
        {
            float x = Board.GridToPixelX(Plant.mPlantCol, Plant.mRow) + tile * TileWidth;
            if (x > 800f)
            {
                break;
            }

            PlantEffectSpawner.SpawnAtPlant(prefab, Plant, tile * TileArtWidth, 0f, EffectSorting.For(Plant.mRow, RenderLayer.Top, 0),
                FlameSeconds);
        }
    }

    private bool InReach(Zombie zombie)
    {
        if (zombie == null || zombie.mRow != Plant.mRow || zombie.IsDeadOrDying() || zombie.mMindControlled
            || zombie.mZombieType == ZombieType.Gravestone)
        {
            return false;
        }

        var plantRect = Plant.GetPlantRect();
        var rect = zombie.GetZombieRect();
        float reachEnd = plantRect.x + plantRect.width / 2f + FlameTiles * TileWidth;
        return rect.x + rect.width >= plantRect.x && rect.x <= Math.Min(reachEnd, 800f)
               && (zombie.EffectedByDamage(DamageRangeFlags.Ground) || zombie.EffectedByDamage(DamageRangeFlags.Flying));
    }

    private bool AnyInReach()
    {
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (InReach(entry.Zombie))
            {
                return true;
            }
        }

        return false;
    }

    private bool Scorch(int damage)
    {
        bool any = false;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            var zombie = entry.Zombie;
            if (!InReach(zombie))
            {
                continue;
            }

            any = true;
            zombie.RemoveColdEffects();
            zombie.TakeDamage(damage, DamageFlags.BypassesShield);
        }

        return any;
    }

    public override void Reset()
    {
        base.Reset();

        phase = Phase.Idle;
        fuel = Tank;
        phaseTicks = 0;
    }
}
