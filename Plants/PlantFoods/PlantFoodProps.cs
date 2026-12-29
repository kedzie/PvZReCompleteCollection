using Il2CppReloaded.Gameplay;
using MelonLoader;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Util;
using UnityEngine;

namespace PvZCompleteCollection2.Plants.PlantFoods;

// The loose pieces of a Plant Food that are only there to be seen: thorns, leaves, butters and the saw in flight, the storm
// cloud, vapour clinging to a zombie. Each is an "fx_..." prefab of the Plant Food bundle (plantfood_art.py EFFECTS), drawn
// at the plants' own pixel scale. They belong to one burst of one plant (children of its object): the burst moves them a
// step every plant tick and takes them all away when it ends, so they pause with the game and go with the plant, at the
// end of a round, and with the level.
//
// A spot on the lawn is given in board pixels and turned into world space around the fed plant's own art.
public sealed class PlantFoodProps
{
    private sealed class Prop
    {
        public GameObject Holder;
        public GameObject Instance;
        public int Age;
        public int Life;
        public float Spin;                       // degrees a tick
        public Func<float, Vector3?> Path;       // 0..1 of its life -> where; null = stay
        public Action Arrive;                    // at the end of its life
    }

    private const float WorldPerBoardPixel = 2.82f;

    private readonly List<Prop> props = new();

    // The burst's art comes first; this adds the stepping and clearing to it.
    public BurstPlantFood Attach(BurstPlantFood burst)
    {
        var each = burst.Each;
        var ended = burst.Ended;
        burst.Each = fx =>
        {
            each?.Invoke(fx);
            Step();
        };
        burst.Ended = fx =>
        {
            ended?.Invoke(fx);
            Clear();
        };
        return burst;
    }

    // --- places ---------------------------------------------------------------------------------------------------------

    // World position of the board point 'x' in lane 'row', 'up' board pixels above the ground there.
    public static bool TryPoint(Plant plant, float x, int row, float up, out Vector3 point)
    {
        point = default;
        var anim = Anim(plant);
        var controller = plant?.mController?.gameObject;
        if (anim == null || controller == null)
        {
            return false;
        }

        var board = plant.mBoard;
        float world = Pixel(plant);
        int column = Mathf.Clamp((int)((x - 40f) / 80f), 0, 8);
        float drop = board.GridToPixelY(column, row) - board.GridToPixelY(plant.mPlantCol, plant.mRow);
        point = anim.position + new Vector3((x - (plant.mX + 40f)) * world, (up - drop) * world, 0f);
        return true;
    }

    // World units of one board pixel.
    public static float Pixel(Plant plant)
    {
        var controller = plant?.mController?.gameObject;
        var parent = controller != null ? controller.transform.parent : null;
        return WorldPerBoardPixel * (parent != null ? parent.lossyScale.x : 1f);
    }

    public static Vector3 On(Zombie zombie, float height = 0.5f)
    {
        var controller = zombie.mController.gameObject;
        return ZombieClipEffect.TryGetDrawnPoint(controller, height, out var point) ? point : controller.transform.position;
    }

    private static Transform Anim(Plant plant)
    {
        return plant?.mController?.AnimationController?.gameObject.transform.Find("SpriteRendererSkin/anim");
    }

    // --- pieces ---------------------------------------------------------------------------------------------------------

    // Puts 'art' at 'at' for 'life' ticks. 'plant' gives the scale and the sorting layer, 'row' the lane it sorts in.
    public GameObject Spawn(Plant plant, string art, Vector3 at, int row, int life, Func<float, Vector3?> path = null,
        Action arrive = null, float scale = 1f, bool mirrored = false, float spin = 0f, string state = null)
    {
        var prop = new Prop { Life = Math.Max(1, life), Path = path, Arrive = arrive, Spin = spin };
        (prop.Holder, prop.Instance) = Create(plant, art, at, row, scale, mirrored, state);
        if (prop.Holder != null)
        {
            // Should the burst never be told that it is over, the piece still goes away by itself.
            UnityEngine.Object.Destroy(prop.Holder, prop.Life / 100f * 4f + 5f);
        }

        // Tracked even without its art: what happens on arrival must still happen.
        props.Add(prop);
        return prop.Instance;
    }

