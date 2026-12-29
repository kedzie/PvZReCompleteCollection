using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Behavior;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Projectile;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Projectiles;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Tumbleweed - PvZ2 premium plant, checked against https://plantsvszombies.wiki.gg/wiki/Tumbleweed (and its Almanac /
// upgrade templates) and PROJECTILETYPES.json (TumbleweedDefault, TumbleweedOnFire).
//
// Wiki vs code:
//  * 50 sun, recharge 5.5 s, 15 damage (level 1)                            -> same.
//  * Instant: planted, he vanishes into light and rolls straight down his lane; every zombie of a row-visit (the one he runs
//    into + the ones in a 120 px forward sweep) takes the damage and rolls its own 60 % knockback of 1.53125 tiles, then he
//    bounces into a neighbouring lane ("bouncing off zombies in-between lanes like Bowling Bulb")        -> same.
//  * Torchwood: "if Tumbleweed encounters a Torchwood he will be set ablaze and deal fire damage to any zombie he bumps
//    into" (TumbleweedOnFire: BaseDamage 40, SplashDamage 20, fire clips animation2/4/6, impact clips 4-6, spawn effect
//    TUMBLEWEED_FIRE_EFFECT)                                                -> DONE: while he rolls through a Torchwood
//    (same row, overlapping it) he ignites for good: the ball switches to its flame clip (animation4), a flame burst
//    (the bundle's "fire" effect) plays on him, and every hit zombie takes 40 instead of 15 (chilled zombies are thawed, as
//    a native fireball does) with the flame splat on it; zombies of the two lanes next to the one he hit, within one tile
//    of the hit zombie, take the 20 splash. Torchwood's own Plant Food bonus is not ported (the wiki says it does not apply).
//    The native Peashooter pea -> fire pea conversion (Plant.UpdateTorchwood -> Projectile.ConvertToFireball) only looks
//    at pea projectile types, so Tumbleweed does the same test himself (his rect overlaps the Torchwood's, same row).
//  * Toss off the lawn: "an even slimmer chance (depending on the type of zombie) to bounce zombies off the lawn
//    completely", table 30 % / 15 % / 5 % / 0 %                           -> DONE (ZombieLawnToss): a hit zombie that
//    survives the damage rolls TossChance by its type (30 % ordinary human-sized walkers, 15 % armoured/shield ones, 5 % big
//    machines, 0 % Gargantuars etc. - the wiki lists PvZ2 zombies, so each Replanted zombie takes the bucket of its closest
//    PvZ2 relative, see ZombieLawnToss.TossChance) and, on success, is thrown in an arc over the right edge and removed (no
//    loot); a tossed zombie gets no knockback / stun.
//  * Stun: "a slim chance to briefly stun" (upgrade table: stun duration 3 s at level 1; the data file says TumbleStunChance
//    0.5 and 2 s - the wiki wins on the duration)                          -> DONE: a hit zombie that is not tossed rolls
//    StunChance and, on success, is stunned 3 s with the game's butter immobiliser (Zombie.ApplyButter, as Stunion/Stallia;
//    it skips what butter does not work on, i.e. the machines). The wiki gives NO number for the chance: 0.3 is a guess (the
//    wiki calls the toss "even slimmer" than the stun, and the toss is up to 30 %, so the stun is a bit above that and well
//    below the data's 0.5; the data's 50 % does not read as "slim").
//  * Knockback 60 % x 1.53125 tiles; the wiki's tile figures use PvZ2's 64-unit tile, kept as 1.53125 of Replanted's 80 px.
//
// Not ported: the 15 % chance to plant several Tumbleweeds at once (multi-shot) and planting on an occupied tile; the
// Appease-mint boost; Plant Food (none); level-ups (the wiki's 25/35/45 damage tiers, 3.5/4/4.5 s stun...); Mastery.
// Hit sound: the code-driven SetHitSfx (CLAUDE.md rule 4); the rolling whooshes are baked into both rolling clips.
[RegisterTypeInIl2Cpp]
public class TumbleweedDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    public TumbleweedDefinition(IntPtr pointer) : base(pointer)
    {
        m_subClass = PlantSubClass.Shooter;

        // Shoots or rolls straight along the lane, which the roof's slope stops: not for a roof level's conveyor belt (see m_notOnRoof).
        m_notOnRoof = true;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Tumbleweed", false);
        SetDescription("A one-way ticket to Bounce Town. Tumbleweed doesn't wait around - the moment he's planted, he's already rolling.", false);
        SetTooltip("Tumbleweed instantly launches himself down the lane, bouncing diagonally between zombies he hits.", false);

        // There is no PlantProperties entry for Tumbleweed in the ripped data, so these are the PvZ2 wiki's numbers (the first
        // port guessed 25 sun / 5 s / 20 damage): 50 sun, recharge 5.5 s, 15 damage.
        m_seedCost = 50;
        m_versusCost = 50;

        m_refreshTime = 550;
        m_versusBaseRefreshTime = 550;
        m_versusSuddenDeathRefreshTime = 138;

        SetSeedPacketImage(CompleteCollectionMod.TumbleweedBundleId, "assets/plantrip/tumbleweed/spr_seedpacket_tumbleweed.png");
        SetPreviewImage(CompleteCollectionMod.TumbleweedBundleId, "assets/plantrip/tumbleweed/spr_seedpacket_tumbleweed.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Tumbleweed_Default",
            AssetBundleId = CompleteCollectionMod.TumbleweedBundleId,
            SkinPrefabId = "assets/plantrip/tumbleweed/models/default/plant/tumbleweed.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<TumbleweedBehaviorController>();
    }
}

