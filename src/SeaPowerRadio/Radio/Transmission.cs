using System;
using System.Collections.Generic;
using SeaPower;
using SeapowerUI.ViewModels;
using SeaPowerRadio.Roster;
using SeaPowerRadio.Voices;
using UnityEngine;

namespace SeaPowerRadio.Radio;

/// <summary>One radio call: who speaks, which clips in which order, how urgent.</summary>
internal sealed class Transmission
{
    public RosterElement Speaker;
    public string Voice;
    public readonly List<string> Clips = new List<string>();   // clip keys; null = short pause between phrases
    public int CallsignClips;                                  // how many of the first clips are the callsign
    public string Phrase;                                      // main phrase key (for queue rules / logs)
    public int Priority;                                       // 1 = most urgent ... 7 = acknowledgement
    public string Profile;                                     // radio flavour, see RadioFx
    public float SubmittedAt;
    public string Text;                                        // human-readable, for the log
    public int CallsignTextLength;                             // the start of Text that names the callsign
    public readonly List<Alert> Alerts = new List<Alert>();     // the bottom-right messages this call speaks

    public CallRole Role = CallRole.Report;                     // from the main phrase, see Catalog

    public bool Urgent => Role == CallRole.Alert;

    /// <summary>
    /// Its place on Keel Audio's speech net (1 most urgent ... 7): alerts first, then units answering the player - an order
    /// should be acknowledged right away, like the stock system's command channel - then reports by their own priority.
    /// </summary>
    public int NetPriority => Role == CallRole.Alert ? Math.Min(Math.Max(Priority, 1), 2)
        : Role == CallRole.Reply ? 3
        : Math.Min(Math.Max(Priority + 1, 4), 7);

    /// <summary>
    /// A newer report of the same unit and phrase takes the place of one still waiting: the latest bearing or fuel state, not
    /// every one. Replies and alerts each stay (two orders, two answers).
    /// </summary>
    public string RepeatKey => Role == CallRole.Report && Phrase != null ? $"{Speaker?.Callsign}:{Phrase}" : null;
}

/// <summary>
/// Turns "Viper 2-1 says EngageTrack 7034" into the clip sequence the voice library holds. Mirrors the assembly
/// rules of tools/voicegen/reel.py: callsign word + flight-position, phrase part a, number pieces, phrase part b.
/// Every clip carries its half of the pause it was cut in, so they are joined back to back - with the pauses at
/// a number closed up (<see cref="MaxPause"/>).
/// </summary>
internal static class TransmissionBuilder
{
    /// <summary>
    /// Most silence allowed where <paramref name="next"/> follows <paramref name="previous"/>. The takes speak a pause
    /// at every cut, also where nobody pauses ("bearing, | two seven three"); left as cut, the numbers sounded read
    /// off a card, so the pauses at a number are closed up (ClipRules, from tools/voicegen/rules.py).
    /// </summary>
    public static float MaxPause(string voice, string previous, string next)
    {
        bool a = IsNumberPiece(previous), b = IsNumberPiece(next);
        if (a && b)
            return ClipRules.GroupPause;
        if (a || b)
            return (Catalog.Of(voice)?.PausesAtNumber(a ? next : previous) ?? true) ? ClipRules.SpokenPause : ClipRules.NumberPause;
        return ClipRules.SpokenPause;
    }

