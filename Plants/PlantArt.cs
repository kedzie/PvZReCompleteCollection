using Il2CppReloaded.Gameplay;
using PvZReCoreLib.Content.Plants;
using PvZReCoreLib.Util;
using UnityEngine;

namespace PvZCompleteCollection2.Plants;

// Ripped art a plant moves itself: a thing it throws (FlyingArt), a thing it stretches between two points (LinkArt). Both
// belong to the plant that made them (its controller holds them and drops them when it leaves the board); no projectile,
// no global list, no patch. Positions are world positions.
public static class PlantArt
{
    // Nothing made here lives longer than this, whatever happens to its owner.
    private const float MaxSeconds = 20f;

    // World units per board pixel at unit board scale (the constant CoreLib's ZombieClipEffect uses).
    private const float WorldPerBoardPixel = 2.82f;

    // The world size of one board pixel, near this plant.
    public static float BoardPixel(Plant plant)
    {
        var owner = plant?.mController?.gameObject;
        float scale = owner != null && owner.transform.parent != null ? owner.transform.parent.lossyScale.x : 1f;
        return WorldPerBoardPixel * scale;
    }

    // Where a zombie's body is drawn: 'height' 0 = feet, 0.5 = middle, 1 = head top.
    public static Vector3? ZombiePoint(Zombie zombie, float height = 0.5f)
    {
        var owner = zombie?.mController?.gameObject;
        if (owner == null)
        {
            return null;
        }

        return ZombieClipEffect.TryGetDrawnPoint(owner, height, out var point) ? point : owner.transform.position;
    }

    public static int Order(Board board, int row)
    {
        return (int)Board.MakeRenderOrder(RenderLayer.Particle, Math.Clamp(row, 0, 5), 1);
    }

    // A copy of 'prefab' with its drawn art centred on the returned object, at the plant's own art scale.
    internal static GameObject Create(GameObject prefab, Plant plant, int sortingOrder, float scale = 1f)
    {
        if (prefab == null || !PlantEffectSpawner.TryGetAnchor(plant, out _, out float unit))
        {
            return null;
        }

        var pivot = ZombieClipEffect.CreateCentred(prefab, unit * scale, sortingOrder);
        if (pivot != null)
        {
            UnityEngine.Object.Destroy(pivot, MaxSeconds);
        }

        return pivot;
    }
}

// A thrown thing: from a fixed start to a target that may move (a walking zombie), over 'ticks' game ticks, with an
// optional arc (world units at the top) and spin (degrees a tick).
public sealed class FlyingArt
{
    private GameObject holder;
    private Vector3 from;
    private Vector3 last;
    private Func<Vector3?> target;
    private Action<Vector3> arrived;
    private int ticks;
    private int age;
    private float arc;
    private float spin;
    private float pointing;

    public bool Done { get; private set; }

    public static FlyingArt Launch(GameObject prefab, Plant plant, Vector3 from, Func<Vector3?> target, int ticks,
        Action<Vector3> arrived, float arc = 0f, float spin = 0f, float scale = 1f, string clip = null,
        float pointing = float.NaN)
    {
        var end = target() ?? from;
        var flight = new FlyingArt
        {
            from = from,
            last = end,
            target = target,
            arrived = arrived,
            ticks = Math.Max(1, ticks),
            arc = arc,
            spin = spin,
            pointing = pointing,
            // Without the art (a missing bundle) the flight still happens.
            holder = PlantArt.Create(prefab, plant, PlantArt.Order(plant.mBoard, plant.mRow), scale),
        };

        if (flight.holder != null)
        {
            flight.holder.transform.position = from;
            if (clip != null)
            {
                UnityUtil.PlayAnimatorState(flight.holder.transform.GetChild(0).gameObject, clip);
            }
        }

        return flight;
    }

    // Once a game tick.
    public void Tick()
    {
        if (Done)
        {
            return;
        }

        age++;
        var end = target() ?? last;
        last = end;

        float t = Mathf.Clamp01((float)age / ticks);
        if (holder != null)
        {
            var position = Vector3.Lerp(from, end, t);
            position.y += arc * 4f * t * (1f - t);
            var moved = position - holder.transform.position;
            holder.transform.position = position;
            // "pointing" is the way the art faces as drawn (degrees): it is turned to the way it is going.
            if (!float.IsNaN(pointing) && moved.sqrMagnitude > 0f)
            {
                holder.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(moved.y, moved.x) * Mathf.Rad2Deg - pointing);
            }

            if (spin != 0f)
            {
                holder.transform.rotation = Quaternion.Euler(0f, 0f, spin * age);
            }
        }

        if (age >= ticks)
        {
            Discard();
            arrived?.Invoke(end);
        }
    }

    public void Discard()
    {
        Done = true;
        if (holder != null)
        {
            UnityEngine.Object.Destroy(holder);
            holder = null;
        }
    }
}

// The plant's throws in the air.
public sealed class FlyingArtList
{
    private readonly List<FlyingArt> flights = new();

    public int Count => flights.Count;

    public void Add(FlyingArt flight) => flights.Add(flight);

    public void Tick()
    {
        for (int i = flights.Count - 1; i >= 0; i--)
        {
            // A landing may add more flights (to the end) or clear the list.
            if (i >= flights.Count)
            {
                continue;
            }

            var flight = flights[i];
            flight.Tick();
            if (flight.Done)
            {
                flights.Remove(flight);
            }
        }
    }

    public void Clear()
    {
        foreach (var flight in flights)
        {
            flight.Discard();
        }

        flights.Clear();
    }
}

// Art stretched between two points (a tongue, an electric fence): rotated to run from one to the other, stretched along its
// own width; its height stays as drawn.
public sealed class LinkArt
{
    private GameObject holder;
    private float width;

    public static LinkArt Create(GameObject prefab, Plant plant, int sortingOrder)
    {
        var holder = PlantArt.Create(prefab, plant, sortingOrder);
        if (holder == null)
        {
            return null;
        }

        var renderers = holder.GetComponentsInChildren<Renderer>(true);
        float width = renderers.Length > 0 ? renderers[0].bounds.size.x : 0f;
        if (width <= 0f)
        {
            UnityEngine.Object.Destroy(holder);
            return null;
        }

        return new LinkArt { holder = holder, width = width };
    }

    public bool Alive => holder != null;

    public void Set(Vector3 from, Vector3 to)
    {
        if (holder == null)
        {
            return;
        }

        var delta = to - from;
        float distance = new Vector2(delta.x, delta.y).magnitude;
        holder.transform.position = (from + to) / 2f;
        holder.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        holder.transform.localScale = new Vector3(Mathf.Max(0.05f, distance / width), 1f, 1f);
    }

    public void Discard()
    {
        if (holder != null)
        {
            UnityEngine.Object.Destroy(holder);
            holder = null;
        }
    }
}
