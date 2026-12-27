using System;
using System.Linq;

namespace SeaPowerRadio;

/// <summary>
/// How R.A.T.S. mods find each other at run time without referencing each other's DLLs: values in the AppDomain, of
/// plain BCL types only, so any mod can read them whatever was loaded first and nothing breaks when one is missing.
/// R.A.T.S. Rigging has the other side for the report mods (its <c>Reports/RatsBus.cs</c>); the contract is written down in
/// <c>docs/rats-bus.md</c>.
/// - <c>rats.radio.version</c> (string): Radio Net runs and knows this contract. The report mods stand down for a Radio
/// assembly without this class (Radio 1.x, which still has the report features itself), so the class keeps its name.
/// - <c>rats.radio.say</c> (<c>Func&lt;object, string[], int[], bool&gt;</c>): other mods speak over the net, see
/// <see cref="RadioApi"/>.
/// - <c>rats.commandtools.features</c> (string): the report mods that run (whynot, contacts ...). Radio Net adapts its
/// handling of the game's own lines to them. The key has its name from Command Tools, the mod that had them all.
/// </summary>
internal static class RatsBus
{
    public const string RadioVersionKey = "rats.radio.version";
    public const string RadioSayKey = "rats.radio.say";
    public const string ToolsFeaturesKey = "rats.commandtools.features";

    public const string WhyNot = "whynot", Contacts = "contacts";

    public static void AnnounceRadio(string version)
    {
        AppDomain.CurrentDomain.SetData(RadioVersionKey, version);
        AppDomain.CurrentDomain.SetData(RadioSayKey, new Func<object, string[], int[], bool>(RadioApi.Say));
    }

    /// <summary>The report features that run, empty when there is none (read live: every mod has been loaded by the time a line comes in).</summary>
    public static string ToolsFeatures => AppDomain.CurrentDomain.GetData(ToolsFeaturesKey) as string ?? "";

    public static bool ToolsHas(string feature) =>
        ToolsFeatures.Split(',').Any(f => string.Equals(f.Trim(), feature, StringComparison.OrdinalIgnoreCase));
}