[RegisterTypeInIl2Cpp]
public class TumbleweedBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    private bool hasFired;
    private bool hasDied;
    private float elapsedSeconds;

    // Same class of bug as Celery Stalker's idle_down->idle fix: calling
    // PlayAnimation this early in a plant's life (right at spawn) doesn't
    // reliably take effect, and none of the completion-detection APIs we
    // tried could be trusted either -
    // AnimationController.IsAnimationPlaying reports "finished" almost
    // immediately regardless of real clip length, raw-Animator
    // IsCustomAnimationActive never became true for any instance, and
    // IsCustomAnimationFinished (normalizedTime) kept reporting "not
    // finished" for 3-4 seconds after visual playback had already ended.
    //
    // So attack2 (the vanish-into-light transition, launch sound baked onto
    // it by hand in the Editor) is now the plant Animator's own default
    // state instead - it's just showing from the instant the object exists,
    // no PlayAnimation call needed at all. All that's left here is a flat
    // real-time delay before firing, tuned purely by ear/eye in-game.
    private const float LaunchDelay = 0.28f;

    // Decoupled from LaunchDelay - the plant's actually invisible inside
    // attack2's bright light well before it fires, so this just lets that
    // light FX finish playing out before the plant object itself (and its
    // lawn tile) actually frees up, rather than yanking it away the instant
    // the projectile spawns. Kept short since a long-occupied tile blocks
    // replanting there.
    private const float DespawnDelay = 0.5f;

    // Same story as FirePeashooter's MouthHeightOffset - SpawnProjectile()
    // spawns at Plant.mY with no vertical correction, and this engine's Y
    // increases downward on screen, so a positive offset here is what
    // actually moves the tumbleweed down toward ground level. First-pass
    // guess, tune by eye in-game.
    private const float LaunchYOffset = 60f;

    // Native Straight motion's default speed reads like it was tuned for a
    // small pea, not a rolling tumbleweed - overriding mVelX once at spawn
    // to something slower. First-pass guess.
    private const float ProjectileSpeed = 150f;

    #endregion

    #region Constructors

    public TumbleweedBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    // Tumbleweed doesn't wait for a launch cycle like a normal shooter - it
    // shows attack2 (its "vanishing into light, becoming the projectile"
    // transition, launch sound baked onto it in the Editor) as its Animator
    // default state from the moment it's planted. Firing and dying are on
    // their own independent fixed delays rather than happening together -
    // the projectile launches first (LaunchDelay), then the plant object
    // itself lingers a bit longer (DespawnDelay) so attack2's light FX gets
    // to finish before the tile frees up. Returning false the whole time
    // skips native Plant.Update() for this plant, which never needs to do
    // anything else in its short life anyway.
    public override bool PrePlantUpdate()
    {
        var shouldContinue = base.PrePlantUpdate();

        if (hasDied)
        {
            return shouldContinue;
        }

        elapsedSeconds += Time.deltaTime;

        if (!hasFired && elapsedSeconds >= LaunchDelay)
        {
            hasFired = true;

            var projectile = SpawnProjectile(TumbleweedProjectileDefinition.TumbleweedProjectileType);
            projectile.mPosY += LaunchYOffset;
            projectile.mVelX = ProjectileSpeed;
        }

        if (elapsedSeconds >= DespawnDelay)
        {
            hasDied = true;
            Plant.Die();
        }

        return false;
    }

    public override void Reset()
    {
        base.Reset();

        hasFired = false;
        hasDied = false;
        elapsedSeconds = 0f;
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class TumbleweedProjectileDefinition : CustomProjectileDefinition
{
    #region Variables

    public static ProjectileType TumbleweedProjectileType;

    // Loaded once here and instantiated fresh per hit by
    // TumbleweedProjectileBehaviorController.PreDoImpact - cheaper than
    // re-loading from the asset bundle on every impact.
    public GameObject HitEffectPrefab;

    // The flame burst played on the ball when it ignites (PvZ2 TUMBLEWEED_FIRE_EFFECT, the bundle's "fire" effect).
    public GameObject FireEffectPrefab;

    #endregion

    #region Constructors

    public TumbleweedProjectileDefinition(IntPtr pointer) : base(pointer)
    {
        TumbleweedProjectileType = m_projectileType;

        m_damage = 15;
        m_crashesIntoRoofSlope = true;
        m_motionType = ProjectileMotion.Straight;
        SetDamageRangeFlags(DamageRangeFlags.Ground);
        SetHitSfx(CompleteCollectionMod.TumbleweedBundleId, "assets/plantrip/tumbleweed/sounds/168329485.ogg");

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.TumbleweedBundleId,
            "assets/plantrip/tumbleweed/models/default/projectile_hit/projectile_hit.prefab",
            prefab => HitEffectPrefab = prefab);

        RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
            CompleteCollectionMod.TumbleweedBundleId,
            "assets/plantrip/tumbleweed/models/default/effects/fire/fire.prefab",
            prefab => FireEffectPrefab = prefab);

        RegisterSkin(new SpriteRendererProjectileSkin()
        {
            skinId = "TumbleweedProjectile_Default",
            AssetBundleId = CompleteCollectionMod.TumbleweedBundleId,
            SkinPrefabId = "assets/plantrip/tumbleweed/models/default/projectile/projectile.prefab",
            // Raw sprite pixel dimensions for the projectile's frames (~150px)
            // are already comparable to the plant's own (~124px) at 1x each,
            // so no real scale mismatch to compensate for - 1x looked a
            // touch small in-game, 1.5x is the current best guess.
            ScaleOverride = new Vector3(1.3f, 1.3f, 1f),
        });
    }

    #endregion

    #region Methods

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<TumbleweedProjectileBehaviorController>();
    }

    #endregion
}

