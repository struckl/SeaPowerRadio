using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SeaPower;
using SeaPowerRadio.Radio;
using UnityEngine;

namespace SeaPowerRadio.Voices;

/// <summary>
/// Finds the installed voice packs and says which one speaks for a country. Discovery scans every folder the game
/// loads mods from - <c>StreamingAssets/&lt;folder&gt;</c> and the Steam Workshop items of the game - plus the base
/// mod's own folder, for a <c>voicepack.ini</c> at the top level or in <c>voices/</c>. A pack the player switched off in
/// the Mods menu stays silent; a folder the game's mod list does not have yet counts as on.
/// </summary>
internal static class VoicePacks
{
    public const string Auto = "Auto";
    public const string GameVoice = "Game voice";
    public const string NatoId = "nato-en";            // the base mod's own pack: its seed stays as in 1.1.0

    private static readonly List<VoicePack> All = new List<VoicePack>();
    private static readonly HashSet<string> Warned = new HashSet<string>();

    public static IReadOnlyList<VoicePack> Installed => All;

    /// <summary>The pack folders that are there but switched off in the Mods menu.</summary>
    public static IReadOnlyList<string> SwitchedOff => off;

    private static List<string> off = new List<string>();

    /// <summary>The stock key table (NATO pack's, else the first pack's): which keys the mod knows, for lines of units no pack speaks for.</summary>
    public static Catalog StockCatalog => (ById(NatoId) ?? All.FirstOrDefault())?.Catalog;

