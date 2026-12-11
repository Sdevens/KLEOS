# Helper scripts (not compiled)

This folder is outside `Assets/`, so Unity ignores it. The audio draft that used to live here is now in
`Assets/_Project/Scripts/Audio/` (finished and compiled).

## tools/ (Python helpers)
- `copy_standins.py <download folder> <Assets/_Project/Resources/Audio/StandIn>`: copies the chosen Kenney CC0 files
  (Impact Sounds, RPG Audio, Interface Sounds, unzipped as `x_impact-sounds`, `x_rpg-audio`, `x_interface-sounds`)
  into one folder per sound id, plus their license files. Packs: https://kenney.nl/assets/impact-sounds,
  /rpg-audio, /interface-sounds. Only Kenney packs are used (see LICENSES.md). Run Python with `-I`.
- `build_registry.py <Registry.txt>` with `visual_rows.py` and `audio_rows.py`: regenerates
  `Assets/_Project/Resources/Placeholders/Registry.txt` (then KLEOS > Placeholders > Generate PLACEHOLDERS.md).