[RegisterTypeInIl2Cpp]
public class TumbleweedProjectileBehaviorController : CustomProjectileBehaviorController
{
    #region Variables

    // How many world-Y units separate two adjacent rows. There's no exposed
    // row-to-Y lookup we found, so this is an eyeballed guess to tune in-game -
    // too small and the diagonal bounce looks flat, too big and it overshoots
    // past the next row before the damage-dealing part of the hop is done.
    private const float RowHeight = 100f;

    // How many ticks the diagonal hop takes to cross one row. Keeps the X
    // travel (handled entirely by native Straight motion, untouched here)
    // and Y travel moving over the same window so it reads as one 45-degree
    // hop rather than a snap.
    private const int BounceTicks = 20;

    // Approximate world-unit width of one lawn column - no clean tile-width
    // constant was found to derive this from (Board.mWidth exists but needs
    // verifying against column count for this board type first), so this is
    // a first-pass guess to tune in-game. Real PvZ2 Tumbleweed pushes the
    // zombie back 2 squares on every hit.
    private const float TileWidth = 80f;

    // Separate from BounceTicks (the projectile's own hop timing) - the
    // zombie's slide-back was riding BounceTicks before and came out too
    // fast, so it gets its own, longer duration to tune independently.
    private const int ZombiePushTicks = 40;

