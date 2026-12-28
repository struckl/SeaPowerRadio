using System.Collections;
using System.Linq;
using HarmonyLib;
using SeaPower;
using SeaPowerRadio.Radio;

namespace SeaPowerRadio.Patches;

/// <summary>
/// The lines the game still says itself (contact reports, countries set to Game voice) no longer cut each other off:
/// - The game has two ways to queue its lines (its option Simultaneous Voiceovers). With the option off every new line stops the
///   one on air; the other way keeps a list and drops old news. The mod always takes the second.
/// - <c>VoiceMessage.StartTransmission</c> gets a line the game has just taken off its list and stops what its channel says. While
///   that channel speaks the line goes back on the list, and the game asks again on the next frame.
/// - The option still decides whether two of the game's lines may sound at once, Overlapping voices whether one may sound next to
///   a radio call.
/// </summary>
internal static class GameLinePatches
{
    // A busy net has one call right after the other: a warning in the game's voice does not wait for its end longer than this.
    private const float UrgentWait = 4f;

    public static void Declare() => Rig.Hooks.Add("GameLines", HookStage.Load,
            "the game's own voice lines cut each other off", optional: true)
        .Hook("SeaPower.VoiceMessage", "UpdatePlaybackMode", null, typeof(GameLinePatches), prefix: nameof(ModePrefix))
        .Hook("SeaPower.VoiceMessage", "StartTransmission", null, typeof(GameLinePatches), prefix: nameof(StartPrefix));

    private static bool ModePrefix(ref bool ____simultaneousVoiceovers)
    {
        if (!RadioPlayer.KeepsLinesWhole)
            return true;        // the game follows its option again and resets its list itself
        ____simultaneousVoiceovers = true;
        return false;
    }

    private static bool StartPrefix(object channel, object message, IList ____channels, IList ____pendingMessages, float ____voiceClock)
    {
        if (!RadioPlayer.KeepsLinesWhole)
            return true;
        bool wait = Speaks(channel) || (!TwoAtOnce && ____channels.Cast<object>().Any(Speaks))
            || (RadioPlayer.HoldsGameLines && !Overdue(message, ____voiceClock));
        if (wait)
            ____pendingMessages.Insert(0, message);
        return !wait;
    }

    private static bool TwoAtOnce => Singleton<OptionsManager>.InstanceExists() && Singleton<OptionsManager>.Instance.SimultaneousVoiceovers;

    private static bool Speaks(object channel) => Traverse.Create(channel).Field("Transmission").GetValue() != null;

    private static bool Overdue(object message, float clock)
    {
        Traverse line = Traverse.Create(message);
        return line.Property("Urgent").GetValue<bool>() && clock - line.Field("SubmittedAt").GetValue<float>() > UrgentWait;
    }
}
