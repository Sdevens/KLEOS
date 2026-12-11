# Work in progress (not compiled)

This folder is outside `Assets/`, so Unity ignores it. It keeps drafts safe in git until they are finished.

## audio/ (audio foundation draft, `SurvivalGame.Audio`)
Move into `Assets/_Project/Scripts/Audio/` when the audio work continues. Not yet compiled or tested.
- `SoundBus.cs`: the mixer groups (Music, Ambience, Effects, UI, Voice).
- `GameAudio.cs`: loads `Resources/Audio/KleosMixer` and applies the volume settings. It needs
  `GameSettings.Ambience` and `GameSettings.UiVolume` (not added yet), and adds `SfxPool`, `AmbienceDirector`,
  `MusicDirector` and `UiSounds` (the last three are not written yet).
- `Sfx.cs`, `SfxPool.cs`: play a sound event by id from a pool of reused sources (final file, then CC0 stand-in,
  then synth).
- `SoundBank.cs`: every sound event id with bus, loudness, pitch variety, range and synth stand-in.
- `SynthLibrary.cs`: code-made stand-in sounds. It calls `SynthSounds.Make(name, seconds, wave)`, so
  `World/SynthSounds.Get` must be made public under that name first.

## tools/ (Python helpers)
- `copy_standins.py <download folder> <Assets/_Project/Resources/Audio/StandIn>`: copies the chosen Kenney CC0 files
  (Impact Sounds, RPG Audio, Interface Sounds, unzipped as `x_impact-sounds`, `x_rpg-audio`, `x_interface-sounds`)
  into one folder per sound id, plus their license files. Packs: https://kenney.nl/assets/impact-sounds,
  /rpg-audio, /interface-sounds. Only Kenney packs are used (see LICENSES.md).
- `build_registry.py <Registry.txt>` with `visual_rows.py` (and later `audio_rows.py`): regenerates
  `Assets/_Project/Resources/Placeholders/Registry.txt`.