    // Replaces the earlier per-hit TossChance roll (30%/15%/5%/0% chance to
    // bounce after the 1st/2nd/3rd/4th+ hit) - that let a packed row of 4+
    // zombies get fully mowed down with zero chance of ever bouncing away,
    // which felt far too strong. Now it ALWAYS bounces after resolving a
    // row. Every zombie of the row-visit is hit (PvZ2 wiki: he knocks back
    // "any zombie he runs into" and hits each only once; the 30%/15% "extra
    // hit" roll of the first port was a misreading of the wiki's toss-off-lawn
    // table and is gone): the one that triggered the impact plus the zombies
    // of a generous forward sweep - only zombies further along in the
    // direction of travel (higher mPosX) than the trigger, within
    // SweepRange, never zombies already passed behind it. Each one takes the
    // damage; the 60% knockback is rolled separately per zombie (KnockBack).
    private const float SweepRange = 120f;

    // Fire (see the header): set for good once the ball has rolled through a Torchwood.
    private bool onFire;
    private int ignitionCheckTick;

    private bool isBouncing;
    private int bounceDirection;
    private int bounceTicksRemaining;
    private int bounceTargetRow;

    #endregion

    #region Constructors

    public TumbleweedProjectileBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void Reset()
    {
        base.Reset();

        onFire = false;
        ignitionCheckTick = 0;
        isBouncing = false;
        bounceDirection = 0;
        bounceTicksRemaining = 0;
        bounceTargetRow = -1;
    }

    public override bool PreDoImpact(Zombie theZombie)
    {
        if (isBouncing)
        {
            // Already swept and resolved this row's hits (or still
            // mid-transition into the next row, mRow hasn't actually changed
            // yet) - without this, the projectile could keep colliding with
            // and hitting OTHER zombies still in the OLD row during that
            // window, on top of whatever the sweep already caught.
            return false;
        }

        // theZombie already passed the native engine's own targeting checks
        // to trigger this call at all, so it's hit unconditionally here
        // rather than being re-validated against FindZombiesToHit's own
        // filters (IsDeadOrDying/EffectedByDamage) - re-checking it caused a
        // real bug where a roll of 1+ could still resolve to 0 actual hits
        // if this exact zombie briefly failed one of those checks despite
        // the engine already having called PreDoImpact for it.
        HitZombie(theZombie);

        foreach (var zombie in FindZombiesToHit(theZombie.mRow, theZombie.mPosX, theZombie))
        {
            HitZombie(zombie);
        }

        if (onFire)
        {
            SplashZombies(theZombie);
        }

        // Board.mPlantRow.Length isn't actually the row count (it didn't
        // clamp correctly in-game) - Board.GetNumRows() is the real,
        // authoritative source (also handles 5 vs 6-row stages).
        int rowCount = Board.GetNumRows();
        int currentRow = Projectile.mRow;

        // Fully random up/down every time, no bias away from the row it just
        // came from - real bowling doesn't seem to avoid re-visiting a lane,
        // so this doesn't either. Only clamped at the top/bottom rows so it
        // can't bounce off the edge of the lawn.
        int direction = UnityEngine.Random.Range(0, 2) == 0 ? -1 : 1;
        if (currentRow + direction < 0) direction = 1;
        if (currentRow + direction >= rowCount) direction = -1;

        isBouncing = true;
        bounceDirection = direction;
        bounceTicksRemaining = BounceTicks;
        bounceTargetRow = currentRow + direction;

        return false;
    }

    // PvZ2 wiki: a hit knocks the zombie back with a 60 % chance, by 1.53125 tiles (so not every hit, and not as far as the
    // first port's flat 2 tiles; its tile figures are in the 64-unit PvZ2 tile, 1.53125 of them are 1.53125 of Replanted's 80 px).
    private const float KnockbackChance = 0.6f;
    private const float KnockbackTiles = 1.53125f;

    // Wiki: "a slim chance to briefly stun", 3 s at level 1. The chance is not given anywhere readable (the data says 0.5 / 2 s,
    // which the wiki's "slim" and its 3 s overrule); 0.3 is a guess, see the header.
    private const float StunChance = 0.3f;
    private const int StunTicks = 300;

    // TumbleweedOnFire: BaseDamage 40, SplashDamage 20. The splash reaches the zombies of the two lanes beside the one that was
    // hit, within a tile of it (in the hit lane the sweep already hits everything ahead of the ball).
    private const int FireDamage = 40;
    private const int FireSplashDamage = 20;
    private const float SplashRange = 80f;

