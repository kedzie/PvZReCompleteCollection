using Il2CppInterop.Runtime;
using Il2CppReloaded.Data;
using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Common.Skins.SkinDataTypes.Subtypes.Plant;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;
using PvZReCoreLib.Content.Plants.Mint;
using PvZReCoreLib.Content.Projectiles;
using PvZReCoreLib.Util;
using UnityEngine;
using Type = Il2CppSystem.Type;

namespace PvZCompleteCollection2.Plants.Defs;

// Scorchoak - PvZ2 (code name "pyroak", which the assets still use), checked against https://plantsvszombies.wiki.gg/wiki/Scorchoak and
// PLANTPROPERTIES.json (PyroakDefault, an older set of numbers) + the ripped PAM (PYROAK, PYROAK_FX).
//
// Wiki (level 1) vs code:
//  * 150 sun, recharge 14 s, toughness 1500, family Reinforce-mint (data)  -> 150 / 14 s / 1500.
//  * Peas pass through it and become fire peas, like a Torchwood                        -> DONE: the game's own ConvertToFireball on
//    peashooter peas (a frozen pea thaws into a plain pea, as at a Torchwood), read from CoreLib's shared ProjectileSnapshot.
//  * "Passive activates when hit by any form of fire damage": for a while it then deals 15 damage a second in the 3x3 around it
//    ("Scorching Duration" 5 s) and heals 100 every 2 s                                 -> DONE, lit by any pea or fire pea passing it.
//    Without fire it is a plain tough wall. A Tumbleweed rolling through it is set ablaze. Other fire reaching it lights it too
//    (LightArea): a Jalapeno in its lane, the flames of Jack O' Lantern, Snapdragon, Hot Date and Lava Guava's eruption, and a
//    Pepper-pult pepper landing within a tile of it.
//  * Not ported: other fire sources lighting it (Jalapeno, flames on the ground, lobbed fire), Plant Food (lava), custom peas of
//    this mod's own plants turning to fire, level-ups.
//
// Plant Food (planting it on itself): wiki: lava and molten boulders over a 3x3 ahead, damage over time on the molten
// tiles (no numbers). Built: 600, then 25 twice a second for 5 s (guesses); no molten ground is drawn.
[RegisterTypeInIl2Cpp]
public class ScorchoakDefinition : CustomPlantDefinition
{
    public static SeedType PlantSeedType;

    // The embers drawn on the plant while it scorches (PYROAK_FX).
    public static GameObject FxPrefab;

    public ScorchoakDefinition(IntPtr pointer) : base(pointer)
    {
        // Runs from its own update, not from the launch counter.
        m_subClass = PlantSubClass.Normal;

        m_entryStatus = ReloadedEntryStatus.Ready;

        SetName("Scorchoak", false);
        SetDescription("Scorchoak is a sturdy, smouldering oak. Peas fired through it catch fire, and the flames wake its own: it scorches the zombies around it and mends itself.", false);
        SetTooltip("Tough. Lights peas that pass through. While lit, scorches the 3x3 around it and heals.", false);

        // Wiki: 150 sun, toughness 1500, recharge 14 s (~100 ticks/sec).
        m_seedCost = 150;
        m_versusCost = 150;
        m_health = 1500;

        m_refreshTime = 1400;
        m_versusBaseRefreshTime = 1400;
        m_versusSuddenDeathRefreshTime = 350;

        m_mintFamily = MintFamily.ReinforceMint;

        SetSeedPacketImage(CompleteCollectionMod.PyroakBundleId, "assets/plantrip/pyroak/spr_seedpacket_pyroak.png");
        SetPreviewImage(CompleteCollectionMod.PyroakBundleId, "assets/plantrip/pyroak/spr_seedpacket_pyroak.png");

        RegisterSkin(new SpriteRendererPlantSkin()
        {
            skinId = "Pyroak_Default",
            AssetBundleId = CompleteCollectionMod.PyroakBundleId,
            SkinPrefabId = "assets/plantrip/pyroak/models/default/plant/pyroak.prefab",
        });

        SetAlmanacBackground(CompleteCollectionMod.EgyptianAssetBundleId, "assets/almanac/backgrounds/pvz2_bg_egypt.png");

        try
        {
            RegistryBridge.LoadAssetFromAssetBundle<GameObject>(
                CompleteCollectionMod.PyroakBundleId,
                "assets/plantrip/pyroak/models/default/effects/fx/fx.prefab",
                prefab => FxPrefab = prefab);
        }
        catch (Exception exception)
        {
            MelonLogger.Warning($"Scorchoak: effect prefab not loaded ({exception.Message})");
        }

        PlantSeedType = m_seedType;
    }

    public override Type GetCustomBehaviorType()
    {
        return Il2CppType.Of<ScorchoakBehaviorController>();
    }
}

// Clips (30 fps): idle / idle2 (default, loop), attack, heal_start -> heal_loop -> loop_end (-> idle). The scorch is timed by the controller.
[RegisterTypeInIl2Cpp]
public class ScorchoakBehaviorController : CustomPlantBehaviorController
{
    #region Variables

    // Wiki, level 1: lit for 5 s by fire; while lit 15 damage a second and 100 health every 2 s (~100 ticks/sec).
    private const int LitTicks = 500;
    private const int ScorchDamage = 15;
    private const int ScorchTicks = 100;
    private const int HealAmount = 100;
    private const int HealTicks = 200;

    // Peas are looked for every PeaCheckInterval ticks in a window wider than what a pea covers in that time.
    private const int PeaCheckInterval = 3;
    private const float PeaWindowBefore = 10f;
    private const float PeaWindowAfter = 40f;

    private const int JalapenoCheckInterval = 20;

