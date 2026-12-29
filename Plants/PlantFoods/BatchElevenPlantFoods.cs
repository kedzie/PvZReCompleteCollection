using PvZCompleteCollection2.Plants.Defs;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Content.Plants.Behavior;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// Plant Food of the 2027-01-01 plants. Each is the plant's own doing (its Feed method, with the numbers from its wiki page), so
// the effect here only calls it: it does not hold the plant, which goes on updating. No Plant Food art of their own yet.
// Solar Tomato and Heath Seeker have none in PvZ2.
public static class BatchElevenPlantFoods
{
    public static void Register()
    {
        Add<ToadstoolBehaviorController>(c => c.Gobble(4));
        Add<CaulipowerBehaviorController>(c => c.Feed());
        Add<RotobagaBehaviorController>(c => c.Feed());
        Add<RedStingerBehaviorController>(c => c.Feed());
        Add<GooPeashooterBehaviorController>(c => c.Feed());
        Add<ImpPearBehaviorController>(c => c.Feed());
        Add<ParsnipBehaviorController>(c => c.Feed());
        Add<StrawburstBehaviorController>(c => c.Feed());
        Add<ElectricCurrantBehaviorController>(c => c.Feed());
        Add<ShrinkingVioletBehaviorController>(c => c.Feed());
        Add<TurkeypultBehaviorController>(c => c.Feed());
        Add<MeteorFlowerBehaviorController>(c => c.Feed());
        Add<ElectricPeelBehaviorController>(c => c.Feed());
    }

    private static void Add<T>(Action<T> feed) where T : CustomPlantBehaviorController
    {
        PlantFood.Register(typeof(T).Name, () => new Instant<T>(feed));
    }

    private sealed class Instant<T> : PlantFoodEffect where T : CustomPlantBehaviorController
    {
        private readonly Action<T> feed;

        public Instant(Action<T> feed)
        {
            this.feed = feed;
        }

        public override bool HoldsPlant => false;

        public override void Begin()
        {
            var controller = Owner.TryCast<T>();
            if (controller != null && Board != null)
            {
                feed(controller);
            }
        }

        public override bool Update() => false;
    }
}
