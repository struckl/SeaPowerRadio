using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SeaPowerRadio.Voices;
using UnityEngine;

namespace SeaPowerRadio.Radio;

/// <summary>
/// The voice clips of the installed packs (&lt;pack&gt;/&lt;persona&gt;/&lt;key&gt;.mp3, voice = packId/personaId), loaded on demand
/// through Keel Sound's clip cache, which every mod shares and which unloads what nobody asked for in a while. The library is
/// ~27k clips; a mission only ever touches a few hundred, so nothing is preloaded.
/// </summary>
internal static class ClipLibrary
{
    private static readonly Dictionary<string, bool> Known = new Dictionary<string, bool>();   // file checks, per session

    /// <summary>File of a clip. <paramref name="voice"/> is <c>packId/personaId</c>; null when the pack is not installed.</summary>
    public static string PathOf(string voice, string key) =>
        VoicePacks.OfVoice(voice)?.PathOf(VoicePacks.PersonaOf(voice), key);

    public static bool Exists(string voice, string key)
    {
        string path = PathOf(voice, key);
        if (path == null) return false;
        string id = voice + "/" + key;
        return Known.TryGetValue(id, out bool yes) ? yes : Known[id] = File.Exists(path);
    }

    /// <summary>
    /// Loads every clip of a transmission; missing clips come back null and are skipped by the caller. Keel Sound may unload
    /// a clip again once its cache is full: each loaded clip is held (<paramref name="holds"/>) until the caller has built the call
    /// and disposes them.
    /// </summary>
    public static IEnumerator LoadAll(string voice, IList<string> keys, AudioClip[] result, List<IDisposable> holds)
    {
        int waiting = 0;
        for (int i = 0; i < keys.Count; i++)
        {
            if (keys[i] == null)
                continue;
            if (!Exists(voice, keys[i]))
            {
                Rig.Log.Warn($"Missing voice clip {voice}/{keys[i]}");
                continue;
            }
            int index = i;
            waiting++;
            KeelNet.Load(PathOf(voice, keys[i]), clip =>
            {
                result[index] = clip;
                if (clip != null)
                    holds.Add(KeelNet.Hold(clip));
                waiting--;
            });
        }
        while (waiting > 0)
            yield return null;
    }
}
