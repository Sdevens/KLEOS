---
paths:
  - "Assets/_Project/Scripts/Match/**"
  - "Assets/_Project/Scripts/Bots/**"
  - "Assets/_Project/Scripts/Stats/**"
  - "Assets/_Project/Scripts/AI/SoloDirector.cs"
  - "Assets/_Project/Scripts/AI/Minotaur*.cs"
  - "Assets/_Project/Scripts/AI/Boss*.cs"
  - "Assets/_Project/Scripts/Networking/**"
---
# Match flow, solo mode, bots, stats, lag

(Moved from CLAUDE.md; loaded automatically when matching files are touched.)

## Match rules (built)
- `Scripts/Match/MatchManager` (on the `Match` object in Sandbox, host-run): Lobby, Countdown, Playing, Finished. No respawns during a round; last standing wins; a trade is a draw. The arena resets each round.
- The lobby is now the **lobby screen** (`Menus/LobbyScreen`, see "Menus and game navigation"); `UI/MatchHud` only draws the countdown, "Fight!", alive count and winner words. In the lobby state the dead respawn, for practice.
- Eliminated players spectate (`Scripts/CameraRig/SpectatorCamera`).

## Bot players (built)
- Run on TestMap: open `Scenes/TestMap`, Play. For a lobby with no internet press F1 on the title screen and use "Start an offline lobby", then Add/Fill bots and Start match. (Play > Host a match does the same through Relay.)
- `Scripts/Bots`: a bot is the real Player prefab, spawned by the host (`BotSpawner`) and owned by it. Bots count as players for winning. Later they fill empty lobby seats.
- `BotBrain` decides (loot, roam, fight, retreat and heal, deal with satyrs); `BotBody`, `BotMelee` and `BotArcher` act. Difficulty numbers (`BotSkill`: reaction, aim error, parry chance and more) are on the Player prefab's Bot Brain.
- Bots only press the buttons in `PlayerControls`, the same ones a person's keys feed. Any new ability must read its input from `PlayerControls`, and bots should be taught to use it.
- A bot is owned by the host, so `IsOwner` is not "the person at this screen". Use `PlayerIdentity.IsLocalHuman` for camera, UI, cursor and keyboard code.

## Solo mode (built)
- **What solo is:** one human, no bots (`MatchManager.IsSolo`, host). It uses 2 map sections, full mob damage and these rules (`AI/SoloDirector`, constants at the top, nothing changes when the match is not solo). Multiplayer is untouched.
- **Escalation:** mob count x2.0 / x3.2 / none in Trials 1 / 2 / 3 (on top of 4 per character), mob toughness (health and damage) x1.25 / x1.6 / x2.0. From Trial 2 about half the spawns are new kinds (`SoloDirector.PickMob`, loaded by name from `Resources/Mobs`): **Hoplite** (22%, bronze, slow, 150 HP, heavy 22-damage swing; `AI/MobShield`: weapon and arrow hits from within 65 degrees of its front deal 15% damage and bounce; heavy / guard-breaking hits go through at 70% and stagger it; magic and hits from the side or behind ignore the shield, so flank it, heavy-attack it or burn it) and **Harpy** (28%, violet, small, 28 HP, 8.5 m/s, fast 9-damage swing, hit and run: `MobBrain._retreatSeconds` backs it away for 1.8 s after each swing). Solo Trial 2 on the dev panel gave 13 mobs: 6 Spartoi, 3 Hoplite, 3 Harpy.
- **Boss** (`AI/MinotaurBoss`, `BossVisuals`, `BossFight`; prefab `Resources/Mobs/Minotaur`): solo Trial 3 has no other mobs. When the countdown ends the Minotaur stands in the middle of the colosseum, wakes for 3 s (untouchable), then fights. 900 HP, big gray box (the Spartoi body scaled 1.9, brown, shoulders, snout, two horns). It is the Spartoi prefab with `MobBrain.ExternalControl` on (MobBrain keeps state, death and corpse; `MinotaurBoss` does the thinking, `MobHitTarget` asks it `CanBeHurt` / `AdjustDamage`).
  - **Attacks, each with a long warning drawn on the floor that fills up and turns amber to red** (`BossVisuals`): **Cleave** (fan, 4.6 m, 140 degrees, 24 damage, 0.9 s warning; blockable; a **parry stuns it 2.6 s**), **Slam** (circle 4.8 m centred 3.2 m in front, 38 damage, 1.25 s warning, breaks blocks and knocks down: leave the circle or dodge; then a 1.8 s recovery), **Charge** (line 3.2 m wide, 45 m long, 1.2 s warning, the line follows you until 60% then locks; 32 damage and knockdown if it catches you; **if it hits a wall it is stunned 3.4 s**; from 10 m away, 7 m in phase 2+, every 9 s).
  - **Openings:** after a Cleave or Slam recovery, or a stun, it takes **+50% damage** (the boss bar says "OPENING - strike now!"). **Poise:** 3 heavy hits (guard-breaking or staggering, vines count) in a short time stun it 2.4 s, then 8 s immune.
  - **Phases** at 66% and 33% health: it roars (2.2 s, untouchable, shoves anyone close away). Phase 2: faster, more slams. Phase 3: faster still, calls 2 Spartoi, slams 50%, and chains a second Cleave half the time; slam circle +25%.
  - **Boss bar** (`UI/BossHealthBar`): name, phase, health with notches at the phase thresholds, a white "ghost" of recent damage, and a status line (what the current warning is and how to answer it, or OPENING / cannot be hurt).
  - Winning solo = the Minotaur dies (`BossFight.IsDefeated`, `TrialManager` Trial3 sets `_soloWon`; +300 credits, `CreditRewards.BossKill`). If the prefab were missing the old 120 s timer is the fallback.