    public static VoicePack ById(string id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    public static VoicePack OfVoice(string voice)
    {
        if (voice == null) return null;
        int slash = voice.IndexOf('/');
        return ById(slash < 0 ? voice : voice.Substring(0, slash));
    }

    public static string PersonaOf(string voice) => voice.Substring(voice.IndexOf('/') + 1);

    /// <summary>Looks again when the player switched a pack on or off since; called before a mission's roster is built.</summary>
    public static void Refresh(Version baseVersion)
    {
        if (!FindOff().SequenceEqual(off))
            Discover(baseVersion);
    }

    public static void Discover(Version baseVersion)
    {
        All.Clear();
        off = FindOff();
        foreach (string folder in off)
            Rig.Log.Info($"Voice pack in {folder} is switched off in the Mods menu: it stays silent.");
        var folders = new List<string> { VoiceLibrary.ModDirectory };
        folders.AddRange(ModFolders().Where(f => !off.Contains(f)));

        var packDirs = new List<string>();
        foreach (string folder in folders)
        {
            foreach (string dir in new[] { folder, Path.Combine(folder, "voices") })
            {
                string full;
                try { full = Path.GetFullPath(dir); } catch (Exception) { continue; }
                AddIfHas(packDirs, full, "voicepack.ini");
            }
        }
        LoadPacks(GroupById(packDirs, baseVersion));
        Rig.Log.Info($"Voice packs installed: {(All.Count == 0 ? "none" : string.Join(", ", All.Select(p => $"{p.Id} {p.Version}")))}");
    }

    private static List<string> FindOff()
    {
        if (!Singleton<FileManager>.InstanceExists())
            return new List<string>();
        var unticked = new HashSet<string>(Singleton<FileManager>.Instance.Directories.Where(d => !d.IsChecked && d.DirectoryInfo != null)
            .Select(d => FullPath(d.DirectoryInfo.FullName)), StringComparer.OrdinalIgnoreCase);
        return ModFolders().Where(f => unticked.Contains(FullPath(f)) && HasPack(f)).ToList();
    }

    private static string FullPath(string folder) => Path.GetFullPath(folder).TrimEnd('\\', '/');

    private static bool HasPack(string folder) =>
        File.Exists(Path.Combine(folder, "voicepack.ini")) || File.Exists(Path.Combine(folder, "voices", "voicepack.ini"));

    private static void AddIfHas(List<string> dirs, string dir, string ini)
    {
        if (File.Exists(Path.Combine(dir, ini)) && !dirs.Contains(dir, StringComparer.OrdinalIgnoreCase))
            dirs.Add(dir);
    }

    /// <summary>The voicepack.ini of every folder. Folders with the same Id are parts of one pack, the newest first.</summary>
    private static Dictionary<string, VoicePack> GroupById(List<string> packDirs, Version baseVersion)
    {
        var read = new List<VoicePack>();
        foreach (string dir in packDirs)
        {
            try
            {
                VoicePack pack = VoicePack.ReadIni(dir, baseVersion);
                if (pack != null)
                    read.Add(pack);
            }
            catch (Exception ex)
            {
                Rig.Log.Warn($"Voice pack in {dir} could not be read: {ex.Message}");
            }
        }
        var found = new Dictionary<string, VoicePack>(StringComparer.OrdinalIgnoreCase);
        foreach (VoicePack pack in read.OrderByDescending(p => p.Version))   // a stable sort: the same version keeps the folder order
        {
            if (!found.TryGetValue(pack.Id, out VoicePack first))
            {
                found[pack.Id] = pack;
                continue;
            }
            first.AddPart(pack);
            Rig.Log.Info($"Voice pack '{pack.Id}' has another folder: {pack.Directory} {pack.Version}.");
        }
        return found;
    }

    /// <summary>Loads every pack's content. The base's own pack loads first: its stock map is the default for packs without a stockmap.txt.</summary>
    private static void LoadPacks(Dictionary<string, VoicePack> found)
    {
        Catalog baseCatalog = null;
        string baseDir = Path.GetFullPath(VoiceLibrary.VoicesDirectory);
        foreach (VoicePack pack in found.Values.OrderBy(p => p.Id == NatoId ? 0 : 1).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!pack.LoadContent(baseCatalog))
                    continue;
                // The default stock map: the base's own pack, or (Radio Net ships no voices) the NATO pack, which loads first.
                if (baseCatalog == null && (pack.Id == NatoId || string.Equals(Path.GetFullPath(pack.Directory), baseDir, StringComparison.OrdinalIgnoreCase)))
                    baseCatalog = pack.Catalog;
                All.Add(pack);
            }
            catch (Exception ex)
            {
                Rig.Log.Warn($"Voice pack '{pack.Id}' could not be loaded: {ex.Message}");
            }
        }
    }

    public static IEnumerable<string> ModFolders()
    {
        var roots = new List<string>();
        // Each root on its own: one that cannot be worked out must not drop the others.
        TryRoot(roots, () => Application.streamingAssetsPath);
        // <game>/Sea Power_Data -> steamapps/workshop/content/<app id>/<item id>
        TryRoot(roots, () => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "workshop", "content", "1286220")));
        TryRoot(roots, () =>
        {
            string parent = Directory.GetParent(VoiceLibrary.ModDirectory)?.FullName;
            return parent != null && parent.IndexOf("workshop", StringComparison.OrdinalIgnoreCase) >= 0 ? parent : null;   // the base itself sits in a Workshop item folder
        });
        foreach (string root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(root)) continue;
            string[] subs;
            try { subs = Directory.GetDirectories(root); } catch (Exception) { continue; }
            foreach (string sub in subs)
            {
                string name = Path.GetFileName(sub);
                if (name == "original" || name == "user" || name == "EntityScenes") continue;
                yield return sub;
            }
        }
    }

    private static void TryRoot(List<string> roots, Func<string> root)
    {
        try
        {
            string path = root();
            if (!string.IsNullOrEmpty(path))
                roots.Add(path);
        }
        catch (Exception ex)
        {
            Rig.Log.Warn($"Could not work out a mod folder root: {ex.Message}");
        }
    }

    /// <summary>
    /// The pack that speaks for a country under the player's setting, or null for the game's own voice.
    /// <c>Auto</c> = the pack that lists the country; an unknown value (a pack that was uninstalled) acts as Auto.
    /// </summary>
    public static VoicePack Resolve(string nation)
    {
        string choice = Settings.NationChoice(nation);
        if (string.Equals(choice, GameVoice, StringComparison.OrdinalIgnoreCase))
            return null;
        if (!string.Equals(choice, Auto, StringComparison.OrdinalIgnoreCase))
        {
            VoicePack chosen = ById(choice);
            if (chosen != null)
                return chosen;
            if (Warned.Add(nation + "|" + choice))
                Rig.Log.Warn($"{nation}: voice pack '{choice}' is not installed, using Auto.");
        }
        return AutoPack(nation);
    }

    public static VoicePack AutoPack(string nation) => All.FirstOrDefault(p => p.ListsNation(nation));
}
