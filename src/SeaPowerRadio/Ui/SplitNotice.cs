using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Rats.Rigging.Notice;
using SeaPowerRadio.Radio;
using SeaPowerRadio.Voices;
using UnityEngine;

namespace SeaPowerRadio.Ui;

/// <summary>
/// R.A.T.S. Radio became Radio Net and came apart: its voices are Workshop items of their own (male, female), and its extras (contact calls, fuel
/// warnings, the order queue window ...) are small mods of their own. Steam subscribes nobody to them, so the mod says it itself,
/// in a game message box on the settled main menu:
/// - Keel too old for Keel Audio: says that no call is spoken and how to update.
/// - No voice pack: a player who comes from Radio 1.x reads what happened and gets the voices, and the extras if wanted, with
///   one click; a new player is only offered the voices. The box comes again at each start until there is a pack.
/// - Packs there, but all switched off (the game lists a new subscription as off): offers to switch them on.
/// - Voices there, but the player had Radio 1.x: the extras are offered once.
/// The Workshop items come from the build (RadioVoicesItem, RadioReportItems in the .csproj). As long as the extras have none, the
/// box says that they come soon, and the offer waits for the build that names them.
/// </summary>
internal sealed class SplitNotice : MonoBehaviour
{
    private const string PacksText =
        "• R.A.T.S. Radio - English Male Pack: 30 voices, about 300 MB\n" +
        "• R.A.T.S. Radio - English Female Pack: 13 voices, about 135 MB\n" +
        "• Take one or both; without a pack you hear the game's own voices";

    private const string MovedText =
        "R.A.T.S. Radio is now R.A.T.S. Radio Net. Its voices are Workshop items of their own now.\n\n" +
        PacksText + "\n";

    private const string Extras = "Contact calls, fuel warnings, search and rescue, why-not answers, the order queue window and more";

    private const string ExtrasSoonText =
        "• " + Extras + " are not in this version. They come back soon as small mods of their own, so you can pick the ones you want\n";

    private const string ExtrasOutText =
        "• " + Extras + " are small mods of their own now, so you can keep only the ones you want\n";

    private const string SettingsText = "• Your settings stay as they are";

    private const string NoVoicesText =
        "R.A.T.S. Radio Net has no voices yet.\n\n" +
        PacksText;

    private const string OfferExtrasText =
        "The extras of the old R.A.T.S. Radio are out as small mods of their own.\n\n" +
        "• " + Extras + "\n" +
        "• Radio Net speaks their calls\n" +
        "• \"Get the extras\" adds all eight; you can switch single ones off in the Mods menu";

    private readonly MenuBox box = new MenuBox(Plugin.Name, Rig.Log);
    private List<WorkshopItem> voices;      // the male pack first
    private List<WorkshopItem> extras;

    /// <summary>Called from the mod's start, after the packs were looked for and Keel Audio was asked. Never throws.</summary>
    public static void Begin()
    {
        try
        {
            var host = new GameObject("SeaPowerRadio.SplitNotice");
            DontDestroyOnLoad(host);
            host.AddComponent<SplitNotice>();
        }
        catch (Exception e)
        {
            Rig.Log.Warn($"No notice: {e.Message}");
        }
    }

    private void Awake()
    {
        voices = Items("Radio.VoicesItem");
        extras = Items("Radio.ReportItems");
    }

    // "<id>=<name>+<id>=<name>" in the build's metadata; an item without an id yet is left out.
    private static List<WorkshopItem> Items(string key)
    {
        string text = typeof(SplitNotice).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value ?? "";
        var items = new List<WorkshopItem>();
        foreach (string part in text.Split('+'))
        {
            string[] pair = part.Split('=');
            if (pair.Length == 2 && ulong.TryParse(pair[0], out ulong id) && id != 0)
                items.Add(new WorkshopItem(id, pair[1]));
        }
        return items;
    }

    private IEnumerator Start()
    {
        // The settled main menu: after the load screen and its questions, and after another R.A.T.S. mod's notice.
        float stable = 0f;
        while (stable < 2f)
        {
            stable = box.CanOpen ? stable + Time.unscaledDeltaTime : 0f;
            yield return null;
        }
        try
        {
            ShowWhatApplies();
        }
        catch (Exception e)
        {
            Rig.Log.Warn($"The notice could not be shown: {e.Message}");
        }
    }

    private void ShowWhatApplies()
    {
        bool hadRadio = Settings.OfferReports.Value;
        if (RadioPlayer.OfflineReason != null)
            ShowKeelTooOld();
        else if (VoicePacks.Installed.Count == 0 && voices.Any(SwitchedOff))
            ShowSwitchedOff();
        else if (VoicePacks.Installed.Count == 0 && voices.Count > 0)
            ShowVoices(hadRadio);
        else if (hadRadio && extras.Any(NotOn))
            ShowExtras();
        else
        {
            Rig.Log.Info(voices.Count == 0 ? "No Workshop items are named for this build: no notice." : "Voices are installed: no notice.");
            Destroy(gameObject);
        }
    }

