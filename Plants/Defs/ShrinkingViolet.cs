using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Shrinking Violet - PvZ2 plant (Enchant-mint), checked against https://plantsvszombies.wiki.gg/wiki/Shrinking_Violet,
// PLANTPROPERTIES.json (ShrinkingVioletDefault) and the ripped PAM (SHRINKING_VIOLET).
//
// Wiki vs code:
//  * 50 sun, recharge 15 s, single use, goes off on contact, 3x3                        -> same.
//  * "Shrunk zombies take double damage"                                                -> same effect by halving their health (body, helmet,
//    shield), and made small with the game's own Zombie.mScaleZombie (the Big Trouble Little Zombie size, 50 %), which the
//    game draws itself and saves with the zombie. A zombie that is already small is left alone.
//  * "Imps are killed outright; Gargantuar-class machines, All-Stars and the like are immune; frozen or buttered zombies too" -> Imps die;
//    Zomboss, vehicles, Football and frozen / buttered zombies are left alone. Gargantuars shrink (only the Prime one is immune in PvZ2).
// Plant Food (wiki: shrinks the whole lawn) -> same.
// Not ported: Enchant-mint boost, level-ups.
[RegisterTypeInIl2Cpp]
public class ShrinkingVioletDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;
    public static GameObject BubblePrefab;

    public ShrinkingVioletDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Shrinking Violet", false);
        SetDescription("Shrinking Violet is very shy, and it is catching. Zombies near her come out half the zombie they were.", false);
        SetTooltip("Shrinks zombies in a 3x3: half health. Imps vanish.", false);

        PlantSetup.Stats(this, 50, 300, 1500, MintFamily.EnchantMint);

        PlantSetup.Art(this, CompleteCollectionMod.ShrinkingVioletBundleId, "shrinking_violet", "ShrinkingViolet_Default");
        PlantSetup.Effect(CompleteCollectionMod.ShrinkingVioletBundleId, "shrinking_violet", "overlay", p => BubblePrefab = p);

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ShrinkingVioletBehaviorController>();
    }
}

// Clips: idle (default) and "attack" (long: the shrink lands on its marker).
[RegisterTypeInIl2Cpp]
public class ShrinkingVioletBehaviorController : CustomPlantBehaviorController
{
    private const int FallbackTicks = 170;
    private const int GoneTicks = 255;
    private const float Size = 0.5f;

    private int tick;
    private int going;      // > 0: going off
    private bool shrunk;
    private bool wholeLawn;

    public ShrinkingVioletBehaviorController(IntPtr pointer) : base(pointer)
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

        if (going > 0)
        {
            going++;
            if (going == FallbackTicks)
            {
                Shrink();
            }
            else if (going >= GoneTicks)
            {
                Plant.Die();
            }

            return;
        }

        if (tick % 5 == 0 && ZombieSnapshot.Get(Board).Any(e => e.Targetable && e.Row == Plant.mRow
                && e.Left < Plant.mX + 80f && e.Right > Plant.mX))
        {
            going = 1;
            PlayAnimation("attack");
        }
    }

    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (going > 0)
        {
            Shrink();
        }
    }

    // He is spent: nothing eats him while the clip runs.
    public override bool CanBeTargetedBy(ZombieAttackType attackType) => going == 0;

    private void Shrink()
    {
        if (shrunk || Board == null)
        {
            return;
        }

        shrunk = true;
        int count = 0;
        float left = Plant.mX - 80f;
        float right = Plant.mX + 160f;
        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            var zombie = entry.Zombie;
            if (!entry.Targetable || (!wholeLawn && (Math.Abs(entry.Row - Plant.mRow) > 1 || entry.Left >= right || entry.Right <= left))
                || zombie.IsDeadOrDying() || zombie.mButteredCounter > 0 || zombie.mIceTrapCounter > 0
                || zombie.mScaleZombie < 0.9f)
            {
                continue;
            }

            switch (zombie.mZombieType)
            {
                case ZombieType.Imp:
                    zombie.DieNoLoot();
                    break;
                case ZombieType.Boss:
                case ZombieType.Zamboni:
                case ZombieType.Catapult:
                case ZombieType.Bobsled:
                case ZombieType.Football:
                    break;
                default:
                    zombie.mScaleZombie *= Size;
                    ZombieEffects.Attach(zombie, new ShrunkDrawFix(), ZombieEffectAttach.KeepExisting);
                    zombie.mBodyHealth = Math.Max(1, zombie.mBodyHealth / 2);
                    zombie.mHelmHealth /= 2;
                    zombie.mShieldHealth /= 2;
                    ZombieClipEffect.SpawnHit(zombie, ShrinkingVioletDefinition.BubblePrefab, 0.7f);
                    count++;
                    break;
            }
        }

        MelonLogger.Msg($"[ShrinkingViolet] shrank {count} zombie(s).");
    }

    // Plant Food (wiki): every zombie on the lawn shrinks.
    internal void Feed()
    {
        wholeLawn = true;
        shrunk = false;
        if (going == 0)
        {
            going = 1;
            PlayAnimation("attack");
        }
    }

    public override void Reset()
    {
        base.Reset();
        tick = 0;
        going = 0;
        shrunk = false;
        wholeLawn = false;
    }
}

// The game keeps the point (30, 120) of a zombie's drawing in place when it scales it (Zombie.UpdateReanim adds
// 30 * (1 - scale) to x and 120 * (1 - scale) to y). For a zombie shrunk mid-walk that put it most of a row down and a
// step back, so the shift is taken out again after the game's own Update. (Not re-attached after a save is reloaded.)
internal sealed class ShrunkDrawFix : ZombieEffect
{
    private const float PivotX = 30f;
    private const float PivotY = 120f;

    private float fixedX = float.NaN;
    private float fixedY = float.NaN;

    public override bool EndsOnDeath => false;

    public override void OnTick(Zombie zombie)
    {
        var controller = zombie.mController;
        if (controller == null)
        {
            return;
        }

        var matrix = controller.m_overlayMatrix;

        // Still our own values: the game did not redraw this tick, so there is nothing to take out.
        if (matrix.m02 == fixedX && matrix.m12 == fixedY)
        {
            return;
        }

        float gone = 1f - zombie.mScaleZombie;
        matrix.m02 -= PivotX * gone;
        matrix.m12 -= PivotY * gone;
        fixedX = matrix.m02;
        fixedY = matrix.m12;
        controller.m_overlayMatrix = matrix;
    }
}
