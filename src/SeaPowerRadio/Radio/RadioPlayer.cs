using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using SeaPower;
using SeaPowerRadio.Roster;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SeaPowerRadio.Radio;

/// <summary>
/// The radio net, on Keel Audio's speech net (<see cref="KeelNet"/>): every call is built here (clips, callsign, the radio
/// sound of <see cref="RadioFx"/>) and said there, one at a time, together with the game's lines and other mods' lines.
/// - A call on air is never cut off. Urgent calls (alerts) speak over it, louder (without Overlapping voices they are the next to speak); replies to the player's orders go before routine reports (<see cref="Transmission.NetPriority"/>).
/// - Calls go stale: replies after 6 s, routine reports after 8 s, the rest after 15 s - a late "copy" is worse than none.
/// - A newer report of the same unit and phrase replaces the waiting one; the same phrase from several units at once (a whole
///   flight acknowledging) is said at most twice.
/// - A short, varying quiet after each call, like a real net.
/// - Every call has a category (<see cref="CallCategory"/>) with its own volume, applied from the next call; the master volume
///   is Radio Net's slider on Keel's Options tab, on top of the game's voice slider, and applies at once.
/// </summary>
internal sealed class RadioPlayer
{
    private const int MaxQueue = 24;
    private const float SamePhraseWindow = 2.5f;
    private const float WarningLevel = 1.4f;  // about 3 dB over the replies: a warning speaks over the other calls
    private const float ReplyNoise = 0.6f;   // replies to the player sound cleaner than the rest of the net

    private readonly MonoBehaviour host;
    private readonly List<Transmission> live = new List<Transmission>();   // being built, waiting on the net or on air
    private Transmission lastCall;          // given to the net last; null when it was never said
    private RosterElement lastSpeaker;      // who said it: the callsign is only said on a change
    private int seed;

    public RadioPlayer(MonoBehaviour host) => this.host = host;

    /// <summary>True once Keel Audio carries the net (<see cref="Connect"/>); without it no call is said and the game keeps its voices.</summary>
    public static bool Online { get; private set; }

    /// <summary>Why the net is not up, in the words of the log, or null; the notice on the main menu tells the player.</summary>
    public static string OfflineReason { get; private set; }

    /// <summary>
    /// Links the mod to Keel Audio, once at the start. On a Keel without Keel Audio (an older one) the link class cannot load:
    /// that is caught here, logged once, and the mod stays silent while its other features run.
    /// </summary>
    public static void Connect()
    {
        string missing;
        try
        {
            missing = Link();
        }
        catch (Exception ex) when (ex is FileNotFoundException || ex is TypeLoadException || ex is MissingMemberException || ex is TypeInitializationException)
        {
            missing = "this Keel has no Keel Audio (update Keel)";
        }
        Online = missing == null;
        OfflineReason = missing;
        if (Online)
            Rig.Log.Info("Radio Net speaks through Keel Audio.");
        else
            Rig.Log.Error($"Radio Net needs Keel with Keel Audio: {missing}. No call is said; the game keeps its own voice lines.");
    }

    // The calls into KeelNet sit in their own methods: a method is compiled at its first call, so on a Keel without Keel Audio
    // only these fail, and only Link is ever called there.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string Link() => KeelNet.TooOld() ?? KeelNet.Start();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void NetTick() => KeelNet.Tick(OnAir, Done);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool NetBusy() => KeelNet.Busy();

    /// <summary>The mod runs the voices, so it also keeps the game's own lines from cutting each other off (Patches/GameLinePatches).</summary>
    public static bool KeepsLinesWhole => Online && Settings.ReplaceStockVoices.Value;

    /// <summary>A call is on air and voices do not overlap: the game's own lines wait.</summary>
    public static bool HoldsGameLines => Online && !Settings.OverlapVoices.Value && NetBusy();

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void NetClear() => KeelNet.Clear();

