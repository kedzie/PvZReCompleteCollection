using PvZReCoreLib.Content.Plants;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// A Plant Food that leaves something behind (armour, a lasting change): the opening clip "on", then the plant works on as
// usual, with the overlay only replacing its looks while a Look is given. The state itself lives on the plant (health above
// the maximum, or a marker), so it survives a save: CoreLib's resume starts the effect again.
public class LastingPlantFood : PlantFoodEffect
{
    public string Art;

    // Further prefabs of the Plant Food bundle the effect draws.
    public string[] Also = Array.Empty<string>();
    public int Clip;                                  // ticks of the opening clip
    public bool Holds = true;                         // the plant waits while it plays
    public Action<LastingPlantFood> Apply;            // not on a resume
    public Func<LastingPlantFood, bool> Still;        // false: it is used up
    public Action<LastingPlantFood> Lost;             // then
    public Func<LastingPlantFood, string> Look;       // overlay state after the opening clip; no Look = the normal plant
    public Func<LastingPlantFood, bool> Squish;       // true: the armour took a squish
    public Action<LastingPlantFood> Strike;           // once, at StrikeAt
    public int StrikeAt;

    private string shown;

    public override bool HoldsPlant => Holds && !Resumed && Ticks < Clip;

    public override bool OutlastsPlay => true;

    public override void Preload()
    {
        PlantFoodSet.Preload(Art);
        PlantFoodSet.Preload(Also);
    }

    public override void Begin()
    {
        shown = Resumed ? "loop" : "on";
        if (!Resumed || Look != null)
        {
            Overlay = PlantSkinOverlay.Create(Owner, PlantFoodSet.Prefab(Art), shown, true);
        }

        if (!Resumed)
        {
            Apply?.Invoke(this);
        }
    }

    public override bool Update()
    {
        if (!Resumed && Ticks == StrikeAt)
        {
            Strike?.Invoke(this);
        }

        if (Resumed || Ticks >= Clip)
        {
            if (Look == null)
            {
                Overlay?.Dispose();
                Overlay = null;
            }
            else if (Ticks % 5 == 0)
            {
                var state = Look(this);
                if (state != shown)
                {
                    shown = state;
                    Overlay?.Play(state);
                }
            }
        }

        if (Still == null)
        {
            return Ticks < Clip;
        }

        if (Still(this))
        {
            return true;
        }

        Lost?.Invoke(this);
        return false;
    }

    public override bool TryAbsorbSquish()
    {
        return Squish != null && Squish(this);
    }
}
