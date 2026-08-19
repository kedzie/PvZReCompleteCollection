using Il2CppReloaded.Gameplay;

namespace PvZCompleteCollection2.Plants;

// The game's own butter immobiliser, used as a "stun" by several plants (Stunion, Stallia, Tumbleweed, Chili Bean, Apple Mortar, Blockoli):
// the zombie neither walks nor chews while Zombie.mButteredCounter runs, and may still be damaged. ApplyButter() is the native entry point
// (it skips what butter never works on, so machines and the like are unaffected); it sets 4 s, which is then set to the requested time. A
// stun already running for longer is never shortened.
public static class ZombieStun
{
    // Stuns the zombie for 'ticks' game ticks (~100 a second). Returns false when the game's butter does not work on it.
    public static bool Apply(Zombie zombie, int ticks)
    {
        if (zombie == null || zombie.IsDeadOrDying())
        {
            return false;
        }

        int previous = zombie.mButteredCounter;
        zombie.ApplyButter();
        if (zombie.mButteredCounter <= 0)
        {
            return false;
        }

        zombie.mButteredCounter = Math.Max(previous, ticks);
        return true;
    }
}