    // Damage, then (for a zombie that survived) the toss / knockback / stun rolls, and the splat. The first zombie of a visit
    // and every zombie of the sweep go through here.
    private void HitZombie(Zombie zombie)
    {
        DealDamage(zombie, onFire ? FireDamage : ProjectileDefinition.m_damage);

        if (onFire && zombie.mChilledCounter > 0)
        {
            // Fire thaws, as a native fireball does (Snapdragon's breath does the same).
            zombie.mChilledCounter = 0;
        }

        bool dying = zombie.IsDeadOrDying();

        // Off the lawn (wiki's toss table): a zombie that survived the hit and wins the roll is thrown, and the throw
        // replaces its knockback and stun. A zombie that died of the hit still slides back as a corpse (see ZombiePushBack).
        if (!dying && UnityEngine.Random.value < ZombieLawnToss.TossChance(zombie.mZombieType))
        {
            ZombieLawnToss.Launch(Board, zombie);
        }
        else
        {
            KnockBack(zombie);
            if (!dying)
            {
                Stun(zombie);
            }
        }

        SpawnHitEffect(zombie);
    }

    private void DealDamage(Zombie zombie, int damage)
    {
        if (damage == ProjectileDefinition.m_damage)
        {
            // The base helper: damage with the definition's flags + the code-driven hit sound.
            DamageZombie(zombie);
            return;
        }

        var customDef = ProjectileDefinition.TryCast<TumbleweedProjectileDefinition>();
        zombie.TakeDamage(damage, customDef != null ? customDef.m_damageFlags : (DamageFlags)0);
        if (customDef?.m_hitSfx != null)
        {
            PlayAudio(customDef.m_hitSfx);
        }
    }

    private void KnockBack(Zombie zombie)
    {
        if (UnityEngine.Random.value < KnockbackChance)
        {
            ZombiePushBack.Push(zombie, Board, TileWidth * KnockbackTiles, ZombiePushTicks);
        }
    }

    // The game's own butter immobiliser (what Stunion and Stallia use): the zombie neither walks nor chews while
    // Zombie.mButteredCounter runs, and may still be damaged. ApplyButter() is the native entry point (it skips what butter
    // never works on, so the machines are unaffected); it sets 4 s, stretched here to the 3 s - or shortened, hence the
    // assignment instead of a Max.
    private void Stun(Zombie zombie)
    {
        if (UnityEngine.Random.value >= StunChance)
        {
            return;
        }

        zombie.ApplyButter();
        if (zombie.mButteredCounter > 0)
        {
            zombie.mButteredCounter = StunTicks;
        }
    }

    // The fire's splash: the zombies of the two lanes beside the hit zombie's, within SplashRange of it.
    private void SplashZombies(Zombie hit)
    {
        foreach (var entry in ZombieSnapshot.Items(Board))
        {
            var zombie = entry.mItem;
            if (zombie == null
                || zombie == hit
                || zombie.IsDeadOrDying()
                || Math.Abs(zombie.mRow - hit.mRow) != 1
                || Math.Abs(zombie.mPosX - hit.mPosX) > SplashRange
                || !zombie.EffectedByDamage(DamageRangeFlags.Ground))
            {
                continue;
            }

            DealDamage(zombie, FireSplashDamage);
            if (zombie.mChilledCounter > 0)
            {
                zombie.mChilledCounter = 0;
            }
        }
    }

    // Generous forward hitbox sweep, not a tight per-zombie collision check -
    // grabs whatever's clustered ahead of the zombie that triggered this
    // impact (closest first, same direction the projectile is traveling) so
    // a single row-visit can hit multiple zombies at once instead of
    // needing repeated native collisions to do it. Zombies already passed
    // (behind, lower mPosX) are excluded - the tumbleweed doesn't hit
    // backward. triggerZombie itself is excluded since PreDoImpact already
    // hits it directly - this only looks for the other zombies of the sweep.
    private List<Zombie> FindZombiesToHit(int row, float centerX, Zombie triggerZombie)
    {
        return ZombieSnapshot.Items(Board)
            .Where(z => z.mItem != null
                        && z.mItem != triggerZombie
                        && z.mItem.mRow == row
                        && !z.mItem.IsDeadOrDying()
                        && z.mItem.EffectedByDamage(DamageRangeFlags.Ground)
                        && z.mItem.mPosX >= centerX
                        && z.mItem.mPosX - centerX <= SweepRange)
            .OrderBy(z => z.mItem.mPosX)
            .Select(z => z.mItem)
            .ToList();
    }

