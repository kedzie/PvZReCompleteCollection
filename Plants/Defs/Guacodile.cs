using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Projectile;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Projectiles;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Plant Food (planting it on itself): wiki: knocks nearby zombies back and sends two smaller copies down the lane (no
// numbers). Built: two small copies of 300 each (guess).
[RegisterTypeInIl2Cpp]
public class GuacodileDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public GuacodileDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;

        // Shoots and rolls straight along the lane, which the roof's slope stops: not for a roof level's conveyor belt (see m_notOnRoof).
        m_notOnRoof = true;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Guacodile", false);
        SetDescription("Guacodile spits avocado pits at anything coming down the lane. Hurt it, and it stops being polite: it launches itself down the lane and chews through everything in its way.", false);
        SetTooltip("Shoots avocado pits. When it is attacked, it launches itself down the lane and chomps everything in its way.", false);

        // PvZ2 GuacodileDefault: Cost 125, PacketCooldown 5, a pit every 1.75-1.85 s. The data file says Hitpoints 50 but the
        // PvZ2 wiki lists toughness 300 (a normal plant) and the rush starts when it is attacked, which has to survive the
        // 0.3 s of the leap clip: 300.
        // PacketCooldown 5 -> m_refreshTime 500 (~100 ticks/sec, same mapping as every other port here); 1.8 s -> 180.
        m_seedCost = 125;
        m_versusCost = 125;
        m_health = 300;

        m_refreshTime = 500;
        m_versusBaseRefreshTime = 500;
        m_versusSuddenDeathRefreshTime = 125;

        m_launchRate = 180;

        // PvZ2 family: Enforcemint.
        m_mintFamily = MintFamily.EnforceMint;

        SetSeedPacketImage(CompleteCollectionMod.GuacodileBundleId, "assets/plantrip/guacodile/spr_seedpacket_guacodile.png");
        SetPreviewImage(CompleteCollectionMod.GuacodileBundleId, "assets/plantrip/guacodile/spr_seedpacket_guacodile.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Guacodile_Default",
            AssetBundleId = CompleteCollectionMod.GuacodileBundleId,
            SkinPrefabId = "assets/plantrip/guacodile/models/default/plant/guacodile.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        // No sounds are loaded or played from code except the pit's impact: the spit sounds are PlaySound Animation Events
        // baked into the "attack" / "special2" clips from the PAM.

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GuacodileBehaviorController>();
    }
}

