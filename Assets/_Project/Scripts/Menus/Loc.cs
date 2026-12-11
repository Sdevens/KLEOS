using System.Collections.Generic;

namespace SurvivalGame.Menus
{
    /// <summary>
    /// Every word the menus show lives here, under a key. To translate the game, add another table
    /// and point <see cref="Table"/> at it; no screen holds its own text.
    /// </summary>
    public static class Loc
    {
        private static readonly Dictionary<string, string> English = new Dictionary<string, string>
        {
            // Main menu
            { "title", "KLEOS" },
            { "title.sub", "Glory is all that remains" },
            { "main.play", "Play" },
            { "main.practice", "Practice" },
            { "main.settings", "Settings" },
            { "main.profile", "Profile" },
            { "main.credits", "Credits" },
            { "main.quit", "Quit" },
            { "main.version", "Early build - gray box" },

            // Play
            { "play.title", "Play" },
            { "play.solo", "Solo" },
            { "play.solo.hint", "You against the mobs and the Minotaur." },
            { "play.host", "Host a match" },
            { "play.host.hint", "Create a lobby and share the join code with friends." },
            { "play.join", "Join a match" },
            { "play.join.hint", "Enter a friend's join code." },
            { "play.quick", "Quick match" },
            { "play.quick.hint", "Coming soon: find a match automatically." },

            // Join
            { "join.title", "Join a match" },
            { "join.prompt", "Enter the join code" },
            { "join.placeholder", "CODE" },
            { "join.go", "Join" },
            { "join.empty", "Type a join code first." },
            { "join.connecting", "Connecting..." },
            { "join.failed", "Could not connect: {0}" },
            { "host.creating", "Creating the room..." },
            { "host.failed", "Could not create the room: {0}" },

            // Lobby
            { "lobby.title", "Lobby" },
            { "lobby.code", "Join code" },
            { "lobby.copy", "Copy" },
            { "lobby.copied", "Copied!" },
            { "lobby.players", "Players" },
            { "lobby.ready", "Ready" },
            { "lobby.notready", "Not ready" },
            { "lobby.bot", "bot" },
            { "lobby.host", "host" },
            { "lobby.you", "you" },
            { "lobby.readyup", "Ready up" },
            { "lobby.unready", "Cancel ready" },
            { "lobby.start", "Start match" },
            { "lobby.start.wait", "Waiting for everyone to be ready" },
            { "lobby.start.need", "Need at least {0} players (add bots)" },
            { "lobby.waithost", "Waiting for the host to start..." },
            { "lobby.addbot", "Add bot" },
            { "lobby.removebot", "Remove bot" },
            { "lobby.fillbots", "Fill to 4" },
            { "lobby.difficulty", "Bot difficulty" },
            { "lobby.sections", "Map sections" },
            { "lobby.sections.auto", "Auto" },
            { "lobby.timer", "Trial timers" },
            { "lobby.timer.normal", "Normal" },
            { "lobby.timer.short", "Short (x0.5)" },
            { "lobby.timer.quick", "Quick (x0.25)" },
            { "lobby.walk", "Walk around" },
            { "lobby.walk.hint", "M brings this screen back." },
            { "lobby.leave", "Leave" },
            { "lobby.hostcontrols", "Host controls" },

            // Pause
            { "pause.title", "Paused" },
            { "pause.title.live", "Menu" },
            { "pause.live", "The match keeps going while this is open." },
            { "pause.resume", "Resume" },
            { "pause.settings", "Settings" },
            { "pause.leave", "Leave match" },
            { "pause.leave.confirm", "Leave the match and return to the main menu?" },
            { "pause.leave.host", "You are the host: leaving ends the match for everyone." },
            { "pause.yes", "Leave" },
            { "pause.no", "Stay" },

            // Death
            { "death.title", "YOU DIED" },
            { "death.by", "Slain by {0}" },
            { "death.by.with", "Slain by {0}  ({1})" },
            { "death.unknown", "The gods claimed you." },
            { "death.spectate", "Spectate" },
            { "death.leave", "Leave match" },
            { "death.hint", "Left / Right or bumpers: next player    Esc: menu" },
            { "death.watching", "Watching {0}" },
            { "death.alive", "{0} of {1} still alive" },

            // Post match
            { "post.tapestry", "T H E   T A P E S T R Y" },
            { "post.victory", "VICTORY" },
            { "post.defeat", "DEFEAT" },
            { "post.draw", "DRAW" },
            { "post.runover", "YOUR RUN IS OVER" },
            { "post.winner", "Winner" },
            { "post.nowinner", "Nobody survived." },
            { "post.place", "Placement" },
            { "post.kills", "Kills" },
            { "post.monsters", "Monsters slain" },
            { "post.damage", "Damage" },
            { "post.credits", "Credits earned" },
            { "post.trial", "Reached" },
            { "post.trial.short", "Trial" },
            { "post.credits.short", "Credits" },
            { "post.time", "Time" },
            { "post.cause", "Cause of death" },
            { "post.survived", "Survived" },
            { "post.lobby", "Return to lobby" },
            { "post.again", "Play again" },
            { "post.menu", "Main menu" },
            { "post.waiting", "Waiting for the host..." },
            { "post.table.player", "Player" },
            { "post.minotaur.down", "The Minotaur has fallen. The gods will sing of you." },
            { "post.minotaur.up", "The Minotaur still stands." },
            { "post.highlight", "{0} took {1} lives and dealt {2} damage." },
            { "trial.1", "Trial I - Outskirts" },
            { "trial.2", "Trial II - City" },
            { "trial.3", "Trial III - Colosseum" },

            // Loading
            { "loading", "Loading..." },
            { "loading.menu", "Returning to the menu..." },
            { "loading.world", "Raising the island..." },
            { "loading.match", "Entering the arena..." },
            { "loading.trial", "The next trial awaits..." },
            { "loading.practice", "Preparing the training yard..." },
            { "loading.tip", "Tip" },

            // Settings
            { "set.title", "Settings" },
            { "set.back", "Back" },
            { "set.reset", "Reset tab" },
            { "set.tab.video", "Video" },
            { "set.tab.audio", "Audio" },
            { "set.tab.controls", "Controls" },
            { "set.tab.gameplay", "Gameplay" },
            { "set.tab.access", "Accessibility" },
            { "set.resolution", "Resolution" },
            { "set.fullscreen", "Display mode" },
            { "set.fs.fullscreen", "Fullscreen" },
            { "set.fs.borderless", "Borderless" },
            { "set.fs.windowed", "Windowed" },
            { "set.quality", "Graphics quality" },
            { "set.shadows", "Shadows" },
            { "set.grass", "Grass and flowers" },
            { "set.renderscale", "Render scale" },
            { "set.aa", "Anti-aliasing" },
            { "set.bloom", "Bloom and glow" },
            { "gfx.off", "Off" },
            { "gfx.low", "Low" },
            { "gfx.medium", "Medium" },
            { "gfx.high", "High" },
            { "gfx.ultra", "Ultra" },
            { "gfx.custom", "custom" },
            { "set.fpscap", "Frame cap" },
            { "set.vsync", "VSync" },
            { "set.unlimited", "Unlimited" },
            { "set.master", "Master volume" },
            { "set.music", "Music" },
            { "set.effects", "Effects" },
            { "set.ambience", "Ambience (wind, birds, sea)" },
            { "set.uivolume", "Interface sounds" },
            { "set.voice", "Narrator voice (the Fates)" },
            { "set.sens", "Look sensitivity" },
            { "set.adssens", "Aim (ADS) sensitivity" },
            { "set.freelook", "Look angle limit" },
            { "set.invert", "Invert Y" },
            { "set.rebind.hint", "Click a key, then press the new one. Esc cancels." },
            { "set.rebind.press", "Press a key..." },
            { "set.rebind.taken", "That key is already used by {0}." },
            { "set.rebind.reserved", "That key is reserved." },
            { "set.rebind.reset", "Reset keys" },
            { "set.hud.health", "Floating health bars" },
            { "set.hud.minimap", "Minimap" },
            { "set.hud.crosshair", "Crosshair" },
            { "set.hud.damage", "Damage numbers" },
            { "set.hud.prompts", "Interaction prompts" },
            { "set.uiscale", "UI scale" },
            { "set.colorblind", "Colorblind-friendly colors" },
            { "set.colorblind.hint", "Gods and spells get distinct shapes and brighter, separated colors." },
            { "set.subtitles", "Narration subtitles" },
            { "set.on", "On" },
            { "set.off", "Off" },

            // Profile / credits
            { "profile.title", "Profile" },
            { "profile.name", "Name" },
            { "profile.soon", "Cosmetics, stats and rewards will live here." },
            { "profile.stats", "Career" },
            { "profile.matches", "Matches played" },
            { "profile.wins", "Wins" },
            { "profile.kills", "Kills" },
            { "profile.best", "Deepest trial" },
            { "credits.title", "Credits" },
            { "credits.body", "KLEOS\nA third-person survival brawler of gods and monsters.\n\nDesign, code and direction\nThe KLEOS developer\n\nBuilt with Unity, Netcode for GameObjects\nand Unity Relay.\n\nPlaceholder art. Real art to come." },

            // Common
            { "common.ok", "OK" },
            { "common.cancel", "Cancel" },
            { "common.close", "Close" },
            { "common.error", "Something went wrong" },
            { "common.disconnected", "You were disconnected." },
            { "common.hint.nav", "Arrows / stick: move    Enter / A: select    Esc / B: back" },
        };

