# The Fates: narration files

- `FatesScript.txt` is the whole narrator script: one line per row, columns separated by TABS
  (id, event, speaker, audience, priority, text, delivery, goal). Edit it in any spreadsheet or text editor.
- KLEOS > The Fates > Export Voice Script (CSV) writes `Narration/FatesVoiceScript.csv` in the project folder
  (outside Assets): one row per audio file to record, with the exact file name in the `file` column.

## Where recordings go (picked up automatically, .wav, .ogg or .mp3)

| Speaker | File |
|---|---|
| Clotho | `Clotho/<line id>.wav`, e.g. `Clotho/TRIAL1_BEGIN_01.wav` |
| Lachesis | `Lachesis/<line id>.wav`, e.g. `Lachesis/LABYRINTH_OPEN_02.wav` |
| Atropos | `Atropos/<line id>.wav`, e.g. `Atropos/DEATH_ANY_03.wav` |
| All three | `Chorus/<line id>_Clotho.wav`, `Chorus/<line id>_Lachesis.wav`, `Chorus/<line id>_Atropos.wav` (the game overlaps them), or one mixed `Chorus/<line id>.wav` |

A line with no file shows its subtitle with a soft hum. KLEOS > The Fates > List Missing Voice Files lists what is
still to record.
