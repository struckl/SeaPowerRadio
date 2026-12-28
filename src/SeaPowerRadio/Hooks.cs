namespace SeaPowerRadio;

/// <summary>
/// Every game method the mod hooks, by feature (Rig.Hooks, R.A.T.S. Rigging), all applied at load. The mission hooks
/// and the aircraft launch are required: the roster is built from them and every call is spoken from the roster, so without
/// them the game's own voices play anyway and the mod stays off. Every other feature is optional: a missing target switches
/// only that feature off. The report features (why-not, contacts, fuel, SAR, RTB, roles) are mods of their own.
/// The game's voice lines are taken over through Keel Audio (Radio/KeelNet); the one hook on them here is for the lines the
/// game still says itself: a new one must not cut off the one on air (Patches/GameLinePatches).
/// </summary>
internal static class Hooks
{
    public static void Declare()
    {
        Patches.SpeedOrderPatches.Declare();
        Rig.Mission.Declare();
        Patches.AircraftLaunchPatches.Declare();
        Patches.AlertPatches.Declare();
        Patches.OptionsPatches.Declare();
        Patches.GameLinePatches.Declare();
    }
}
