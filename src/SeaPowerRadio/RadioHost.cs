using System;
using SeaPowerRadio.Radio;

namespace SeaPowerRadio;

/// <summary>
/// The persistent object the radio net's per-frame work hangs on (RigHost, R.A.T.S. Rigging), on a DontDestroyOnLoad
/// object created at load, so it survives scene changes between menu and missions.
/// </summary>
internal sealed class RadioHost : RigHost
{
    /// <summary>The radio net. Null while no host runs (mod off): the stock voice router and RadioApi then stand aside.</summary>
    public static RadioPlayer Player { get; private set; }

    private RadioPlayer player;
    private bool toolsChecked;

    protected override void Awake()
    {
        base.Awake();
        Player = player = new RadioPlayer(this);
        Settings.FemaleVoices.SettingChanged += OnFemaleVoicesChanged;
    }

    protected override void OnMissionReady()
    {
        player.Clear();
        if (!toolsChecked)
            LogTools();
    }

    // Once, at the first mission: by then every mod has started and announced itself.
    private void LogTools()
    {
        toolsChecked = true;
        string features = RatsBus.ToolsFeatures;
        Rig.Log.Info(features.Length > 0
            ? $"Report mods on: {features}. Their reports are spoken on the net."
            : "No report mod is on: no why-not, contact, fuel or rescue calls.");
        if (!RatsBus.ToolsHas(RatsBus.Contacts))
            Rig.Log.Info("R.A.T.S. Contact Reports does not run: the game's own contact lines play.");
    }

    private static void OnFemaleVoicesChanged(object sender, EventArgs args)
    {
        if (Settings.FemaleVoices.Value)
            return;                                   // back on: voices already chosen stay, new missions use the whole pool
        int changed = Roster.RosterService.Current?.Revoice() ?? 0;
        Rig.Log.Info($"Female voices off: {changed} speaker(s) moved to a male voice.");
    }

    protected override void OnMissionEnded()
    {
        player.Clear();
        AlertLink.Clear();
    }

    protected override void Tick()
    {
        player.Tick();
        AlertLink.Tick();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Settings.FemaleVoices.SettingChanged -= OnFemaleVoicesChanged;
        if (Player == player)
            Player = null;
    }
}
