# The R.A.T.S. bus: how mods talk to R.A.T.S. Radio Net

Radio Net is the radio net: voices, roster, callsigns, moods, packs, the game's voice lines. Reports come from other mods
(R.A.T.S. Command Tools first) that speak through it. No mod references another's DLL: Keel loads each mod's DLL on its
own, so a type shared across mods would break, and each mod has to work alone. Mods meet in the AppDomain instead, with
plain .NET types only.

## Keys

| Key | Type | Set by | Meaning |
|---|---|---|---|
| `rats.radio.version` | `string` | Radio Net at start | Radio Net runs and knows this contract |
| `rats.radio.say` | `Func<object, string[], int[], bool>` | Radio Net at start | speak over the net, see below |
| `rats.commandtools.version` | `string` | Command Tools at start | Command Tools runs |
| `rats.commandtools.features` | `string`, comma list | Command Tools at start | the features it runs: `queue`, `links`, `roles`, `rtb`, `whynot`, `contacts`, `fuel`, `sar` |

- Code: `src/SeaPowerRadio/RatsBus.cs` and `RadioApi.cs` here; Command Tools' side: its `RatsBus.cs`, `RadioVoice.cs` and
  `docs/radio-contract.md`.
- Read the keys when they are needed (a mission, a game line), not in the entry point: Keel starts mods in no fixed order,
  and by the first frame every mod has written its keys.
- Change nothing here without changing Command Tools' side in the same round.

## Speaking: `rats.radio.say`

```csharp
if (AppDomain.CurrentDomain.GetData("rats.radio.say") is Func<object, string[], int[], bool> say)
    say(unit, new[] { "SarPickupCount", "SarFull" }, new[] { 4, -1 });
```

- `unit`: the speaking unit (`SeaPower.ObjectBase`), or `null` for the task force's command voice. Radio Net uses that
  unit's voice, callsign and mood, and queues the call by its catalog priority (alerts cut in, replies before reports).
- `phrases`: phrase keys of the unit's voice pack catalog (`catalog.txt`), in order, one transmission.
- `numbers`: one per phrase; `-1` = no number. A number goes into the phrase's slot (bearing, track, altitude, count).
- Returns `true` if the call was queued. `false`: no mission, Keel without Keel Sound, a country that keeps the game's
  voice, or the voice has no clip for the phrase. The caller's own message then stands alone. It never throws.
- Messages: raise the message bottom right first, then call `say` in the same frame. Radio Net takes the messages raised
  for that unit in that frame and keeps them visible until the call was spoken, with the amber bar while it is spoken.

## Command Tools and Radio Net together

- Command Tools runs its features alone (messages, windows, colours) and voices its reports through `rats.radio.say`
  when Radio Net is there.
- Radio Net reads `rats.commandtools.features`:
  - `contacts` missing: the game's own contact lines play in the game's voice (nobody reports contacts in ours).
  - `whynot` missing: no "queued, number three in line" for a stacked attack order, no "holding formation" for a VID
    order to a wingman in formation.
- Order on shared game methods:
  - `VoiceMessage.SubmitMessage`: Command Tools listens with high Harmony priority, before Keel Sound's take-over that
    hands the line to Radio Net; it has released the wingman or raised its message by then.
  - `MainGameViewModel.AlertyMcAlertFace` (message setter): Command Tools makes the links first (high priority), Radio Net
    may then replace the setter to keep messages until spoken.
- A Radio before Radio Net (1.x) still has the report features itself. Command Tools tells it by its DLL, which has no class
  `SeaPowerRadio.RatsBus` (so never rename that class here); it then stands down completely and says so in its log and in
  Keel's report. A missing `rats.radio.version` does not decide it: Radio Net may start after Command Tools.
