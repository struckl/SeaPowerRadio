using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;

namespace SeaPowerRadio;

/// <summary>
/// BepInEx config at <c>BepInEx/config/dev.sewerlabs.seapowerradio.cfg</c> (opened by Rig.Settings, R.A.T.S. Rigging, which
/// binds "1. General" Enable mod and Verbose log). Sections are numbered so they sort in the order a player would look for them.
/// Sections 3 to 7 (contacts, why-not, order queue, air ops, formation manager) and "Clickable units and tracks" went to
/// the report mods with those features; their numbers stay free so the other sections keep their saved values.
/// </summary>
internal static class Settings
{
    public static ConfigEntry<bool> ReplaceStockVoices;
    public static ConfigEntry<float> RadioNoise;
    public static ConfigEntry<float> ReportVolume;
    public static ConfigEntry<bool> LinkAlerts;
    public static ConfigEntry<bool> CallsignEveryCall;
    public static ConfigEntry<bool> FemaleVoices;
    public static ConfigEntry<bool> RandomVoices;
    public static ConfigEntry<bool> OverlapVoices;
    public static ConfigEntry<int> MaxOverlap;
    public static ConfigEntry<int> ConfigMigration;
    public static ConfigEntry<bool> OfferReports;

    // Per-category volume of the calls (multiplier on top of Radio Net's slider on Keel's Options tab), see Radio/CallCategory.
    public static ConfigEntry<float> VolumeContacts;
    public static ConfigEntry<float> VolumeCombat;
    public static ConfigEntry<float> VolumeWarnings;
    public static ConfigEntry<float> VolumeOrders;
    public static ConfigEntry<float> VolumeOther;

    public static ConfigEntry<bool> LogRoster;
    public static ConfigEntry<bool> LogStockVoice;
    public static ConfigEntry<bool> LogRadio;