    public override void PostUpdateNormalMotion()
    {
        base.PostUpdateNormalMotion();

        if (!onFire && ++ignitionCheckTick % IgnitionCheckInterval == 0)
        {
            TryIgnite();
        }

        if (!isBouncing)
        {
            return;
        }

        Projectile.mPosY += bounceDirection * (RowHeight / BounceTicks);
        bounceTicksRemaining--;

        if (bounceTicksRemaining <= 0)
        {
            Projectile.mRow = bounceTargetRow;
            isBouncing = false;
        }
    }

    // Torchwood ignition. The native Torchwood only converts pea projectile types (Plant.UpdateTorchwood: same row, the
    // projectile's rect overlapping the Torchwood's attack rect, type pea / snow pea), so for the Tumbleweed the same test is
    // made here: a live Torchwood in the ball's row whose rect the ball's centre is inside. A tick or two of check interval is
    // far finer than the ball's pace (about 1.5 px a tick) against an 80 px plant. Scorchoak lights him the same way.
    private const int IgnitionCheckInterval = 2;

    private void TryIgnite()
    {
        if (Board?.m_plants?.m_list == null || Projectile.mDead)
        {
            return;
        }

        // The ball's rect is a native call: only made once a live Torchwood of the row is found (usually none).
        bool haveBall = false;
        float ballCenter = 0f;

        foreach (var item in Board.m_plants.m_list)
        {
            var plant = item.mItem;
            if (plant == null
                || plant.mDead
                || (plant.mSeedType != SeedType.Torchwood && plant.mSeedType != ScorchoakDefinition.PlantSeedType)
                || plant.mRow != Projectile.mRow)
            {
                continue;
            }

            if (!haveBall)
            {
                var ballRect = Projectile.GetProjectileRect();
                ballCenter = ballRect.x + ballRect.width / 2f;
                haveBall = true;
            }

            var plantRect = plant.GetPlantRect();
            if (ballCenter >= plantRect.x && ballCenter <= plantRect.x + plantRect.width)
            {
                Ignite();
                return;
            }
        }
    }

    // The ball switches to its flame clip (the second variant of the rolling loop, "animation4" = TumbleweedOnFire's
    // AttachedPAMAnimationToPlay animation4; the bundle has it looping with the rolling whooshes) and the ignition burst plays on it.
    private void Ignite()
    {
        onFire = true;

        try
        {
            var controllerObject = Projectile.mController?.gameObject;
            if (controllerObject == null)
            {
                return;
            }

            UnityUtil.PlayAnimatorState(controllerObject, FireRollClip);

            var customDef = ProjectileDefinition.TryCast<TumbleweedProjectileDefinition>();
            if (customDef?.FireEffectPrefab != null)
            {
                // The burst's art is anchored at its own lowest point, like the ball's: both at the projectile's position.
                // Lifetime: the clip is 19 frames at 30 fps.
                ZombieClipEffect.SpawnAtWorld(customDef.FireEffectPrefab, controllerObject.transform.position, 0.8f, "animation2");
            }
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[Tumbleweed] ignition effects failed: {e.Message}");
        }
    }

    // The rolling and impact clips of the lit ball (PvZ2: attached animation4, impact animation5, the same size variant as
    // the plain ball's animation3 / the splat's default).
    private const string FireRollClip = "animation4";
    private const string FireHitClip = "animation5";
    private const float FireHitSeconds = 0.9f;

    private void SpawnHitEffect(Zombie theZombie)
    {
        var customDef = ProjectileDefinition.TryCast<TumbleweedProjectileDefinition>();
        if (customDef?.HitEffectPrefab == null || theZombie.mController == null)
        {
            return;
        }

        if (onFire)
        {
            // The flame splat. 25 frames at 30 fps.
            ZombieClipEffect.SpawnHit(theZombie, customDef.HitEffectPrefab, FireHitSeconds, FireHitClip);
            return;
        }

        ZombieClipEffect.SpawnHit(theZombie, customDef.HitEffectPrefab, 1f);
    }

    #endregion
}