    // A one-off with nothing to steer: it takes itself away after 'seconds'.
    public static void Flash(Plant plant, string art, Vector3 at, int row, float seconds, float scale = 1f)
    {
        var (holder, _) = Create(plant, art, at, row, scale, false, null);
        if (holder != null)
        {
            UnityEngine.Object.Destroy(holder, seconds);
        }
    }

    // The prefab with its anchor on 'at', at the plant's own pixel scale, in the lane's effect layer. Nulls without art.
    private static (GameObject Holder, GameObject Instance) Create(Plant plant, string art, Vector3 at, int row,
        float scale, bool mirrored, string state)
    {
        GameObject holder = null;
        try
        {
            var prefab = PlantFoodSet.Prefab(art);
            var plantAnim = Anim(plant);
            if (prefab == null || plantAnim == null)
            {
                return default;
            }

            holder = new GameObject("PlantFoodProp");
            // A child of the fed plant, like its overlays: it goes with the plant and with the level.
            holder.transform.SetParent(plant.mController.gameObject.transform, false);
            holder.transform.position = at;
            var instance = UnityEngine.Object.Instantiate(prefab, holder.transform, false);
            instance.SetActive(true);
            instance.transform.localScale = Vector3.one;

            var anim = instance.transform.Find("anim");
            if (anim != null && anim.lossyScale.x != 0f)
            {
                float factor = scale * plantAnim.lossyScale.x / anim.lossyScale.x;
                instance.transform.localScale = new Vector3(mirrored ? -factor : factor, factor, factor);
                instance.transform.position += holder.transform.position - anim.position;

                var renderer = anim.GetComponent<SpriteRenderer>();
                if (renderer != null)
                {
                    var plantRenderer = plantAnim.GetComponent<SpriteRenderer>();
                    if (plantRenderer != null)
                    {
                        renderer.sortingLayerID = plantRenderer.sortingLayerID;
                    }

                    renderer.sortingOrder = EffectSorting.For(row);
                }
            }

            if (state != null)
            {
                UnityUtil.PlayAnimatorState(instance, state);
            }

            return (holder, instance);
        }
        catch (Exception e)
        {
            MelonLogger.Warning($"[PlantFood] effect '{art}' not drawn: {e.Message}");
            if (holder != null)
            {
                UnityEngine.Object.Destroy(holder);
            }

            return default;
        }
    }

    // Flies from 'from' to wherever 'to' is (asked every tick, the last answer is kept), on an arc 'arc' world units high.
    public void Fly(Plant plant, string art, Vector3 from, Func<Vector3?> to, int row, int ticks, float arc = 0f,
        Action arrive = null, float spin = 0f, float scale = 1f, bool mirrored = false)
    {
        var target = to() ?? from;
        Spawn(plant, art, from, row, ticks, t =>
        {
            target = to() ?? target;
            var point = Vector3.Lerp(from, target, t);
            point.y += arc * 4f * t * (1f - t);
            return point;
        }, arrive, scale, mirrored, spin);
    }

    public void Step()
    {
        // Arrivals may add pieces (a pea that bursts), so only those there now are stepped.
        for (int i = props.Count - 1; i >= 0; i--)
        {
            var prop = props[i];
            prop.Age++;
            if (prop.Holder != null)
            {
                var point = prop.Path?.Invoke(Mathf.Min(1f, prop.Age / (float)prop.Life));
                if (point.HasValue)
                {
                    prop.Holder.transform.position = point.Value;
                }

                if (prop.Spin != 0f)
                {
                    prop.Holder.transform.Rotate(0f, 0f, prop.Spin);
                }
            }

            if (prop.Age < prop.Life)
            {
                continue;
            }

            props.RemoveAt(i);
            Destroy(prop);
            prop.Arrive?.Invoke();
        }
    }

    public void Clear()
    {
        foreach (var prop in props)
        {
            Destroy(prop);
        }

        props.Clear();
    }

    private static void Destroy(Prop prop)
    {
        if (prop.Holder != null)
        {
            UnityEngine.Object.Destroy(prop.Holder);
        }
    }
}
