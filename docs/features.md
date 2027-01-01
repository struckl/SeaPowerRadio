# R.A.T.S. Radio Net: feature detail

Everything the mod does, in full. The short list is in the [README](../README.md).

## Voices

- 43 voices: American, Canadian, English, Scottish, Irish, Northern Irish, Australian and New Zealand accents, men and
  women. Every player unit, and every aircraft a carrier or airbase can launch, gets its own voice the moment it exists.
- Ships and shore units say their in-game short name ("Iowa", "Pargo"), aircraft their squadron callsign from the game
  ("Lancer 3-2"), everyone else a generated NATO callsign ("Viper two-one", "Sentinel").
- Every clip is cut from a whole spoken sentence, so callsign, phrase, bearing, track number, altitude and count join
  like one person talking: no pause before a number ("bearing two seven three") unless the sentence has one
  ("track 7034, faded").
- The game's voice lines are muted and spoken again by the unit that said them. Voice lines of other mods play as before.
  - Speed and altitude orders say which way they go and where to: "coming up to two thirds", "descending, angels
    five". A speed set in knots too.
  - Launch calls name the weapon that is leaving: "harpoon away", "anti-ship away", "missile away", "torpedo away".
- Accents follow the nation (1.4.0): the US and Canada speak with American and Canadian voices, the UK with English,
  Scottish and Northern Irish ones, Australia with Australian, New Zealand with New Zealand then Australian.
  - Units get unused voices of their nation's accents first and share inside them when those run out.
  - About one unit in ten takes a female voice first, the others a male one; a unit only one of them can speak for gets that.
  - A ship's name is rendered in voices of its own nation's accents. Until those clips are rendered, the ship says its
    generated callsign.
  - The list is data in the pack (`accents.txt`). Countries not listed use the whole pack. Pins in `aliases.txt` and
    remembered campaign voices win.
- Random voices each mission (on by default since 1.4.0): a fresh start of a mission shuffles the voices. Callsigns stay.
  - Loading a save keeps the voices of that mission's latest start (`BepInEx/config/SeaPowerRadio/voice-salts.txt`).
  - Linear campaigns keep their remembered voices; dynamic campaigns are not shuffled.
  - Off: a mission always has the same voices.
- Male or female voices are chosen by the pack: English Male Pack, English Female Pack or both (the setting Female voices is gone since 2.0).
- Voice gender per squadron, in a text file (no menu entry): `BepInEx/config/SeaPowerRadio/squadrons.txt`, lines like
  `Bear Aces = female` or `Viper = male` (squadron name or callsign).
  Details: [docs/squadron-voices.md](docs/squadron-voices.md).
- Overlapping voices (on by default): a new call starts 0.6 to 1.4 seconds after the last one began, while that one is
  still playing. Up to 3 at once (Voices at once in the config file, 2 to 4), a little left and right, never the
  same unit twice: Radio Net's own channel on Keel Audio's speech net. Off: one voice at a time.

## The net

- A unit says its name only when it takes over the net from someone else. The same unit again just goes on, and a
  wingman of the same flight gives its number only ("two, fox three"). The setting Callsign on every call (config file
  only, off by default) makes every call start with the name.
