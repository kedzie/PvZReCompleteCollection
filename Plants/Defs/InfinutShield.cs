using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Infi-nut's Plant Food force field: one of these plants in every lane of the Infi-nut's column. Never chosen or planted by
// the player. It is a CoreLib Shield plant (TileLayer.Shield): the tile it stands on is planted, repaired and dug as if it
// were empty, zombies eat it before the plant behind it, and it alone takes a smash or crush. Zombies chew it with their own
// eating, the game saves it with the board, and it stays for the next round of Survival like any plant.
//
// PvZ2 (GRIDITEMPROPS HoloShieldDefault; art POPANIM_EFFECTS_INFINUT_PLANTFOOD_SHIELD): the whole field has one health,
// 10000, or seven Gargantuar smashes, and no time limit. That health is the Infi-nut's (its Plant.mTargetX): each segment
// hands on what it has lost. It goes with the Infi-nut.
[RegisterTypeInIl2Cpp]
public class InfinutShieldDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    private const string Prefab = "assets/plantrip/plantfood/infinut_shield/infinut_shield.prefab";

    public InfinutShieldDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Normal;
        m_entryStatus = ReloadedEntryStatus.Ready;
        SetName("Infi-nut Field", false);
        SetDescription("A hologram wall thrown up by a fed Infi-nut.", false);
        SetTooltip("Infi-nut's force field.", false);

        m_layer = TileLayer.Shield;
        m_internal = true;

        m_seedCost = 0;
        m_versusCost = 0;
        // Never lost: what a segment is missing is passed to the Infi-nut every tick.
        m_health = InfinutDefinition.FieldHitPoints;

        SetSeedPacketImage(CompleteCollectionMod.InfinutBundleId, "assets/plantrip/infinut/spr_seedpacket_infinut.png");
        SetPreviewImage(CompleteCollectionMod.InfinutBundleId, "assets/plantrip/infinut/spr_seedpacket_infinut.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "InfinutShield_Default",
            AssetBundleId = CompleteCollectionMod.PlantFoodBundleId,
            SkinPrefabId = Prefab,
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<InfinutShieldBehaviorController>();
    }
}

// Clips: "on" (switching on, the default) -> "field"; "damage1" / "damage2" below two thirds / one third of the field.
[RegisterTypeInIl2Cpp]
public class InfinutShieldBehaviorController : CustomPlantBehaviorController
{
    private const int CheckInterval = 4;

    // A crush repeats every tick it lasts; it counts once.
    private const int SmashTicks = 20;

    private int ticks;
    private int lastSmash = -SmashTicks;
    private int smashes;                    // damage from smashes not yet handed on
    private string shown = "field";

    public InfinutShieldBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    public override bool CanBeSquished()
    {
        return false;
    }

    public override void OnSquishPrevented()
    {
        if (ticks - lastSmash >= SmashTicks)
        {
            lastSmash = ticks;
            smashes += InfinutDefinition.FieldSmashDamage;
        }
    }

    public override void Reset()
    {
        base.Reset();
        ticks = 0;
        lastSmash = -SmashTicks;
        smashes = 0;
        shown = "field";
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (!IsSkinApplied)
        {
            return;
        }

        ticks++;
        bool check = ticks % CheckInterval == 0;
        int lost = smashes + Plant.mPlantMaxHealth - Plant.mPlantHealth;
        if (!check && lost <= 0)
        {
            return;
        }

        var owner = Owner();
        if (owner == null)
        {
            Plant.Die();
            return;
        }

        if (lost > 0)
        {
            owner.mTargetX = Math.Max(0, owner.mTargetX - lost);
            smashes = 0;
            Plant.mPlantHealth = Plant.mPlantMaxHealth;
        }

        if (owner.mTargetX <= 0)
        {
            Plant.Die();
            return;
        }

        if (!check)
        {
            return;
        }

        int health = owner.mTargetX;
        string look = health * 3 > InfinutDefinition.FieldHitPoints * 2 ? "field"
            : health * 3 > InfinutDefinition.FieldHitPoints ? "damage1"
            : "damage2";
        if (look != shown)
        {
            shown = look;
            PlayAnimation(look);
        }

        StopLeapers();
    }

    // The Infi-nut of this column whose field is up, or null.
    private Plant Owner()
    {
        foreach (var item in Board.m_plants.m_list)
        {
            var plant = item.mItem;
            if (plant != null && !plant.mDead && plant.mPlantCol == Plant.mPlantCol
                && plant.mSeedType == InfinutDefinition.PlantSeedType
                && plant.mTargetX > 0 && plant.mTargetX <= InfinutDefinition.FieldHitPoints)
            {
                return plant;
            }
        }

        return null;
    }

    // What would jump, bounce, float or drive past a wall without stopping to eat it. Like a Tall-nut: the vaulter drops his
    // pole, the pogo his stick, the dolphin is left behind, the balloon comes down; then they chew it like anyone else.
    private void StopLeapers()
    {
        float line = Plant.mX + 66f;
        foreach (var item in ZombieSnapshot.Items(Board))
        {
            var zombie = item.mItem;
            if (zombie == null || zombie.mRow != Plant.mRow || zombie.mMindControlled || zombie.IsDeadOrDying())
            {
                continue;
            }

            var phase = zombie.mZombiePhase;
            bool pogo = phase >= ZombiePhase.PogoBouncing && phase <= ZombiePhase.PogoForwardBounce7;
            bool vehicle = zombie.mZombieType is ZombieType.Zamboni or ZombieType.Catapult;
            bool balloon = phase == ZombiePhase.BalloonFlying;
            if (!pogo && !vehicle && !balloon && phase != ZombiePhase.PolevaulterPreVault && phase != ZombiePhase.DolphinRiding)
            {
                continue;
            }

            float x = balloon ? zombie.mPosX + 20f : zombie.GetZombieAttackRect().x;
            if (x > line + (vehicle ? 10f : 0f) || x < line - 45f)
            {
                continue;
            }

            if (vehicle)
            {
                // It wrecks itself on the field, at the price of a smash.
                OnSquishPrevented();
                zombie.TakeDamage(20000, (DamageFlags)0);
            }
            else if (balloon)
            {
                zombie.LandFlyer((DamageFlags)0);
            }
            else if (pogo)
            {
                zombie.PogoBreak((DamageFlags)0);
            }
            else if (phase == ZombiePhase.PolevaulterPreVault)
            {
                zombie.mZombiePhase = ZombiePhase.PolevaulterPostVault;
                zombie.DropPole();
                zombie.StartWalkAnim(0);
            }
            else
            {
                // The state the dolphin's own jump leaves him in.
                zombie.mZombiePhase = ZombiePhase.DolphinWalkingInPool;
                var body = zombie.mZombieRect;
                body.x = 20f;
                zombie.mZombieRect = body;
                var attack = zombie.mZombieAttackRect;
                attack.x = 30f;
                zombie.mZombieAttackRect = attack;
                zombie.StartWalkAnim(0);
            }
        }
    }
}