    private static bool NotOn(WorkshopItem item) => item.State() != WorkshopItem.StateOn;

    // On disk, so Steam has it, and a folder of its number is among the packs found switched off.
    private static bool SwitchedOff(WorkshopItem item) => VoicePacks.SwitchedOff.Any(f => Path.GetFileName(f) == item.Id.ToString());

    private void ShowKeelTooOld()
    {
        box.Show("R.A.T.S. Radio Net cannot speak: it needs a newer Keel.\n\n" +
                 $"• What is missing: {RadioPlayer.OfflineReason}\n" +
                 "• Steam updates Keel by itself: close the game, restart Steam, wait for the download\n" +
                 "• Until then you hear the game's own voices",
            new MenuBox.Button("Open Keel's Workshop page", new WorkshopItem(3835527459, "Keel").OpenPage), new MenuBox.Button("Close"));
        Rig.Log.Info("Notice shown: Keel is too old.");
    }

    private void ShowSwitchedOff()
    {
        List<WorkshopItem> packs = voices.Where(SwitchedOff).ToList();
        box.Show("Your voice packs are switched off in the Mods menu, so you hear the game's own voices.\n\n" +
                 string.Join("\n", packs.Select(p => "• " + p.Name)),
            new MenuBox.Button(packs.Count > 1 ? "Switch both on" : "Switch it on", () => Get(packs)),
            new MenuBox.Button("Not now"),
            packs.Count > 1 ? new MenuBox.Button("Male voices only", () => Get(packs.Take(1))) : null);
        Rig.Log.Info("Notice shown: the voice packs are switched off.");
    }

    private void ShowVoices(bool hadRadio)
    {
        var later = new MenuBox.Button("Not now", () => Rig.Log.Info("Not now: no voices this time, the notice comes again at the next start."));
        if (hadRadio && extras.Count > 0)
            box.Show(MovedText + ExtrasOutText + SettingsText,
                new MenuBox.Button("Get voices and extras", () => Get(voices.Concat(extras))),
                later,
                new MenuBox.Button("Voices only", () => Get(voices)));
        else
            box.Show(hadRadio ? MovedText + ExtrasSoonText + SettingsText : NoVoicesText,
                new MenuBox.Button(voices.Count > 1 ? "Get both packs" : "Get the voices", () => Get(voices)),
                later,
                voices.Count > 1 ? new MenuBox.Button("Male voices only", () => Get(voices.Take(1))) : null);
        Rig.Log.Info($"Notice shown: no voice pack{(hadRadio ? ", the player had Radio 1.x" : "")}.");
    }

    private void ShowExtras()
    {
        box.Show(OfferExtrasText,
            new MenuBox.Button("Get the extras", () => Get(extras)),
            new MenuBox.Button("No thanks", () => Settings.OfferReports.Value = false));
        Rig.Log.Info("Notice shown: the extras are mods of their own.");
    }

    private void Get(IEnumerable<WorkshopItem> wanted)
    {
        List<WorkshopItem> items = wanted.ToList();
        Rig.Log.Info($"Getting from the Workshop: {string.Join(", ", items.Select(i => i.Name))}.");
        bool withExtras = items.Any(extras.Contains);
        StartCoroutine(WorkshopItem.Get(items, box, Rig.Log, first: false, result => Done(result, withExtras)));
    }

    private void Done(WorkshopItem.Result result, bool withExtras)
    {
        // A pack is data: found again now, it speaks from the next mission on. The report mods are code and start with the game.
        VoicePacks.Discover(Version.Parse(Plugin.Version));
        if (result.Cancelled)
            return;
        if (result.Failed != null)
        {
            ShowFailure(result);
            return;
        }
        // Not out yet: the offer stays open for the update that names them.
        if (extras.Count > 0)
            Settings.OfferReports.Value = false;
        box.Show((VoicePacks.Installed.Count > 0 ? "The voices are ready.\n\n• They speak from the next mission on, no restart needed" : "Everything is switched on.\n") +
                 (withExtras ? "\n• The extras start with the next game start" : ""),
            new MenuBox.Button("OK"));
        Rig.Log.Info("Everything is there; notice done.");
    }

    private void ShowFailure(WorkshopItem.Result result)
    {
        Rig.Log.Warn($"{result.Failed.Name} was not {(result.Downloaded ? "switched on" : "downloaded")}: {result.Failure}.");
        box.Show((result.Downloaded
                ? $"{result.Failed.Name} is downloaded but could not be switched on ({result.Failure}).\n\n• Switch it on in the Mods menu\n"
                : $"Steam did not finish downloading {result.Failed.Name} ({result.Failure}).\n\n• Subscribe to it on its Workshop page and switch it on in the Mods menu\n") +
            "• This message comes again at the next start",
            new MenuBox.Button("Open the Workshop page", result.Failed.OpenPage), new MenuBox.Button("Close"));
    }
}
