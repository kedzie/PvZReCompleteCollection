using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Solar Tomato - PvZ2 plant (Enlighten-mint), checked against https://plantsvszombies.wiki.gg/wiki/Solar_Tomato, PLANTPROPERTIES.json
// (SolarTomatoProps) and the ripped PAMs (SOLAR_TOMATO, SOLAR_TOMATO_EFFECT).
//
// Wiki vs code:
//  * 100 sun, recharge 25 s (starts at 20 s), 3000 toughness, single use               -> 100, 25 s (the shorter first wait is not ported).
//  * "Stuns every zombie in 3x3 for 8 s; each drops 50 sun"                            -> same (the stun is the game's butter, so what butter
//    never works on is not stunned and gives no sun).
// Not ported: Enlighten-mint boost, level-ups (the level-3 burn).
[RegisterTypeInIl2Cpp]
public class SolarTomatoDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject FlarePrefab;

    public SolarTomatoDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Solar Tomato", false);
        SetDescription("Solar Tomato goes off like a little sunrise. Zombies stop to stare, and sunshine falls out of them.", false);
        SetTooltip("Stuns zombies in a 3x3 for 8 seconds. Each one drops 50 sun.", false);

        PlantSetup.Stats(this, 100, 3000, 2500, MintFamily.EnlightenMint);

        string bundle = CompleteCollectionMod.SolarTomatoBundleId;
        PlantSetup.Art(this, bundle, "solar_tomato", "SolarTomato_Default");
        PlantSetup.Effect(bundle, "solar_tomato", "flare", p => FlarePrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<SolarTomatoBehaviorController>();
    }
}

// Clips: idle (default) and "attack" (the flare, on its marker).
[RegisterTypeInIl2Cpp]
public class SolarTomatoBehaviorController : CustomPlantBehaviorController
{
    private const int StartTicks = 30;
    private const int FallbackTicks = 175;
    private const int GoneTicks = 215;
    private const int StunTicks = 800;

    private int tick;
    private bool flared;

    public SolarTomatoBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        tick++;
        if (tick == StartTicks)
        {
            PlayAnimation("attack");
        }
        else if (tick == FallbackTicks)
        {
            Flare();
        }
        else if (tick >= GoneTicks)
        {
            Plant.Die();
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();
        Flare();
    }

    private void Flare()
    {
        if (flared || Board == null)
        {
            return;
        }

        flared = true;

        var at = PlantEffectSpawner.ArtPoint(Plant, 0f, 60f);
        if (SolarTomatoDefinition.FlarePrefab != null && at != null
            && PlantEffectSpawner.TryGetAnchor(Plant, out _, out float unit))
        {
            ZombieClipEffect.SpawnAtWorld(SolarTomatoDefinition.FlarePrefab, at.Value, 2f, "animation_t3", unit);
        }

        float left = Plant.mX - 80f;
        float right = Plant.mX + 160f;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && Math.Abs(entry.Row - Plant.mRow) <= 1 && entry.Left < right && entry.Right > left
                && ZombieStun.Apply(entry.Zombie, StunTicks))
            {
                Board.AddCoin((int)entry.Zombie.mPosX, (int)entry.Zombie.mPosY, CoinType.LargeSun, CoinMotion.FromPlant);
            }
        }
    }

    public override void Reset()
    {
        base.Reset();
        tick = 0;
        flared = false;
    }
}
