# Make a radio pack

A radio pack is a folder with a few text files and your mp3 clips. No code. R.A.T.S. Radio Net finds it, gives its voices to
the units and puts the calls on the net.

## The folder

```text
MyRadioPack/
  _info.ini              the game's mod file (name, description)
  voices/
    voicepack.ini        what the pack is
    personas.txt         who speaks
    catalog.txt          what they can say
    stockmap.txt         which game line plays which phrase
    my_voice_01/         one folder of clips per voice
      SpeedUpStandard_1.mp3
```

- Where: `Sea Power_Data/StreamingAssets/` while you build it, a Workshop item when it is done.
- On the Workshop, set R.A.T.S. Radio Net as a required item.
- Text files are UTF-8; lines that start with `#` are comments.

## voicepack.ini

```ini
[Pack]
Id=my-pack
Name=My radio pack
Language=en
Nations=US
Version=1.0.0
MinBaseVersion=2.0.0
```

| Key | What |
| --- | --- |
| `Id` | unique name of the pack; two folders with the same Id are one pack with the voices of both |
| `Name` | what players see in the options |
| `Language` | `en`; other languages load too, but numbers and callsigns are put together the English way for now |
| `Nations` | the game's nation ids the pack speaks for; players can choose another pack per country |
| `MinBaseVersion` | the oldest Radio Net the pack works with |

## personas.txt: who speaks

`id|language|gender|accent`, one voice per line. The id is the folder of its clips, gender is `m` or `f`, the accent is a word of your choice.

```text
my_voice_01|en|m|us
```

## stockmap.txt: from the game's line to your phrase

`game line|phrase|number`. `-` as the number means the line has none.

```text
Affirmative|Affirmative|-
SetSpeed_Ahead_Standard|SpeedUpStandard|-
```

- A game line that is not in the file plays in the game's own voice.
- `-` as the phrase means: say nothing for this line.
- The game's lines: [stock-voice-events.md](stock-voice-events.md). Radio Net also writes each one it hears to `BepInEx/LogOutput.log` (`[stock-voice]`).
- Without this file the pack uses the map of the English packs, when one is installed.

## catalog.txt: what your voices can say

`phrase|variant|slot|has _a|has _b|priority|role`.

```text
Affirmative|1|-|0|0|7|reply
Affirmative|2|-|0|0|7|reply
SpeedUpStandard|1|-|0|0|6|reply
```

- The clips are `<phrase>_<variant>.mp3`: `Affirmative_1.mp3`, `Affirmative_2.mp3`. Radio Net does not repeat the same take twice in a row.
- Role: `reply` (an answer to an order), `alert` (urgent, speaks next) or `report` (background).
- Priority: a smaller number is more urgent.
- Lines with a number use a slot (such as `brg` for a bearing) and clips for the part before (`_a`) and after (`_b`) the number.
  The English packs are the full example, clips included.

## Phrases with a fixed name

Radio Net picks these itself, from what the unit really does. Use exactly these names:

| Order | Phrases |
| --- | --- |
| Ahead one third, two thirds, standard | `SpeedUpOneThird`, `SpeedUpTwoThirds`, `SpeedUpStandard`; slower: `SpeedDownOneThird`, `SpeedDownTwoThirds`, `SpeedDownStandard` |
| Ahead full, or faster when the lines above are missing | `SetSpeedFull`, variant 1 "ahead full", variant 2 "increasing speed" |
| Slower, when the lines above are missing | `SetSpeedSlow` |
| The speed it already has | `Confirmed` |
| New altitude (slot `alt`) | `SetAltitude`, variant 1 climbing, 2 leveling off, 3 descending |
| Launch from a ship or submarine | `AshmAway` (variant 1 Harpoon, 2 other anti-ship missile), `AsumAway` (torpedo), `SamAway` (other missile) |

The game line still has to be in `stockmap.txt`.

## Optional files

| File | What |
| --- | --- |
| `names.txt` | ship and squadron names your voices can say: `key\|name in the game\|unit or squadron\|voices` |
| `accents.txt` | which accents a nation uses, best first: `US\|us,ca` |

Without `names.txt` units use generated callsigns.

- Their clips are `cs_<word>.mp3` in the voice's folder, such as `cs_intrepid.mp3` (ships) or `cs_viper.mp3` (fighters).
- A missing one is written to the log, and the call goes out without the callsign.

## Try it

1. Start the game with Keel, Rigging and Radio Net on.
2. `BepInEx/LogOutput.log` shows your pack: `Voice pack 'my-pack' ...: 1 personas ...`, and says what is wrong with a file.
3. Options > Audio > R.A.T.S. Radio Net > Voice packs: choose it for a country, then start a mission.
4. With the two files above, order a US ship from slower to Ahead Standard: your clip plays.

Questions, or a pack to show: [R.A.T.S. Discord](https://discord.gg/CzuHd4f8Yf).

Your own mod should speak on the net? See [rats-bus.md](rats-bus.md).
