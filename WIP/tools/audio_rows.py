# Audio placeholder rows for the registry: (id, category, impact, used_in, ext, stand_in, spec, prompt)
import os
FOLDER = {"Sound effect": "Audio", "Music": "Audio", "Ambience": "Audio"}
HERE = os.path.dirname(os.path.abspath(__file__))
STANDIN = os.path.join(HERE, "..", "..", "Assets", "_Project", "Resources", "Audio", "StandIn")
EXT = ".ogg"
SFX_SPEC = "Mono, 44.1 or 48 kHz, OGG or WAV, trimmed to the first transient, no reverb tail baked in (the game adds space), peak -3 dBFS. A folder of 3-6 takes = random variations."
LOOP_SPEC = "Stereo, 44.1 kHz OGG, seamless loop, 60-120 s, peak -6 dBFS, no sudden events in the first or last second."
MUSIC_SPEC = "Stereo, 44.1 kHz OGG, 2-4 min, ancient Greek instruments (lyre/kithara, aulos, frame drums, bronze horn) with a light orchestral bed; loopable unless noted."

# id: (impact, used in, what it should sound like)
SFX = {
 "sfx_footstep_grass": (4, "Footsteps on grass (Audio/FootstepAudio)", "single soft footstep in leather sandals on dry grass"),
 "sfx_footstep_stone": (4, "Footsteps on paving and buildings", "single footstep in leather sandals on worn marble paving"),
 "sfx_footstep_dirt": (4, "Footsteps on roads and earth", "single footstep in leather sandals on a packed dirt road"),
 "sfx_footstep_sand": (3, "Footsteps on sand and beaches", "single footstep in sandals on soft dry sand"),
 "sfx_footstep_wood": (2, "Footsteps on wood (floors, carts, crates)", "single footstep in sandals on old wooden planks"),
 "sfx_land": (3, "Landing after a jump or fall", "body landing on its feet on earth, soft thud with cloth rustle"),
 "sfx_dodge": (4, "Dodge roll (Combat/CombatSounds)", "quick dodge roll, cloth whoosh and a scuff on the ground"),
 "sfx_mantle": (2, "Mantle and vault (Player/PlayerTraversal)", "climbing up onto a stone ledge, hands slap stone, grunt-free"),
 "sfx_ladder": (2, "Ladder rungs while climbing", "hand and foot on a wooden ladder rung, single creak"),
 "sfx_swing_light": (5, "Light weapon swings", "fast sword swing whoosh through air, bright and short"),
 "sfx_swing_heavy": (5, "Heavy swings, charges, the Minotaur's cleave", "heavy two-handed weapon swing, deep long whoosh"),
 "sfx_hit_flesh": (5, "Melee hits on players, bots and mobs", "sword hit on a body with leather armor, punchy, not gory"),
 "sfx_hit_heavy": (5, "Heavy hits, guard breaks", "heavy weapon impact on a body, big low thump with leather crunch"),
 "sfx_block": (5, "Blocked hits (melee and arrows)", "bronze sword blocked by another blade, metallic clang"),
 "sfx_parry": (5, "Parries", "perfect parry, sharp ringing bronze clang with a bright shimmer"),
 "sfx_kick": (3, "Kick hits", "kick to a shield or chest, dull heavy thump"),
 "sfx_weapon_draw": (3, "Drawing a weapon", "drawing a short bronze sword from a leather scabbard"),
 "sfx_weapon_stow": (2, "Putting a weapon away", "sliding a sword into a leather scabbard with a belt buckle tap"),
 "sfx_dagger_throw": (3, "Dagger throw", "thrown dagger spinning through the air, quick whirr"),
 "sfx_bow_draw": (3, "Drawing the bow", "wooden recurve bow being drawn, string and wood creak"),
 "sfx_bow_release": (5, "Arrow loosed (Combat/BowSounds)", "bow string release and arrow whoosh, crisp twang"),
 "sfx_arrow_hit_flesh": (4, "Arrow hits a body", "arrow thudding into a body with leather armor"),
 "sfx_arrow_hit_wood": (2, "Arrow hits wood", "arrow thunking into a wooden post"),
 "sfx_arrow_hit_stone": (3, "Arrow hits stone or misses", "arrow clattering off stone and dropping"),
 "sfx_axe_chop": (4, "Chopping trees", "hand axe biting into a living tree trunk, woody chunk"),
 "sfx_tree_fall": (3, "A tree falling", "small tree cracking and crashing down through branches onto grass"),
 "sfx_pickup": (4, "Picking up items (Inventory/PouchSwoosh)", "small item tucked into a leather pouch, soft and satisfying"),
 "sfx_equip_armor": (2, "Putting on armor", "leather armor strapped on, buckles and creaks"),
 "sfx_chest_open": (4, "Opening a chest (Loot/LootChest)", "heavy wooden chest lid creaking open with a metal latch"),
 "sfx_craft_start": (3, "Crafting starts (Crafting/PlayerCrafting)", "hands working with wood, string and metal scraps, short"),
 "sfx_craft_done": (3, "Crafting done", "small item finished, a satisfying tap and a soft chime"),
 "sfx_heal": (3, "Healing", "warm soft herbal healing shimmer with a breath"),
 "sfx_door": (1, "Doors (tunnel inner door)", "heavy stone door grinding open"),
 "sfx_sigil_equip": (3, "Equipping a sigil", "carved stone sigil awakening, low stone hum and a bright magical ping"),
 "sfx_spell_fire": (4, "Hephaestus Forge Fire beam", "roaring flamethrower burst from a forge, crackling"),
 "sfx_spell_lightning": (4, "Zeus Thunder beam", "crackling continuous electric arc with sharp zaps"),
 "sfx_spell_sunbolt": (4, "Apollo Sun Bolt", "bright golden magic bolt launched, airy whoosh with shimmer"),
 "sfx_spell_silver_arrow": (3, "Artemis Silver Arrow", "silvery magical arrow, crystalline whistle"),
 "sfx_spell_blink": (3, "Hermes Swift Step", "instant teleport, quick wing flutter and air pop"),
 "sfx_spell_vines": (3, "Demeter Grasping Vines", "vines bursting out of the ground and tightening, creaking leaves"),
 "sfx_spell_vines_burn": (3, "Fire on vines", "dry vines catching fire with a whoosh and crackle"),
 "sfx_spell_wave": (3, "Poseidon Tidal Wave", "wall of seawater crashing forward"),
 "sfx_spell_drain": (3, "Hades Soul Drain", "dark ghostly suction, whispering souls"),
 "sfx_spell_aegis": (3, "Athena Aegis", "bronze shield of light snapping up, resonant hum"),
 "sfx_spell_warcry": (3, "Ares War Cry", "deep martial war shout with a metallic ring"),
 "sfx_spell_impact": (3, "Spell bolts hitting", "magical bolt impact, sparkly thump"),
 "sfx_spell_fizzle": (2, "Spell refused (no ichor, cooldown)", "magic fizzling out, small sad sizzle"),
 "sfx_spartoi_rattle": (4, "Spartoi idle (AI/MobSounds)", "skeleton bones rattling, dry and clicky"),
 "sfx_spartoi_swing": (3, "Spartoi attack", "bony arm swinging a rusty blade, rattle and whoosh"),
 "sfx_spartoi_hurt": (3, "Spartoi staggered", "bones cracking under a hit"),
 "sfx_spartoi_death": (4, "Spartoi dies", "skeleton collapsing into a pile of bones"),
 "sfx_hoplite_swing": (3, "Hoplite and Minotaur swings", "heavy bronze spear swing, armor clank"),
 "sfx_hoplite_shield": (3, "Hoplite shield blocks", "weapon bouncing off a big bronze shield, deep gong-like clang"),
 "sfx_harpy_screech": (3, "Harpy attack and death", "harpy screech, shrill bird-woman cry, not too long"),
 "sfx_satyr_flee": (2, "Satyr runs away", "goat hooves scampering and a startled bleat-laugh"),
 "sfx_minotaur_roar": (5, "Minotaur wakes and changes phase", "huge bull-man roar echoing in a stone arena"),
 "sfx_minotaur_slam": (4, "Minotaur slam", "giant fists slamming stone ground, debris"),
 "sfx_minotaur_charge": (4, "Minotaur charge", "massive bull charging, snort and thundering hooves"),
 "sfx_minotaur_step": (3, "Minotaur footsteps", "single heavy hoof step on sand over stone"),
 "sfx_minotaur_stun": (3, "Minotaur stunned", "huge creature dazed, groan with ringing"),
 "sfx_signal_thunder": (2, "Zeus challenge signal", "distant thunderclap rolling across hills"),
 "sfx_signal_horn": (2, "Ares challenge signal", "ancient bronze war horn call heard from afar"),
 "sfx_signal_owl": (2, "Athena challenge signal", "owl hooting, clear, slightly echoing"),
 "sfx_signal_wail": (2, "Hades challenge signal", "ghostly wail rising from below ground"),
 "sfx_signal_chime": (2, "Hermes and Apollo signals", "bright bronze chimes in the wind"),
 "sfx_signal_bellows": (2, "Hephaestus challenge signal", "great forge bellows breathing and hammer on anvil"),
 "sfx_signal_splash": (2, "Poseidon challenge signal", "fountain erupting with a big splash"),
 "sfx_thunder": (3, "Storm thunder (World/SkyVisuals)", "close thunderclap, sharp crack then a long rumble"),
 "sfx_gates_open": (4, "Gates open (entry window)", "huge stone gates grinding open with a bronze horn call"),
 "sfx_trial_start": (4, "A trial begins", "deep ceremonial gong strike with drums"),
 "sfx_countdown_tick": (3, "Countdown ticks", "short wooden tick, clear"),
 "sfx_victory": (4, "You win", "triumphant short fanfare on lyre and bronze horns, 4 s"),
 "sfx_defeat": (4, "You lose", "sad short lament on lyre, 4 s"),
 "sfx_player_death": (4, "Someone dies", "funeral bell toll, single, slightly far"),
 "sfx_credits": (3, "Credits gained", "a few bronze coins clinking into a purse"),
 "sfx_merchant_trade": (3, "Merchant opens and trades", "coins on a wooden counter, cloth rustle"),
 "sfx_book_open": (2, "Journal opens", "old parchment book opening"),
 "sfx_book_close": (2, "Journal closes", "old book closing softly"),
 "sfx_ui_click": (4, "Button presses (Audio/UiSounds)", "soft stone-and-wood UI click"),
 "sfx_ui_hover": (3, "Pointer over a button", "very soft tick, almost subliminal"),
 "sfx_ui_open": (3, "A menu opens", "parchment unrolling, short"),
 "sfx_ui_close": (3, "A menu closes", "parchment rolling up, short"),
 "sfx_ui_back": (2, "Back in menus", "soft downward wooden tap"),
 "sfx_ui_confirm": (3, "Confirm", "warm bronze confirmation chime"),
 "sfx_ui_error": (2, "Refused action", "dull muted stone knock"),
 "sfx_ui_toggle": (2, "Toggles", "small wooden switch click"),
}
AMB = {
 "amb_wind": (4, "Everywhere outside, stronger high up and in storms", "warm Mediterranean breeze over hills, gentle gusts"),
 "amb_birds": (4, "Outskirts by day", "Mediterranean countryside birds, larks and sparrows, sparse"),
 "amb_cicadas": (3, "Outskirts in hot daylight", "summer cicadas in olive groves, shimmering"),
 "amb_crickets": (4, "Night", "crickets at night in a dry meadow, calm"),
 "amb_sea": (3, "Near the cliffs and coast", "waves breaking at the foot of cliffs, distant"),
 "amb_rain": (4, "Storms", "steady heavy rain on stone and earth"),
 "amb_city": (3, "Inside the abandoned city", "empty ancient town: wind through doorways, a shutter knocking, crows"),
 "amb_colosseum": (3, "The colosseum", "huge empty stone arena, hollow wind, faint echoes"),
 "amb_tunnel": (4, "Hidden tunnels and the labyrinth", "deep stone labyrinth, low rumble, water drips, distant echoes"),
}
MUSIC = {
 "music_menu": (5, "Title screen", "calm heroic Greek theme on solo lyre over a soft drone, Dorian mode, 72 bpm, inviting"),
 "music_explore": (5, "Exploring by day (plays, then rests)", "light adventurous lyre and aulos melody, Dorian, 84 bpm, sparse, not looped - plays once"),
 "music_night": (4, "Exploring at night", "quiet mysterious night music, slow lyre, Aeolian, 60 bpm, lots of space"),
 "music_combat": (5, "Fighting (an enemy within 18 m)", "driving battle music, frame drums and bronze horns, Phrygian, 132 bpm, urgent but not frantic"),
 "music_labyrinth": (4, "Inside the tunnels", "ominous labyrinth ambience music, low drones, distant plucks, slow drum like footsteps, 50 bpm"),
 "music_colosseum": (5, "Trial 3 in the colosseum", "epic arena music, war drums and long horn lines, Aeolian, 110 bpm, crowd-less grandeur"),
 "music_boss": (5, "The Minotaur fight", "heavy epic boss battle, pounding drums, roaring brass, Phrygian, 144 bpm"),
}

