using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SeaPower;
using SeaPowerKeel.Audio;
using SeaPowerRadio.Core;
using UnityEngine;

namespace SeaPowerRadio.Radio;

/// <summary>
/// Radio Net's one link to Keel Audio (Keel's sound interface, SeaPowerKeel.Audio.dll), and the only class that names its types:
/// on a Keel without Keel Audio the first call here fails to load, <see cref="RadioPlayer.Connect"/> catches that, and the
/// rest of the mod never touches this class.
/// - The game's voice lines: taken over (voice.line) where the stock voice router says the unit speaks them itself.
/// - Every call: said on Keel Audio's speech net, one at a time, shared with the game's lines and other mods' lines.
/// - The volume: a bus of its own on Keel's Options tab, on the game's voice slider.
/// - Clips: loaded through Keel Audio's shared cache.
/// </summary>
internal static class KeelNet
{
    private const string BusId = "seapowerradio.net";
    private const string ChannelId = "seapowerradio.net";
    private const string WarningChannelId = "seapowerradio.warnings";

    /// <summary>A call handed to the net, until the net is done with it.</summary>
    private sealed class Line
    {
        public Transmission Call;
        public SpeechHandle Handle;
        public AudioClip Clip;
        public bool OnAir;
    }

    private static readonly List<Line> lines = new List<Line>();
    private static SoundBus bus;

    /// <summary>
    /// Why this Keel Audio is too old for the mod, or null. A member it lacks would only show at the first call, with the game's
    /// lines taken over by then. The constant is the level this DLL was built against, the field is the running one.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static string TooOld()
    {
        int running = typeof(KeelAudio).GetField(nameof(KeelAudio.Level))?.GetRawConstantValue() as int? ?? 0;
        return running < KeelAudio.Level ? $"its Keel Audio is level {running}, this mod needs {KeelAudio.Level} (update Keel)" : null;
    }

    /// <summary>
    /// Registers the bus and the take-over of the game's voice lines. Returns why the net cannot speak at all, or null.
    /// A Keel Audio without the voice line point still carries the mod's own calls; the game then keeps its voice lines.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static string Start()
    {
        if (!KeelAudio.Running)
            return "Keel Audio did not start (Keel's report says why)";
        bus = KeelAudio.Buses.Register(BusId, Plugin.Name, GameBus.Voice, 1f, BusPriority.High);
        Settings.MoveOldVolume(VolumeSetting);
        Channel();
        Settings.OverlapVoices.SettingChanged += (s, e) => Channel();
        Settings.MaxOverlap.SettingChanged += (s, e) => Channel();
        SoundPoint voice = KeelAudio.Point(SoundPoints.VoiceLine);
        if (voice != null && voice.Supports(SoundVerb.TakeOver))
            KeelAudio.TakeOver(SoundPoints.VoiceLine, Accept, _ => StockVoiceRouter.Speak());
        else
            Rig.Log.Warn($"Keel Audio cannot take over the game's voice lines here ({voice?.Unavailable ?? "no voice.line point"}): " +
                         "the game speaks its own lines, Radio Net only its reports.");
        return null;
    }

    // Radio Net's own channel on the net: with Overlapping voices several calls at once, each a little to one side, a new one
    // joining about a second after the last began (the net Radio had before Keel Audio).
    private static void Channel()
    {
        bool overlap = Settings.OverlapVoices.Value;
        KeelAudio.Speech.Channel(ChannelId, 0f, overlap ? Settings.MaxOverlap.Value : 1, overlap ? 0.25f : 0f, overlap ? 1f : 0f);
        KeelAudio.Speech.Channel(WarningChannelId, 0f, Settings.MaxOverlap.Value, 0.25f, 1f);
    }

    // With Overlapping voices a warning has a channel of its own: it speaks over a full net at once instead of waiting for a place.
    private static bool SpeaksOver(Transmission t) => t.Urgent && Settings.OverlapVoices.Value;

    // Keel Audio asks before the game queues a line: true = Radio Net says it (the router has built the call), the game never queues it.
    private static bool Accept(SoundEvent sound)
    {
        VoiceLine line = sound.Line;
        return line != null && StockVoiceRouter.Accept(new StockVoiceRequest
        {
            Key = line.Key,
            Speaker = sound.Unit as ObjectBase,
            Nation = line.Nation,
            Number = line.Number,
            Appended = line.Appended,
            Frame = line.Frame,
            Weapon = line.Weapon as WeaponBase,
        });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static IDisposable Hold(AudioClip clip) => KeelAudio.Clips.Hold(clip);

    /// <summary>The R.A.T.S. Radio Net bus's saved volume (Keel's tab shows it too), for the mod's own page.</summary>
    public static BepInEx.Configuration.ConfigEntry<float> VolumeSetting => bus?.Setting;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Load(string path, Action<AudioClip> done) => KeelAudio.Clips.Load(path, done);

    /// <summary>
    /// Puts a built call on the speech net. <paramref name="pause"/> is the quiet after it before the next call on its channel. False when the net refused it; the caller then drops the call and its clip.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Say(Transmission t, AudioClip clip, float volume, float staleAfter, float pause)
    {
        SpeechHandle handle = KeelAudio.Speech.Say(new SpeechLine
        {
            Clips = new[] { clip },
            PauseAfter = pause,
            Channel = SpeaksOver(t) ? WarningChannelId : ChannelId,
            WaitForGame = !SpeaksOver(t),
            Priority = t.NetPriority,
            CutIn = false,                // a warning speaks over the others or goes first in the queue, but cuts nobody off
            Shielded = true,              // and no other mod's line cuts a call either
            ThroughPause = true,          // the net goes on while the game is paused, as Radio always did
            StaleAfter = staleAfter,
            RepeatKey = t.RepeatKey,
            Speaker = t.Speaker?.Unit,
            ModBus = bus,
            Volume = volume,
            Text = t.Text,
        });
        if (handle == null)
            return false;
        lines.Add(new Line { Call = t, Handle = handle, Clip = clip });
        return true;
    }

    /// <summary>
    /// Every frame: tells the player which calls went on air and which the net is done with (spoken, cut, dropped as stale or
    /// replaced, taken back), and frees their clips.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Tick(Action<Transmission> onAir, Action<Transmission, string> done)
    {
        for (int i = lines.Count - 1; i >= 0; i--)
        {
            Line l = lines[i];
            // Dropped or taken back while it waited: it never went on air, so its message must not light up.
            if (!l.OnAir && l.Handle.State is (SpeechState.Speaking or SpeechState.Spoken or SpeechState.Cut))
            {
                l.OnAir = true;
                onAir(l.Call);
            }
            if (!l.Handle.Done)
                continue;
            lines.RemoveAt(i);
            UnityEngine.Object.Destroy(l.Clip);
            done(l.Call, l.Handle.State.ToString());
        }
    }

    /// <summary>Someone speaks on the net right now, this mod or another one.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Busy() => KeelAudio.Speech.Speaking;

    /// <summary>The net says this call right now.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static bool Speaking(Transmission t) => lines.Exists(l => l.Call == t && l.Handle.State == SpeechState.Speaking);

    /// <summary>Takes one waiting call back (the player's queue is full).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Cancel(Transmission t) => lines.Find(l => l.Call == t)?.Handle.Cancel();

    /// <summary>Takes back every call of the mod, waiting or on air; the next <see cref="Tick"/> reports them done.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Clear() => KeelAudio.Speech.Clear();
}