        private static readonly string[] Tips =
        {
            "Hold Shift to run for free. Sprinting costs stamina.",
            "A parry staggers your attacker. Block just before the hit lands.",
            "Press Q to swap to your wood axe and chop trees for Wood.",
            "Bows cannot be drawn when an enemy is in your face. Switch to your blade.",
            "Merchants wait in the hidden hall inside every gate. Spend your credits there.",
            "Apollo's bolts can be dodged. Fire when your target is committed.",
            "Vines hold a foe in place. Fire burns the vines away and punishes whoever is caught.",
            "Mobs hit harder when you are alone. Stay close to the others.",
            "Your pouch holds everything. Drag the best gear into your loadout.",
            "The Minotaur's red warnings fill up before the blow. Leave the shape.",
            "Daggers strike double from behind.",
            "Touch the satyr's Magic Source to gain a point of Favor.",
        };

        private static readonly string[] Lore =
        {
            "The gods grew bored of heroes who died quietly, so they built an island to make them loud.",
            "Beyond the walls an abandoned city waits, empty of people and full of memory.",
            "Every gate hides a long road, and every road a merchant who asks no questions.",
            "The Minotaur sleeps in the sand. It is a light sleeper.",
            "Kleos: the glory that outlives the one who earned it.",
            "Zeus lends his lightning to one mortal per match. He never lends it to the same mortal twice.",
            "The satyrs know where the old magic sleeps. They run before they say.",
        };

        private static readonly System.Random Random = new System.Random();

        /// <summary>The table in use. Replace it to change language.</summary>
        public static Dictionary<string, string> Table { get; set; } = English;

        public static string T(string key)
        {
            return Table.TryGetValue(key, out string value) ? value : key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }

        public static string RandomTip()
        {
            return Tips[Random.Next(Tips.Length)];
        }

        public static string RandomLore()
        {
            return Lore[Random.Next(Lore.Length)];
        }
    }
}
