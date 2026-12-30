// Made by PapaGordon
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace WindowsGSM.Functions
{
    // what a console line is about, each kind has its own color and sign
    public enum ConsoleKind
    {
        Other,
        Error,
        Warning,
        Network,
        Player
    }

    // Sorts console lines into kinds. Every game writes its console differently, so the games
    // I run myself have their own rules. All others and the plugins go by words like "error" and "warning".
    // First rule that fits wins, so the order in a set matters.
    public class ConsoleRules
    {
        // long lines are judged by their beginning, that's where a game says what the line is
        private const int LongestLook = 400;
        private const RegexOptions Options = RegexOptions.Compiled | RegexOptions.CultureInvariant;
        private const RegexOptions AnyCase = Options | RegexOptions.IgnoreCase;

        private readonly KeyValuePair<ConsoleKind, Regex>[] _rules;

        // where a game puts names into its lines
        private Regex _names;

        // Java servers. A line starts with its level there, so an exception below a warning belongs to it.
        public bool Java { get; private set; }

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
            if (_names != null) { look = _names.Replace(look, "-"); }
            foreach (var rule in _rules)
            {
                if (rule.Value.IsMatch(look)) { return rule.Key; }
            }

            return ConsoleKind.Other;
        }

        // only continues the line above, like a stack trace frame
        public static bool Continues(string line)
        {
            return !string.IsNullOrEmpty(line) && (line[0] == '\t' || line.StartsWith("  ", StringComparison.Ordinal)) && line.Trim().Length > 0;
        }

        private static readonly Regex TraceHead = new Regex(@"^\S+(Exception|Error)(:|$)", Options);
        private static readonly Regex TraceFrame = new Regex(@"^(\s+at [\w.$<>`]+[(.]|\s*Caused by:|\s*\.\.\. \d+ more\b)", Options);

        // exception name at the start of a line: "java.io.IOException: disk full"
        public static bool IsTraceHead(string line)
        {
            return line != null && TraceHead.IsMatch(line);
        }

        // never the beginning of something: stack trace frame, "Caused by:", "... 3 more"
        public static bool IsTraceFrame(string line)
        {
            return line != null && TraceFrame.IsMatch(line);
        }

        // Stack traces of Java and .NET, and the usual words. "0 errors" and "no errors" are good news,
        // unless the same line counts something else that went wrong.
        private static readonly KeyValuePair<ConsoleKind, Regex>[] Words =
        {
            Rule(ConsoleKind.Other, @"^(?!.*\b[1-9]\d* (errors?|warnings?|failed|failures?|crashe[sd])\b).*\b(0|no) (errors?|warnings?|failed|failures?|crashes)\b", AnyCase),
            Rule(ConsoleKind.Other, @"\b(error|crash) (handler|reporter|reporting|logging)( is| was)? (installed|enabled|disabled|initialized|started|loaded|ready|on|off)\W*$", AnyCase),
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

        // Java servers name the level in every line: "[12:00:00] [Server thread/WARN]: ..." or "[12:00:00 WARN]: ..."
        // Only looked for at the beginning. After that comes chat, and a player can type "/ERROR]".
        private const string Level = @"^[^\[\]<>]{0,30}(\[[^\]]*\] ?)?\[[^\]]*[/ ]";
        private static readonly KeyValuePair<ConsoleKind, Regex>[] MinecraftRules =
        {
            Rule(ConsoleKind.Error, Level + @"(ERROR|FATAL|SEVERE)\]"),
            Rule(ConsoleKind.Error, @"^\s+at [\w.$<>]+\("),
            Rule(ConsoleKind.Error, @"^(Caused by:|\S+(Exception|Error)(:|$))"),
            Rule(ConsoleKind.Warning, Level + @"WARN(ING)?\]"),
            Rule(ConsoleKind.Player, @"\]: (\[Not Secure\] )?(<[^>]+>|\[(Server|Rcon)\]) "),
            Rule(ConsoleKind.Player, @"\]: \S+ (joined|left) the game$"),
            Rule(ConsoleKind.Player, @"\]: \S+ (has made the advancement|has completed the challenge|has reached the goal) "),
            Rule(ConsoleKind.Player, @" logged in with entity id |\]: UUID of player "),
            Rule(ConsoleKind.Network, @" lost connection: |\bDisconnect(ed|ing)?\b|\b(RCON|Rcon|Query) (running|Listener|Client)|Thread (RCON|Query)"),
            Rule(ConsoleKind.Network, @"Starting Minecraft server on |\bConnection (reset|refused|timed out)\b|\b[Tt]imed out\b|authlib|\bNetty\b"),
            // the rest is INFO or DEBUG, no news
            Rule(ConsoleKind.Other, Level + @"(INFO|DEBUG|TRACE)\]"),
        };

        // Bedrock is no Java server: "[2026-12-29 18:15:18:450 INFO] Server started."
        private static readonly KeyValuePair<ConsoleKind, Regex>[] BedrockRules =
        {
            Rule(ConsoleKind.Error, @"^\[[\d: -]+(ERROR|FATAL)\]"),
            Rule(ConsoleKind.Warning, @"^\[[\d: -]+WARN(ING)?\]"),
            Rule(ConsoleKind.Player, @"^\[[\d: -]+INFO\] Player (connected|disconnected|Spawned)\b", AnyCase),
            Rule(ConsoleKind.Network, @"^\[[\d: -]+INFO\] (IPv[46] supported|Listening on|Accepting clients on|Signed in to signaling)"),
            Rule(ConsoleKind.Other, @"^\[[\d: -]+(INFO|DEBUG|TRACE|VERBOSE)\]"),
        };

        // Source and GoldSource. Lua errors of Garry's Mod come as "[ERROR] file:line: text" with numbered frames below.
        private static readonly KeyValuePair<ConsoleKind, Regex>[] SourceRules =
        {
            // Addon and file list at the start. An addon can be called "Error Hide", a file "rcon.lua".
            // Just names.
            Rule(ConsoleKind.Other, @"^(\[DOWNLOADER\] |Processing addon \d+: |Adding Filesystem Addon |//)"),
            // players first: somebody called "Lua Error" only joins
            Rule(ConsoleKind.Player, @"^Client "".*"" (connected|spawned)|^Dropped .+ from server|^Console: "),
            Rule(ConsoleKind.Player, @"^L \d\d/\d\d/\d{4} - [\d:]+ "".*<.*>"" (connected|entered the game|disconnected|say|say_team|joined team|changed name)"),
            Rule(ConsoleKind.Error, @"^\s*\[ERROR\]|\bLua Error\b|^ERROR[:!]|\bHost_Error\b|^Error[:!]"),
            Rule(ConsoleKind.Error, @"^\s+\d+\. .+ - .+:-?\d+\s*$"),
            Rule(ConsoleKind.Error, @"\battempt to (call|index|compare|concatenate|perform)\b"),
            Rule(ConsoleKind.Warning, @"^\s*\[WARNING\]|^(WARNING|Warning)[:!]|\bWarning!"),
            // said at every start and the server runs fine anyway: map without .nav file, a map file it won't load
            Rule(ConsoleKind.Warning, @"^Failed to load \.nav file|\bfailed whitelist check\b|^Can't use cheat cvar "),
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

        // DayZ and Arma 3. BattlEye lines are network, also when they name a player.
        // First what the log says at the start of a line, then chat and players, words last.
        // A player who writes "help me!!!" is no server error.
        private const string Clock = @"^\s*([\d:.]+\s+)?";

        // Somebody will be called "Error" some day, so names don't count.
        private static readonly Regex DayZNames = new Regex(
            @"(?<=\b[Pp]layer:? ).{1,64}?(?= \(|\[| id=| (is |has |has been )?(connect|disconnect|kicked))"
            + @"|(?<=\b[Pp]arty ).{1,64}?(?= \()"
            + @"|(?<=\bAdmin \().{1,64}?(?=\) \()"
            + @"|(?<=\bname[ =]).{1,64}(?=, id )|(?<=\bname=).{1,64}(?= [A-Z]+ ->)"
            + @"|(?<=, to \d+ \().*(?=\)$)"
            + @"|""[^""]*""", Options);

        private static readonly KeyValuePair<ConsoleKind, Regex>[] DayZRules =
        {
            Rule(ConsoleKind.Error, Clock + @"(!!!|[A-Z]+\s*\(E\):|(Error|ERROR)\s*:)"),
            Rule(ConsoleKind.Warning, Clock + @"([A-Z]+\s*\(W\):|Warning Message:|(Warning|WARNING)\s*:)"),
            Rule(ConsoleKind.Player, Clock + @"(BattlEye Server: )?(Chat\(|\((Global|Direct|Side|Group|Vehicle|Command)\) )"),
            Rule(ConsoleKind.Network, Clock + @"BattlEye (Server|Client)\b"),
            Rule(ConsoleKind.Player, Clock + @"Player .+ (connected|disconnected|connecting|kicked|has been kicked)\b"),
            Rule(ConsoleKind.Error, @"!!!|\bSCRIPT\s*\(E\)|\(E\):|\bNULL pointer\b|\bUnhandled exception\b|\bCrash\b"),
            Rule(ConsoleKind.Error, @"\b(Error|ERROR)\b|\bCannot \b|\bCan't \b"),
            Rule(ConsoleKind.Warning, @"\bSCRIPT\s*\(W\)|\(W\):|\b(Warning|WARNING)\b"),
            Rule(ConsoleKind.Network, @"\bBattlEye\b|\bBE (Master|Server)\b"),
            // The log names its part in capitals: "0:00:12.345  NETWORK      : ..."
            Rule(ConsoleKind.Network, @"^\s*[\d:.]+\s+NETWORK\s*:"),
            Rule(ConsoleKind.Player, @"\bPlayer .+ (connected|disconnected|connecting|kicked|initiated disconnect|aborted logout)\b|\[(Login|LoginMachine|Logout|Disconnect)\]|\[StateMachine\]: Player "),
            Rule(ConsoleKind.Player, @"\bChat\(|\((Global|Direct|Side|Group|Vehicle)\) "),
            Rule(ConsoleKind.Network, @"\bNetServer\b|\bSteam\w*\b|\bConnection\b|\b[Tt]imeout\b|\bRCon\b|\bHost identity\b|\bGame Port\b|\bQuery\b"),
        };

        public static readonly ConsoleRules General = new ConsoleRules(Words);
        private static readonly ConsoleRules Minecraft = new ConsoleRules(MinecraftRules, Words) { Java = true };
        private static readonly ConsoleRules Bedrock = new ConsoleRules(BedrockRules, Words);
        private static readonly ConsoleRules Source = new ConsoleRules(SourceRules, Words);
        private static readonly ConsoleRules Zomboid = new ConsoleRules(ZomboidRules, Words) { Java = true };
        private static readonly ConsoleRules DayZ = new ConsoleRules(DayZRules, Words) { _names = DayZNames };

        private static readonly Regex SourceGames = new Regex(
            @"Garry's Mod|Counter-Strike|Team Fortress|Day of Defeat|Half-Life|Left 4 Dead|No More Room in Hell|Zombie Panic|^Insurgency Dedicated|Ricochet|Deathmatch Classic|Source SDK", Options);

        // by the full class name of the game
        public static ConsoleRules For(string game)
        {
            if (string.IsNullOrEmpty(game)) { return General; }
            if (game.Contains("Bedrock")) { return Bedrock; }
            if (game.Contains("Minecraft")) { return Minecraft; }
            if (game.Contains("Project Zomboid")) { return Zomboid; }
            if (game.Contains("DayZ") || game.Contains("Arma 3")) { return DayZ; }
            return SourceGames.IsMatch(game) ? Source : General;
        }
    }
}