- No call is cut off. Urgent calls (missile inbound, we're hit, bingo) speak over the others at once, about 3 dB louder than a
  reply; only the same unit finishes its own call first. With Overlapping voices off they are the next to speak.
- The game's own lines (contact reports, countries set to Game voice) finish too: a new one waits instead of stopping the one
  on air, only the newest contact report waits, and after 8 seconds it is dropped.
- Replies to your orders go before routine reports and are mixed louder and cleaner. Routine traffic plays at half
  level by default (Reports volume in the config file).
- Stale calls are dropped: a late "copy" is worse than none.
- The same phrase from a whole flight is said at most twice.
- Radio sound per transmission: carrier hiss, mic click, crackle, squelch tail. It plays through the game's voice
  channel, so the game's voice volume slider applies.
- Every call goes on Keel Audio's speech net: one voice at a time, shared with the game's own lines and other mods'
  lines, with a short varying quiet after each call. A newer report of the same unit replaces the one still waiting.
- Radio volume: the R.A.T.S. Radio Net slider under Sound on the Keel tab of the Options, on top of the game's voice slider.
- The message of a call stays bottom right until it has been spoken, with a thin marker on the one being spoken.

## With the R.A.T.S. report mods

Each report feature is a mod of its own: Why Not, Contact Reports, Fuel Calls, Rescue Calls, Message Links, RTB Highlight,
Unit Roles and Order Queue.

- With one of them installed, that mod raises its messages and Radio Net speaks them in the reporting unit's voice,
  callsign (`rats.radio.say`, [docs/rats-bus.md](rats-bus.md)).
- Radio Net alone: the game's voice lines are spoken in your units' voices, its contact reports too: "new surface contact,
  bearing 273" by the unit that holds the contact, "track 7034, hostile", "lost contact, track 7034" by the command ship. There
  are no why-not, fuel or SAR calls.
- Radio Net's own replies that need R.A.T.S. Why Not: "queued, number three in line" for a stacked attack order,
  "holding formation on lead" for a VID order to a wingman in formation.

## Settings and voice packs

- Options > Audio has a group **R.A.T.S. Radio Net**: random voices,
  radio static (0 to 150 %, 100 % = the default amount) and a volume for each kind of call (contact and track
  calls, combat calls, warning calls, replies to orders, other calls). Changes apply at once and are saved.
- Every setting has its own entry in the config file (below).
- A pack speaks when it is switched on in the Mods menu; a change there applies from the next mission. The game lists a new
  subscription as off: when every pack is off, a message on the main menu offers to switch them on.
- The 43 voices are the **NATO (English)** pack, in two Workshop items (30 male, 13 female). With one of them a ship whose name
  it cannot say gets a callsign. Other languages come later as separate Workshop items (no DLL needed).
- Options > Audio > R.A.T.S. Radio Net > **Voice packs** lists every country (NATO, Warsaw Pact, Other) with a drop-down:
  *Auto* (the installed pack for that country, else the game's voice), *Game voice* or a pack.
  - A country without a pack keeps the game's own voice: the Soviets speak the game's Russian. Choose *NATO (English)*
    for that country to get the English radio net.
  - A line a pack lacks is also left to the game.
  - Applies from the next mission. Pack format: [docs/voice-packs.md](docs/voice-packs.md).


Voices are pre-rendered: 43 distinct voices (30 male, 13 female; based on speakers of the VCTK corpus, rendered with
Chatterbox) put through the radio chain from [Ratten Chatter](https://github.com/struckl/RattenChatter). Nothing is
rendered at runtime; everything works offline.

## Config file and text files

- `<Sea Power>\BepInEx\config\dev.sewerlabs.seapowerradio.cfg`, sections General, Radio, Call volumes, Diagnostics,
  Voice packs.
  - Settings with no menu entry: Callsign on every call, Reports volume, Voices at once, the log switches.
  - The report settings (contacts, why-not, order queue, air ops, formation manager, clickable units and tracks) are in
    the config files of the report mods since those features became mods of their own.
- Text files in `<Sea Power>\BepInEx\config\SeaPowerRadio\`: `aliases.txt` (ship names, below), `squadrons.txt`
  (voice gender per squadron), `voice-salts.txt` (kept by the mod, do not edit).


## Mod ships and their names

A ship says its name only if that name was rendered as a clip (every ship and shore unit
of the base game, `voices/names.txt`); any other name gets a generated callsign. Hull prefixes such as USS, HMS, HMCS or
FGS are stripped automatically, so a modded "USS Pargo" says "Pargo". For everything else there is
`<Sea Power>\BepInEx\config\SeaPowerRadio\aliases.txt` (created at the first mission, Workshop updates never touch it):

```
USS Pargo = Pargo                  # say the name of a base-game ship
HMS Bristol = Bristol | gb_m_06    # and pin it to one voice
HMS Bristol = | gb_m_06            # only pin the voice
CVN-68* = Nimitz                   # '*': every name that starts with it
Akira O-ren = Victory              # or keep a callsign word for good
*prefix HNoMS, HSwMS               # more prefixes to strip
```

It can only point to names that have clips: a base-game ship name, or one of the ship, submarine and shore callsign
words (Bulwark, Sentinel, Victory, Warden, Guardian, Valiant, Resolute, Steadfast, Vigilant, Defiant, Intrepid, Courage,
Shadow, Silent, Deepwater, Barracuda, Castle, Bastion, Harbor, Lighthouse). A word given this way is that ship's alone. A
truly new name needs new clips. Edits apply from the next mission, and the
log says when a line names a ship or voice that does not exist. A ship mod can ship its own `rats-radio-aliases.txt` in
its folder. Details: [docs/name-aliases.md](docs/name-aliases.md).

Interim fix for "contact faded" spam without any mod: Options > Audio > **Report Faded Contacts** > off.
