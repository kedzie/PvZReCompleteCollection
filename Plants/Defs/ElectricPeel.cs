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

// Electric Peel - PvZ2 plant (Fila-mint), checked against https://plantsvszombies.wiki.gg/wiki/Electric_Peel, PLANTPROPERTIES.json
// (ElectricPeelDefault) and the ripped PAMs (ELECTRICPEEL, ELECTRICPEEL_PROJECTILE).
//
// Wiki vs code:
//  * 125 sun (data 175 is older), recharge 15 s, 300 toughness                          -> same.
//  * "Throws his peel 4 tiles out and back, 30 damage each time it passes a zombie, every 1.5-1.75 s" -> same.
// Not ported: the water bonus and electrified water (he is a land plant here), Fila-mint boost, level-ups.
// Plant Food (wiki: a great peel down the whole lane) -> 1000, out and back.
[RegisterTypeInIl2Cpp]
public class ElectricPeelDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject PeelPrefab;
    public static GameObject SparkPrefab;

    public ElectricPeelDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_notOnRoof = true;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Electric Peel", false);
        SetDescription("Electric Peel skims his charged peel down the lane and catches it on the way back.", false);
        SetTooltip("Throws a peel four tiles out and back, hitting everything both ways.", false);

        PlantSetup.Stats(this, 125, 300, 1500, MintFamily.FilaMint);

        string bundle = CompleteCollectionMod.ElectricPeelBundleId;
        PlantSetup.Art(this, bundle, "electricpeel", "ElectricPeel_Default");
        PlantSetup.Shot(bundle, "electricpeel", "projectile", p => PeelPrefab = p);
        PlantSetup.Effect(bundle, "electricpeel", "spark", p => SparkPrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ElectricPeelBehaviorController>();
    }
}

// Clips: idle (default), "attack" (the peel leaves on its marker) -> attack2 (bare, held while it is out) -> attack2_end (catch).
[RegisterTypeInIl2Cpp]
public class ElectricPeelBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private const int CooldownMin = 150;
    private const int CooldownMax = 175;
    private const int FailsafeTicks = 100;
    private const int Damage = 30;
    private const float Reach = 4f * 80f;
    private const float Speed = 5f;          // board px a tick
    private const float PeelUp = 60f;        // art px above the anchor

    private GameObject peel;
    private float travelled = -1f;           // -1: the peel is at home
    private bool returning;
    private readonly HashSet<IntPtr> struck = new();
    private int cooldown = 60;
    private int cast;
    private bool great;

    private float Range => great ? 800f : Reach;

    #endregion

    public ElectricPeelBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null || !IsSkinApplied)
        {
            return;
        }

        if (travelled >= 0f)
        {
            Fly();
        }

        if (cast > 0 && ++cast >= FailsafeTicks)
        {
            Throw();
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        if (travelled >= 0f || !ZombieSnapshot.Get(Board).Any(e => e.Targetable && e.Row == Plant.mRow
                && e.Right > Plant.mX && e.Left < Plant.mX + 40f + Reach))
        {
            cooldown = 5;
            return;
        }

        cooldown = UnityEngine.Random.Range(CooldownMin, CooldownMax + 1);
        cast = 1;
        PlayAnimation("attack");
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (cast > 0)
        {
            Throw();
        }
    }

    private void Throw()
    {
        cast = 0;
        if (travelled >= 0f || Board == null)
        {
            return;
        }

        travelled = 0f;
        returning = false;
        struck.Clear();
        peel = PlantArt.Create(ElectricPeelDefinition.PeelPrefab, Plant, PlantArt.Order(Board, Plant.mRow), great ? 2f : 1f);
    }

    private void Fly()
    {
        travelled += Speed;
        if (!returning && travelled >= Range)
        {
            returning = true;
            travelled = 0f;
            if (!great)
            {
                struck.Clear();
            }
        }

        float along = returning ? Range - travelled : travelled;
        float x = Plant.mX + 40f + along;

        if (peel != null && PlantEffectSpawner.TryGetAnchor(Plant, out var anchor, out float unit))
        {
            peel.transform.position = anchor + new Vector3(along * PlantArt.BoardPixel(Plant), PeelUp * unit, 0f);
        }

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (entry.Targetable && entry.Row == Plant.mRow && x >= entry.Left && x <= entry.Right + 20f
                && struck.Add(entry.Zombie.Pointer) && !entry.Zombie.IsDeadOrDying())
            {
                entry.Zombie.TakeDamage(great ? 1000 : Damage, default);
                ZombieClipEffect.SpawnHit(entry.Zombie, ElectricPeelDefinition.SparkPrefab, 0.4f, "animation2");
            }
        }

        if (returning && travelled >= Range)
        {
            Catch();
            PlayAnimation("attack2_end");
        }
    }

    private void Catch()
    {
        travelled = -1f;
        great = false;
        if (peel != null)
        {
            UnityEngine.Object.Destroy(peel);
            peel = null;
        }
    }

    public override void OnLeftPlay()
    {
        base.OnLeftPlay();
        Catch();
    }

    // Plant Food (wiki): one great peel the whole length of the lane, 1000.
    internal void Feed()
    {
        Catch();
        great = true;
        Throw();
        PlayAnimation("attack");
    }

    public override void Reset()
    {
        base.Reset();
        Catch();
        cooldown = 60;
        cast = 0;
        returning = false;
        struck.Clear();
    }

    #endregion
}