    // Set on the oak's own plant (mTargetX, unused by a plant that does not aim) by whatever fire reaches it.
    private const int LitMarker = 1;

    // The last frame any Scorchoak was on the board, so fire plants do not look through the plants when there is none.
    private static int lastSeenFrame = -10;

    // Fire has burnt the area: every Scorchoak in these lanes whose middle is between left and right lights up.
    public static void LightArea(Board board, int firstRow, int lastRow, float left, float right)
    {
        if (Time.frameCount - lastSeenFrame > 2 || board?.m_plants?.m_list == null)
        {
            return;
        }

        foreach (var item in board.m_plants.m_list)
        {
            var plant = item.mItem;
            if (plant == null
                || plant.mDead
                || plant.mSeedType != ScorchoakDefinition.PlantSeedType
                || plant.mRow < firstRow
                || plant.mRow > lastRow
                || plant.mX + 40f < left
                || plant.mX + 40f > right)
            {
                continue;
            }

            plant.mTargetX = LitMarker;
        }
    }

    // The game's Jalapeno gives no call to hook: one standing in the lane is about to burn it.
    private bool JalapenoInLane()
    {
        foreach (var item in Board.m_plants.m_list)
        {
            var plant = item.mItem;
            if (plant != null && !plant.mDead && plant.mSeedType == SeedType.Jalapeno && plant.mRow == Plant.mRow)
            {
                return true;
            }
        }

        return false;
    }

    // The 3x3 around it: the lane either side, 1.5 tiles either way.
    private const float ReachX = 120f;
    private const int ReachRows = 1;

    private const int CheckInterval = 5;

    private int tick;
    private int scorchCooldown;
    private int healCooldown;
    private int litLeft;
    private bool skinApplied;

    #endregion

    #region Constructors

    public ScorchoakBehaviorController(IntPtr pointer) : base(pointer)
    {
    }

    #endregion

    #region Methods

    public override void PostPlantUpdate()
    {
        base.PostPlantUpdate();

        if (Board == null)
        {
            return;
        }

        if (!skinApplied)
        {
            if (!IsSkinApplied)
            {
                return;
            }

            skinApplied = true;
        }

        tick++;
        lastSeenFrame = Time.frameCount;

        if (tick % PeaCheckInterval == 0)
        {
            LightPeas();
        }

        if (tick % JalapenoCheckInterval == 0 && JalapenoInLane())
        {
            litLeft = LitTicks;
        }

        if (Plant.mTargetX == LitMarker)
        {
            Plant.mTargetX = -1;
            litLeft = LitTicks;
        }

        if (litLeft > 0)
        {
            litLeft--;
        }

        if (scorchCooldown > 0)
        {
            scorchCooldown--;
        }

        if (healCooldown > 0)
        {
            healCooldown--;
        }

        if (litLeft <= 0 || tick % CheckInterval != 0)
        {
            return;
        }

        if (healCooldown <= 0 && Plant.mPlantHealth > 0 && Plant.mPlantHealth < Plant.mPlantMaxHealth)
        {
            healCooldown = HealTicks;
            Plant.mPlantHealth = Math.Min(Plant.mPlantMaxHealth, Plant.mPlantHealth + HealAmount);
            PlayAnimation("heal_start");
        }

        if (scorchCooldown <= 0)
        {
            Scorch();
        }
    }

    // Peas passing over it catch fire (the game's own Torchwood conversion), and any fire pea passing lights the oak.
    private void LightPeas()
    {
        float x = Plant.mX;
        int row = Plant.mRow;

        foreach (var entry in ProjectileSnapshot.Get(Board))
        {
            if (entry.Row != row || entry.X < x - PeaWindowBefore || entry.X > x + PeaWindowAfter || entry.Projectile.mDead)
            {
                continue;
            }

            switch (entry.Type)
            {
                case ProjectileType.Pea:
                case ProjectileType.PeashooterPea:
                    entry.Projectile.ConvertToFireball(Plant.mPlantCol);
                    break;
                case ProjectileType.Snowpea:
                    entry.Projectile.ConvertToPea(Plant.mPlantCol);
                    continue;
                case ProjectileType.Fireball:
                case ProjectileType.PeashooterFireball:
                    break;
                default:
                    // A Tumbleweed rolling through catches fire too (his controller does that), and lights the oak.
                    if (entry.Type != TumbleweedProjectileDefinition.TumbleweedProjectileType)
                    {
                        continue;
                    }

                    break;
            }

            litLeft = LitTicks;
        }
    }

    private void Scorch()
    {
        var plantRect = Plant.GetPlantRect();
        float centerX = plantRect.x + plantRect.width / 2f;
        bool any = false;

        foreach (var entry in ZombieSnapshot.Get(Board))
        {
            if (!entry.Targetable
                || Math.Abs(entry.Row - Plant.mRow) > ReachRows
                || entry.Left >= centerX + ReachX
                || entry.Right <= centerX - ReachX)
            {
                continue;
            }

            entry.Zombie.TakeDamage(ScorchDamage, DamageFlags.HitsShieldAndBody | DamageFlags.DoesntCauseFlash);
            any = true;
        }

        if (!any)
        {
            return;
        }

        scorchCooldown = ScorchTicks;

        var plantObject = Plant.mController?.gameObject;
        if (ScorchoakDefinition.FxPrefab != null && plantObject != null)
        {
            ZombieClipEffect.SpawnAtWorld(ScorchoakDefinition.FxPrefab, plantObject.transform.position, 1f);
        }
    }

    public override void Reset()
    {
        base.Reset();

        tick = 0;
        scorchCooldown = 0;
        healCooldown = 0;
        litLeft = 0;
        skinApplied = false;
    }

    #endregion
}