- **Run summary**: solo runs end on the shared post-match screen (`Menus/PostMatchScreen`: VICTORY or YOUR RUN IS OVER, Minotaur defeated or not, monsters slain, credits, time, Play again). The old `RunSummaryHud` was removed. `TrialManager` still syncs `IsSoloRun`, `RunKills`, `RunTrial`, `RunDuration`.
- **Rebuilding the mobs:** `KLEOS > Build Solo Mobs` (`Editor/SoloMobBuilder`) clones the Spartoi prefab into `Resources/Mobs` (Hoplite, Harpy, Minotaur), makes their tinted materials, gives each its own network id and adds them to `DefaultNetworkPrefabs`.
- **F1 panel, SOLO RUN** (inside TRIALS): "Solo at Trial 1 / 2 / 3" (removes bots, then starts a match there; solo Trial 3 goes straight to the boss), "Spawn the Minotaur in front of me (fights anywhere)", "Skip boss phase" (to the start of the next phase; in phase 3 it kills it) and "Kill the Minotaur", plus a readout of the mob scales and kills.

## Testing a solo run
- TestMap, Play, Play > Solo: that is a solo run (it starts at once, you start in one of 2 sections). Trial 1 is 10 min (F1 timer 0.25x shortens it): about 8 mobs, tougher than multiplayer. "End this step now" until the window, walk into a tunnel, shop at the merchant, and come out in Trial 2: about 13 mobs including shielded Hoplites and fast Harpies. Another window and tunnel, then Trial 3: the Minotaur wakes in the middle.
- Straight to a trial: F1 "Solo at Trial 2" or "Solo at Trial 3".
- Boss fight to try: watch the red shapes. Block or parry a Cleave (a parry staggers it), leave the Slam circle, sidestep the Charge line (lure it into a wall for a long stun), then hit it while the bar says OPENING. At 66% and 33% it roars and is untouchable for 2 s. F1 "Skip boss phase" jumps to the next phase to see them quickly.
- Death: let the boss or mobs kill you (or F1 god mode off, F1 kill): the summary shows trial reached, kills, credits and time.


## Match stats (built)
- `Stats/MatchStats` (host, static) records every match and writes `match_<time>.json` to `Application.persistentDataPath/MatchStats` (`MatchRecord`: winner, length, seconds per trial, kills and mob kills by weapon or spell, damage by weapon, spell or mob, credits earned and spent, items bought, and per player placement, kills, damage, credits, trial reached, killer and weapon, time of death). Reports come from: `PlayerCombat` (weapon name from the item, "Kick", "Bow bash"), `PlayerBow` ("Arrow", "Arrow (headshot)"), `DaggerThrow`, `PlayerMagic.Hurt` (spell name), `MobMelee` and `MinotaurBoss` (mob name), `PlayerCredits` (earned, spent, items bought). Deaths and mob kills are found by `MatchStats.Tick` (called from `MatchManager`); `MatchStats.Begin` runs when the countdown ends and `End` when a round finishes. A divine-fire death is noted in `MatchManager.Smite`.
- The host sends the final table to everyone (`MatchManager.ShowSummaryRpc`, parsed by `Stats/MatchReport`) and tells a victim how they died (`ShowDeathRpc`); the death and post-match screens read `MatchReport`.
- **Bot-only batches** (`Stats/BatchRunner`, F1 panel): runs N bot-only matches back to back (you are an observer: `MatchManager.ObserverMode` keeps the host's person out of the round), at 2x to 12x game speed and shortened trial timers, then writes a summary (`batch_<time>.txt` in the same folder) with averages and totals per weapon, spell and mob. A match is abandoned after 25 real minutes.

## Lag simulation (built)
- `Networking/LagSimulator` drives Unity Transport's own network simulator (editor and development builds only): a delay and jitter on everything this computer sends, and a packet loss percentage both ways. F1 > LAG SIMULATION (also on the title screen, applied to the next connection). It only matters while another computer or editor is connected; a host playing alone has no network, so test with Multiplayer Play Mode and set it on the client.