    /// <summary>Queues a call; false when it is not said (no net, a duplicate, or the queue is full of more urgent ones).</summary>
    public bool Submit(Transmission t)
    {
        if (t == null || t.Voice == null || !Online)
            return false;
        float now = Time.unscaledTime;
        if (live.Count(q => q.Phrase == t.Phrase && now - q.SubmittedAt < SamePhraseWindow) >= 2)
        {
            Rig.Log.Debug($"[radio] drop duplicate {t.Text}");
            AlertLink.Release(t);
            return false;
        }
        live.Add(t);
        AlertLink.Hold(t);
        if (live.Count > MaxQueue && Waiting().OrderByDescending(q => q.NetPriority).ThenBy(q => q.SubmittedAt).First() is Transmission least)
        {
            Drop(least);
            if (least == t)
                return false;
        }
        if (Settings.LogRadio.Value)
            Rig.Log.Info($"[radio] queued p{t.NetPriority} {t.Voice}: {t.Text}");
        // It takes the place of the last call while that one waits: the callsign would go with it.
        if (lastCall == null || t.RepeatKey == null || t.RepeatKey != lastCall.RepeatKey || !Waiting().Contains(lastCall))
            Abbreviate(t);
        lastCall = t;
        lastSpeaker = t.Speaker;
        host.StartCoroutine(Prepare(t));
        return true;
    }

    // The calls that can still be taken back without cutting one off.
    private IEnumerable<Transmission> Waiting() => live.Where(q => !KeelNet.Speaking(q));

    // The call is over. One that was never said is no "same unit again" for the next: that one gives its callsign.
    private void Finish(Transmission t, bool said)
    {
        live.Remove(t);
        AlertLink.Release(t);
        if (said || t != lastCall)
            return;
        lastCall = null;
        lastSpeaker = null;
    }

    public void Clear()
    {
        if (Online)
            NetClear();
        lastCall = null;
        lastSpeaker = null;
        foreach (Transmission t in live)
            AlertLink.Release(t);
        live.Clear();
    }

    public void Tick()
    {
        if (Online)
            NetTick();
    }

    private static void OnAir(Transmission t)
    {
        AlertLink.StartSpeaking(t);
        if (Settings.LogRadio.Value)
            Rig.Log.Info($"[radio] >> {t.Voice}: {t.Text}");
    }

    private void Done(Transmission t, string how)
    {
        Finish(t, said: how == "Spoken" || how == "Cut");
        if (how != "Spoken" && Settings.LogRadio.Value)
            Rig.Log.Info($"[radio] {how.ToLowerInvariant()}: {t.Text}");
    }

    // A call still being built leaves the list (Prepare then stops); one on the net is taken back there.
    private void Drop(Transmission t)
    {
        Finish(t, said: false);
        KeelNet.Cancel(t);
    }

    // Seconds a call may wait before it is no longer worth saying; alerts never go stale.
    private const float ReplyStale = 6f, RoutineStale = 8f, OtherStale = 15f;

    private static float StaleAfter(Transmission t) =>
        t.Urgent ? 0f : t.Role == CallRole.Reply ? ReplyStale : t.Priority >= ClipRules.RoutineMinPriority ? RoutineStale : OtherStale;

    // Random quiet after a call before the net takes the next line, like a real net.
    private const float SilenceGapMin = 0.35f, SilenceGapMax = 0.9f;

    private IEnumerator Prepare(Transmission t)
    {
        var clips = new AudioClip[t.Clips.Count];
        var holds = new List<System.IDisposable>();
        yield return ClipLibrary.LoadAll(t.Voice, t.Clips, clips, holds);
        try
        {
            Built(t, clips);
        }
        catch (Exception ex)
        {
            Finish(t, said: false);   // else its messages stay pinned for good
            Rig.Log.Warn($"[radio] {t.Text} is not said: {ex.Message}");
        }
        finally
        {
            foreach (System.IDisposable h in holds)
                h.Dispose();
        }
    }

