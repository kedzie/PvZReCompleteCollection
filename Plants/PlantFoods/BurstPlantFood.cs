using Il2CppReloaded.Gameplay;
using PvZReCoreLib.Content.Plants;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// A Plant Food burst described by data: one overlay, strikes at fixed ticks (frame * 100 / 30 of the baked clips, so they line
// up with the art and still happen when the art is missing), then done. Sounds are baked into the clips.
public class BurstPlantFood : PlantFoodEffect
{
    public string Art;

    // Further prefabs of the Plant Food bundle the effect draws.
    public string[] Also = Array.Empty<string>();
    public int Duration;                     // ticks until the effect is over
    public int[] Strikes = Array.Empty<int>();
    public Action<BurstPlantFood, int> Strike;
    public Action<BurstPlantFood> Started;
    public Action<BurstPlantFood> Each;      // every tick
    public Action<BurstPlantFood> Ended;     // over, or the plant is gone
    public (int Tick, string State)[] Cues;  // other clips to play at given ticks
    public int OffAt;                        // tick to play the "off" clip that ends a loop
    public int HoldTicks;                    // > 0: the plant goes back to normal then, the effect carries on (a cloud)

    private int fired;

    public override bool HoldsPlant => HoldTicks <= 0 || Ticks < HoldTicks;

    public override void Preload()
    {
        PlantFoodSet.Preload(Art);
        PlantFoodSet.Preload(Also);
    }

    public override void Begin()
    {
        Overlay = PlantSkinOverlay.Create(Owner, PlantFoodSet.Prefab(Art));
        Started?.Invoke(this);
    }

    public override bool Update()
    {
        if (Cues != null)
        {
            foreach (var cue in Cues)
            {
                if (cue.Tick == Ticks)
                {
                    Overlay?.Play(cue.State);
                }
            }
        }

        if (OffAt > 0 && Ticks == OffAt)
        {
            Overlay?.Play("off");
        }

        if (HoldTicks > 0 && Ticks >= HoldTicks && Overlay != null)
        {
            Overlay.Dispose();
            Overlay = null;
        }

        while (fired < Strikes.Length && Ticks >= Strikes[fired])
        {
            Strike?.Invoke(this, fired++);
        }

        Each?.Invoke(this);
        return Ticks < Duration;
    }

    public override void End()
    {
        Ended?.Invoke(this);
    }

    // Ticks of a frame of a 30 fps clip.
    public static int Frame(int frame)
    {
        return frame * 100 / 30;
    }

    // 'count' strike ticks starting at 'first', 'step' apart.
    public static int[] Repeat(int first, int step, int count)
    {
        var ticks = new int[count];
        for (int i = 0; i < count; i++)
        {
            ticks[i] = first + i * step;
        }

        return ticks;
    }
}
