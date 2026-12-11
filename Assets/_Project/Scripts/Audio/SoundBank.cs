using System;
using System.Collections.Generic;
using UnityEngine;

namespace SurvivalGame.Audio
{
    /// <summary>
    /// Every sound event of the game: its id (the placeholder registry id), the mixer bus it plays on, loudness,
    /// pitch variety, how far it carries and the synthesized stand-in used when no file exists. Clips are looked up in
    /// this order: a final file at Replace/Audio/&lt;id&gt; (registry), a stand-in file in Resources/Audio/StandIn/&lt;id&gt;
    /// (free CC0 packs, see LICENSES.md), then the synth. Add a sound: a line here, a row in the registry.
    /// </summary>
    public static class SoundBank
    {
        public sealed class Def
        {
            public string Id;
            public SoundBus Bus;
            public float Volume;
            public float PitchVariety;
            public float Range;
            public Func<AudioClip> Synth;
        }

        private static Dictionary<string, Def> _defs;

        public static Def Get(string id)
        {
            if (_defs == null)
            {
                Build();
            }

            return id != null && _defs.TryGetValue(id, out Def def) ? def : null;
        }

        public static IEnumerable<Def> All
        {
            get
            {
                if (_defs == null)
                {
                    Build();
                }

                return _defs.Values;
            }
        }

        private static void Add(string id, SoundBus bus, float volume, float pitch, float range, Func<AudioClip> synth = null)
        {
            _defs[id] = new Def { Id = id, Bus = bus, Volume = volume, PitchVariety = pitch, Range = range, Synth = synth };
        }