// Clips (30 fps): "idle" (loops, the Animator default), "attack" (65 frames; use_action at +35 = the pit leaves the
// mouth, baked as an ExecuteAttack event) and "special2" (26 frames, the leap; start_motion at +9 is baked as an
// ExecuteAttack event too).
//
// PvZ2's wiki: it rushes "when it is attacked" (a bite, a lobbed shot, an explosion). So does this: the first look that finds
// its health lower than before starts "special2";
// when its start_motion event comes, the plant is replaced by the chewing croc (GuacodileChompProjectile) that runs
// down the lane: PvZ2's ChompsPerSecond 5 / DamagePerChomp 150 / speed 200, going through everything. The plant
// removes itself one tick later (not inside the animation event). Every delay is counted in game ticks, so it
// follows the game speed.
[RegisterTypeInIl2Cpp]
public class GuacodileBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Same nudge as the other pea shooters (identical PvZ2 spawn offset 35/-32), plus the pit's half height: its art is
    // anchored at its lowest point (35 art px tall, 2.82 art px per board pixel). Tune by eye in game.
    private const float MouthHeightOffset = 23f + 6f;

    // The croc's art is anchored at its feet; the ground of the lane is about this far below SpawnProjectile's spot (the
    // same value Tumbleweed's ball uses). Tune by eye in game.
    public const float ChompYOffset = 60f;

    // PvZ2: speed 200 (board px per second: a native pea is 333). 200 looked far too fast in game (2026-12-04 test), so it is
    // 120 now (a bit under a tile and a half a second). Tune by eye.
    public const float ChompSpeed = 120f;

    private const int CheckInterval = 5;

    // The leap is 26 frames at 30 fps; start_motion is at +9. If the event never arrives the croc leaves anyway.
    private const int LeapFailsafeTicks = 120;

    private enum State
    {
        Idle,
        Leaping,
        Gone,
    }

    private State state = State.Idle;
    private int stateTicks;
    private int ticks;

    private bool skinApplied;
    private int lastHealth = -1;
    private bool dieCalled;

    #endregion

    #region Constructors

    public GuacodileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void OnLaunchCounterTriggered()
    {
        base.OnLaunchCounterTriggered();

        if (state != State.Idle || FindTarget() == null)
        {
            return;
        }

        PlayAnimation("attack");
    }

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (!skinApplied)
        {
            if (!IsSkinApplied)
            {
                return;
            }

            skinApplied = true;
            lastHealth = Plant.mPlantHealth;
        }

        ticks++;
        stateTicks++;

        switch (state)
        {
            case State.Idle:
                if (ticks % CheckInterval == 0 && WasHurt())
                {
                    state = State.Leaping;
                    stateTicks = 0;
                    PlayAnimation("special2");
                }

                lastHealth = Plant.mPlantHealth;
                break;

            case State.Leaping:
                if (stateTicks >= LeapFailsafeTicks)
                {
                    Launch();
                }

                break;

            case State.Gone:
                // The croc is out; the plant goes now (not inside the animation event).
                if (!dieCalled)
                {
                    dieCalled = true;
                    Plant.Die();
                }

                break;
        }
    }

    // ExecuteAttack event: the pit leaves the mouth ("attack"), or the croc leaves the tile ("special2").
    public override void OnAnimationAttackEvent()
    {
        base.OnAnimationAttackEvent();

        if (state == State.Leaping)
        {
            Launch();
            return;
        }

        if (state != State.Idle)
        {
            return;
        }

        var target = FindTarget();
        if (target == null)
        {
            return;
        }

        var projectile = SpawnProjectile(GuacodileProjectileDefinition.GuacodileProjectileType);
        projectile.mPosY += MouthHeightOffset;
        projectile.mTargetZombieID = target.mRelatedZombieID;
        projectile.mDamageRangeFlags = DamageRangeFlags.Ground;
    }

    private void Launch()
    {
        if (state == State.Gone)
        {
            return;
        }

        state = State.Gone;

        var projectile = SpawnProjectile(GuacodileChompProjectileDefinition.GuacodileChompProjectileType);
        projectile.mPosY += ChompYOffset;
        projectile.mVelX = ChompSpeed;
        projectile.mDamageRangeFlags = DamageRangeFlags.Ground;
    }

    // The plant lost health since the last tick (any attack: a bite, a lobbed shot, an explosion).
    private bool WasHurt()
    {
        return lastHealth >= 0 && Plant.mPlantHealth < lastHealth;
    }

    // Nearest living zombie ahead of the plant in its lane.
    private Zombie FindTarget()
    {
        if (Board?.m_zombies?.m_list == null)
        {
            return null;
        }

        return ZombieSnapshot.Items(Board)
            .Where(z => z.mItem != null
                        && !z.mItem.IsDeadOrDying()
                        && (z.mItem.mRow == Plant.mRow || z.mItem.mZombieType == ZombieType.Boss)
                        && z.mItem.EffectedByDamage(DamageRangeFlags.Ground)
                        && z.mItem.mPosX > Plant.mX)
            .OrderBy(z => z.mItem.mPosX)
            .Select(z => z.mItem)
            .FirstOrDefault();
    }

    public override void Reset()
    {
        base.Reset();

        state = State.Idle;
        stateTicks = 0;
        ticks = 0;
        skinApplied = false;
        lastHealth = -1;
        dieCalled = false;
    }

    #endregion
}