    // The loaded parts become one call with the radio sound and go on the net.
    private void Built(Transmission t, AudioClip[] clips)
    {
        if (!live.Contains(t))
            return;                       // dropped or cleared meanwhile

        var parts = new List<AudioClip>();
        var pauses = new List<float>();    // most silence where each part joins the one before
        string previous = null;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null && t.Clips[i] != null)
                continue;
            parts.Add(clips[i]);
            pauses.Add(previous != null && t.Clips[i] != null ? TransmissionBuilder.MaxPause(t.Voice, previous, t.Clips[i]) : float.MaxValue);
            previous = t.Clips[i];
        }
        if (!parts.Any(c => c != null))
        {
            Finish(t, said: false);   // nothing to say after all: its messages fade normally instead of staying pinned
            return;
        }

        // The mix hierarchy: alerts loudest, then replies to the player, clean and in front, reports behind them. On top: the
        // volume of the call's category (options page); above 1 it is baked into the clip, a source cannot go louder than 1.
        float gain = CallCategories.Volume(CallCategories.Of(t.Phrase, t.Role));
        float boost = Mathf.Max(1f, gain);
        float role = t.Urgent ? WarningLevel : t.Role == CallRole.Report ? Settings.ReportVolume.Value : 1f;
        float level = role * boost;
        float noise = Settings.RadioNoise.Value * (t.Role == CallRole.Reply ? ReplyNoise : 1f);
        AudioClip clip = RadioFx.Build(parts, pauses, t.Profile, unchecked(++seed * 7919), noise, level);
        float stale = StaleAfter(t);
        if (stale > 0f)
            stale = Mathf.Max(0.1f, stale - (Time.unscaledTime - t.SubmittedAt));
        if (!KeelNet.Say(t, clip, Mathf.Clamp01(gain / boost), stale, Random.Range(SilenceGapMin, SilenceGapMax)))
        {
            Finish(t, said: false);
            UnityEngine.Object.Destroy(clip);
        }
    }

    /// <summary>
    /// The callsign only when someone else is talking than before: the same unit again just goes on ("fox three"),
    /// a wingman of the same flight gives its number only ("two, fox three") - like a real net once everyone
    /// knows who is up. The message bottom right still names the unit. "Before" is the call given to the net before
    /// this one: the net may still put a more urgent call between them.
    /// </summary>
    private void Abbreviate(Transmission t)
    {
        if (Settings.CallsignEveryCall.Value || lastSpeaker == null || t.Speaker == null || t.CallsignClips == 0)
            return;
        ObjectBase unit = t.Speaker.Unit, last = lastSpeaker.Unit;
        bool sameUnit = t.Speaker == lastSpeaker || (unit != null && unit == last);
        if (sameUnit)
        {
            t.Clips.RemoveRange(0, t.CallsignClips);
            t.CallsignClips = 0;
            t.Text = "(same unit)" + t.Text.Substring(t.CallsignTextLength);
            return;
        }
        if (FlightmateClip(t.Voice, unit, last, out int position) is string positionClip)
        {
            t.Clips.RemoveRange(0, t.CallsignClips);
            t.Clips.Insert(0, positionClip);
            t.CallsignClips = 1;
            t.Text = $"({position})" + t.Text.Substring(t.CallsignTextLength);
        }
    }

    /// <summary>The number clip ("two") of a wingman of the flight that spoke last; null when it is none.</summary>
    private static string FlightmateClip(string voice, ObjectBase unit, ObjectBase last, out int position)
    {
        position = 0;
        if (unit == null || last == null
            || !Names.TryParseAircraft(unit.Name.Value, out string word, out int number, out position)
            || !Names.TryParseAircraft(last.Name.Value, out string lastWord, out int lastNumber, out _)
            || position <= 0 || number != lastNumber || !string.Equals(word, lastWord, StringComparison.OrdinalIgnoreCase))
            return null;
        string clip = TransmissionBuilder.CallsignNumberClip(position);
        return clip != null && ClipLibrary.Exists(voice, clip) ? clip : null;
    }
}