def standin(i, synth):
    d = os.path.join(STANDIN, i)
    if os.path.isdir(d) and any(f.endswith(".ogg") for f in os.listdir(d)):
        n = len([f for f in os.listdir(d) if f.endswith(".ogg")])
        return "Kenney CC0 (%d take%s, Resources/Audio/StandIn/%s)" % (n, "" if n == 1 else "s", i)
    return synth

rows = []
for i, (imp, used, what) in SFX.items():
    rows.append((i, "Sound effect", imp, used, EXT, standin(i, "Code synth (Audio/SynthLibrary)"), SFX_SPEC,
                 "Sound effect: " + what + ". Ancient Greek fantasy game, stylized, clean, 0.2-1.5 s, no music, no voice."))
for i, (imp, used, what) in AMB.items():
    rows.append((i, "Ambience", imp, used, EXT, "Code synth loop (Audio/AmbienceSynth)", LOOP_SPEC,
                 "Ambience loop: " + what + ". Seamless loop, no music, no voices, 90 s."))
for i, (imp, used, what) in MUSIC.items():
    rows.append((i, "Music", imp, used, EXT, "Code-composed (Audio/MusicSynth)", MUSIC_SPEC,
                 "Instrumental game music: " + what + ". Ancient Greek mythology, cute but epic, no vocals."))
