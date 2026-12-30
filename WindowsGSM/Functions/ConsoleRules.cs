// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    /// <summary>What a console line is about. The console shows each kind in its own color and with its own sign.</summary>
    public enum ConsoleKind
    {
        Other,
        Error,
        Warning,
        Network,
        Player
    }

    /// <summary>
    /// Sorts console lines into kinds. Every game writes its console in its own way, so the games we run ourselves
    /// have their own rules. All other games and the plugins go by words like "error" and "warning".
    /// The first rule that fits decides, so the order within a set matters.
    /// </summary>
    public class ConsoleRules
    {
        // Long lines are judged by their beginning. That is where a game says what the line is.
        private const int LongestLook = 400;
        private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        private const RegexOptions AnyCase = Options | RegexOptions.IgnoreCase;

        private readonly KeyValuePair<ConsoleKind, Regex>[] _rules;

        private ConsoleRules(params KeyValuePair<ConsoleKind, Regex>[][] sets)
        {
            var rules = new List<KeyValuePair<ConsoleKind, Regex>>();
            foreach (var set in sets) { rules.AddRange(set); }
            _rules = rules.ToArray();
        }

        private static KeyValuePair<ConsoleKind, Regex> Rule(ConsoleKind kind, string pattern, RegexOptions options = Options)
        {
            return new KeyValuePair<ConsoleKind, Regex>(kind, new Regex(pattern, options));
        }

        public ConsoleKind Classify(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) { return ConsoleKind.Other; }

            string look = line.Length > LongestLook ? line.Substring(0, LongestLook) : line;
            foreach (var rule in _rules)
            {
                if (rule.Value.IsMatch(look)) { return rule.Key; }
            }

            return ConsoleKind.Other;
        }

        /// <summary>A line that only continues the one above it, like the frames of a stack trace.</summary>
        public static bool Continues(string line)
        {
            return !string.IsNullOrEmpty(line) && (line[0] == '\t' || line.StartsWith("  ", StringComparison.Ordinal)) && line.Trim().Length > 0;
        }

        private static readonly Regex TraceHead = new Regex(@"^(Caused by:|\S+(Exception|Error)(:|$))", Options);

        /// <summary>A line that belongs to the error or warning above it and is no new one: a frame, "Caused by:", the name of the exception.</summary>
        public static bool IsPart(string line)
        {
            return Continues(line) || (line != null && TraceHead.IsMatch(line));
        }

        // Stack traces of Java and .NET, and the usual words. "0 errors" and "no errors" are good news.
        private static readonly KeyValuePair<ConsoleKind, Regex>[] Words =
        {
            Rule(ConsoleKind.Other, @"\b(0|no) (errors?|warnings?)\b", AnyCase),
            Rule(ConsoleKind.Error, @"^\s+at [\w.$<>`]+[(.]"),
            Rule(ConsoleKind.Error, @"^Caused by:"),
            Rule(ConsoleKind.Error, @"\b(error|errors|fatal|severe|critical|exception|crash|crashed|traceback|unhandled)\b", AnyCase),
            Rule(ConsoleKind.Error, @"\w(Exception|Error)\b"),
            Rule(ConsoleKind.Error, @"\b(failed|failure)\b", AnyCase),
            Rule(ConsoleKind.Warning, @"\b(warn|warning|warnings|deprecated)\b", AnyCase),
            Rule(ConsoleKind.Player, @"\b(joined|left) the (game|server)\b", AnyCase),
            Rule(ConsoleKind.Player, @"\bplayer\b.*\b(connected|disconnected|joined|left|kicked|banned)\b", AnyCase),
            Rule(ConsoleKind.Network, @"\b(connect\w*|disconnect\w*|reconnect\w*|timed out|timeout|listening on|socket|handshake|rcon|steam\w*|upnp)\b", AnyCase),
        };

        // Java servers name the level of every line: "[12:00:00] [Server thread/WARN]: ..."
        private static readonly KeyValuePair<ConsoleKind, Regex>[] MinecraftRules =
        {
            Rule(ConsoleKind.Error, @"[/ ](ERROR|FATAL|SEVERE)\]"),
            Rule(ConsoleKind.Error, @"^\s+at [\w.$<>]+\("),
            Rule(ConsoleKind.Error, @"^(Caused by:|\S+(Exception|Error)(:|$))"),
            Rule(ConsoleKind.Warning, @"[/ ]WARN(ING)?\]"),
            Rule(ConsoleKind.Player, @"\]: (\[Not Secure\] )?(<[^>]+>|\[(Server|Rcon)\]) "),
            Rule(ConsoleKind.Player, @"\]: \S+ (joined|left) the game$"),
            Rule(ConsoleKind.Player, @"\]: \S+ (has made the advancement|has completed the challenge|has reached the goal) "),
            Rule(ConsoleKind.Player, @" logged in with entity id |\]: UUID of player "),
            Rule(ConsoleKind.Network, @" lost connection: |\bDisconnect(ed|ing)?\b|\b(RCON|Rcon|Query) (running|Listener|Client)|Thread (RCON|Query)"),
            Rule(ConsoleKind.Network, @"Starting Minecraft server on |\bConnection (reset|refused|timed out)\b|\b[Tt]imed out\b|authlib|\bNetty\b"),
            // What is left has a level of INFO or DEBUG and is no news
            Rule(ConsoleKind.Other, @"[/ ](INFO|DEBUG|TRACE)\]"),
        };

        // Source and GoldSource. Lua errors of Garry's Mod come as "[ERROR] file:line: text" with numbered frames below.
        private static readonly KeyValuePair<ConsoleKind, Regex>[] SourceRules =
        {
            // The list of addons and files at the start. An addon may be called "Error Hide" and a file "rcon.lua":
            // those are names, no error and no network.
            Rule(ConsoleKind.Other, @"^(\[DOWNLOADER\] |Processing addon \d+: |Adding Filesystem Addon |//)"),
            Rule(ConsoleKind.Error, @"^\s*\[ERROR\]|\bLua Error\b|^ERROR[:!]|\bHost_Error\b|^Error[:!]"),
            Rule(ConsoleKind.Error, @"^\s+\d+\. .+ - .+:-?\d+\s*$"),
            Rule(ConsoleKind.Error, @"\battempt to (call|index|compare|concatenate|perform)\b"),
            Rule(ConsoleKind.Warning, @"^\s*\[WARNING\]|^(WARNING|Warning)[:!]|\bWarning!"),
            // Things the server says at every start and runs fine without: a map with no .nav file, a file in the map it won't load
            Rule(ConsoleKind.Warning, @"^Failed to load \.nav file|\bfailed whitelist check\b|^Can't use cheat cvar "),
            Rule(ConsoleKind.Player, @"^Client "".*"" (connected|spawned)|^Dropped .+ from server|^Console: "),
            Rule(ConsoleKind.Player, @"^L \d\d/\d\d/\d{4} - [\d:]+ "".*<.*>"" (connected|entered the game|disconnected|say|say_team|joined team|changed name)"),
            Rule(ConsoleKind.Network, @"^Network: |\bSteam\b|\bVAC\b|^WS: |\bWorkshop\b|^Adding master server|master server", AnyCase),
            Rule(ConsoleKind.Network, @"\brcon from\b|\bBad Rcon\b|\btimed out\b|^Connection to |\bNetChannel\b|\bnet_\w+", AnyCase),
        };

        // "LOG  : General     , 1766000000000> text", with WARN and ERROR in the same place
        private static readonly KeyValuePair<ConsoleKind, Regex>[] ZomboidRules =
        {
            Rule(ConsoleKind.Error, @"^ERROR\s*:|^SEVERE\b"),
            Rule(ConsoleKind.Error, @"^\s+at [\w.$<>]+\(|^(Caused by:|\S+(Exception|Error)(:|$))|\bjava\.lang\.\w+(Exception|Error)\b"),
            Rule(ConsoleKind.Warning, @"^WARN\s*:"),
            Rule(ConsoleKind.Player, @"fully[- ]connected|is trying to connect|Disconnected player|\bChatMessage\{|\b(connected|disconnected) player\b", AnyCase),
            Rule(ConsoleKind.Network, @"^LOG\s*: Network\b|\bRCON\b|\bSteam\w*\b|\bUPnP\b|\bRakNet\b|\bZNet\b"),
            Rule(ConsoleKind.Other, @"^(LOG|DEBUG)\s*:"),
        };

        // DayZ and Arma 3. BattlEye talks about connections, so its lines are network, also when they name a player.
        private static readonly KeyValuePair<ConsoleKind, Regex>[] DayZRules =
        {
            Rule(ConsoleKind.Error, @"!!!|\bSCRIPT\s*\(E\)|\(E\):|\bNULL pointer\b|\bUnhandled exception\b|\bCrash\b"),
            Rule(ConsoleKind.Error, @"\b(Error|ERROR)\b|\bCannot \b|\bCan't \b"),
            Rule(ConsoleKind.Warning, @"\bSCRIPT\s*\(W\)|\(W\):|\b(Warning|WARNING)\b"),
            Rule(ConsoleKind.Network, @"\bBattlEye\b|\bBE (Master|Server)\b"),
            // The log names its part in capitals: "0:00:12.345  NETWORK      : ..."
            Rule(ConsoleKind.Network, @"^\s*[\d:.]+\s+NETWORK\s*:"),
            Rule(ConsoleKind.Player, @"\bPlayer .+ (connected|disconnected|connecting|is connected|kicked|has been kicked)\b|\[(Login|Logout|Disconnect)\]|\[StateMachine\]: Player "),
            Rule(ConsoleKind.Player, @"\bChat\(|\((Global|Direct|Side|Group|Vehicle)\) "),
            Rule(ConsoleKind.Network, @"\bNetServer\b|\bSteam\w*\b|\bConnection\b|\b[Tt]imeout\b|\bRCon\b|\bHost identity\b|\bGame Port\b|\bQuery\b"),
        };

        public static readonly ConsoleRules General = new ConsoleRules(Words);
        private static readonly ConsoleRules Minecraft = new ConsoleRules(MinecraftRules, Words);
        private static readonly ConsoleRules Source = new ConsoleRules(SourceRules, Words);
        private static readonly ConsoleRules Zomboid = new ConsoleRules(ZomboidRules, Words);
        private static readonly ConsoleRules DayZ = new ConsoleRules(DayZRules, Words);

        private static readonly Regex SourceGames = new Regex(
            @"Garry's Mod|Counter-Strike|Team Fortress|Day of Defeat|Half-Life|Left 4 Dead|No More Room in Hell|Zombie Panic|^Insurgency Dedicated|Ricochet|Deathmatch Classic|Source SDK", Options);

        /// <summary>The rules for a game, by the full name of its class.</summary>
        public static ConsoleRules For(string game)
        {
            if (string.IsNullOrEmpty(game)) { return General; }
            if (game.Contains("Minecraft")) { return Minecraft; }
            if (game.Contains("Project Zomboid")) { return Zomboid; }
            if (game.Contains("DayZ") || game.Contains("Arma 3")) { return DayZ; }
            return SourceGames.IsMatch(game) ? Source : General;
        }
    }
}