    private static bool IsNumberPiece(string key) =>
        Array.Exists(ClipRules.NumberPieces, prefix => key.StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>The flight-position clip ("two-one") of a callsign; null when that combination was not rendered.</summary>
    public static string FlightPositionClip(int flight, int position) =>
        flight >= ClipRules.FlightMin && flight <= ClipRules.FlightMax
        && position >= ClipRules.PositionMin && position <= ClipRules.PositionMax ? $"fp_{flight}{position}" : null;

    /// <summary>The number after a game callsign word ("Lancer | three"); null when that number was not rendered.</summary>
    public static string CallsignNumberClip(int number) =>
        number >= ClipRules.CallsignNumberMin && number <= ClipRules.CallsignNumberMax ? $"cn_{number}" : null;

    public static Transmission Build(RosterElement speaker, string phrase, int? number, int variant = 0)
    {
        var t = Start(speaker);
        return Append(t, phrase, number, variant) ? t : null;
    }

    public static Transmission Start(RosterElement speaker)
    {
        var t = new Transmission
        {
            Speaker = speaker,
            Voice = speaker.Voice?.FullId,
            SubmittedAt = Time.unscaledTime,
            Priority = 7,
        };
        t.Clips.AddRange(CallsignFor(speaker, out string said));
        t.CallsignClips = t.Clips.Count;
        t.Text = said + ",";
        t.CallsignTextLength = t.Text.Length;
        return t;
    }

    /// <summary>
    /// The callsign as the game shows it right now: a ship's short name ("Pargo"), an aircraft's squadron callsign
    /// ("Lancer 3", a wingman "Lancer 3-2" - read live, because formations rename aircraft). Falls back to the
    /// generated NATO callsign when the name wasn't rendered in this voice (custom mission names, mod ships,
    /// squadrons without callsigns).
    /// </summary>
    public static List<string> CallsignFor(RosterElement e, out string said)
    {
        ObjectBase unit = e.Unit;
        string voice = e.Voice?.FullId;
        if (voice == null)
        {
            said = null;               // the game's own voice: no mod callsign
            return new List<string>();
        }
        if (unit != null)
        {
            GameName name = Roster.Roster.NameOf(unit, e.Voice.Pack);
            if (name != null && ClipLibrary.Exists(voice, name.Key))
            {
                if (!name.Squadron)
                {
                    said = name.Text;
                    return new List<string> { name.Key };
                }
                if (Names.TryParseAircraft(unit.Name.Value, out _, out int number, out int position))
                {
                    var clips = new List<string> { name.Key };
                    string numberClip = (position > 0 ? FlightPositionClip(number, position) : null) ?? CallsignNumberClip(number);
                    if (numberClip != null)
                        clips.Add(numberClip);
                    said = unit.Name.Value;
                    return clips;
                }
            }
        }
        said = e.Callsign;
        return new List<string>(Callsign(e.Callsign));
    }

    /// <summary>
    /// Add a phrase (with an optional number) to the transmission, <paramref name="variant"/> &gt; 0 = only that
    /// variant. False if it can't be spoken.
    /// </summary>
    public static bool Append(Transmission t, string phrase, int? number, int variant = 0)
    {
        if (t.Voice == null)
            return false;
        PhraseVariant v = Catalog.Of(t.Voice)?.Pick(phrase, t.Voice, number.HasValue, variant);
        if (v == null)
            return false;
        // A number the pack lacks pieces for would be spoken with holes: let the game say the line instead.
        List<string> numberClips = v.Slot != null ? new List<string>(NumberPieces(v.Slot, number.Value, t.Voice)) : null;
        if (numberClips != null && numberClips.Exists(c => !ClipLibrary.Exists(t.Voice, c)))
            return false;

        if (t.Phrase != null)
        {
            t.Clips.Add(null); // a beat between two phrases in one call
        }
        else
        {
            t.Phrase = phrase;
            t.Role = v.Role;
        }
        t.Priority = Math.Min(t.Priority, v.Priority);

        if (v.Slot == null)
        {
            t.Clips.Add($"{phrase}_{v.N}");
            t.Text += $" {phrase}";
        }
        else
        {
            if (v.HasA) t.Clips.Add($"{phrase}_{v.N}_a");
            t.Clips.AddRange(numberClips);
            if (v.HasB) t.Clips.Add($"{phrase}_{v.N}_b");
            t.Text += $" {phrase}({number.Value})";
        }
        t.Profile = ProfileFor(t.Speaker, t.Priority);
        return true;
    }

    /// <summary>"Viper 2-1" -> cs_viper + fp_21; "Sentinel" or "Sentinel 2" -> cs_sentinel.</summary>
    public static IEnumerable<string> Callsign(string callsign)
    {
        if (string.IsNullOrEmpty(callsign))
            yield break;
        string[] parts = callsign.Split(' ');
        yield return "cs_" + parts[0].ToLowerInvariant();
        if (parts.Length > 1 && parts[1].Length == 3 && parts[1][1] == '-')
            yield return $"fp_{parts[1][0]}{parts[1][2]}";
    }

    /// <summary>
    /// Number pieces: brg_DDD (a whole bearing), dm_D (leading digit), pm_PP (pair, more to come), pe_PP (closing
    /// pair), alt_ / alt_lo_ (altitude), cnt_ (count). Libraries rendered before whole bearings existed fall back to
    /// dm + pe. The voice tools assemble numbers the same way (number_pieces in tools/voicegen/rules.py).
    /// </summary>
    private static IEnumerable<string> NumberPieces(string kind, int value, string voice)
    {
        switch (kind)
        {
            case "brg":
                value = ((value % 360) + 360) % 360;
                string b = value.ToString("000");
                if (voice == null || ClipLibrary.Exists(voice, "brg_" + b))
                {
                    yield return "brg_" + b;
                    break;
                }
                yield return "dm_" + b[0];
                yield return "pe_" + b.Substring(1);
                break;
            case "alt":
                if (value >= 1000)
                    yield return "alt_" + Mathf.Clamp(Mathf.RoundToInt(value / 1000f), ClipRules.AngelsMin, ClipRules.AngelsMax);
                else
                    yield return "alt_lo_" + NearestLowAltitude(value);
                break;
            case "count":
                yield return "cnt_" + Mathf.Clamp(value, ClipRules.CountMin, ClipRules.CountMax);
                break;
            default: // trk, num
                value = Math.Abs(value);
                string s = value.ToString();
                if (s.Length >= 4)
                {
                    s = s.Substring(s.Length - 4);
                    yield return "pm_" + s.Substring(0, 2);
                    yield return "pe_" + s.Substring(2);
                }
                else if (s.Length == 3)
                {
                    yield return "dm_" + s[0];
                    yield return "pe_" + s.Substring(1);
                }
                else
                {
                    yield return "pe_" + value.ToString("00");
                }
                break;
        }
    }

    private static int NearestLowAltitude(int feet)
    {
        int best = ClipRules.LowAltitudeHundreds[0];
        foreach (int h in ClipRules.LowAltitudeHundreds)
            if (Math.Abs(h * 100 - feet) < Math.Abs(best * 100 - feet))
                best = h;
        return best;
    }

    private static string ProfileFor(RosterElement speaker, int priority)
    {
        switch (speaker.Kind)
        {
            case CallsignKind.Ship:
            case CallsignKind.Submarine:
            case CallsignKind.Shore:
            case CallsignKind.Support:
                return "station";
            default:
                return priority <= ClipRules.AlertMaxPriority ? "cockpit_hot" : "near";
        }
    }
}
