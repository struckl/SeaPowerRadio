using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SeaPower;
using SeaPowerRadio.Core;
using SeaPowerRadio.Roster;
using Unity.Entities;

namespace SeaPowerRadio.Radio;

/// <summary>
/// The game's contact reports (new, classified, faded) as calls of the unit that holds the contact. The game strings each report
/// together from pieces ("new" + "surface contact" + ...) and names no unit, so the call is built at the first piece from the
/// lists the task force is reading out at that moment (Taskforce.CheckNewContactMessage and its two neighbours); the router
/// swallows the other pieces. R.A.T.S. Contact Reports, when it runs, reports contacts itself and this class stays out.
/// </summary>
internal static class ContactCalls
{
    private const int MostTracks = 2;            // classified tracks named in one call
    private const double ReportEvery = 3.0;      // the game sets each list's next report this far ahead when it starts reading it out

    // The line or first piece of every contact report.
    private static readonly HashSet<string> Openers = new HashSet<string>
    {
        "NewF", "NewContactMultiple", "Multiple", "TrackNumber", "ContactFaded",
        "ClassifiedHostileAir", "ClassifiedHostileAirMultiple", "ClassifiedHostileMultiple", "ClassifiedContactMultiple",
    };

    public static bool Opens(StockVoiceRequest request) => request.Speaker == null && Openers.Contains(request.Key);

    /// <summary>The call for the report this line opens, or null when no unit can say it (the game then says all of it).</summary>
    public static Transmission Build(StockVoiceRequest request, Roster.Roster roster)
    {
        Taskforce own = Globals._playerTaskforce;
        if (own == null)
            return null;
        switch (request.Key)
        {
            case "ContactFaded":
                return Say(roster.CommandVoice(), "ContactFaded", request.Number);
            case "NewF":
                return NewContact(own, roster, several: false);
            case "NewContactMultiple":
                return NewContact(own, roster, several: true);
            case "Multiple":
                return ReadsClassified(own) ? Classified(own, roster) : NewContact(own, roster, several: true);
            default:
                return Classified(own, roster);
        }
    }

    // "Multiple" opens two reports. The game reads the new contacts out before the classified ones, so the second timer is only
    // set to this moment once the classified list is being read.
    private static bool ReadsClassified(Taskforce own) =>
        own._classifiedContactsToReportTime == GameTime.missionElapsedTime + ReportEvery;

    private static List<ObjectBase> Waiting(Taskforce own, string list) =>
        Traverse.Create(own).Field(list).GetValue<List<ObjectBase>>() ?? new List<ObjectBase>();

    private static Transmission NewContact(Taskforce own, Roster.Roster roster, bool several)
    {
        List<ObjectBase> classified = Waiting(own, "_classifiedContactsToReport");
        ObjectBase contact = Waiting(own, "_newContactsToReport").FirstOrDefault(c => c != null && !classified.Contains(c) && c.GetMapVehicle(own) != null);
        if (contact == null)
            return null;
        Vehicle track = contact.GetMapVehicle(own);
        RosterElement speaker = Holder(track, roster);
        if (speaker?.Unit == null)
            return null;
        int bearing = GameDistance.Bearing(speaker.Unit._geoPosition, track.Position.Value);
        if (several)
            return Say(speaker, "NewContactsMultiple", bearing);
        // "possible sub" only for one: a torpedo or a whale is a "subsurface contact".
        int variant = Domain(contact) == "NewContactSubsurface" && !(contact is Submarine) ? ClipRules.Variant.NewContactSubsurface_Contact : 0;
        return Say(speaker, Domain(contact), bearing, variant);
    }

    private static string Domain(ObjectBase contact)
    {
        switch (contact._type)
        {
            case ObjectBase.ObjectType.Vessel:
                return "NewContactSurface";
            case ObjectBase.ObjectType.LandUnit:
                return ((LandUnit)contact).LandUnitParams._landUnitSubType == LandUnitParameters.LandUnitSubType.OilRig ? "NewContactSurface" : "NewContactLand";
            case ObjectBase.ObjectType.Submarine:
            case ObjectBase.ObjectType.Biologic:
            case ObjectBase.ObjectType.Torpedo:
            case ObjectBase.ObjectType.Noisemaker:
            case ObjectBase.ObjectType.Decoy:
                return "NewContactSubsurface";
            default:
                return "NewContactAir";
        }
    }

    /// <summary>"Track 7034, hostile": the hostile tracks when there are any, else the others, the first few in one call.</summary>
    private static Transmission Classified(Taskforce own, Roster.Roster roster)
    {
        var tracks = Waiting(own, "_classifiedContactsToReport")
            .Select(c => c == null ? null : c.GetMapVehicle(own))
            .Where(track => track != null)
            // the side the plot knows, never the contact's true one: a disguised enemy stays what the plot says
            .Select(track => (track, phrase: RelationPhrase(track.CurrentRelationship())))
            .Where(c => c.phrase != null)
            .OrderBy(c => c.phrase == "TrackHostile" ? 0 : 1).ToList();
        if (tracks.Count == 0)
            return null;
        string phrase = tracks[0].phrase;
        RosterElement speaker = Holder(tracks[0].track, roster);
        if (speaker?.Voice == null)
            return null;
        Transmission call = TransmissionBuilder.Start(speaker);
        foreach (var (track, _) in tracks.Where(c => c.phrase == phrase).Take(MostTracks))
            if (!TransmissionBuilder.Append(call, phrase, track.Id))
                return null;
        return call;
    }

    private static string RelationPhrase(RelationsState relation)
    {
        switch (relation)
        {
            case RelationsState.Hostile: return "TrackHostile";
            case RelationsState.Neutral: return "TrackNeutral";
            case RelationsState.Friendly: return "TrackFriendly";
            default: return null;
        }
    }

    private static Transmission Say(RosterElement speaker, string phrase, int number, int variant = 0) =>
        speaker?.Voice == null || number < 0 ? null : TransmissionBuilder.Build(speaker, phrase, number, variant);

    /// <summary>The player's unit whose sensor holds the contact (the newest track, as in the game's own message), else the command voice.</summary>
    private static RosterElement Holder(Vehicle track, Roster.Roster roster)
    {
        ObjectBase unit = null;
        foreach (Entity e in track.ValidTracks())
        {
            TrackComponent? held = TrackEntityUtils.GetTrackComponent(e);
            ObjectBase source = held.HasValue ? TrackEntityUtils.GetObjectBase(held.Value.Source) : null;
            if (source != null && !source.IsDestroyed)
                unit = source;
        }
        return roster.Resolve(unit) ?? roster.CommandVoice();
    }
}