// PvZ2 GuacodileDefault: BaseDamage 20, shooter damage flags, speed 333 (a pea's), art T_GUACODILE_PROJECTILE (an
// avocado pit), splat T_SPLAT_PEA animation4-6, impact sound Play_Plant_Guacodile_Impact. Flies like a pea.
[RegisterTypeInIl2Cpp]
public class GuacodileProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType GuacodileProjectileType;

    // Instantiated per impact by GuacodileProjectileBehaviorController.
    public GameObject HitEffectPrefab;

    #endregion

    #region Constructors

    public GuacodileProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        GuacodileProjectileType = m_projectileType;

        m_damage = 20;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);
        // Impact sounds are code-driven (not in the PAM): Play_Plant_Guacodile_Impact, first of its three variants.
        SetHitSfx(CompleteCollectionMod.GuacodileBundleId, "assets/plantrip/guacodile/sounds/526883149.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.GuacodileBundleId,
            "assets/plantrip/guacodile/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "Guacodile_Pit_Default",
            AssetBundleId = CompleteCollectionMod.GuacodileBundleId,
            SkinPrefabId = "assets/plantrip/guacodile/models/default/projectile/projectile.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GuacodileProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class GuacodileProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Constructors

    public GuacodileProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The engine only knows its own projectile types, so the hit is done here (same as the Primal Pea): the zombie
    // takes the damage (and the hit sound plays), the splat is drawn on it, then the pit is gone.
    public override bool PreDoImpact(Zombie theZombie)
    {
        var customDef = ProjectileDefinition.TryCast<GuacodileProjectileDefinition>();

        if (theZombie != null)
        {
            DamageZombie(theZombie);

            if (customDef?.HitEffectPrefab != null && theZombie.mController != null)
            {
                // The splat is T_SPLAT_PEA's animation4 (the green ones are 4-6), about 20 frames = 0.67 s at 30 fps.
                ZombieClipEffect.SpawnHit(theZombie, customDef.HitEffectPrefab, 1f, "animation4");
            }
        }

        // Returning false skips the native DoImpact, which is what normally ends the projectile.
        Projectile.Die();
        return false;
    }

    #endregion
}

// PvZ2 PlantfoodGuacodileDefault: BaseDamage 0, DiesOnImpact false, FollowsGround, speed 200, ChompsPerSecond 5,
// DamagePerChomp 150, collision rect 60 x 60. The art is the plant's own "special2_projectile" clip (a 12-frame loop of
// the croc chewing), its own effect prefab in the bundle. Damage and the chewing are done by the behaviour controller.
[RegisterTypeInIl2Cpp]
public class GuacodileChompProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType GuacodileChompProjectileType;

    #endregion

    #region Constructors

    public GuacodileChompProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        GuacodileChompProjectileType = m_projectileType;

        m_damage = 150;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "Guacodile_Chomp_Default",
            AssetBundleId = CompleteCollectionMod.GuacodileBundleId,
            SkinPrefabId = "assets/plantrip/guacodile/models/default/effects/chomp/chomp.prefab",
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<GuacodileChompBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class GuacodileChompBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // PvZ2 ChompsPerSecond 5 -> every 20 ticks (~100 ticks a second); DamagePerChomp 150.
    private const int ChompIntervalTicks = 20;
    private const int ChompDamage = 150;

    // PvZ2 CollisionRect 60 x 60 around the projectile's origin: a zombie whose body is within 30 px either side.
    private const float HalfReach = 30f;

    private int ticksSinceChomp = ChompIntervalTicks;

    #endregion

    #region Constructors

    public GuacodileChompBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // The native motion carries the croc down the lane; every 20 ticks everything it overlaps is chomped.
    public override bool PreUpdateNormalMotion()
    {
        base.PreUpdateNormalMotion();

        ticksSinceChomp++;
        if (ticksSinceChomp >= ChompIntervalTicks && Board != null)
        {
            bool bit = false;
            int row = Projectile.mRow;
            float x = Projectile.mPosX;
            foreach (var entry in ZombieSnapshot.Get(Board))
            {
                if (entry.Targetable && entry.Row == row && entry.Left < x + HalfReach && entry.Right > x - HalfReach
                    && !entry.Zombie.IsDeadOrDying())
                {
                    entry.Zombie.TakeDamage(ChompDamage, DamageFlags.HitsShieldAndBody);
                    bit = true;
                }
            }

            if (bit)
            {
                ticksSinceChomp = 0;
            }
        }

        return true;
    }

    // It goes through everything: the native collision never ends it (PvZ2 DiesOnImpact false).
    public override bool PreDoImpact(Zombie theZombie)
    {
        base.PreDoImpact(theZombie);
        return false;
    }

    public override void Reset()
    {
        base.Reset();

        ticksSinceChomp = ChompIntervalTicks;
    }

    #endregion
}
