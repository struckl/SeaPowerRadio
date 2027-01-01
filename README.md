# Sea Power: R.A.T.S. Radio Net

The interface for radio voices in [Sea Power: Naval Combat in the Missile Age](https://store.steampowered.com/app/1286220/):
radio packs run on it, and other mods can speak through it. It has no voices of its own.

| | |
| --- | --- |
| Questions | [R.A.T.S. Discord](https://discord.gg/CzuHd4f8Yf): help, ideas, talk; the first place to ask |
| Version | `2.0.2` (2027-01-01) |
| Game | Sea Power 0.9.3 (build 261116), the current main version |
| Needs | [Keel](https://steamcommunity.com/sharedfiles/filedetails/?id=3835527459), the mod loader, 0.10.0 or newer, and [R.A.T.S. Rigging](https://steamcommunity.com/sharedfiles/filedetails/?id=3843688859), the part the R.A.T.S. mods share (a copy comes with this mod for now) |
| Voices | [R.A.T.S. Radio - English Male Pack](https://steamcommunity.com/sharedfiles/filedetails/?id=3864626995) (30 voices, about 300 MB) and [English Female Pack](https://steamcommunity.com/sharedfiles/filedetails/?id=3864604906) (13 voices, about 135 MB), Workshop items of their own; the mod offers them on the main menu |
| Get it | [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3826433579) |
| Settings | Options > Audio > R.A.T.S. Radio Net; volume: Options > Keel > Audio; or `BepInEx\config\dev.sewerlabs.seapowerradio.cfg` |
| Bug reports | [R.A.T.S. Discord](https://discord.gg/CzuHd4f8Yf) |
| Video | [YouTube, 1:49](https://youtu.be/pGwOIPXckpY) |
| Source | R.A.T.S. Source License, see `LICENSE` |

![Radio Net in the middle; voice packs, your pack, your mod and the game connect to it](workshop/screenshots/00-main.jpg)

## For modders

- [Make a radio pack](docs/make-a-voice-pack.md): text files and mp3 clips, no code.
- [Speak on the net](docs/rats-bus.md): one call from your own mod, in the unit's voice and callsign.

## Features

- Each unit gets its own voice from the installed voice packs the moment it exists; voices follow the nation (1.4.0).
- Ships and shore units say their in-game name, aircraft their squadron callsign, others a NATO callsign ([details](docs/features.md)).
- The game's voice lines are muted and spoken by the unit that said them; other mods' lines play as before.
- Random voices each mission are switchable; male or female per squadron goes in `squadrons.txt`.
- A radio net on Keel Audio: no call is cut off, warnings speak over the others and louder, then answers to orders, stale calls are dropped, up to three voices overlap (2 to 4 in the config file).
- Messages of a call stay bottom right until it is spoken.
- Speaks the game's contact reports in your units' voices: new, classified and lost contacts, with bearing or track number.
- Speaks the calls of other R.A.T.S. mods in the unit's voice ([docs/rats-bus.md](docs/rats-bus.md)): detailed contact reports, fuel warnings, rescue and why-not answers left Radio and come back soon as small mods.
- Voice packs per country (Options > Audio > R.A.T.S. Radio Net > Voice packs): [docs/voice-packs.md](docs/voice-packs.md).

Full detail: [docs/features.md](docs/features.md).

## Install

1. Install [Keel](https://steamcommunity.com/sharedfiles/filedetails/?id=3835527459), the mod loader
   (subscribe, switch it on in the Mods menu, run its setup once).
2. Subscribe to [R.A.T.S. Radio Net](https://steamcommunity.com/sharedfiles/filedetails/?id=3826433579) on the Workshop;
   Steam offers its required items with it, [Keel](https://steamcommunity.com/sharedfiles/filedetails/?id=3835527459)
   and [R.A.T.S. Rigging](https://steamcommunity.com/sharedfiles/filedetails/?id=3843688859).
3. Start the game: a message on the main menu gets the voices with one click, both packs or only the male one. Your settings from R.A.T.S. Radio stay.
4. Start a mission. `<Sea Power>\BepInEx\LogOutput.log` lists the voice packs and the roster (unit, callsign, voice, nation).

Manual install: unzip the release into `<Sea Power>\Sea Power_Data\StreamingAssets\SeaPowerRadio\`.

## Settings

| Setting | Default | What |
| --- | --- | --- |
| Random voices | on | a fresh mission start shuffles the voices |
| Overlapping voices | on | a new call may start while the last one plays |
| Radio volume | 100 % | on the Keel tab (Options > Keel > Audio) |
| Radio static | 100 % | 0 to 150 % |
| Call volumes | per kind | contacts, combat, warnings, replies, other |
| Voice packs | Auto | per country: pack, game voice or Auto |

- All settings: `<Sea Power>\BepInEx\config\dev.sewerlabs.seapowerradio.cfg`; ship names in `aliases.txt`, squadron gender in `squadrons.txt` (formats in [docs/features.md](docs/features.md)).
- Quick fix for "contact faded" spam without any mod: Options > Audio > Report Faded Contacts > off.

## Building

- Needs the .NET SDK (8+), a Sea Power install and the SeaPowerRigging repo (R.A.T.S. Rigging) next to this one.
- One build for the game's current main version.

```bash
dotnet build src/SeaPowerRadio/SeaPowerRadio.csproj -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Sea Power"
```

Details, voice pipeline and continuing on another PC: [docs/building.md](docs/building.md). Releases:
[docs/workshop.md](docs/workshop.md);
game internals: [docs/how-it-works.md](docs/how-it-works.md).

## Credits and license

- Code and voices: [R.A.T.S. Source License](LICENSE); read it, fork it, send fixes; no re-uploads, no reuse in other projects. Releases before 2026-11-18 stay MIT (code) and CC BY 4.0 (voices).
- Voices are pre-rendered with [Chatterbox](https://github.com/resemble-ai/chatterbox) (MIT) from speakers of the CSTR VCTK Corpus, licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/); credits in [VOICES-LICENSE.md](VOICES-LICENSE.md).
- Corpus: Yamagishi, Veaux, MacDonald (2019). *CSTR VCTK Corpus (version 0.92)*, University of Edinburgh, https://doi.org/10.7488/ds/2645.
- Radio chain from [Ratten Chatter](https://github.com/struckl/RattenChatter); word alignment with wav2vec2-base-960h (Apache-2.0).
- Built on [BepInEx](https://github.com/BepInEx/BepInEx), [HarmonyX](https://github.com/BepInEx/HarmonyX) and [Anchor Chain](https://github.com/SeaPower-Modders/AnchorChain).
- Works with [R.A.T.S. Topo](https://github.com/struckl/SeaPowerTopo) and [R.A.T.S. Pop-Out](https://github.com/struckl/SeaPowerPopOut). No game files are changed.
- Not affiliated with Triassic Games or MicroProse.