        private static void Build()
        {
            _defs = new Dictionary<string, Def>();
            const SoundBus E = SoundBus.Effects;
            const SoundBus U = SoundBus.UI;

            // Movement
            Add("sfx_footstep_grass", E, 0.32f, 0.12f, 22f, () => SynthLibrary.Stomp);
            Add("sfx_footstep_stone", E, 0.32f, 0.12f, 22f, () => SynthLibrary.Stomp);
            Add("sfx_footstep_wood", E, 0.34f, 0.12f, 22f, () => SynthLibrary.Stomp);
            Add("sfx_footstep_dirt", E, 0.32f, 0.12f, 22f, () => SynthLibrary.Stomp);
            Add("sfx_footstep_sand", E, 0.3f, 0.12f, 22f, () => SynthLibrary.Stomp);
            Add("sfx_land", E, 0.5f, 0.1f, 25f, () => SynthLibrary.Stomp);
            Add("sfx_dodge", E, 0.45f, 0.1f, 25f, () => SynthLibrary.Dodge);
            Add("sfx_mantle", E, 0.4f, 0.1f, 20f, () => SynthLibrary.Dodge);
            Add("sfx_ladder", E, 0.35f, 0.15f, 20f, () => SynthLibrary.Ladder);

            // Melee
            Add("sfx_swing_light", E, 0.45f, 0.12f, 30f, () => SynthLibrary.Whoosh);
            Add("sfx_swing_heavy", E, 0.6f, 0.08f, 35f, () => SynthLibrary.HeavyWhoosh);
            Add("sfx_hit_flesh", E, 0.8f, 0.1f, 40f);
            Add("sfx_hit_heavy", E, 0.9f, 0.08f, 45f);
            Add("sfx_block", E, 0.75f, 0.1f, 40f);
            Add("sfx_parry", E, 0.9f, 0.06f, 50f);
            Add("sfx_kick", E, 0.75f, 0.1f, 35f);
            Add("sfx_weapon_draw", E, 0.4f, 0.1f, 18f);
            Add("sfx_weapon_stow", E, 0.35f, 0.1f, 18f);
            Add("sfx_dagger_throw", E, 0.5f, 0.1f, 30f, () => SynthLibrary.Whoosh);

            // Bow
            Add("sfx_bow_draw", E, 0.45f, 0.08f, 25f);
            Add("sfx_bow_release", E, 0.65f, 0.08f, 45f, () => SynthLibrary.Twang);
            Add("sfx_arrow_hit_flesh", E, 0.75f, 0.1f, 40f);
            Add("sfx_arrow_hit_wood", E, 0.65f, 0.1f, 40f);
            Add("sfx_arrow_hit_stone", E, 0.6f, 0.12f, 40f);

            // World and items
            Add("sfx_axe_chop", E, 0.75f, 0.1f, 45f);
            Add("sfx_tree_fall", E, 0.9f, 0.08f, 70f);
            Add("sfx_pickup", E, 0.5f, 0.1f, 15f);
            Add("sfx_equip_armor", E, 0.55f, 0.1f, 15f);
            Add("sfx_chest_open", E, 0.7f, 0.06f, 30f);
            Add("sfx_craft_start", E, 0.5f, 0.08f, 15f);
            Add("sfx_craft_done", E, 0.6f, 0.06f, 15f);
            Add("sfx_heal", E, 0.55f, 0.03f, 20f, () => SynthLibrary.Heal);
            Add("sfx_door", E, 0.7f, 0.08f, 35f);
            Add("sfx_sigil_equip", E, 0.55f, 0.04f, 20f, () => SynthLibrary.Chime);

            // Magic
            Add("sfx_spell_fire", E, 0.6f, 0.05f, 45f, () => SynthLibrary.Fire);
            Add("sfx_spell_lightning", E, 0.85f, 0.08f, 90f, () => SynthLibrary.Lightning);
            Add("sfx_spell_sunbolt", E, 0.6f, 0.08f, 50f, () => SynthLibrary.SunBolt);
            Add("sfx_spell_silver_arrow", E, 0.6f, 0.08f, 50f, () => SynthLibrary.SunBolt);
            Add("sfx_spell_blink", E, 0.6f, 0.05f, 35f, () => SynthLibrary.Blink);
            Add("sfx_spell_vines", E, 0.65f, 0.06f, 40f, () => SynthLibrary.Vines);
            Add("sfx_spell_vines_burn", E, 0.75f, 0.06f, 50f, () => SynthLibrary.Fire);
            Add("sfx_spell_wave", E, 0.8f, 0.05f, 60f, () => SynthLibrary.Wave);
            Add("sfx_spell_drain", E, 0.6f, 0.05f, 40f, () => SynthLibrary.Drain);
            Add("sfx_spell_aegis", E, 0.6f, 0.04f, 35f, () => SynthLibrary.Shield);
            Add("sfx_spell_warcry", E, 0.8f, 0.05f, 60f, () => SynthLibrary.WarCry);
            Add("sfx_spell_impact", E, 0.55f, 0.1f, 40f, () => SynthLibrary.Impact);
            Add("sfx_spell_fizzle", E, 0.4f, 0.05f, 15f, () => SynthLibrary.Dodge);

            // Creatures
            Add("sfx_spartoi_rattle", E, 0.5f, 0.15f, 30f);
            Add("sfx_spartoi_swing", E, 0.5f, 0.12f, 30f, () => SynthLibrary.Whoosh);
            Add("sfx_spartoi_hurt", E, 0.65f, 0.12f, 35f);
            Add("sfx_spartoi_death", E, 0.8f, 0.1f, 45f);
            Add("sfx_hoplite_swing", E, 0.6f, 0.08f, 35f, () => SynthLibrary.HeavyWhoosh);
            Add("sfx_hoplite_shield", E, 0.85f, 0.08f, 45f);
            Add("sfx_harpy_screech", E, 0.6f, 0.12f, 55f, () => SynthLibrary.Screech);
            Add("sfx_satyr_flee", E, 0.6f, 0.08f, 45f, () => SynthLibrary.Chime);
            Add("sfx_minotaur_roar", E, 1f, 0.04f, 160f, () => SynthLibrary.Roar);
            Add("sfx_minotaur_slam", E, 1f, 0.05f, 90f, () => SynthLibrary.Boom);
            Add("sfx_minotaur_charge", E, 0.9f, 0.05f, 90f, () => SynthLibrary.Growl);
            Add("sfx_minotaur_step", E, 0.7f, 0.08f, 60f, () => SynthLibrary.Stomp);
            Add("sfx_minotaur_stun", E, 0.8f, 0.04f, 70f, () => SynthLibrary.Bell);

            // Signals, weather, the match
            Add("sfx_signal_thunder", E, 1f, 0.05f, 1600f, () => SynthLibrary.Thunder);
            Add("sfx_signal_horn", E, 0.9f, 0.02f, 1600f, () => SynthLibrary.Horn);
            Add("sfx_signal_owl", E, 0.9f, 0.04f, 1600f, () => SynthLibrary.Owl);
            Add("sfx_signal_wail", E, 0.9f, 0.04f, 1600f, () => SynthLibrary.Wail);
            Add("sfx_signal_chime", E, 0.9f, 0.02f, 1600f, () => SynthLibrary.Chime);
            Add("sfx_signal_bellows", E, 0.7f, 0.05f, 60f, () => SynthLibrary.Bellows);
            Add("sfx_signal_splash", E, 0.8f, 0.05f, 1600f, () => SynthLibrary.Splash);
            Add("sfx_thunder", E, 0.9f, 0.1f, 0f, () => SynthLibrary.Thunder);
            Add("sfx_gates_open", U, 0.8f, 0f, 0f, () => SynthLibrary.Horn);
            Add("sfx_trial_start", U, 0.75f, 0f, 0f, () => SynthLibrary.Gong);
            Add("sfx_countdown_tick", U, 0.6f, 0f, 0f, () => SynthLibrary.Bell);
            Add("sfx_victory", U, 0.8f, 0f, 0f, () => SynthLibrary.Fanfare);
            Add("sfx_defeat", U, 0.75f, 0f, 0f, () => SynthLibrary.Lament);
            Add("sfx_player_death", E, 0.8f, 0.05f, 50f, () => SynthLibrary.Death);
            Add("sfx_credits", U, 0.45f, 0.06f, 0f);
            Add("sfx_merchant_trade", U, 0.6f, 0.06f, 0f);
            Add("sfx_book_open", U, 0.5f, 0.06f, 0f);
            Add("sfx_book_close", U, 0.5f, 0.06f, 0f);

            // Interface
            Add("sfx_ui_click", U, 0.45f, 0.04f, 0f);
            Add("sfx_ui_hover", U, 0.18f, 0.04f, 0f);
            Add("sfx_ui_open", U, 0.45f, 0.03f, 0f);
            Add("sfx_ui_close", U, 0.45f, 0.03f, 0f);
            Add("sfx_ui_back", U, 0.4f, 0.03f, 0f);
            Add("sfx_ui_confirm", U, 0.5f, 0.02f, 0f);
            Add("sfx_ui_error", U, 0.45f, 0.02f, 0f);
            Add("sfx_ui_toggle", U, 0.4f, 0.03f, 0f);
        }
    }
}
