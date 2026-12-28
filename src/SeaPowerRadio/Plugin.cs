using System.Runtime.CompilerServices;
using AnchorChain;

namespace SeaPowerRadio;

/// <summary>
/// Entry point, run by Keel (it calls TriggerEntryPoint of an [ACPlugin] class). The start itself is R.A.T.S. Rigging's:
/// the plugin names it as a dependency, so Keel starts it first and keeps this mod out when it is missing or too old.
/// </summary>
[ACPlugin(Guid, Name, Version)]
[ACDependency("dev.sewerlabs.seapowerrigging", "1.1.0", null)]
public class Plugin : IAnchorChainMod
{
    public const string Guid = "dev.sewerlabs.seapowerradio";
    public const string Version = "2.0.1";
    public const string Name = "R.A.T.S. Radio Net";

    public void TriggerEntryPoint() => Start();

    // Apart from the entry point, so this class has no Rigging type in it and loads on its own.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Start() => Rig.Start<RadioHost>(Settings.Bind, Hooks.Declare, Announce);

    // After the hooks went on and before the host starts: other mods can find the net from here on (RatsBus).
    private static void Announce()
    {
        RatsBus.AnnounceRadio(Version);
        Voices.VoicePacks.Discover(System.Version.Parse(Version));
        Roster.RosterService.Init();
        Radio.RadioPlayer.Connect();
        Rig.Log.Info($"Features: {Rig.Hooks.Summary()}");
        Ui.SplitNotice.Begin();
    }
}