    public const string VoicePackSection = "10. Voice packs";
    private static readonly Dictionary<string, ConfigEntry<string>> NationEntries =
        new Dictionary<string, ConfigEntry<string>>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The voice pack setting of one country (<see cref="Voices.VoicePacks.Auto"/>, <see cref="Voices.VoicePacks.GameVoice"/>
    /// or a pack id), bound on first use: the list of countries comes from the game, which is not loaded yet when the
    /// config is read.
    /// </summary>
    public static ConfigEntry<string> NationEntry(string nation)
    {
        if (NationEntries.TryGetValue(nation, out ConfigEntry<string> entry))
            return entry;
        entry = Rig.Settings.File.Bind(VoicePackSection, nation, Voices.VoicePacks.Auto,
            $"Voice pack for the units of {nation}: Auto (the pack that lists the country, else the game's own voice), " +
            "Game voice (the mod stays silent and the game's own voice lines play) or the Id of an installed voice pack. " +
            "Takes effect at the next mission start. Also on the Audio page of the Options.");
        NationEntries[nation] = entry;
        return entry;
    }

    public static string NationChoice(string nation)
    {
        if (string.IsNullOrEmpty(nation) || Rig.Settings.File == null)
            return Voices.VoicePacks.Auto;
        string value = NationEntry(nation).Value;
        return string.IsNullOrWhiteSpace(value) ? Voices.VoicePacks.Auto : value.Trim();
    }

    /// <summary>Binds the countries the mod knows without the game (nations.txt) and those an earlier run left in the file, so saving never drops them.</summary>
    public static void BindNations()
    {
        foreach (string nation in Voices.Nations.Listed())
            NationEntry(nation);
        // The countries an earlier run saved (BepInEx rewrites the file from its bound entries only).
        foreach (string nation in SavedNations())
            NationEntry(nation);
    }

    private static IEnumerable<string> SavedNations()
    {
        var found = new List<string>();
        try
        {
            bool inSection = false;
            foreach (string raw in File.ReadAllLines(Rig.Settings.File.ConfigFilePath))
            {
                string line = raw.Trim();
                if (line.StartsWith("["))
                    inSection = line == "[" + VoicePackSection + "]";
                else if (inSection && line.Length > 0 && !line.StartsWith("#") && line.IndexOf('=') > 0)
                    found.Add(line.Substring(0, line.IndexOf('=')).Trim());
            }
        }
        catch (Exception ex)
        {
            Rig.Log.Warn($"Could not read the saved voice pack settings: {ex.Message}");
        }
        return found;
    }

    /// <summary>The mod's own entries, after Rig.Settings has opened the file and bound "1. General".</summary>
    public static void Bind(ConfigFile file)
    {
        ConfigMigration = file.Bind("1. General", "Config migration", 0,
            "Bookkeeping, leave as it is: the number of one-time settings migrations that have run (1 = Female voices " +
            "was reset to off once, 1.4.0; 2 = the radio volume moved to Keel's Options tab). A setting you change afterwards is kept.");
        // Step 1 done and step 2 not yet: the file was last written by Radio 1.x, whose reports are mods of their own now.
        OfferReports = file.Bind("1. General", "Offer the report mods", ConfigMigration.Value == 1,
            "Bookkeeping, leave as it is: true until a player who had R.A.T.S. Radio 1.x has answered the notice about the report mods.");
        BindRadio(file);
        BindCallVolumes(file);
        BindDiagnostics(file);
        BindNations();
        RigSettings.Migrate(ConfigMigration, (1, ResetFemaleVoices));
    }

    private static void BindRadio(ConfigFile file)
    {
        ReplaceStockVoices = file.Bind("2. Radio", "Replace stock voices", true,
            "Mute the game's voice lines and have every unit say them in its own voice and callsign.");
        ReportVolume = file.Bind("2. Radio", "Reports volume", 0.5f,
            new ConfigDescription("Level of the background traffic (contacts, launches, status) relative to replies to your " +
                                  "orders and alerts, which always play at full level. 0.5 = about 6 dB quieter.",
                                  new AcceptableValueRange<float>(0f, 1f)));
        LinkAlerts = file.Bind("2. Radio", "Keep messages until spoken", true,
            "The message bottom right that belongs to a radio call stays visible until the call has been spoken, " +
            "and is highlighted while it is being spoken.");
        CallsignEveryCall = file.Bind("2. Radio", "Callsign on every call", false,
            "Say the unit's name at the start of every call. Off: only when a different unit talks than the one " +
            "before - the same unit again just goes on, a wingman of the same flight only gives its number.");
        RadioNoise = file.Bind("2. Radio", "Radio noise", 1.0f,
            new ConfigDescription("Static: how much hiss and crackle sits under the voices, and how loud the mic click and squelch are. 1 = the default " +
                                  "amount, 0 = clean voice without click or squelch. Also on the Audio page of the game's Options (0-150 %). Applies from the next call.",
                                  new AcceptableValueRange<float>(0f, 3f)));
        FemaleVoices = file.Bind("2. Radio", "Female voices", false,
            "On: women's voices are picked for units too. Off (the default since 1.4.0): only male voices. Takes effect at the " +
            "next mission start; switching it off during a mission moves the speakers that have a female voice to a male one " +
            "at once. A unit whose name exists only in a female voice keeps it.");
        RandomVoices = file.Bind("2. Radio", "Random voices each mission", true,
            "On: every fresh start of a mission shuffles the voices anew (ships and aircraft sound different each time you " +
            "play it); loading a save of that mission keeps the voices it had at its latest start. Callsigns stay as they are. " +
            "Linear campaigns keep their remembered voices and dynamic campaigns are not shuffled. Off: the voices of a mission " +
            "are always the same. Takes effect at the next mission start.");
        OverlapVoices = file.Bind("2. Radio", "Overlapping voices", true,
            "Several stations can talk over each other, like a busy net: a new call starts 0.6 to 1.4 seconds after the last one " +
            "began, panned a little left and right (never the same unit twice at once). Off: one call at a time, the rest wait.");
        MaxOverlap = file.Bind("2. Radio", "Voices at once", 3,
            new ConfigDescription("Most calls playing at the same time when Overlapping voices is on.", new AcceptableValueRange<int>(2, 4)));
    }

    private static void BindCallVolumes(ConfigFile file)
    {
        VolumeContacts = file.Bind("8. Call volumes", "Contacts and tracks", 1.0f,
            new ConfigDescription("Volume of new / lost / identified contact and track calls (multiplier, 1 = default).",
                                  new AcceptableValueRange<float>(0f, 2f)));
        VolumeCombat = file.Bind("8. Call volumes", "Weapons and combat", 1.0f,
            new ConfigDescription("Volume of weapon launch, splash, hit, kill and jamming calls.", new AcceptableValueRange<float>(0f, 2f)));
        VolumeWarnings = file.Bind("8. Call volumes", "Warnings and damage", 1.0f,
            new ConfigDescription("Volume of urgent calls: missile or torpedo inbound, we are hit, flooding, bingo, emergencies.",
                                  new AcceptableValueRange<float>(0f, 2f)));
        VolumeOrders = file.Bind("8. Call volumes", "Replies to orders", 1.0f,
            new ConfigDescription("Volume of acknowledgements, status replies and the spoken reasons an order is refused.",
                                  new AcceptableValueRange<float>(0f, 2f)));
        VolumeOther = file.Bind("8. Call volumes", "Air ops and other", 1.0f,
            new ConfigDescription("Volume of launch / recovery, fuel, search and rescue, mission and everything else.",
                                  new AcceptableValueRange<float>(0f, 2f)));
    }

    private static void BindDiagnostics(ConfigFile file)
    {
        LogRoster = file.Bind("9. Diagnostics", "Log roster", true,
            "On mission start, log every player element with its callsign and voice.");
        LogStockVoice = file.Bind("9. Diagnostics", "Log stock voice events", true,
            "Log every voice line the game asks for (key, speaker, number).");
        LogRadio = file.Bind("9. Diagnostics", "Log radio calls", true,
            "Log every call the mod queues and speaks.");
    }

    // 1.4.0: Female voices now defaults to off; a config saved by an older version that still says true is switched to false
    // once. The step counter keeps a player who turns it back on afterwards.
    /// <summary>
    /// Radio 1.x kept the radio volume in this file, now it is Radio Net's slider in Keel: a player's own value goes there once.
    /// Above 1 there is no more room. A slider that was already moved stays as it is.
    /// </summary>
    public static void MoveOldVolume(ConfigEntry<float> slider) => RigSettings.Migrate(ConfigMigration, (2, () =>
    {
        ConfigFile file = ConfigMigration.ConfigFile;
        ConfigEntry<float> old = file.Bind("2. Radio", "Volume", 1f, "Moved to Keel's Options tab.");
        float volume = UnityEngine.Mathf.Clamp01(old.Value);
        file.Remove(old.Definition);
        if (slider == null || volume == 1f || slider.Value != 1f)
            return;
        slider.Value = volume;
        Rig.Log.Info($"Config: the radio volume ({volume * 100f:0} %) moved to Radio Net's slider on Keel's Options tab.");
    }));

    private static void ResetFemaleVoices()
    {
        if (!FemaleVoices.Value)
            return;
        FemaleVoices.Value = false;
        Rig.Log.Info("Config: 'Female voices' was on (the old default); switched to off once, as in 1.4.0.");
    }
}
