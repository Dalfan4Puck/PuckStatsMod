                                                                                                                                                            // -----------------------------------------------------------------------------
// DEBUG MODE — comment out for production builds.
//   Server: appends stats_debug_server.txt to the ./stats/ folder.
//   Client: appends stats_debug_client.txt to Application.persistentDataPath.
// -----------------------------------------------------------------------------
// #define DEBUG_MODE

// -----------------------------------------------------------------------------
// API DUMP — enable to write puck_api_dump.txt on first server start.
// Reflects every loaded assembly at runtime and dumps types/methods/fields so
// broken API references can be identified after a game update.
// Comment out after grabbing the dump file.
// -----------------------------------------------------------------------------
// #define PUCK_API_DUMP

    using Codebase;
using HarmonyLib;
using Newtonsoft.Json;
using StatsTooltip.Configs;
// Alias to disambiguate from the game's global ServerConfig struct
using ModServerConfig = StatsTooltip.Configs.ServerConfig;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace StatsTooltip {
    public partial class Stats : IPuckPlugin {
        #region Constants
        /// <summary>
        /// Const string, version of the mod.
        /// </summary>
        private static readonly string MOD_VERSION = "2.08";

        /// <summary>
        /// The client version the server requires. Sent to each connecting client so it can
        /// compare against its own MOD_VERSION and notify the user if out of date.
        /// Bump this whenever a client update is mandatory/recommended.
        /// </summary>
        private static readonly string COMPATIBLE_CLIENT_VERSION = "2.00";

        /// <summary>
        /// ReadOnlyCollection of string, collection of datanames to not log.
        /// </summary>
        private static readonly ReadOnlyCollection<string> DATA_NAMES_TO_IGNORE = new ReadOnlyCollection<string>(new List<string> {
            "eventName",
        });

        /// <summary>
        /// Const string, data name for batching the SOG.
        /// </summary>
        private const string BATCH_SOG = Constants.MOD_NAME + "BATCHSOG";

        /*/// <summary>
        /// Const string, data name for resetting the SOG.
        /// </summary>
        private const string RESET_SOG = Constants.MOD_NAME + "RESETSOG";*/

        /// <summary>
        /// Const string, data name for batching the save percentage.
        /// </summary>
        private const string BATCH_SAVEPERC = Constants.MOD_NAME + "BATCHSAVEPERC";

        /*/// <summary>
        /// Const string, data name for resetting the save percentage.
        /// </summary>
        private const string RESET_SAVEPERC = Constants.MOD_NAME + "RESETSAVEPERC";*/

        /// <summary>
        /// Const string, data name for batching the blocked shots.
        /// </summary>
        private const string BATCH_BLOCK = Constants.MOD_NAME + "BATCHBLOCK";

        /*/// <summary>
        /// Const string, data name for resetting the blocked shots.
        /// </summary>
        private const string RESET_BLOCK = Constants.MOD_NAME + "RESETBLOCK";*/

        /// <summary>
        /// Const string, data name for batching the hits.
        /// </summary>
        private const string BATCH_HIT = Constants.MOD_NAME + "BATCHHIT";

        /*/// <summary>
        /// Const string, data name for resetting the hits.
        /// </summary>
        private const string RESET_HIT = Constants.MOD_NAME + "RESETHIT";*/

        /// <summary>
        /// Const string, data name for batching the takeaways.
        /// </summary>
        private const string BATCH_TAKEAWAY = Constants.MOD_NAME + "BATCHTAKEAWAY";

        /*/// <summary>
        /// Const string, data name for resetting the takeaways.
        /// </summary>
        private const string RESET_TAKEAWAY = Constants.MOD_NAME + "RESETTAKEAWAY";*/

        /// <summary>
        /// Const string, data name for batching the turnovers.
        /// </summary>
        private const string BATCH_TURNOVER = Constants.MOD_NAME + "BATCHTURNOVER";

        /*/// <summary>
        /// Const string, data name for resetting the turnovers.
        /// </summary>
        private const string RESET_TURNOVER = Constants.MOD_NAME + "RESETTURNOVER";*/

        /// <summary>
        /// Const string, data name for batching the passes.
        /// </summary>
        private const string BATCH_PASS = Constants.MOD_NAME + "BATCHPASS";

        private const string BATCH_PUCK_TOUCH = Constants.MOD_NAME + "BATCHPUCKTOUCH";

        private const string BATCH_EXIT = Constants.MOD_NAME + "BATCHEXIT";

        private const string BATCH_ENTRY = Constants.MOD_NAME + "BATCHENTRY";

        private const string BATCH_POSSESSION_TIME = Constants.MOD_NAME + "BATCHPOSSESSIONTIME";

        private const string BATCH_PUCK_BATTLE_WINS = Constants.MOD_NAME + "BATCHPUCKBATTLEWINS";

        private const string BATCH_PUCK_BATTLE_LOSSES = Constants.MOD_NAME + "BATCHPUCKBATTLELOSSES";

        private const string BATCH_SHOT_ATTEMPTS = Constants.MOD_NAME + "BATCHSHOTATTEMPTS";
        private const string BATCH_HOME_PLATE_SOGS = Constants.MOD_NAME + "BATCHHOMEPLATESOGS";
        private const string BATCH_TEAM_SHOTS = Constants.MOD_NAME + "BATCHTEAMSHOTS";
        private const string BATCH_TEAM_SHOT_ATTEMPTS = Constants.MOD_NAME + "BATCHTEAMSHOTATTEMPTS";
        private const string BATCH_TEAM_HOME_PLATE_SOGS = Constants.MOD_NAME + "BATCHTEAMHOMEPLATESOGS";
        private const string BATCH_TEAM_PASSES = Constants.MOD_NAME + "BATCHTEAMPASSES";
        private const string BATCH_TEAM_FACEOFF_WINS = Constants.MOD_NAME + "BATCHTEAMFACEOFFWINS";
        private const string BATCH_TEAM_FACEOFF_TOTAL = Constants.MOD_NAME + "BATCHTEAMFACEOFFTOTAL";
        private const string BATCH_TEAM_POSSESSION_TIME = Constants.MOD_NAME + "BATCHTEAMPOSSESSIONTIME";
        private const string BATCH_TEAM_PUCK_BATTLE_WINS = Constants.MOD_NAME + "BATCHTEAMPUCKBATTLEWINS";
        private const string BATCH_TEAM_PUCK_BATTLE_LOSSES = Constants.MOD_NAME + "BATCHTEAMPUCKBATTLELOSSES";
        private const string BATCH_TEAM_TAKEAWAYS = Constants.MOD_NAME + "BATCHTEAMTAKEAWAYS";
        private const string BATCH_TEAM_TURNOVERS = Constants.MOD_NAME + "BATCHTEAMTURNOVERS";
        private const string BATCH_TEAM_EXITS = Constants.MOD_NAME + "BATCHTEAMEXITS";
        private const string BATCH_TEAM_ENTRIES = Constants.MOD_NAME + "BATCHTEAMENTRIES";
        private const string BATCH_STICK_SAVES = Constants.MOD_NAME + "BATCHSTICKSAVES";
        private const string BATCH_BODY_SAVES = Constants.MOD_NAME + "BATCHBODYSAVES";
        private const string BATCH_HOME_PLATE_SAVES = Constants.MOD_NAME + "BATCHHOMEPLATESAVES";
        private const string BATCH_HOME_PLATE_SHOTS_FACED = Constants.MOD_NAME + "BATCHHOMEPLATESHOTSFACED";

        /*/// <summary>
        /// Const string, data name for resetting the passes.
        /// </summary>
        private const string RESET_PASS = Constants.MOD_NAME + "RESETPASS";*/

        /// <summary>
        /// Const string, data name for resetting all stats.
        /// </summary>
        private const string RESET_ALL = Constants.MOD_NAME + "RESETALL";

        /// <summary>
        /// Const string, data name for receiving a star player.
        /// </summary>
        private const string STAR = Constants.MOD_NAME + "STAR";

        private const string MEDAL_GOLD = "\U0001F947";
        private const string MEDAL_SILVER = "\U0001F948";
        private const string MEDAL_BRONZE = "\U0001F949";

        /// <summary>White star (U+2B50) for scoreboard rich-text; medal emoji often fails in UITK labels.</summary>
        private const string STAR_GLYPH = "\u2B50";

        private static string GetStarMedalGlyph(int starKey) {
            if (starKey == 1) return MEDAL_GOLD;
            if (starKey == 2) return MEDAL_SILVER;
            if (starKey == 3) return MEDAL_BRONZE;
            return "";
        }


        private const string HIT_HEADER_LABEL_NAME = "HitHeaderLabel";

        private const string HIT_LABEL = "HitLabel";

        private const string TURNOVER_HEADER_LABEL_NAME = "TurnoverHeaderLabel";

        private const string TURNOVER_LABEL = "TurnoverLabel";

        private const string TAKEAWAY_HEADER_LABEL_NAME = "TakeawayHeaderLabel";

        private const string TAKEAWAY_LABEL = "TakeawayLabel";
        #endregion

        #region Fields and Properties
        // Server-side.
        /// <summary>
        /// ModServerConfig, config set and sent by the server.
        /// </summary>
        internal static ModServerConfig ModServerConfig { get; set; } = new ModServerConfig();
        private static bool TraceCounters => ModServerConfig.LogInfo && ModServerConfig.LogLiveCounters;

        private static readonly ShotFlight _flight = new ShotFlight();
        private static bool _awaitingDrawTouch;
        private static PlayByPlayEvent _drawTouch;
        private static int _lastScoredShotId = -1;
        private static PlayByPlayEvent _savedShot;
        private static PlayByPlayEvent _savedStop;

        /// <summary>
        /// LockDictionary of ulong and string, dictionary of all players clientId and steamId.
        /// </summary>
        private static readonly LockDictionary<ulong, string> _players_ClientId_SteamId = new LockDictionary<ulong, string>();

        /// <summary>
        /// <summary>
        /// Last MOD_VERSION reported by each client via ASK_SERVER_FOR_STARTUP_DATA.
        /// </summary>
        private static readonly LockDictionary<ulong, string> _clientReportedModVersions = new LockDictionary<ulong, string>();



        private static readonly LockDictionary<PlayerTeam, SaveCheck> _checkIfPuckWasSaved = new LockDictionary<PlayerTeam, SaveCheck> {
            { PlayerTeam.Blue, new SaveCheck() },
            { PlayerTeam.Red, new SaveCheck() },
        };

        /// <summary>
        /// One scoring play ends a live segment. Only a new draw can reopen it.
        /// </summary>
        private static bool goalRecorded;

        /// <summary>
        /// Bool, true if the mod's logic has to be runned.
        /// </summary>
        private static bool _logic = true;

        // Client-side and server-side.
        /// <summary>
        /// Harmony, harmony instance to patch the Puck's code.
        /// </summary>
        private static readonly Harmony _harmony = new Harmony(Constants.MOD_NAME);

        /// <summary>
        /// Bool, true if the mod has been patched in.
        /// </summary>
        private static bool _harmonyPatched = false;

        /// <summary>Original methods patched on enable — used for safe per-target unpatch on disable.</summary>
        private static readonly List<MethodBase> _harmonyPatchTargets = new List<MethodBase>();

        /// <summary>
        /// Bool, true if the mod has registered with the named message handler for server/client communication.
        /// </summary>
        private static bool _hasRegisteredWithNamedMessageHandler = false;
        private static CustomMessagingManager _clientMessagingManager;

        private static readonly LockDictionary<string, int> _sog = new LockDictionary<string, int>();
        // Client-side: synced from server
        private static readonly LockDictionary<string, int> _shotAttempts = new LockDictionary<string, int>();
        private static readonly LockDictionary<string, int> _homePlateSogs = new LockDictionary<string, int>(); // SOGs only (for tooltip)

        private static readonly LockDictionary<string, (int Saves, int Shots)> _savePerc = new LockDictionary<string, (int Saves, int Shots)>();

        private static readonly LockDictionary<string, int> _stickSaves = new LockDictionary<string, int>();
        private static readonly LockDictionary<string, int> _bodySaves = new LockDictionary<string, int>();
        private static readonly LockDictionary<string, int> _homePlateSaves = new LockDictionary<string, int>();
        private static readonly LockDictionary<string, int> _homePlateShots = new LockDictionary<string, int>();

        private static readonly LockDictionary<string, int> _blocks = new LockDictionary<string, int>();

        private static readonly LockDictionary<string, int> _hits = new LockDictionary<string, int>();

        private static readonly LockDictionary<string, int> _takeaways = new LockDictionary<string, int>();

        private static readonly LockDictionary<string, int> _turnovers = new LockDictionary<string, int>();

        private static readonly LockDictionary<string, int> _passes = new LockDictionary<string, int>();

        private static readonly LockDictionary<string, int> _puckTouches = new LockDictionary<string, int>();

        private static readonly LockDictionary<string, int> _exits = new LockDictionary<string, int>();
        private static readonly LockDictionary<string, int> _entries = new LockDictionary<string, int>();

        // Live control time is accumulated from the game control events.
        private static readonly LockDictionary<string, double> _possessionTimeSeconds = new LockDictionary<string, double>();

        // Time on ice (TOI) tracking - tracks total time player is on ice during Playing phase
        private static readonly LockDictionary<string, double> _timeOnIceSeconds = new LockDictionary<string, double>();

        // Plus/Minus tracking - tracks +/- for skaters (not goalies)
        private static readonly LockDictionary<string, int> _plusMinus = new LockDictionary<string, int>();

        // Track last zone for each player (for zone exit/entry detection)
        
        // Only decided battles contribute a paired win and loss.
        private static readonly LockDictionary<string, int> _puckBattleWins = new LockDictionary<string, int>();
        private static readonly LockDictionary<string, int> _puckBattleLosses = new LockDictionary<string, int>();
        
        private static readonly LockList<GoalInfo> _goals = new LockList<GoalInfo>();

        private static readonly LockDictionary<int, string> _stars = new LockDictionary<int, string> {
            { 1, "" },
            { 2, "" },
            { 3, "" },
        };

        // Play-by-play tracking
        private static readonly List<PlayByPlayEvent> _playByPlayEvents = new List<PlayByPlayEvent>();
        private static int _nextPlayByPlayEventId = 0;
        private static float _gameStartTime = 0f;
        private static readonly PlayClock MatchClock = new PlayClock();
        private static readonly ShiftClock Shifts = new ShiftClock();
        private static string _currentGameReferenceId = "";
        private static PlayerTeam _currentTeamInPossession = PlayerTeam.None;
        private static int _currentPlayInPossession = 0;
        // Track last event for outcome determination
        private static PlayByPlayEvent _lastEvent = null;
        
        // Track faceoff outcomes
        private static bool _trackingFaceoffOutcome = false;
        private static GamePhase _lastRecordedPhase = GamePhase.None;
        /// <summary>Suppress Puck's "Unknown command" for mod slash commands (may arrive async after the RPC).</summary>
        private static float _suppressUnknownChatCommandUntil = 0f;
        private static bool _faceoffRecordedForCurrentPeriod = false;
        private static PlayByPlayEvent _pendingBlueFaceoffOutcome = null;
        private static PlayByPlayEvent _pendingRedFaceoffOutcome = null;

        // Client-side.
        /// <summary>
        /// ClientConfig, config set by the client.
        /// </summary>
        internal static ClientConfig _clientConfig = new ClientConfig();

        /// <summary>
        /// DateTime, last time client asked the server for startup data.
        /// </summary>
        private static DateTime _lastDateTimeAskStartupData = DateTime.MinValue;

        /// <summary>
        /// Bool, true if the server has responded and sent the startup data.
        /// </summary>
        private static bool _serverHasResponded = false;


        /// <summary>
        /// Int, number of time client asked the server for startup data.
        /// </summary>
        private static int _askServerForStartupDataCount = 0;

        /// <summary>True while the client period/gameclock.txt export loop is scheduled.</summary>
        private static bool _clientClockExportLoopActive = false;
        /// <summary>Last values written, used to avoid redundant disk writes between clock ticks.</summary>
        private static int _lastExportedPeriod = int.MinValue;
        private static int _lastExportedClockTick = int.MinValue;
        private sealed class PlayerTooltipPointerHandlers {
            internal Player Owner;
            internal VisualElement Row;
            internal Label Shots, SavePercentage;
            private int shownShots = -1, shownSaves = -1, shownFaced = -1;
            private string shotText, saveText;

            // Keep the native cells and styling. The normal scoreboard render
            // refreshes these labels from Puck, including on ping changes.
            internal void Sync(string id) {
                if (!checkDisplay || !Owner || !PlayerUtils.IsPlayingTeam(Owner.Team)) return;
                int value = CountOf(_sog, id);
                if (value != shownShots) {
                    shotText = UIUtils.FormatCount(value);
                    shownShots = value;
                }
                if (Shots != null && Shots.text != shotText) Shots.text = shotText;
                _savePerc.TryGetValue(id,out var sv);
                if (sv.Saves != shownSaves || sv.Shots != shownFaced) {
                    saveText = sv.Shots == 0 ? "-" : sv.Saves == sv.Shots ? "100%" :
                        GetGoalieSavePerc(sv.Saves,sv.Shots);
                    shownSaves = sv.Saves;
                    shownFaced = sv.Shots;
                }
                if (SavePercentage != null && SavePercentage.text != saveText) SavePercentage.text = saveText;
            }

            internal void Restore() {
                if (!Owner || Row.panel == null || !PlayerUtils.IsPlayingTeam(Owner.Team)) return;
                if (Shots != null && shotText != null && Shots.text == shotText)
                    Shots.text = UIUtils.FormatCount((int)Owner.ShotsOnGoal);
                if (SavePercentage != null && saveText != null && SavePercentage.text == saveText)
                    SavePercentage.text = UIUtils.FormatSavePercentage((int)Owner.Saves,(int)Owner.GoalsAgainst);
            }
            internal EventCallback<DetachFromPanelEvent> Detach;
            internal EventCallback<PointerEnterEvent> Enter;
            internal EventCallback<PointerLeaveEvent> Leave;
        }

        private static readonly Dictionary<string, PlayerTooltipPointerHandlers> _playerTooltipPointerHandlers =
            new Dictionary<string, PlayerTooltipPointerHandlers>();


        // Team-level stat tracking (stats stay with team when players switch)
        private static readonly LockDictionary<PlayerTeam, int> _teamShots = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamShotAttempts = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamHomePlateSogs = new LockDictionary<PlayerTeam, int>(); // SOGs only (for tooltip)
        private static readonly LockDictionary<PlayerTeam, int> _teamPasses = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, double> _teamPossessionTime = new LockDictionary<PlayerTeam, double>();
        private static readonly LockDictionary<PlayerTeam, int> _teamPuckBattleWins = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamPuckBattleLosses = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamFaceoffWins = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamFaceoffTotal = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamTakeaways = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamTurnovers = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamExits = new LockDictionary<PlayerTeam, int>();
        private static readonly LockDictionary<PlayerTeam, int> _teamEntries = new LockDictionary<PlayerTeam, int>();
        
        // Stat update batching system
        private static readonly LockDictionary<string, string> _pendingStatUpdates = new LockDictionary<string, string>();
        private static DateTime _lastStatBatchSendTime = DateTime.UtcNow;
        private static readonly PlayerTeam[] PlayLogicTeams = { PlayerTeam.Blue, PlayerTeam.Red };
        
        // Circuit breaker for batching failures - prevents server crashes
        private static int _batchingFailureCount = 0;
        private static DateTime _lastBatchingFailureTime = DateTime.MinValue;
        private static bool _batchingDisabled = false;
        private const int MAX_BATCHING_FAILURES = 3; // Disable after 3 failures
        private const double BATCHING_DISABLE_DURATION_SECONDS = 60.0; // Re-enable after 60 seconds
        private const double STAT_BATCH_INTERVAL_SECONDS = 5.0;
        #endregion

        // =====================================================================
        // DEBUG TRACE SYSTEM
        // Enabled by #define DEBUG_MODE at the top of the file.
        // Server trace ? ./stats/stats_debug_server.txt
        // Client trace ? {Application.persistentDataPath}/stats_debug_client.txt
        // =====================================================================
#if DEBUG_MODE
        private static class DebugTrace {
            private static readonly System.Text.StringBuilder _buf = new System.Text.StringBuilder(8192);
            private static readonly object _lock = new object();
            private static DateTime _startTime = DateTime.UtcNow;
            private static string _filePath = null;
            private static bool _isServer;
            private static int _lineCount = 0;

            public static void Init(bool isServer) {
                _isServer = isServer;
                _startTime = DateTime.UtcNow;
                _lineCount = 0;
                try {
                    if (isServer) {
                        string dir = Path.Combine(Path.GetFullPath("."), "stats");
                        Directory.CreateDirectory(dir);
                        _filePath = Path.Combine(dir, "stats_debug_server.txt");
                    } else {
                        // Write to AppData\Local ? always writable without admin rights.
                        string dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                        dir = Path.Combine(dir, "Puck");
                        Directory.CreateDirectory(dir);
                        _filePath = Path.Combine(dir, "stats_debug_client.txt");
                    }
                    // Truncate the file fresh each run
                    File.WriteAllText(_filePath,
                        $"========================================\r\n" +
                        $"  STATS MOD DEBUG TRACE ? {(isServer ? "SERVER" : "CLIENT")}\r\n" +
                        $"  Started : {_startTime:yyyy-MM-dd HH:mm:ss} UTC\r\n" +
                        $"  Version : {MOD_VERSION}\r\n" +
                        $"========================================\r\n\r\n");
                } catch { /* if path fails we still buffer in memory */ }
            }

            /// <summary>Write one trace line.  section = "LIFECYCLE", "NETWORK", "SCOREBOARD", etc.</summary>
            public static void Write(string section, string message) {
                string elapsed = (DateTime.UtcNow - _startTime).ToString(@"hh\:mm\:ss\.fff");
                string line = $"[{elapsed}] [{section,-14}] {message}";
                lock (_lock) {
                    _buf.AppendLine(line);
                    _lineCount++;
                    if (_lineCount % 20 == 0) Flush();    // flush every 20 lines
                }
            }

            /// <summary>Flush the in-memory buffer to the trace file.</summary>
            public static void Flush() {
                lock (_lock) {
                    if (_buf.Length == 0 || _filePath == null) return;
                    try {
                        File.AppendAllText(_filePath, _buf.ToString());
                        _buf.Clear();
                    } catch { }
                }
            }

            /// <summary>Write a section separator to make the file easier to scan.</summary>
            public static void Section(string title) {
                string line = $"\r\n--- {title} {new string('-', Math.Max(0, 50 - title.Length))} [{DateTime.UtcNow:HH:mm:ss}]\r\n";
                lock (_lock) { _buf.AppendLine(line); }
            }
        }
#endif

        #region Harmony Patches
        /// <summary>
        /// Class that patches the Server_SpawnPuck event from PuckManager.
        /// </summary>
        [HarmonyPatch(typeof(PuckManager), "SpawnPuck")]
        public class PuckManager_Server_SpawnPuck_Patch {
            [HarmonyPostfix]
            public static void Postfix(ref Puck __result, Vector3 position, Quaternion rotation, bool isReplay) {
                try {
                    // If this is not the server or this is a replay or game is not started, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || isReplay || (StatsLive.Game.Phase != GamePhase.Play && StatsLive.Game.Phase != GamePhase.FaceOff))
                        return;

                    EndControl();
                    _matchPuck = __result;
                    ResetPuckWasSavedOrBlockedChecks();
                    drawArea = true;
                    
                    if (__result && StatsLive.Game.Phase == GamePhase.Play && !_faceoffRecordedForCurrentPeriod)
                        BeginDraw();
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in PuckManager_Server_SpawnPuck_Patch Postfix().\n{ex}", ModServerConfig);
                }
            }
        }

        /// <summary>
        /// MatchStatistics receives Puck's chosen credits before ScoreGoal sends
        /// the notification, switches phase and can start a replay.
        /// </summary>
        [HarmonyPatch(typeof(MatchStatistics), nameof(MatchStatistics.RecordGoal))]
        internal static class MatchGoalPatch {
            [HarmonyPostfix]
            private static void Postfix(PlayerTeam __0, PlayerSnapshot? __1,
                PlayerSnapshot? __2, PlayerSnapshot? __3) {
                if (!ServerFunc.IsDedicatedServer() || !_logic || goalRecorded ||
                    !StatsLive.Game || StatsLive.Game.Phase != GamePhase.Play ||
                    !PlayerUtils.IsPlayingTeam(__0)) return;
                try {
                    RecordMatchGoal(__0, __1?.SteamId, __2?.SteamId, __3?.SteamId);
                } catch (Exception ex) {
                    Logging.LogError("Goal tracking failed. " + ex, ModServerConfig);
                }
            }
        }

        private static void RecordMatchGoal(PlayerTeam team, string scorerId, string first, string second) {
            EndControl();
            bool own = string.IsNullOrEmpty(scorerId);
            var subjectTeam = own ? TeamFunc.GetOtherTeam(team) : team;
            // No offensive credit can mean control changed, the scorer left,
            // or a defender put it in. Never name the last deflection as blame.
            var subject = own ? null : PlayerRegistry.GetPlayerBySteamId(scorerId);
            if (subject && subject.Team != subjectTeam) subject = null;
            var position = _matchPuck ? _matchPuck.Rigidbody.position : Vector3.zero;
            float time = GetCurrentGameTime();
            int period = GetCurrentPeriod();
            if (!own) SendSOGDuringGoal(scorerId, team, subject, position, time);
            var type = own ? PlayByPlayEventType.OwnGoal : PlayByPlayEventType.Goal;
            int next = _nextPlayByPlayEventId;
            RecordPlayByPlayEventInternal(type, subject, position, Vector3.zero,
                gameTimeOverride: time, subjectId: scorerId ?? "", subjectTeam: subjectTeam);
            var row = _lastEvent?.EventId == next && _lastEvent.EventType == type ? _lastEvent : null;
            var (goalieId, empty) = ResolveDefendingGoalieForGoal(row, team);
            if (row != null) {
                row.Flags = empty ? "empty" : "goalie=" + goalieId;
                if (!string.IsNullOrEmpty(first)) row.Flags += "|a1=" + first;
                if (!string.IsNullOrEmpty(second)) row.Flags += "|a2=" + second;
            }
            _goals.Add(new GoalInfo {
                GameTime = time, Period = period, Team = team.ToString(),
                Scorer = scorerId ?? "", PrimaryAssist = first, SecondaryAssist = second,
                DefendingGoalieSteamId = goalieId, IsEmptyNet = empty
            });
            goalRecorded = true;
            ResetPuckWasSavedOrBlockedChecks();
            _lastEvent = null;
            if (!empty) ReconcileGoalieShotsFaced(goalieId);
            if (own && StatsLive.Chat)
                StatsLive.Chat.Server_BroadcastChatMessage($"Goal for {team}. No scorer credited.");
        }

        /// <summary>
        /// Class that patches the RemovePlayer event from UIScoreboard.
        /// </summary>
        public class UIScoreboard_RemovePlayer_Patch {
            [HarmonyPostfix]
            public static void Postfix(Player player) {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return;

                    string steamId = player.SteamId;
                    UnregisterPlayerTooltipPointerHandlers(steamId);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in UIScoreboard_RemovePlayer_Patch Postfix().\n{ex}", _clientConfig);
                }
            }
        }

        /// <summary>
        /// Performs full server-side stats and play-by-play reset. Called on PreGame entry (new game) or Warmup -> FaceOff fallback.
        /// </summary>
        private static void ResetAllServerStatsAndPlayByPlay() {
            finished = retryExport = false;
            finalResult = null;
            finalPoints = null;
            _stars[1] = _stars[2] = _stars[3] = "";
            damping = default;
            blueFrame = redFrame = default;
            // Missing counters already read as zero. Clear every player's
            // prior game together, including skaters who switched roles.
            _savePerc.Clear();
            _stickSaves.Clear();
            _bodySaves.Clear();
            _homePlateSaves.Clear();
            _homePlateShots.Clear();
            _homePlateSogs.Clear();
            _blocks.Clear();
            _hits.Clear();
            _takeaways.Clear();
            _turnovers.Clear();
            _puckTouches.Clear();
            _shotAttempts.Clear();
            _exits.Clear();
            _entries.Clear();
            _passes.Clear();
            _sog.Clear();
            _possessionTimeSeconds.Clear();
            Control.Clear();
            _releasePlayer = null;
            ResetScoring();
            _teamShots.Clear();
            _teamShotAttempts.Clear();
            _teamHomePlateSogs.Clear();
            _teamPasses.Clear();
            _teamPossessionTime.Clear();
            _teamFaceoffWins.Clear();
            _teamFaceoffTotal.Clear();
            _teamTakeaways.Clear();
            _teamTurnovers.Clear();
            _teamExits.Clear();
            _teamEntries.Clear();
            _timeOnIceSeconds.Clear();
            Shifts.Reset();
            _plusMinus.Clear();
            _goals.Clear();
            _playByPlayEvents.Clear(); ResetObservations(); ResetBoardGame();
            _nextPlayByPlayEventId = 0;
            _currentGameReferenceId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            _currentTeamInPossession = PlayerTeam.None;
            _currentPlayInPossession = 0;
            _gameStartTime = Time.time;
            _faceoffRecordedForCurrentPeriod = false;
            _lastEvent = null;
            MatchClock.Reset();
            _pendingStatUpdates.Clear();
        }

        // Server_ResetGameState was removed in B310.
        // Early-export is handled by Event_Everyone_OnGameStateChanged.
        // Per-game stat reset is handled by ResetAllServerStatsAndPlayByPlay().

        /// <summary>
        /// Batch network updates at the server clock rate. Resolve pending
        /// goalie contacts on physics steps, independent of this clock.
        /// </summary>
        [HarmonyPatch(typeof(Puck), "FixedUpdate")]
        internal static class PendingStopPatch {
            [HarmonyPostfix]
            private static void Postfix(Puck __instance) {
                if (!ReferenceEquals(_matchPuck, __instance) || !_stopPending) return;
                try {
                    if (!IsLive(__instance)) return;
                    _stopPending = false;
                    foreach (var defense in PlayLogicTeams) {
                        if (!_checkIfPuckWasSaved[defense].HasToCheck) continue;
                        ResolveSave(defense, false);
                        _stopPending |= _checkIfPuckWasSaved[defense].HasToCheck;
                    }
                } catch (Exception ex) { Logging.LogError("Pending save failed. " + ex, ModServerConfig); }
            }
        }

        private static bool _stopPending;
        [HarmonyPatch(typeof(GameManager), "Server_Tick")]
        public class GameManager_Server_Tick_Patch {
            [HarmonyPostfix]
            public static void Postfix() {
                try {
                    // If this is not the server, do not use the patch.
                    // Compact clients read counters on demand. Legacy clients use the old stream.
                    if (LegacyPeers.Count == 0 || !_logic || !ServerFunc.IsDedicatedServer()) return;
                    DateTime now = DateTime.UtcNow;
                    if ((now - _lastStatBatchSendTime).TotalSeconds >= STAT_BATCH_INTERVAL_SECONDS) {
                        // SendBatchedStatUpdates has its own error handling, but wrap here as extra safety
                        try {
                            Control.Flush(Time.timeAsDouble);
                            SendBatchedStatUpdates();
                        }
                        catch (Exception ex) {
                            // Extra safety net - should never reach here due to internal try-catch
                            // but this ensures the server never crashes from batching
                            Logging.LogError($"Unexpected error calling SendBatchedStatUpdates (this should not happen): {ex}", ModServerConfig);
                        }
                    }
                    
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in ServerManager_Update_Patch Postfix().\n{ex}", ModServerConfig);
                }

                return;
            }
        }

        /// <summary>
        /// Class that patches the UpdatePlayer event from UIScoreboard.
        /// </summary>
        // UpdatePlayer was renamed in B323; using string literal so compile succeeds ? verify method name at runtime
        [HarmonyPatch(typeof(UIScoreboard), "Render")]
        public class UIScoreboard_StylePlayer_Patch {
            [HarmonyPostfix]
            public static void Postfix(UIScoreboard __instance) {
                try {
                    // If this is the server, do not use the patch.
                    if (ServerFunc.IsDedicatedServer())
                        return;

                    #if DEBUG_MODE
                    DebugTrace.Write("StylePlayer", $"Patch firing. serverHasResponded={_serverHasResponded} registered={_hasRegisteredWithNamedMessageHandler}");
                    #endif

                    EnsureClientHandshake();
                    PollBoard();


                    StyleScoreboard(__instance);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in UIScoreboard_UpdateServer_Patch Postfix().\n{ex}", _clientConfig);
                }
            }
        }

        /// <summary>
        /// Re-applies position sort after the game's SortPlayers so vanilla reordering does not win.
        /// </summary>
        public class UIScoreboard_SortPlayers_Patch {
            [HarmonyPostfix]
            public static void Postfix(UIScoreboard __instance) {
                if (ServerFunc.IsDedicatedServer())
                    return;

                try {
                    VisualElement scoreboardContainer = SystemFunc.GetPrivateField<VisualElement>(typeof(UIScoreboard), __instance, "scoreboard");
                    ReorderScoreboardPlayers(scoreboardContainer);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in UIScoreboard_SortPlayers_Patch Postfix().\n{ex}", _clientConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the OnCollisionEnter event from Puck.
        /// </summary>
        [HarmonyPatch(typeof(Puck), "OnCollisionEnter")]
        public class Puck_OnCollisionEnter_Patch {
            [HarmonyPostfix]
            public static void Postfix(Puck __instance, Collision collision) {
                // If this is not the server or game is not started, do not use the patch.
                if (!ServerFunc.IsDedicatedServer() || !IsMatchPuck(__instance)) return;

                try {
                    var game = StatsLive.Game;
                    if (!game) return;
                    bool scored = game.Phase != GamePhase.Play;
                    if (scored && !scoreWindow.Allows(game.Phase, Time.fixedTimeAsDouble)) return;
                    if (ObserveRinkImpact(__instance, collision, scored) || scored) return;
                    // Contact credit is driven by PuckTouched. Inspect raw collisions
                    // only when a carrier could actually be challenged.
                    if (carrierTouch == null) return;
                    Stick stick = SystemFunc.GetStick(collision.gameObject);
                    if (stick && stick.Player) StickImpulse(__instance, stick.Player, collision.impulse);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in Puck_OnCollisionEnter_Patch Postfix().\n{ex}", ModServerConfig);
                }
            }
        }

        /// <summary>
        /// Class that patches the OnCollisionExit event from Puck.
        /// </summary>
        [HarmonyPatch(typeof(Puck), "OnCollisionExit")]
        public class Puck_OnCollisionExit_Patch {
            [HarmonyPostfix]
            public static void Postfix(Puck __instance, Collision collision) {
                try {
                    // If this is not the server or game is not started, do not use the patch.
                    if (!ServerFunc.IsDedicatedServer() || !IsLive(__instance))
                        return;

                    Stick stick = SystemFunc.GetStick(collision.gameObject);
                    if (!stick || !stick.Player)
                        return;

                    Player player = stick.Player;
                    if (Control.Owner != null && player && player.SteamId == Control.Owner)
                        challenge.Lift(Control.Owner, Time.fixedTimeAsDouble);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in Puck_OnCollisionExit_Patch Postfix().\n{ex}", ModServerConfig);
                }
            }
        }


        /// <summary>
        /// Event handler called when the game state changes.
        /// Replaces the Server_SetPhase Harmony patch (method removed in B310); handles
        /// phase transitions for play-by-play tracking, early-export logic, and cleanup.
        /// </summary>
        internal static void Event_Everyone_OnGameStateChanged(GameState newGameState) {
            try {
                if (!ServerFunc.IsDedicatedServer() || !_logic)
                    return;

                GamePhase phase = newGameState.Phase;
                if (phase != scoreWindow.Phase) scoreWindow.Enter(phase, Time.fixedTimeAsDouble);
                if (phase == GamePhase.Play)
                    MatchClock.Observe(newGameState.Period, newGameState.Tick, Time.timeAsDouble);
                else
                    MatchClock.Freeze(Time.timeAsDouble);
                if (phase == _lastRecordedPhase) return;
                if (phase == GamePhase.Play) {
                    _lastRecordedPhase = phase;
                    Shifts.Start();
                    double start = MatchClock.Read(Time.timeAsDouble);
                    var players = PlayerRegistry.GetPlayers();
                    for (int i = 0; i < players.Count; ++i) UpdateShift(players[i], false, start);
                    if (_gameStartTime == 0f) _gameStartTime = Time.time;
                    if (string.IsNullOrEmpty(_currentGameReferenceId))
                        _currentGameReferenceId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                    // The spawn request and the phase event can arrive in either order.
                    if (_matchPuck && !_faceoffRecordedForCurrentPeriod) BeginDraw();
                    return;
                }
                if (_lastRecordedPhase == GamePhase.Play) {
                    Shifts.Stop(MatchClock.Read(Time.timeAsDouble));
                    if (_stopPending && !goalRecorded && (phase == GamePhase.Intermission || phase == GamePhase.GameOver))
                        foreach (var defense in PlayLogicTeams) ResolveSave(defense, false, true);
                    EndControl();
                    ResolvePendingFaceoffOnTrackingStop();
                }
#if DEBUG_MODE
                if (phase != _lastRecordedPhase) {
                    DebugTrace.Section($"GAME_STATE  {_lastRecordedPhase} -> {phase}");
                    DebugTrace.Write("GAME_STATE", $"Phase changed: {_lastRecordedPhase} -> {phase}  pbpEvents={_playByPlayEvents.Count}  goals={_goals.Count}  RedScore={newGameState.RedScore}  BlueScore={newGameState.BlueScore}");
                    DebugTrace.Flush();
                }
#endif
                if (phase == GamePhase.PreGame) {
                    // PreGame always marks a new game (vote reset, lobby countdown, FaceOff -> PreGame, etc.).
                    // Server-side wipe only; clients sync on PreGame -> FaceOff (no broadcast here).
                    if (_playByPlayEvents.Count > 0) FinishGame(false);
                    ResetAllServerStatsAndPlayByPlay();
                    _lastRecordedPhase = GamePhase.PreGame;
                }
                else if (phase == GamePhase.FaceOff || phase == GamePhase.Warmup || phase == GamePhase.GameOver) {
                    ResetPuckWasSavedOrBlockedChecks();
                    ResolvePendingFaceoffOnTrackingStop();
                    _awaitingDrawTouch = false;
                    _drawTouch = null;

                    // Initialize play-by-play tracking
                    if (phase == GamePhase.FaceOff) {
                        // A direct Play to FaceOff can be a stoppage within the same match.
                        bool isNewGame = _lastRecordedPhase == GamePhase.Warmup || _lastRecordedPhase == GamePhase.GameOver;
                        if (isNewGame) {
                            if (_lastRecordedPhase == GamePhase.GameOver) FinishGame(false);
                            SafeSendDataToAll(RESET_ALL, "1");
                            ResetAllServerStatsAndPlayByPlay();
                        }
                        else if (_lastRecordedPhase == GamePhase.PreGame) {
                            // PreGame entry already wiped server stats (no broadcast). Sync clients at lobby faceoff.
                            SafeSendDataToAll(RESET_ALL, "1");
                        }
                        // Don't update period here - FaceOff happens after every goal, not just period transitions
                        // Period is read directly from GameState when needed

                        // Reset faceoff flag so each faceoff (including after goals) gets recorded
                        _faceoffRecordedForCurrentPeriod = false;

                        _lastRecordedPhase = phase;
                    }
                    else if (phase == GamePhase.Warmup) {
                        // Keep scores visible until the next game's first faceoff.
                        if (_playByPlayEvents.Count > 0 && _lastRecordedPhase != GamePhase.None) FinishGame(false);
                        ResetScoring();
                        // Release play history, but retain all final box totals for a
                        // hover during warmup. Clear the board on the next game reset.
                        _playByPlayEvents.Clear();
                        ResetObservations(keepTotals: true);
                        _nextPlayByPlayEventId = 0;
                        _currentTeamInPossession = PlayerTeam.None;
                        _currentPlayInPossession = 0;
                        _gameStartTime = 0f; // Reset so it initializes on next game start
                        _lastRecordedPhase = phase;

                        // Reset game time tracking for fractional precision
                        MatchClock.Reset();
                        Shifts.Reset();
                    }
                    else {
                        _lastRecordedPhase = phase;
                    }

                    // Reset the event chain separately from elapsed control time.
                    _currentTeamInPossession = PlayerTeam.None;
                    _currentPlayInPossession = 0;

                    if (phase == GamePhase.GameOver) {
                        if (!finished) finalResult = StatsLive.FinishedResult(newGameState.BlueScore,newGameState.RedScore);
                        FinishGame(true);
                    }
                } else if (phase != GamePhase.PostGame || _lastRecordedPhase != GamePhase.GameOver) {
                    _lastRecordedPhase = phase;
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in Event_Everyone_OnGameStateChanged.\n{ex}", ModServerConfig);
            }
        }
        /// <summary>
        /// Class that patches WrapPlayerUsername event from UIChat.
        /// </summary>
        // WrapPlayerUsername may have been renamed in B323; using string literal ? verify at runtime
        [HarmonyPatch(typeof(UIChat), "GetChatMessagePrefix")]
        public static class UIChat_GetChatMessagePrefix_Patch {
            public static void Postfix(ChatMessage chatMessage, ref string __result) {
                if (!chatMessage.SteamID.HasValue)
                    return;

                string steamId = chatMessage.SteamID.Value.ToString();
                if (string.IsNullOrEmpty(steamId) || !_stars.Values.Contains(steamId))
                    return;

                __result = GetStarTagForChat(steamId) + __result;
            }
        }

        /// <summary>
        /// Patches Application.OpenURL so that Workshop/steamcommunity URLs open in the Steam overlay browser instead of the system browser.
        /// </summary>
        [HarmonyPatch(typeof(Application), nameof(Application.OpenURL))]
        public static class Application_OpenURL_Patch {
            public static bool Prefix(string url) {
                if (string.IsNullOrEmpty(url) || !url.Contains("steamcommunity.com"))
                    return true;

                try {
                    foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies()) {
                        Type steamFriends = asm.GetType("Steamworks.SteamFriends");
                        if (steamFriends == null)
                            continue;

                        MethodInfo method = steamFriends.GetMethod("ActivateGameOverlayToWebPage", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(string) }, null);
                        if (method != null) {
                            method.Invoke(null, new object[] { url });
                            return false;
                        }

                        method = steamFriends.GetMethod("OpenWebOverlay", BindingFlags.Public | BindingFlags.Static, null, new Type[] { typeof(string), typeof(bool) }, null);
                        if (method != null) {
                            method.Invoke(null, new object[] { url, false });
                            return false;
                        }
                    }
                }
                catch { }

                return true;
            }
        }

        /// <summary>
        /// Method that launches when the mod is being enabled.
        /// </summary>
        /// <returns>Bool, true if the mod successfully enabled.</returns>
        public bool OnEnable() {
            try {
                if (_harmonyPatched)
                    return true;

                bool isServer = ServerFunc.IsDedicatedServer();
#if DEBUG_MODE
                DebugTrace.Init(isServer);
                DebugTrace.Section("LIFECYCLE");
                DebugTrace.Write("LIFECYCLE", $"OnEnable called. IsDedicatedServer={isServer} Version={MOD_VERSION}");
#endif
#if PUCK_API_DUMP
                if (isServer)
                    DumpGameAPI();
#endif
                Logging.Log($"Enabling...", ModServerConfig, true);

                // ── Pre-patch reflection validation ──────────────────────────────────
                // Verify every patched method/property exists BEFORE Harmony touches it.
                // This produces a clear "method not found" message instead of a cryptic Harmony error.
                var missingTargets = new List<string>();
                void CheckMethod(Type t, string methodName) {
                    if (t == null) { missingTargets.Add($"(null type).{methodName}()"); return; }
                    var flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                    if (t.GetMethod(methodName, flags) == null)
                        missingTargets.Add($"{t.FullName}.{methodName}()");
                }
                void CheckProp(Type t, string propName) {
                    if (t == null) { missingTargets.Add($"(null type).{propName}"); return; }
                    var flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                    if (t.GetProperty(propName, flags) == null)
                        missingTargets.Add($"{t.FullName}.{propName} (property)");
                }
                CheckMethod(typeof(Puck), "OnCollisionEnter");
                if (ServerFunc.IsDedicatedServer()) CheckMethod(typeof(Puck), "OnCollisionStay");
                CheckMethod(typeof(Puck), "OnCollisionExit");
                CheckMethod(typeof(Puck), "FixedUpdate");
                CheckMethod(typeof(MatchStatistics), "RecordHit");
                CheckProp(typeof(MatchStatistics), "IsRecording");
                CheckProp(typeof(Puck), "IsTouchingStick");
                CheckMethod(typeof(PuckManager), "SpawnPuck");
                CheckMethod(typeof(UIScoreboard), "Render");
                CheckMethod(typeof(MatchStatistics), "RecordGoal");
                CheckMethod(typeof(MatchStatistics), "RecordPassAttempted");
                CheckMethod(typeof(GameManager), "Server_Tick");
                CheckMethod(typeof(UIChat), "GetChatMessagePrefix");

                if (missingTargets.Count > 0) {
                    string missingReport = string.Join("\n", missingTargets.Select(m => "  MISSING: " + m));
                    Logging.LogError($"Pre-patch validation failed — {missingTargets.Count} target(s) not found in current game build:\n{missingReport}", ModServerConfig);
#if DEBUG_MODE
                    DebugTrace.Section("HARMONY");
                    foreach (var m in missingTargets)
                        DebugTrace.Write("HARMONY", $"PRE-PATCH MISSING: {m}");
                    DebugTrace.Flush();
#endif
                }
                else {
                    Logging.Log("Pre-patch validation OK — all target methods/properties found.", ModServerConfig, true);
#if DEBUG_MODE
                    DebugTrace.Section("HARMONY");
                    DebugTrace.Write("HARMONY", "Pre-patch validation OK");
#endif
                }

                // ── Harmony patching ────────────────────────────────────────────────
                _harmonyPatchTargets.Clear();
                var patchErrors = new List<string>();
                var patchSuccess = new List<string>();
                foreach (var type in Assembly.GetExecutingAssembly().GetTypes()) {
                    if (type == typeof(Puck_OnCollisionStay_Patch) && !ServerFunc.IsDedicatedServer()) continue;
                    try {
                        var patchMethods = _harmony.CreateClassProcessor(type).Patch();
                        if (patchMethods != null && patchMethods.Count > 0) {
                            patchSuccess.Add(type.Name);
                            _harmonyPatchTargets.AddRange(patchMethods);
                        }
                    }
                    catch (Exception patchEx) {
                        string inner = patchEx.InnerException != null ? $" → {patchEx.InnerException.Message}" : "";
                        patchErrors.Add($"  {type.Name}: {patchEx.Message}{inner}");
                    }
                }

                string patchSummary = $"Harmony: {patchSuccess.Count} OK, {patchErrors.Count} FAILED";
                Logging.Log(patchSummary, ModServerConfig, true);
                foreach (var ok in patchSuccess)
                    Logging.Log($"  PATCHED: {ok}", ModServerConfig, true);
                if (patchErrors.Count > 0)
                    Logging.LogError($"Harmony patch failures ({patchErrors.Count}):\n{string.Join("\n", patchErrors)}", ModServerConfig);

#if DEBUG_MODE
                DebugTrace.Write("HARMONY", patchSummary);
                foreach (var ok in patchSuccess)
                    DebugTrace.Write("HARMONY", $"  OK: {ok}");
                foreach (var err in patchErrors)
                    DebugTrace.Write("HARMONY", $"  FAIL: {err}");
                DebugTrace.Flush();
#endif
                // Don't hard-fail on patch errors — log them and continue so partial functionality works.
                // Critical patches (collision/saves) failing will surface naturally through missing stats.

                Logging.Log($"Enabled.", ModServerConfig, true);

                Logging.Log("Stats mod loaded", _clientConfig);

#if DEBUG_MODE
                DebugTrace.Write("LIFECYCLE", "Registering network handlers...");
#endif
                NetworkCommunication.AddToNotLogList(DATA_NAMES_TO_IGNORE);

                if (ServerFunc.IsDedicatedServer()) {
#if DEBUG_MODE
                    DebugTrace.Write("LIFECYCLE", "Server path: registering named message handlers...");
#endif
                    Server_RegisterNamedMessageHandler();

                    Logging.Log("Setting server sided config.", ModServerConfig, true);
#if DEBUG_MODE
                    DebugTrace.Write("LIFECYCLE", "Reading server config...");
#endif
                    ModServerConfig = ModServerConfig.ReadConfig();
                    
                    // Derive FileHeaderName from the server name, unless admin has opted into a custom name.
                    // Format: "[Bracket Tag] | League Name | City"  →  second pipe-segment used (e.g. "PHL_Official_#")
                    try {
                        if (!ModServerConfig.UseCustomFileHeaderName) {
                            string serverName = StatsLive.ServerName;
                            if (!string.IsNullOrEmpty(serverName)) {
                                string[] segments = serverName.Split('|');
                                if (segments.Length >= 2) {
                                    // Use the second segment (index 1) — the league/event name portion
                                    serverName = segments[1].Trim();
                                }
                                else {
                                    serverName = serverName.Trim();
                                }
                                // Sanitize for filename use
                                serverName = StripHtmlTags(serverName);
                                serverName = serverName.Replace("[", "").Replace("]", "");
                                serverName = serverName.Replace("(", "").Replace(")", "");
                                serverName = serverName.Replace(" ", "_");
                                char[] invalidChars = Path.GetInvalidFileNameChars();
                                foreach (char c in invalidChars) {
                                    serverName = serverName.Replace(c.ToString(), "");
                                }
                                while (serverName.Contains("__"))
                                    serverName = serverName.Replace("__", "_");
                                serverName = serverName.Trim('_');
                                if (string.IsNullOrEmpty(serverName)) {
                                    serverName = "puck";
                                }
                                ModServerConfig.FileHeaderName = serverName;
                                Logging.Log($"FileHeaderName set from server name: {ModServerConfig.FileHeaderName}", ModServerConfig, true);
                                
                                // Write updated config back to file
                                try {
                                    string rootPath = Path.GetFullPath(".");
                                    string configPath = Path.Combine(rootPath, Constants.MOD_NAME + "_serverconfig.json");
                                    File.WriteAllText(configPath, ModServerConfig.ToString());
                                    Logging.Log($"Updated server config file with FileHeaderName: {ModServerConfig.FileHeaderName}", ModServerConfig, true);
                                }
                                catch (Exception writeEx) {
                                    Logging.LogError($"Can't write the server config file after updating FileHeaderName. (Permission error ?)\n{writeEx}", ModServerConfig);
                                }
                            }
                        }
                    }
                    catch (Exception ex) {
                        Logging.LogError($"Error setting FileHeaderName from server name: {ex}", ModServerConfig);
                    }
                }
                else {
                    Logging.Log("Setting client sided config.", ModServerConfig, true);
#if DEBUG_MODE
                    DebugTrace.Write("LIFECYCLE", "Client path: reading client config...");
#endif
                    _clientConfig = ClientConfig.ReadConfig();
#if DEBUG_MODE
                    DebugTrace.Write("LIFECYCLE", "Client config loaded.");
#endif
                }

                Logging.Log("Subscribing to events.", ModServerConfig, true);
                StatsLive.StartGameEvents();
#if DEBUG_MODE
                DebugTrace.Write("LIFECYCLE", "Subscribing to EventManager events...");
#endif

                if (ServerFunc.IsDedicatedServer()) {
                    SubscribeEvent(Codebase.Constants.STATS_MOD_NAME,       Event_OnStatsTrigger);
                    DalfClientVersionHub.Start(
                        DalfClientVersionHub.PriorityStats,
                        DalfClientVersionHub.KeyStats,
                        "Stats Tooltip",
                        COMPATIBLE_CLIENT_VERSION);
                }
                else {
                    // The scoreboard only renders while it is open. Announce the version
                    // as soon as we are connected so the server hub does not call a
                    // running mod "missing".
                    ClientVersionAnnounceHost.Ensure();
                }

                _harmonyPatched = true;
                _logic = true;
#if DEBUG_MODE
                DebugTrace.Write("LIFECYCLE", $"OnEnable complete. IsDedicatedServer={isServer} Version={MOD_VERSION}");
                DebugTrace.Flush();
#endif
                return true;
            }
            catch (Exception ex) {
                Logging.LogError($"Failed to enable.\n{ex}", ModServerConfig);
#if DEBUG_MODE
                DebugTrace.Write("LIFECYCLE", $"OnEnable EXCEPTION: {ex}");
                DebugTrace.Flush();
#endif
                return false;
            }
        }

        /// <summary>
        /// Wraps EventManager.AddEventListener with trace logging so any broken/renamed
        /// event names surface immediately in the debug log instead of silently doing nothing.
        /// </summary>
        private static void SubscribeEvent(string eventName, Action<Dictionary<string, object>> handler) {
            try {
                ModEventBus.AddEventListener(eventName, handler);
                Logging.Log($"  Subscribed: {eventName}", ModServerConfig, true);
#if DEBUG_MODE
                DebugTrace.Write("LIFECYCLE", $"  Event OK: {eventName}");
#endif
            }
            catch (Exception ex) {
                Logging.LogError($"  Failed to subscribe to event '{eventName}': {ex.Message}", ModServerConfig);
#if DEBUG_MODE
                DebugTrace.Write("LIFECYCLE", $"  Event FAIL: {eventName} — {ex.Message}");
                DebugTrace.Flush();
#endif
            }
        }

        /// <summary>
        /// Method that launches when the mod is being disabled.
        /// </summary>
        /// <returns>Bool, true if the mod successfully disabled.</returns>
        public bool OnDisable() {
            try {
                if (!_harmonyPatched)
                    return true;

                Logging.Log($"Disabling...", ModServerConfig, true);

                Logging.Log("Unsubscribing from events.", ModServerConfig, true);
                EndControl();
                originPuck = null;
                _matchPuck = null;
                StatsLive.StopGameEvents();
                NetworkManager.Singleton?.CustomMessagingManager?.UnregisterNamedMessageHandler(BoardChannel);
                DisconnectBoard();
                NetworkCommunication.RemoveFromNotLogList(DATA_NAMES_TO_IGNORE);
                if (ServerFunc.IsDedicatedServer()) {
                    ModEventBus.RemoveEventListener(Codebase.Constants.STATS_MOD_NAME, Event_OnStatsTrigger);
                    NetworkManager.Singleton?.CustomMessagingManager?.UnregisterNamedMessageHandler(Constants.FROM_CLIENT_TO_SERVER);
                    DalfClientVersionHub.Stop();
                }
                else {
                    Event_Client_OnClientStopped();
                    NetworkManager.Singleton?.CustomMessagingManager?.UnregisterNamedMessageHandler(Constants.FROM_SERVER_TO_CLIENT);
                    ClientVersionAnnounceHost.DestroyHost();
                }

                _hasRegisteredWithNamedMessageHandler = false;
                _clientMessagingManager = null;
                _serverHasResponded = false;
                _askServerForStartupDataCount = 0;

                ScoreboardModifications(false);

                UnpatchHarmonySafely();

                Logging.Log($"Disabled.", ModServerConfig, true);
#if DEBUG_MODE
                DebugTrace.Section("LIFECYCLE");
                DebugTrace.Write("LIFECYCLE", "OnDisable called ? final flush.");
                DebugTrace.Flush();
#endif
                return true;
            }
            catch (Exception ex) {
                Logging.LogError($"Failed to disable.\n{ex}", ModServerConfig);
                return true;
            }
            finally {
                _harmonyPatched = false;
                _logic = true;
            }
        }

        /// <summary>
        /// Removes Harmony patches. UnpatchSelf can throw on open generic targets (e.g. BaseGameMode`1);
        /// fall back to per-type unpatch so leaving a server always clears client patches.
        /// </summary>
        private static void UnpatchHarmonySafely() {
            try {
                _harmony.UnpatchSelf();
                return;
            }
            catch (Exception ex) {
                Logging.LogError($"Harmony UnpatchSelf failed, falling back to per-type unpatch: {ex.Message}", ModServerConfig);
            }

            foreach (var target in _harmonyPatchTargets.ToList()) {
                try {
                    _harmony.Unpatch(target, HarmonyPatchType.All, Constants.MOD_NAME);
                }
                catch (Exception ex) {
                    Logging.LogError($"Failed to unpatch {target?.DeclaringType?.Name}.{target?.Name}: {ex.Message}", ModServerConfig);
                }
            }
            _harmonyPatchTargets.Clear();
        }
        #endregion

        #region Events
        public static void Event_OnStatsTrigger(Dictionary<string, object> message) {
            try {
                foreach (KeyValuePair<string, object> kvp in message) {
                    string value = (string)kvp.Value;

                    switch (kvp.Key) {
                        case Codebase.Constants.SOG:
                            // MatchGoalPatch and RecordStop already account for shots faced.
                            break;

                        case Codebase.Constants.LOGIC:
                            _logic = bool.Parse(value);
                            if (!_logic) EndControl();
                            break;
                    }
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_OnStatsTrigger)}.\n{ex}", ModServerConfig);
            }
        }

        /// <summary>
        /// Method called when a client has connected (joined a server) on the server-side.
        /// Used to set server-sided stuff after the game has loaded.
        /// </summary>
        internal static void Event_OnClientConnected(ulong clientId) {
            if (!ServerFunc.IsDedicatedServer())
                return;

            //Logging.Log("Event_Everyone_OnClientConnected", ModServerConfig);

            try {
                Server_RegisterNamedMessageHandler();

                Player connectedPlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                _players_ClientId_SteamId[clientId] = connectedPlayer ? connectedPlayer.SteamId : "";

                // Send the required client version so the client can compare and notify the user if outdated
                NetworkCommunication.SendData(Constants.MOD_NAME + "_" + nameof(MOD_VERSION), COMPATIBLE_CLIENT_VERSION, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_OnClientConnected)}.\n{ex}", ModServerConfig);
            }
        }

        /// <summary>
        /// Method called when a client has disconnect (left a server) on the server-side.
        /// Used to unset data linked to the player like rule status.
        /// </summary>
        internal static void Event_OnClientDisconnected(ulong clientId) {
            if (!ServerFunc.IsDedicatedServer())
                return;

            //Logging.Log("Event_Everyone_OnClientDisconnected", ModServerConfig);

            try {
                BoardPeers.Remove(clientId);
                if (LegacyPeers.Remove(clientId) && LegacyPeers.Count == 0) _pendingStatUpdates.Clear();
                if (_players_ClientId_SteamId.TryGetValue(clientId, out var clientSteamId) && !string.IsNullOrEmpty(clientSteamId)) {
                    if (clientSteamId == Control.Owner) CloseInterval("Departed");
                    Control.Forget(clientSteamId, Time.timeAsDouble);
                    ForgetContact(clientSteamId);
                }

                _players_ClientId_SteamId.Remove(clientId);
                _clientReportedModVersions.Remove(clientId);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_OnClientDisconnected)}.\n{ex}", ModServerConfig);
            }
        }

        /// <summary>
        /// Method called when the client has stopped on the client-side.
        /// Used to reset the config so that it doesn't carry over between servers.
        /// </summary>
        /// <param name="message">Dictionary of string and object, content of the event.</param>
        internal static void Event_Client_OnClientStopped() {
            if (NetworkManager.Singleton == null || ServerFunc.IsDedicatedServer())
                return;

            //Logging.Log("Event_OnClientStopped", _clientConfig);

            try {
                StopClientClockExportLoop();
                ModServerConfig = new ModServerConfig();

                DisconnectBoard();
                _serverHasResponded = false;
                _askServerForStartupDataCount = 0;

                foreach (int key in new List<int>(_stars.Keys))
                    _stars[key] = "";
                _stickSaves.Clear();
                _bodySaves.Clear();
                _homePlateSaves.Clear();
                _homePlateShots.Clear();
                _passes.Clear();
                _blocks.Clear();
                _hits.Clear();
                _takeaways.Clear();
                _turnovers.Clear();
                _exits.Clear();
                _entries.Clear();
                _shotAttempts.Clear();
                _puckBattleWins.Clear();
                _puckBattleLosses.Clear();
                _goals.Clear();
                // Reset SOG and save percentage
                Client_ResetSOG();
                Client_ResetSavePerc();
                // Reset puck touches
                Client_ResetPuckTouches();
                // Reset possession time and related tracking
                Client_ResetPossessionTime();
                // Reset puck battles
                Client_ResetPuckBattles();
                // Reset home plate SOGs
                Client_ResetHomePlateSogs();
                // Reset team stats
                Client_ResetTeamStats();

                ScoreboardModifications(false);
            }
            catch (Exception ex) {
                Logging.LogError($"Error in {nameof(Event_Client_OnClientStopped)}.\n{ex}", _clientConfig);
            }
        }

        // StickSpawned follows attachment and StickDespawned precedes detachment.
        // Player state can change on either side of those events.
        internal static void UpdateShift(Player player, bool leaving, double at = -1) {
            if (!Shifts.Running || !player || player.IsReplay) return;
            bool active = !leaving && player.Phase == PlayerPhase.Play && player.IsCharacterSpawned &&
                PlayerUtils.IsPlayingTeam(player.Team);
            var opened = Shifts.Set(player.SteamId, active, at >= 0 ? at : MatchClock.Read(Time.timeAsDouble),
                player.Team, player.Role == PlayerRole.Goalie);
            if (opened == null) return;
            shiftRows.Add(new ControlEvent {
                EventType = PlayByPlayEventType.Shift, Shift = opened,
                PlayerSteamId = player.SteamId, Team = opened.Team == PlayerTeam.Blue ? "Blue" : "Red",
                PlayerPosition = opened.Goalie ? "G" : "S", Period = GetCurrentPeriod(), GameTime = GetCurrentGameTime(),
                Draw = _faceoffRecordedForCurrentPeriod ? drawNumber : drawNumber + 1
            });
        }

        internal static void Event_OnPlayerRoleChanged(PlayerGameStateChanged message) {
            var player = message.Player;
            if (!player || player.IsReplay) return;
            UpdateShift(player, false);
            rosterSnapshot = null;
            string playerSteamId = player.SteamId;
            if (string.IsNullOrEmpty(playerSteamId)) return;

            // Only the changed player can have a new client-to-Steam mapping.
            if (!player.IsBot) _players_ClientId_SteamId[player.OwnerClientId] = playerSteamId;
            var oldGameState = message.OldGameState;
            var newRole = message.NewGameState.Role;
            if (oldGameState.Role == newRole)
                return;

            if (newRole != PlayerRole.Goalie) {
                if (!_sog.TryGetValue(playerSteamId, out int _))
                    _sog.Add(playerSteamId, 0);

                if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.SOG + playerSteamId, _sog[playerSteamId].ToString());
            }
            else {
                if (!_savePerc.TryGetValue(playerSteamId, out var _))
                    _savePerc.Add(playerSteamId, (0, 0));

                if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.SAVEPERC + playerSteamId, _savePerc[playerSteamId].ToString());
            }
        }
        #endregion

        #region Methods/Functions

        /// <summary>
        /// Formats time in seconds as "M:SS" (e.g., 213 seconds = "3:33")
        /// </summary>
        /// <param name="timeSeconds">Time in seconds</param>
        /// <returns>Formatted string as "M:SS"</returns>
        private static string FormatTimeAsMinutesSeconds(double timeSeconds) {
            int totalSeconds = (int)timeSeconds;
            int minutes = totalSeconds / 60;
            int seconds = totalSeconds % 60;
            return $"{minutes}:{seconds:D2}";
        }

        private static string DetermineShotFlag(Vector3 position, PlayerTeam playerTeam) {
            Vector3 local = RinkSpace.ToLocal(position);
            return ScoringRules.Slot(playerTeam, local.x, local.z) ? "HomePlate" : "Outside";
        }

        /// <summary>
        /// Use the game clock for ice time and native role totals for position and fallback.
        /// </summary>
        private static void CalculateTimeOnIce(Dictionary<string, (PlayerTeam Team, bool Goalie, double Seconds)> primaryRoles,
            Dictionary<string,IceTime> usage, List<PlayerResult> nativeRows) {
            IceTime Line(string id) {
                if (!usage.TryGetValue(id,out var total)) usage.Add(id,total = new IceTime());
                return total;
            }
            _timeOnIceSeconds.Clear();
            var timed = new Dictionary<string, double>();
            foreach (var row in MatchStatisticsRegistry.PlayerResults) {
                if (row == null || string.IsNullOrEmpty(row.steamId)) continue;
                nativeRows?.Add(row); // Include zero-minute rows and both sides of a team switch.
                double seconds = (row.skater?.timeOnIce ?? 0) + (row.goalie?.timeOnIce ?? 0);
                if (seconds <= 0) continue;
                Line(row.steamId).AddNative(row.skater,row.goalie);
                timed.TryGetValue(row.steamId, out double total);
                timed[row.steamId] = total + seconds;
                // Keep the longest playing-team stint, preserving the first row on ties.
                if (PlayerUtils.IsPlayingTeam(row.team) &&
                    (!primaryRoles.TryGetValue(row.steamId, out var prior) || seconds > prior.Seconds)) {
                    primaryRoles[row.steamId] = (row.team, (row.goalie?.timeOnIce ?? 0) > (row.skater?.timeOnIce ?? 0), seconds);
                }
            }
            var fallback = new RosterClock(timed);
            double end = 0;
            foreach (var row in _playByPlayEvents.OrderBy(e => e.GameTime)) {
                if (row.GameTime < 0) continue;
                end = row.GameTime;
                if (row.EventType == PlayByPlayEventType.GameEnd) break;
                fallback.Sample(row.GameTime, row.TeamForwardsSteamID, row.TeamDefencemenSteamID,
                    row.TeamGoalieSteamID, row.OpposingTeamForwardsSteamID, row.OpposingTeamDefencemenSteamID,
                    row.OpposingTeamGoalieSteamID);
            }
            fallback.Finish(end);
            double shiftEnd = MatchClock.Read(Time.timeAsDouble);
            Shifts.ApplyTo(timed, shiftEnd);
            foreach (var shift in shiftRows) {
                Line(shift.PlayerSteamId).AddShift(shift.Shift.Goalie,shift.Shift.Seconds(shiftEnd));
            }
            foreach (var span in intervals) {
                if (span.PlayerPosition == "G")
                    Line(span.PlayerSteamId).GoalieControl += ReferenceEquals(span,currentInterval)
                        ? Time.timeAsDouble - span.Started : span.Duration;
            }
            foreach (var pair in timed) _timeOnIceSeconds[pair.Key] = end > 0 ? Math.Min(pair.Value, end) : pair.Value;
        }

        private static HashSet<string> ExtractSteamIdsFromRosterField(string rosterField) =>
            RosterClock.Ids(rosterField);

        /// <summary>
        /// Calculates Plus/Minus for all skaters based on goal events
        /// Skaters get +1 for being on ice when their team scores, -1 when opponent scores
        /// Goalies do not have +/- (only skaters)
        /// </summary>
        private static void CalculatePlusMinus() {
            // Clear existing +/- stats
            _plusMinus.Clear();
            
            // Get all goal events (excluding own goals)
            var goalEvents = _playByPlayEvents
                    .Where(e => e.EventType == PlayByPlayEventType.Goal || e.EventType == PlayByPlayEventType.OwnGoal)
                .OrderBy(e => e.GameTime)
                .ToList();
            
            foreach (var goalEvent in goalEvents) {
                // Get the scoring team from the goal event
                PlayerTeam scoringTeam = (PlayerTeam)goalEvent.PlayerTeam;
                if (scoringTeam == PlayerTeam.None)
                    continue;

                PlayerTeam opposingTeam = scoringTeam == PlayerTeam.Blue ? PlayerTeam.Red : PlayerTeam.Blue;
                
                // Extract all skaters on ice from roster data
                HashSet<string> scoringTeamSkaters = new HashSet<string>();
                HashSet<string> opposingTeamSkaters = new HashSet<string>();
                
                // Get skaters from scoring team (forwards + defencemen, exclude goalies)
                // Note: TeamForwardsSteamID/TeamDefencemenSteamID are from the goal scorer's team perspective
                // OpposingTeamForwardsSteamID/OpposingTeamDefencemenSteamID are from the opposing team
                // Since goalEvent.PlayerTeam is the scoring team, TeamForwardsSteamID is always the scoring team
                scoringTeamSkaters.UnionWith(ExtractSteamIdsFromRosterField(goalEvent.TeamForwardsSteamID));
                scoringTeamSkaters.UnionWith(ExtractSteamIdsFromRosterField(goalEvent.TeamDefencemenSteamID));
                
                opposingTeamSkaters.UnionWith(ExtractSteamIdsFromRosterField(goalEvent.OpposingTeamForwardsSteamID));
                opposingTeamSkaters.UnionWith(ExtractSteamIdsFromRosterField(goalEvent.OpposingTeamDefencemenSteamID));
                    // Skater fields already exclude the goalie at the time of the goal.
                    // A later change of position cannot rewrite a previous shift.
                    if (goalEvent.EventType == PlayByPlayEventType.OwnGoal)
                        (scoringTeamSkaters, opposingTeamSkaters) = (opposingTeamSkaters, scoringTeamSkaters);
                foreach (string steamId in scoringTeamSkaters) {
                    if (string.IsNullOrEmpty(steamId))
                        continue;
                    
                    if (!_plusMinus.TryGetValue(steamId, out int _))
                        _plusMinus.Add(steamId, 0);
                    _plusMinus[steamId] += 1;
                }
                
                // Give -1 to all skaters on opposing team
                foreach (string steamId in opposingTeamSkaters) {
                    if (string.IsNullOrEmpty(steamId))
                        continue;
                    
                    if (!_plusMinus.TryGetValue(steamId, out int _))
                        _plusMinus.Add(steamId, 0);
                    _plusMinus[steamId] -= 1;
                }
            }
        }

        /// <summary>
        /// Tell the server which Stats build this client is running. UIScoreboard.Render
        /// does not run until the scoreboard is open, and the version hub marks the mod
        /// missing after 22 seconds with no report.
        /// </summary>
        private static void EnsureClientHandshake() {
            if (ServerFunc.IsDedicatedServer())
                return;

            NetworkManager network = NetworkManager.Singleton;
            if (network?.CustomMessagingManager == null || !network.IsConnectedClient)
                return;

            if (network.IsHost) {
                if (InPractice) Practice.Start();
                else Practice.Stop();
                return;
            }
            // Netcode builds a new CustomMessagingManager per session, so a handler
            // registered before connecting is lost and server replies are dropped.
            if (!_hasRegisteredWithNamedMessageHandler || !ReferenceEquals(_clientMessagingManager, network.CustomMessagingManager)) {
                DisconnectBoard();
                _serverHasResponded = false;
                _askServerForStartupDataCount = 0;
                network.CustomMessagingManager.RegisterNamedMessageHandler(BoardChannel, ReceiveBoard);
                network.CustomMessagingManager.RegisterNamedMessageHandler(Constants.FROM_SERVER_TO_CLIENT, ReceiveData);
                _clientMessagingManager = network.CustomMessagingManager;
                _hasRegisteredWithNamedMessageHandler = true;
            }

            // A server version push must not count as the client having checked in.
            bool needAnnounce = _askServerForStartupDataCount == 0 || !_serverHasResponded;
            if (!needAnnounce)
                return;
            if (_askServerForStartupDataCount >= 10)
                return;

            DateTime now = DateTime.UtcNow;
            if (_lastDateTimeAskStartupData + TimeSpan.FromSeconds(1) >= now)
                return;

            _lastDateTimeAskStartupData = now;
            _askServerForStartupDataCount++;
            NetworkCommunication.SendData(Constants.ASK_SERVER_FOR_STARTUP_DATA, MOD_VERSION, NetworkManager.ServerClientId, Constants.FROM_CLIENT_TO_SERVER, _clientConfig);
        }

        private sealed class ClientVersionAnnounceHost : MonoBehaviour {
            private static ClientVersionAnnounceHost _instance;

            internal static void Ensure() {
                if (_instance != null)
                    return;
                var go = new GameObject("StatsClientVersionAnnounce");
                UnityEngine.Object.DontDestroyOnLoad(go);
                go.hideFlags = HideFlags.HideAndDontSave;
                _instance = go.AddComponent<ClientVersionAnnounceHost>();
            }

            internal static void DestroyHost() {
                if (_instance == null)
                    return;
                UnityEngine.Object.Destroy(_instance.gameObject);
                _instance = null;
            }

            private void Update() {
                double now = Time.unscaledTimeAsDouble;
                if (now >= nextHandshakeCheck) {
                    nextHandshakeCheck = now + 1;
                    EnsureClientHandshake();
                }
                if (negotiatedBoard && now >= nextBoardPoll) PollBoard();
                if (waitingDetail != null && now >= nextDetail) SendHover(now);
            }
        }

        private static void Server_RegisterNamedMessageHandler() {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.CustomMessagingManager != null && !_hasRegisteredWithNamedMessageHandler) {
                Logging.Log($"RegisterNamedMessageHandler {Constants.FROM_CLIENT_TO_SERVER}.", ModServerConfig);
                NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(BoardChannel, ReceiveBoard);
                NetworkManager.Singleton.CustomMessagingManager.RegisterNamedMessageHandler(Constants.FROM_CLIENT_TO_SERVER, ReceiveData);

                _hasRegisteredWithNamedMessageHandler = true;
            }
        }

        /// <summary>
        /// Method that manages received data from client-server communications.
        /// </summary>
        /// <param name="clientId">Ulong, Id of the client that sent the data. (0 if the server sent the data)</param>
        /// <param name="reader">FastBufferReader, stream containing the received data.</param>
        public static void ReceiveData(ulong clientId, FastBufferReader reader) {
            try {
                string dataName, dataStr;
                if (clientId == NetworkManager.ServerClientId) // If client Id is 0, we received data from the server, so we are client-sided.
                    (dataName, dataStr) = NetworkCommunication.GetData(clientId, reader, _clientConfig);
                else
                    (dataName, dataStr) = NetworkCommunication.GetData(clientId, reader, ModServerConfig);

                // Normalize corrupted RESET_ALL (defense-in-depth if send uses ReliableSequenced)
                bool isClientFromServer = clientId == NetworkManager.ServerClientId;
                bool isShortUnstructuredPayload = dataStr != null && dataStr.Length <= 4 && !dataStr.Contains(';');
                bool couldBeCorruptedReset = isClientFromServer && dataName != null && dataName.StartsWith(Constants.MOD_NAME) && dataName != RESET_ALL
                    && dataName.Length <= Constants.MOD_NAME.Length + 5
                    && (dataStr == "1" || isShortUnstructuredPayload);
                if (couldBeCorruptedReset) {
                    dataName = RESET_ALL;
                    dataStr = "1";
                }

                switch (dataName) {
                    case Constants.MOD_NAME + "_" + nameof(MOD_VERSION): // CLIENT-SIDE: server sends the required client version; compare and notify if outdated.
                        _serverHasResponded = true;
#if DEBUG_MODE
                        DebugTrace.Section("NETWORK HANDSHAKE");
                        DebugTrace.Write("NETWORK", $"CLIENT received required version from server. required='{dataStr}' ours='{MOD_VERSION}' match={MOD_VERSION == dataStr}");
#endif
                        // Hidden scoreboards initialize on their next visible Render.
                        if (StatsLive.Scoreboard && StatsLive.Scoreboard.IsVisible)
                            StyleScoreboard(StatsLive.Scoreboard);
                        if (_clientConfig.LogClientSideStats) EnsureClientClockExportLoop();
                        break;

                    case Constants.MOD_NAME + "_kick": // SERVER-SIDE: old clients (pre-graceful-update code) send this when their version doesn't match.
                        // Do NOT kick — just broadcast a public notice so the server is aware and the player knows to update.
                        if (dataStr != "1")
                            break;
                        try {
                            Player outdatedPlayer = PlayerRegistry.GetPlayerByClientId(clientId);
                            if (outdatedPlayer != null && !string.IsNullOrEmpty(outdatedPlayer.Username))
                                Logging.Log($"Client {clientId} ({outdatedPlayer.Username}) has outdated Stats mod — ignoring kick request.", ModServerConfig);
                        } catch { }
                        break;

                    case Constants.ASK_SERVER_FOR_STARTUP_DATA: // SERVER-SIDE : client sends its MOD_VERSION; respond with our required version + batch stats.
                        if (string.IsNullOrEmpty(dataStr))
                            break;
#if DEBUG_MODE
                        DebugTrace.Section("NETWORK HANDSHAKE");
                        DebugTrace.Write("NETWORK", $"SERVER received ASK_SERVER_FOR_STARTUP_DATA from clientId={clientId} clientVersion='{dataStr}'. Sending COMPATIBLE_CLIENT_VERSION={COMPATIBLE_CLIENT_VERSION}");
                        DebugTrace.Flush();
#endif
                        NetworkCommunication.SendData(Constants.MOD_NAME + "_" + nameof(MOD_VERSION), COMPATIBLE_CLIENT_VERSION, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);

                        if (_clientReportedModVersions.TryGetValue(clientId, out string _))
                            _clientReportedModVersions[clientId] = dataStr;
                        else
                            _clientReportedModVersions.Add(clientId, dataStr);

                        DalfClientVersionHub.Report(
                            clientId,
                            DalfClientVersionHub.KeyStats,
                            dataStr,
                            IsClientModVersionOutdated(dataStr, COMPATIBLE_CLIENT_VERSION));

                        int capability = BoardWire.Capability(dataStr);
                        if (capability >= 0) {
                            EnableBoard(clientId, capability);
                            foreach (var star in _stars)
                                if (!string.IsNullOrEmpty(star.Value))
                                    NetworkCommunication.SendData(STAR, $"{star.Value};{star.Key}", clientId,
                                        Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                            break;
                        }
                        BoardPeers.Remove(clientId);
                        Control.Flush(Time.timeAsDouble);
                        LegacyPeers.Add(clientId);
                        if (_sog.Count != 0) {
                            string batchSOG = "";
                            foreach (string key in new List<string>(_sog.Keys))
                                batchSOG += key + ';' + _sog[key].ToString() + ';';
                            batchSOG = batchSOG.Remove(batchSOG.Length - 1);
                            NetworkCommunication.SendData(BATCH_SOG, batchSOG, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_savePerc.Count != 0) {
                            string batchSavePerc = "";
                            foreach (string key in new List<string>(_savePerc.Keys))
                                batchSavePerc += key + ';' + _savePerc[key].ToString() + ';';
                            batchSavePerc = batchSavePerc.Remove(batchSavePerc.Length - 1);
                            NetworkCommunication.SendData(BATCH_SAVEPERC, batchSavePerc, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_blocks.Count > 0) {
                            string blocks = string.Join(";", _blocks.Keys.Select(id => id + ";" + _blocks[id]));
                            NetworkCommunication.SendData(BATCH_BLOCK, blocks, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }
                        if (_hits.Count != 0) {
                            string batchHits = "";
                            foreach (string key in new List<string>(_hits.Keys))
                                batchHits += key + ';' + _hits[key].ToString() + ';';
                            batchHits = batchHits.Remove(batchHits.Length - 1);
                            NetworkCommunication.SendData(BATCH_HIT, batchHits, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_turnovers.Count != 0) {
                            string batchTurnovers = "";
                            foreach (string key in new List<string>(_turnovers.Keys))
                                batchTurnovers += key + ';' + _turnovers[key].ToString() + ';';
                            batchTurnovers = batchTurnovers.Remove(batchTurnovers.Length - 1);
                            NetworkCommunication.SendData(BATCH_TURNOVER, batchTurnovers, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_takeaways.Count != 0) {
                            string batchTakeaways = "";
                            foreach (string key in new List<string>(_takeaways.Keys))
                                batchTakeaways += key + ';' + _takeaways[key].ToString() + ';';
                            batchTakeaways = batchTakeaways.Remove(batchTakeaways.Length - 1);
                            NetworkCommunication.SendData(BATCH_TAKEAWAY, batchTakeaways, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_passes.Count != 0) {
                            string batchPasses = "";
                            foreach (string key in new List<string>(_passes.Keys))
                                batchPasses += key + ';' + _passes[key].ToString() + ';';
                            batchPasses = batchPasses.Remove(batchPasses.Length - 1);
                            NetworkCommunication.SendData(BATCH_PASS, batchPasses, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_puckTouches.Count != 0) {
                            string batchPuckTouches = "";
                            foreach (string key in new List<string>(_puckTouches.Keys))
                                batchPuckTouches += key + ';' + _puckTouches[key].ToString() + ';';
                            batchPuckTouches = batchPuckTouches.Remove(batchPuckTouches.Length - 1);
                            NetworkCommunication.SendData(BATCH_PUCK_TOUCH, batchPuckTouches, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_exits.Count != 0) {
                            string batchExits = "";
                            foreach (string key in new List<string>(_exits.Keys))
                                batchExits += key + ';' + _exits[key].ToString() + ';';
                            batchExits = batchExits.Remove(batchExits.Length - 1);
                            NetworkCommunication.SendData(BATCH_EXIT, batchExits, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_entries.Count != 0) {
                            string batchEntries = "";
                            foreach (string key in new List<string>(_entries.Keys))
                                batchEntries += key + ';' + _entries[key].ToString() + ';';
                            batchEntries = batchEntries.Remove(batchEntries.Length - 1);
                            NetworkCommunication.SendData(BATCH_ENTRY, batchEntries, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_possessionTimeSeconds.Count != 0) {
                            string batchPossessionTime = "";
                            foreach (string key in new List<string>(_possessionTimeSeconds.Keys))
                                batchPossessionTime += key + ';' + PossessionLedger.Encode(_possessionTimeSeconds[key]) + ';';
                            batchPossessionTime = batchPossessionTime.Remove(batchPossessionTime.Length - 1);
                            NetworkCommunication.SendData(BATCH_POSSESSION_TIME, batchPossessionTime, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_puckBattleWins.Count != 0) {
                            string batchPuckBattleWins = "";
                            foreach (string key in new List<string>(_puckBattleWins.Keys))
                                batchPuckBattleWins += key + ';' + _puckBattleWins[key].ToString() + ';';
                            batchPuckBattleWins = batchPuckBattleWins.Remove(batchPuckBattleWins.Length - 1);
                            NetworkCommunication.SendData(BATCH_PUCK_BATTLE_WINS, batchPuckBattleWins, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_puckBattleLosses.Count != 0) {
                            string batchPuckBattleLosses = "";
                            foreach (string key in new List<string>(_puckBattleLosses.Keys))
                                batchPuckBattleLosses += key + ';' + _puckBattleLosses[key].ToString() + ';';
                            batchPuckBattleLosses = batchPuckBattleLosses.Remove(batchPuckBattleLosses.Length - 1);
                            NetworkCommunication.SendData(BATCH_PUCK_BATTLE_LOSSES, batchPuckBattleLosses, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_shotAttempts.Count != 0) {
                            string batchShotAttempts = "";
                            foreach (string key in new List<string>(_shotAttempts.Keys))
                                batchShotAttempts += key + ';' + _shotAttempts[key].ToString() + ';';
                            batchShotAttempts = batchShotAttempts.Remove(batchShotAttempts.Length - 1);
                            NetworkCommunication.SendData(BATCH_SHOT_ATTEMPTS, batchShotAttempts, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_homePlateSogs.Count != 0) {
                            string batchHomePlateSogs = "";
                            foreach (string key in new List<string>(_homePlateSogs.Keys))
                                batchHomePlateSogs += key + ';' + _homePlateSogs[key].ToString() + ';';
                            batchHomePlateSogs = batchHomePlateSogs.Remove(batchHomePlateSogs.Length - 1);
                            NetworkCommunication.SendData(BATCH_HOME_PLATE_SOGS, batchHomePlateSogs, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        // Send team stats
                        if (_teamShots.Count != 0) {
                            string batchTeamShots = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamShots.Keys))
                                batchTeamShots += team.ToString() + ';' + _teamShots[team].ToString() + ';';
                            batchTeamShots = batchTeamShots.Remove(batchTeamShots.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_SHOTS, batchTeamShots, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamShotAttempts.Count != 0) {
                            string batchTeamShotAttempts = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamShotAttempts.Keys))
                                batchTeamShotAttempts += team.ToString() + ';' + _teamShotAttempts[team].ToString() + ';';
                            batchTeamShotAttempts = batchTeamShotAttempts.Remove(batchTeamShotAttempts.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_SHOT_ATTEMPTS, batchTeamShotAttempts, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamHomePlateSogs.Count != 0) {
                            string batchTeamHomePlateSogs = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamHomePlateSogs.Keys))
                                batchTeamHomePlateSogs += team.ToString() + ';' + _teamHomePlateSogs[team].ToString() + ';';
                            batchTeamHomePlateSogs = batchTeamHomePlateSogs.Remove(batchTeamHomePlateSogs.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_HOME_PLATE_SOGS, batchTeamHomePlateSogs, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamFaceoffWins.Count != 0) {
                            string batchTeamFaceoffWins = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamFaceoffWins.Keys))
                                batchTeamFaceoffWins += team.ToString() + ';' + _teamFaceoffWins[team].ToString() + ';';
                            batchTeamFaceoffWins = batchTeamFaceoffWins.Remove(batchTeamFaceoffWins.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_FACEOFF_WINS, batchTeamFaceoffWins, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamFaceoffTotal.Count != 0) {
                            string batchTeamFaceoffTotal = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamFaceoffTotal.Keys))
                                batchTeamFaceoffTotal += team.ToString() + ';' + _teamFaceoffTotal[team].ToString() + ';';
                            batchTeamFaceoffTotal = batchTeamFaceoffTotal.Remove(batchTeamFaceoffTotal.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_FACEOFF_TOTAL, batchTeamFaceoffTotal, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamTakeaways.Count != 0) {
                            string batchTeamTakeaways = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamTakeaways.Keys))
                                batchTeamTakeaways += team.ToString() + ';' + _teamTakeaways[team].ToString() + ';';
                            batchTeamTakeaways = batchTeamTakeaways.Remove(batchTeamTakeaways.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_TAKEAWAYS, batchTeamTakeaways, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamTurnovers.Count != 0) {
                            string batchTeamTurnovers = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamTurnovers.Keys))
                                batchTeamTurnovers += team.ToString() + ';' + _teamTurnovers[team].ToString() + ';';
                            batchTeamTurnovers = batchTeamTurnovers.Remove(batchTeamTurnovers.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_TURNOVERS, batchTeamTurnovers, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamExits.Count != 0) {
                            string batchTeamExits = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamExits.Keys))
                                batchTeamExits += team.ToString() + ';' + _teamExits[team].ToString() + ';';
                            batchTeamExits = batchTeamExits.Remove(batchTeamExits.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_EXITS, batchTeamExits, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamEntries.Count != 0) {
                            string batchTeamEntries = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamEntries.Keys))
                                batchTeamEntries += team.ToString() + ';' + _teamEntries[team].ToString() + ';';
                            batchTeamEntries = batchTeamEntries.Remove(batchTeamEntries.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_ENTRIES, batchTeamEntries, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamPasses.Count != 0) {
                            string batchTeamPasses = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamPasses.Keys))
                                batchTeamPasses += team.ToString() + ';' + _teamPasses[team].ToString() + ';';
                            batchTeamPasses = batchTeamPasses.Remove(batchTeamPasses.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_PASSES, batchTeamPasses, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamPossessionTime.Count != 0) {
                            string batchTeamPossessionTime = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamPossessionTime.Keys))
                                batchTeamPossessionTime += team.ToString() + ';' + PossessionLedger.Encode(_teamPossessionTime[team]) + ';';
                            batchTeamPossessionTime = batchTeamPossessionTime.Remove(batchTeamPossessionTime.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_POSSESSION_TIME, batchTeamPossessionTime, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamPuckBattleWins.Count != 0) {
                            string batchTeamPuckBattleWins = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamPuckBattleWins.Keys))
                                batchTeamPuckBattleWins += team.ToString() + ';' + _teamPuckBattleWins[team].ToString() + ';';
                            batchTeamPuckBattleWins = batchTeamPuckBattleWins.Remove(batchTeamPuckBattleWins.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_PUCK_BATTLE_WINS, batchTeamPuckBattleWins, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        if (_teamPuckBattleLosses.Count != 0) {
                            string batchTeamPuckBattleLosses = "";
                            foreach (PlayerTeam team in new List<PlayerTeam>(_teamPuckBattleLosses.Keys))
                                batchTeamPuckBattleLosses += team.ToString() + ';' + _teamPuckBattleLosses[team].ToString() + ';';
                            batchTeamPuckBattleLosses = batchTeamPuckBattleLosses.Remove(batchTeamPuckBattleLosses.Length - 1);
                            NetworkCommunication.SendData(BATCH_TEAM_PUCK_BATTLE_LOSSES, batchTeamPuckBattleLosses, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        // Send stick saves
                        if (_stickSaves.Count != 0) {
                            string batchStickSaves = "";
                            foreach (string key in new List<string>(_stickSaves.Keys))
                                batchStickSaves += key + ';' + _stickSaves[key].ToString() + ';';
                            batchStickSaves = batchStickSaves.Remove(batchStickSaves.Length - 1);
                            NetworkCommunication.SendData(BATCH_STICK_SAVES, batchStickSaves, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        // Send body saves
                        if (_bodySaves.Count != 0) {
                            string batchBodySaves = "";
                            foreach (string key in new List<string>(_bodySaves.Keys))
                                batchBodySaves += key + ';' + _bodySaves[key].ToString() + ';';
                            batchBodySaves = batchBodySaves.Remove(batchBodySaves.Length - 1);
                            NetworkCommunication.SendData(BATCH_BODY_SAVES, batchBodySaves, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        // Send home plate saves
                        if (_homePlateSaves.Count != 0) {
                            string batchHomePlateSaves = "";
                            foreach (string key in new List<string>(_homePlateSaves.Keys))
                                batchHomePlateSaves += key + ';' + _homePlateSaves[key].ToString() + ';';
                            batchHomePlateSaves = batchHomePlateSaves.Remove(batchHomePlateSaves.Length - 1);
                            NetworkCommunication.SendData(BATCH_HOME_PLATE_SAVES, batchHomePlateSaves, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        // Send home plate shots faced
                        if (_homePlateShots.Count != 0) {
                            string batchHomePlateShots = "";
                            foreach (string key in new List<string>(_homePlateShots.Keys))
                                batchHomePlateShots += key + ';' + _homePlateShots[key].ToString() + ';';
                            batchHomePlateShots = batchHomePlateShots.Remove(batchHomePlateShots.Length - 1);
                            NetworkCommunication.SendData(BATCH_HOME_PLATE_SHOTS_FACED, batchHomePlateShots, clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        }

                        foreach (int key in new List<int>(_stars.Keys))
                            NetworkCommunication.SendData(STAR, $"{_stars[key]};{key}", clientId, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig);
                        break;

                    /*case RESET_SOG:
                        if (dataStr != "1")
                            break;

                        Client_ResetSOG();
                        break;

                    case RESET_SAVEPERC:
                        if (dataStr != "1")
                            break;

                        Client_ResetSavePerc();
                        break;*/

                    case RESET_ALL:
                        if (dataStr != "1")
                            break;

                        Client_ResetSOG();
                        Client_ResetSavePerc();
                        Client_ResetPasses();
                        Client_ResetBlocks();
                        Client_ResetHits();
                        Client_ResetTakeaways();
                        Client_ResetTurnovers();
                        Client_ResetExits();
                        Client_ResetEntries();
                        Client_ResetShotAttempts();
                        Client_ResetHomePlateSogs();
                        Client_ResetPuckTouches();
                        Client_ResetPossessionTime();
                        Client_ResetPuckBattles();
                        Client_ResetStickSaves();
                        Client_ResetBodySaves();
                        Client_ResetHomePlateSaves();
                        Client_ResetHomePlateShots();
                        Client_ResetTeamStats();
                        Client_RefreshTooltipsAndLabelsAfterReset();
                        break;

                    case BATCH_SOG:
                        string[] splittedSOG = dataStr.Split(';');
                        string steamIdSOG = "";
                        for (int i = 0; i < splittedSOG.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdSOG = splittedSOG[i];
                            else // SOG
                                ReceiveData_SOG(steamIdSOG, splittedSOG[i]);
                        }
                        break;

                    case BATCH_SAVEPERC:
                        string[] splittedSavePerc = dataStr.Split(';');
                        string steamIdSavePerc = "";
                        for (int i = 0; i < splittedSavePerc.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdSavePerc = splittedSavePerc[i];
                            else // SavePerc
                                ReceiveData_SavePerc(steamIdSavePerc, splittedSavePerc[i]);
                        }
                        break;

                    case STAR:
                        string[] splittedStar = dataStr.Split(';');
                        string steamIdStar = "";
                        for (int i = 0; i < splittedStar.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdStar = splittedStar[i];
                            else // Star index
                                ReceiveData_Star(steamIdStar, splittedStar[i]);
                        }
                        break;

                    case BATCH_BLOCK:
                        string[] splittedBlocks = dataStr.Split(';');
                        string steamIdBlock = "";
                        for (int i = 0; i < splittedBlocks.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdBlock = splittedBlocks[i];
                            else // Blocks
                                ReceiveData_Block(steamIdBlock, splittedBlocks[i]);
                        }
                        break;

                    case BATCH_HIT:
                        string[] splittedHits = dataStr.Split(';');
                        string steamIdHit = "";
                        for (int i = 0; i < splittedHits.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdHit = splittedHits[i];
                            else // Hits
                                ReceiveData_Hit(steamIdHit, splittedHits[i]);
                        }
                        break;

                    case BATCH_TURNOVER:
                        string[] splittedTurnovers = dataStr.Split(';');
                        string steamIdTurnover = "";
                        for (int i = 0; i < splittedTurnovers.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdTurnover = splittedTurnovers[i];
                            else // Turnovers
                                ReceiveData_Turnover(steamIdTurnover, splittedTurnovers[i]);
                        }
                        break;

                    case BATCH_TAKEAWAY:
                        string[] splittedTakeaways = dataStr.Split(';');
                        string steamIdTakeaway = "";
                        for (int i = 0; i < splittedTakeaways.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdTakeaway = splittedTakeaways[i];
                            else // Takeaways
                                ReceiveData_Takeaway(steamIdTakeaway, splittedTakeaways[i]);
                        }
                        break;

                    case BATCH_PASS:
                        string[] splittedPasses = dataStr.Split(';');
                        string steamIdPass = "";
                        for (int i = 0; i < splittedPasses.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdPass = splittedPasses[i];
                            else // Passes
                                ReceiveData_Pass(steamIdPass, splittedPasses[i]);
                        }
                        break;

                    case BATCH_PUCK_TOUCH:
                        string[] splittedPuckTouches = dataStr.Split(';');
                        string steamIdPuckTouch = "";
                        for (int i = 0; i < splittedPuckTouches.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdPuckTouch = splittedPuckTouches[i];
                            else // Puck Touches
                                ReceiveData_PuckTouch(steamIdPuckTouch, splittedPuckTouches[i]);
                        }
                        break;

                    case BATCH_EXIT:
                        string[] splittedExits = dataStr.Split(';');
                        string steamIdExit = "";
                        for (int i = 0; i < splittedExits.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdExit = splittedExits[i];
                            else // Exits
                                ReceiveData_Exit(steamIdExit, splittedExits[i]);
                        }
                        break;

                    case BATCH_ENTRY:
                        string[] splittedEntries = dataStr.Split(';');
                        string steamIdEntry = "";
                        for (int i = 0; i < splittedEntries.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdEntry = splittedEntries[i];
                            else // Entries
                                ReceiveData_Entry(steamIdEntry, splittedEntries[i]);
                        }
                        break;

                    case BATCH_POSSESSION_TIME:
                        string[] splittedPossessionTime = dataStr.Split(';');
                        string steamIdPossessionTime = "";
                        for (int i = 0; i < splittedPossessionTime.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdPossessionTime = splittedPossessionTime[i];
                            else // Possession Time
                                ReceiveData_PossessionTime(steamIdPossessionTime, splittedPossessionTime[i]);
                        }
                        break;

                    case BATCH_PUCK_BATTLE_WINS:
                        string[] splittedPuckBattleWins = dataStr.Split(';');
                        string steamIdPuckBattleWins = "";
                        for (int i = 0; i < splittedPuckBattleWins.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdPuckBattleWins = splittedPuckBattleWins[i];
                            else // Puck Battle Wins
                                ReceiveData_PuckBattleWins(steamIdPuckBattleWins, splittedPuckBattleWins[i]);
                        }
                        break;

                    case BATCH_PUCK_BATTLE_LOSSES:
                        string[] splittedPuckBattleLosses = dataStr.Split(';');
                        string steamIdPuckBattleLosses = "";
                        for (int i = 0; i < splittedPuckBattleLosses.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdPuckBattleLosses = splittedPuckBattleLosses[i];
                            else // Puck Battle Losses
                                ReceiveData_PuckBattleLosses(steamIdPuckBattleLosses, splittedPuckBattleLosses[i]);
                        }
                        break;

                    case BATCH_SHOT_ATTEMPTS:
                        string[] splittedShotAttempts = dataStr.Split(';');
                        string steamIdShotAttempts = "";
                        for (int i = 0; i < splittedShotAttempts.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdShotAttempts = splittedShotAttempts[i];
                            else // Shot Attempts
                                ReceiveData_ShotAttempts(steamIdShotAttempts, splittedShotAttempts[i]);
                        }
                        break;


                    case BATCH_TEAM_SHOTS:
                        string[] splittedTeamShots = dataStr.Split(';');
                        string teamStrShots = "";
                        for (int i = 0; i < splittedTeamShots.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrShots = splittedTeamShots[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrShots, out PlayerTeam teamShots)) // Shots
                                ReceiveData_TeamShots(teamShots, splittedTeamShots[i]);
                        }
                        break;

                    case BATCH_TEAM_SHOT_ATTEMPTS:
                        string[] splittedTeamShotAttempts = dataStr.Split(';');
                        string teamStrShotAttempts = "";
                        for (int i = 0; i < splittedTeamShotAttempts.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrShotAttempts = splittedTeamShotAttempts[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrShotAttempts, out PlayerTeam teamShotAttempts)) // Shot Attempts
                                ReceiveData_TeamShotAttempts(teamShotAttempts, splittedTeamShotAttempts[i]);
                        }
                        break;


                    case BATCH_HOME_PLATE_SOGS:
                        string[] splittedHomePlateSogs = dataStr.Split(';');
                        string steamIdHomePlateSogs = "";
                        for (int i = 0; i < splittedHomePlateSogs.Length; i++) {
                            if (i % 2 == 0) // SteamId
                                steamIdHomePlateSogs = splittedHomePlateSogs[i];
                            else // Home Plate SOGs
                                ReceiveData_HomePlateSogs(steamIdHomePlateSogs, splittedHomePlateSogs[i]);
                        }
                        break;

                    case BATCH_TEAM_HOME_PLATE_SOGS:
                        string[] splittedTeamHomePlateSogs = dataStr.Split(';');
                        string teamStrHomePlateSogs = "";
                        for (int i = 0; i < splittedTeamHomePlateSogs.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrHomePlateSogs = splittedTeamHomePlateSogs[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrHomePlateSogs, out PlayerTeam teamHomePlateSogs)) // Home Plate SOGs
                                ReceiveData_TeamHomePlateSogs(teamHomePlateSogs, splittedTeamHomePlateSogs[i]);
                        }
                        break;

                    case BATCH_TEAM_PASSES:
                        string[] splittedTeamPasses = dataStr.Split(';');
                        string teamStrPasses = "";
                        for (int i = 0; i < splittedTeamPasses.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrPasses = splittedTeamPasses[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrPasses, out PlayerTeam teamPasses)) // Passes
                                ReceiveData_TeamPasses(teamPasses, splittedTeamPasses[i]);
                        }
                        break;

                    case BATCH_TEAM_FACEOFF_WINS:
                        string[] splittedTeamFaceoffWins = dataStr.Split(';');
                        string teamStrFaceoffWins = "";
                        for (int i = 0; i < splittedTeamFaceoffWins.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrFaceoffWins = splittedTeamFaceoffWins[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrFaceoffWins, out PlayerTeam teamFaceoffWins)) // Faceoff Wins
                                ReceiveData_TeamFaceoffWins(teamFaceoffWins, splittedTeamFaceoffWins[i]);
                        }
                        break;

                    case BATCH_TEAM_FACEOFF_TOTAL:
                        string[] splittedTeamFaceoffTotal = dataStr.Split(';');
                        string teamStrFaceoffTotal = "";
                        for (int i = 0; i < splittedTeamFaceoffTotal.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrFaceoffTotal = splittedTeamFaceoffTotal[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrFaceoffTotal, out PlayerTeam teamFaceoffTotal)) // Faceoff Total
                                ReceiveData_TeamFaceoffTotal(teamFaceoffTotal, splittedTeamFaceoffTotal[i]);
                        }
                        break;

                    case BATCH_TEAM_TAKEAWAYS:
                        string[] splittedTeamTakeaways = dataStr.Split(';');
                        string teamStrTakeaways = "";
                        for (int i = 0; i < splittedTeamTakeaways.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrTakeaways = splittedTeamTakeaways[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrTakeaways, out PlayerTeam teamTakeaways)) // Takeaways
                                ReceiveData_TeamTakeaways(teamTakeaways, splittedTeamTakeaways[i]);
                        }
                        break;

                    case BATCH_TEAM_TURNOVERS:
                        string[] splittedTeamTurnovers = dataStr.Split(';');
                        string teamStrTurnovers = "";
                        for (int i = 0; i < splittedTeamTurnovers.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrTurnovers = splittedTeamTurnovers[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrTurnovers, out PlayerTeam teamTurnovers)) // Turnovers
                                ReceiveData_TeamTurnovers(teamTurnovers, splittedTeamTurnovers[i]);
                        }
                        break;

                    case BATCH_TEAM_EXITS:
                        string[] splittedTeamExits = dataStr.Split(';');
                        string teamStrExits = "";
                        for (int i = 0; i < splittedTeamExits.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrExits = splittedTeamExits[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrExits, out PlayerTeam teamExits)) // Exits
                                ReceiveData_TeamExits(teamExits, splittedTeamExits[i]);
                        }
                        break;

                    case BATCH_TEAM_ENTRIES:
                        string[] splittedTeamEntries = dataStr.Split(';');
                        string teamStrEntries = "";
                        for (int i = 0; i < splittedTeamEntries.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrEntries = splittedTeamEntries[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrEntries, out PlayerTeam teamEntries)) // Entries
                                ReceiveData_TeamEntries(teamEntries, splittedTeamEntries[i]);
                        }
                        break;

                    case BATCH_TEAM_POSSESSION_TIME:
                        string[] splittedTeamPossessionTime = dataStr.Split(';');
                        string teamStrPossessionTime = "";
                        for (int i = 0; i < splittedTeamPossessionTime.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrPossessionTime = splittedTeamPossessionTime[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrPossessionTime, out PlayerTeam teamPossessionTime)) // Possession Time
                                ReceiveData_TeamPossessionTime(teamPossessionTime, splittedTeamPossessionTime[i]);
                        }
                        break;

                    case BATCH_TEAM_PUCK_BATTLE_WINS:
                        string[] splittedTeamPuckBattleWins = dataStr.Split(';');
                        string teamStrPuckBattleWins = "";
                        for (int i = 0; i < splittedTeamPuckBattleWins.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrPuckBattleWins = splittedTeamPuckBattleWins[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrPuckBattleWins, out PlayerTeam teamPuckBattleWins)) // Wins
                                ReceiveData_TeamPuckBattleWins(teamPuckBattleWins, splittedTeamPuckBattleWins[i]);
                        }
                        break;

                    case BATCH_TEAM_PUCK_BATTLE_LOSSES:
                        string[] splittedTeamPuckBattleLosses = dataStr.Split(';');
                        string teamStrPuckBattleLosses = "";
                        for (int i = 0; i < splittedTeamPuckBattleLosses.Length; i++) {
                            if (i % 2 == 0) // Team
                                teamStrPuckBattleLosses = splittedTeamPuckBattleLosses[i];
                            else if (Enum.TryParse<PlayerTeam>(teamStrPuckBattleLosses, out PlayerTeam teamPuckBattleLosses)) // Losses
                                ReceiveData_TeamPuckBattleLosses(teamPuckBattleLosses, splittedTeamPuckBattleLosses[i]);
                        }
                        break;

                    case BATCH_STICK_SAVES:
                        string[] splittedStickSaves = dataStr.Split(';');
                        for (int i = 0; i < splittedStickSaves.Length; i += 2) {
                            if (i + 1 < splittedStickSaves.Length) {
                                string playerSteamId = splittedStickSaves[i];
                                string value = splittedStickSaves[i + 1];
                                ReceiveData_StickSaves(playerSteamId, value);
                            }
                        }
                        break;

                    case BATCH_BODY_SAVES:
                        string[] splittedBodySaves = dataStr.Split(';');
                        for (int i = 0; i < splittedBodySaves.Length; i += 2) {
                            if (i + 1 < splittedBodySaves.Length) {
                                string playerSteamId = splittedBodySaves[i];
                                string value = splittedBodySaves[i + 1];
                                ReceiveData_BodySaves(playerSteamId, value);
                            }
                        }
                        break;

                    case BATCH_HOME_PLATE_SAVES:
                        string[] splittedHomePlateSaves = dataStr.Split(';');
                        for (int i = 0; i < splittedHomePlateSaves.Length; i += 2) {
                            if (i + 1 < splittedHomePlateSaves.Length) {
                                string playerSteamId = splittedHomePlateSaves[i];
                                string value = splittedHomePlateSaves[i + 1];
                                ReceiveData_HomePlateSaves(playerSteamId, value);
                            }
                        }
                        break;

                    case BATCH_HOME_PLATE_SHOTS_FACED:
                        string[] splittedHomePlateShotsFaced = dataStr.Split(';');
                        for (int i = 0; i < splittedHomePlateShotsFaced.Length; i += 2) {
                            if (i + 1 < splittedHomePlateShotsFaced.Length) {
                                string playerSteamId = splittedHomePlateShotsFaced[i];
                                string value = splittedHomePlateShotsFaced[i + 1];
                                ReceiveData_HomePlateShotsFaced(playerSteamId, value);
                            }
                        }
                        break;

                    default:
                        // Game display counts are handled before the short-payload reset heuristic.
                        // Their names start with the mod prefix and the count itself is a short number,
                        // which is the same shape as a corrupted RESET_ALL.

                        // Fallback: handle corrupted RESET_ALL when normalization missed it
                        bool fromServer = clientId == NetworkManager.ServerClientId;
                        bool shortPayload = dataStr != null && dataStr.Length <= 4 && !dataStr.Contains(';');
                        if (fromServer && shortPayload && dataName != null && dataName.StartsWith(Constants.MOD_NAME)) {
                            Client_ResetSOG();
                            Client_ResetSavePerc();
                            Client_ResetPasses();
                            Client_ResetBlocks();
                            Client_ResetHits();
                            Client_ResetTakeaways();
                            Client_ResetTurnovers();
                            Client_ResetExits();
                            Client_ResetEntries();
                            Client_ResetShotAttempts();
                            Client_ResetHomePlateSogs();
                            Client_ResetPuckTouches();
                            Client_ResetPossessionTime();
                            Client_ResetPuckBattles();
                            Client_ResetStickSaves();
                            Client_ResetBodySaves();
                            Client_ResetHomePlateSaves();
                            Client_ResetHomePlateShots();
                            Client_ResetTeamStats();
                            Client_RefreshTooltipsAndLabelsAfterReset();
                        }
                        else if (dataName.StartsWith(Codebase.Constants.SOG)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.SOG, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_SOG(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.SAVEPERC)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.SAVEPERC, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_SavePerc(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.BLOCK)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.BLOCK, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_Block(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.HIT)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.HIT, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_Hit(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.TURNOVER)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.TURNOVER, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_Turnover(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.TAKEAWAY)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.TAKEAWAY, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_Takeaway(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.PASS)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.PASS, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_Pass(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.PUCK_TOUCH)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.PUCK_TOUCH, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_PuckTouch(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.EXIT)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.EXIT, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_Exit(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.ENTRY)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.ENTRY, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_Entry(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.POSSESSION_TIME)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.POSSESSION_TIME, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_PossessionTime(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.PUCK_BATTLE_WINS)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.PUCK_BATTLE_WINS, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_PuckBattleWins(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.PUCK_BATTLE_LOSSES)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.PUCK_BATTLE_LOSSES, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;

                            ReceiveData_PuckBattleLosses(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.SHOT_ATTEMPTS)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.SHOT_ATTEMPTS, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;
                            ReceiveData_ShotAttempts(playerSteamId, dataStr);
                        }


                        if (dataName.StartsWith(Codebase.Constants.HOME_PLATE_SOGS)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.HOME_PLATE_SOGS, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;
                            ReceiveData_HomePlateSogs(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.STICK_SAVES)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.STICK_SAVES, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;
                            ReceiveData_StickSaves(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.BODY_SAVES)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.BODY_SAVES, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;
                            ReceiveData_BodySaves(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.HOME_PLATE_SAVES)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.HOME_PLATE_SAVES, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;
                            ReceiveData_HomePlateSaves(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.HOME_PLATE_SHOTS_FACED)) {
                            string playerSteamId = dataName.Replace(Codebase.Constants.HOME_PLATE_SHOTS_FACED, "");
                            if (string.IsNullOrEmpty(playerSteamId))
                                return;
                            ReceiveData_HomePlateShotsFaced(playerSteamId, dataStr);
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_SHOTS)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_SHOTS, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamShots(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_SHOT_ATTEMPTS)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_SHOT_ATTEMPTS, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamShotAttempts(team, dataStr);
                            }
                        }


                        if (dataName.StartsWith(Codebase.Constants.TEAM_HOME_PLATE_SOGS)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_HOME_PLATE_SOGS, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamHomePlateSogs(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_PASSES)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_PASSES, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamPasses(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_TAKEAWAYS)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_TAKEAWAYS, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamTakeaways(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_TURNOVERS)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_TURNOVERS, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamTurnovers(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_EXITS)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_EXITS, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamExits(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_ENTRIES)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_ENTRIES, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamEntries(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_POSSESSION_TIME)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_POSSESSION_TIME, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamPossessionTime(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_PUCK_BATTLE_WINS)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_PUCK_BATTLE_WINS, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamPuckBattleWins(team, dataStr);
                            }
                        }

                        if (dataName.StartsWith(Codebase.Constants.TEAM_PUCK_BATTLE_LOSSES)) {
                            string teamStr = dataName.Replace(Codebase.Constants.TEAM_PUCK_BATTLE_LOSSES, "");
                            if (string.IsNullOrEmpty(teamStr))
                                return;
                            if (Enum.TryParse<PlayerTeam>(teamStr, out PlayerTeam team)) {
                                ReceiveData_TeamPuckBattleLosses(team, dataStr);
                            }
                        }
                        break;
                }
            }
            catch (Exception ex) {
                Logging.LogError($"Error in ReceiveData.\n{ex}", ModServerConfig);
            }
        }

        private static void ReceiveData_SOG(string playerSteamId, string dataStr) {
            int sog = int.Parse(dataStr);

            _sog[playerSteamId] = sog;
        }

        private static void ReceiveData_SavePerc(string playerSteamId, string dataStr) {
            var fields = dataStr.Trim('(', ')').Split(',');
            if (fields.Length != 2 || !int.TryParse(fields[0], out int saves) ||
                !int.TryParse(fields[1], out int shots) || saves < 0 || shots < saves) return;
            _savePerc[playerSteamId] = (saves, shots);
            QueueClientExport();
        }

        private static void ReceiveData_Star(string playerSteamId, string dataStr) {
            int starIndex = int.Parse(dataStr);

            if (_stars.TryGetValue(starIndex, out string _))
                _stars[starIndex] = playerSteamId;
            else
                _stars.Add(starIndex, playerSteamId);
        }

        private static void ReceiveData_Block(string playerSteamId, string dataStr) {
            int blocks = int.Parse(dataStr);

            if (_blocks.TryGetValue(playerSteamId, out int _)) {
                _blocks[playerSteamId] = blocks;
            }
            else {
                _blocks.Add(playerSteamId, blocks);
            }
        }

        private static void ReceiveData_Hit(string playerSteamId, string dataStr) {
            int hits = int.Parse(dataStr);

            if (_hits.TryGetValue(playerSteamId, out int _)) {
                _hits[playerSteamId] = hits;
            }
            else {
                _hits.Add(playerSteamId, hits);
            }
        }

        private static void ReceiveData_Turnover(string playerSteamId, string dataStr) {
            int turnovers = int.Parse(dataStr);

            if (_turnovers.TryGetValue(playerSteamId, out int _)) {
                _turnovers[playerSteamId] = turnovers;
            }
            else {
                _turnovers.Add(playerSteamId, turnovers);
            }
        }

        private static void ReceiveData_Takeaway(string playerSteamId, string dataStr) {
            int takeaways = int.Parse(dataStr);

            if (_takeaways.TryGetValue(playerSteamId, out int _)) {
                _takeaways[playerSteamId] = takeaways;
            }
            else {
                _takeaways.Add(playerSteamId, takeaways);
            }
        }

        private static void ReceiveData_Pass(string playerSteamId, string dataStr) {
            int passes = int.Parse(dataStr);

            if (_passes.TryGetValue(playerSteamId, out int _)) {
                _passes[playerSteamId] = passes;
            }
            else {
                _passes.Add(playerSteamId, passes);
            }
        }

        private static void ReceiveData_PuckTouch(string playerSteamId, string dataStr) {
            int puckTouches = int.Parse(dataStr);

            if (_puckTouches.TryGetValue(playerSteamId, out int _)) {
                _puckTouches[playerSteamId] = puckTouches;
            }
            else {
                _puckTouches.Add(playerSteamId, puckTouches);
            }
        }

        private static void ReceiveData_Exit(string playerSteamId, string dataStr) {
            int exits = int.Parse(dataStr);

            if (_exits.TryGetValue(playerSteamId, out int _)) {
                _exits[playerSteamId] = exits;
            }
            else {
                _exits.Add(playerSteamId, exits);
            }
        }

        private static void ReceiveData_Entry(string playerSteamId, string dataStr) {
            int entries = int.Parse(dataStr);

            if (_entries.TryGetValue(playerSteamId, out int _)) {
                _entries[playerSteamId] = entries;
            }
            else {
                _entries.Add(playerSteamId, entries);
            }
        }

        private static void ReceiveData_PossessionTime(string playerSteamId, string dataStr) {
            if (!PossessionLedger.TryDecode(dataStr, out double possessionTime)) return;

            if (_possessionTimeSeconds.TryGetValue(playerSteamId, out double _)) {
                _possessionTimeSeconds[playerSteamId] = possessionTime;
            }
            else {
                _possessionTimeSeconds.Add(playerSteamId, possessionTime);
            }
        }

        private static void ReceiveData_PuckBattleWins(string playerSteamId, string dataStr) {
            int wins = int.Parse(dataStr);

            if (_puckBattleWins.TryGetValue(playerSteamId, out int _)) {
                _puckBattleWins[playerSteamId] = wins;
            }
            else {
                _puckBattleWins.Add(playerSteamId, wins);
            }
        }

        private static void ReceiveData_PuckBattleLosses(string playerSteamId, string dataStr) {
            int losses = int.Parse(dataStr);

            if (_puckBattleLosses.TryGetValue(playerSteamId, out int _)) {
                _puckBattleLosses[playerSteamId] = losses;
            }
            else {
                _puckBattleLosses.Add(playerSteamId, losses);
            }
        }

        private static void ReceiveData_ShotAttempts(string playerSteamId, string dataStr) {
            int attempts = int.Parse(dataStr);
            if (_shotAttempts.TryGetValue(playerSteamId, out int _))
                _shotAttempts[playerSteamId] = attempts;
            else
                _shotAttempts.Add(playerSteamId, attempts);
        }


        private static void ReceiveData_HomePlateSogs(string playerSteamId, string dataStr) {
            int homePlateSog = int.Parse(dataStr);
            if (_homePlateSogs.TryGetValue(playerSteamId, out int _))
                _homePlateSogs[playerSteamId] = homePlateSog;
            else
                _homePlateSogs.Add(playerSteamId, homePlateSog);
        }

        private static void ReceiveData_TeamShots(PlayerTeam team, string dataStr) {
            int shots = int.Parse(dataStr);
            if (_teamShots.TryGetValue(team, out int _)) {
                _teamShots[team] = shots;
            } else {
                _teamShots.Add(team, shots);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamShotAttempts(PlayerTeam team, string dataStr) {
            int attempts = int.Parse(dataStr);
            if (_teamShotAttempts.TryGetValue(team, out int _))
                _teamShotAttempts[team] = attempts;
            else
                _teamShotAttempts.Add(team, attempts);
            QueueClientExport();
        }


        private static void ReceiveData_TeamHomePlateSogs(PlayerTeam team, string dataStr) {
            int homePlateSog = int.Parse(dataStr);
            if (_teamHomePlateSogs.TryGetValue(team, out int _))
                _teamHomePlateSogs[team] = homePlateSog;
            else
                _teamHomePlateSogs.Add(team, homePlateSog);
            QueueClientExport();
        }

        private static void ReceiveData_TeamPasses(PlayerTeam team, string dataStr) {
            int passes = int.Parse(dataStr);
            if (_teamPasses.TryGetValue(team, out int _)) {
                _teamPasses[team] = passes;
            } else {
                _teamPasses.Add(team, passes);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamFaceoffWins(PlayerTeam team, string dataStr) {
            int wins = int.Parse(dataStr);
            if (_teamFaceoffWins.TryGetValue(team, out int _)) {
                _teamFaceoffWins[team] = wins;
            } else {
                _teamFaceoffWins.Add(team, wins);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamFaceoffTotal(PlayerTeam team, string dataStr) {
            int total = int.Parse(dataStr);
            if (_teamFaceoffTotal.TryGetValue(team, out int _)) {
                _teamFaceoffTotal[team] = total;
            } else {
                _teamFaceoffTotal.Add(team, total);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamTakeaways(PlayerTeam team, string dataStr) {
            int takeaways = int.Parse(dataStr);
            if (_teamTakeaways.TryGetValue(team, out int _)) {
                _teamTakeaways[team] = takeaways;
            } else {
                _teamTakeaways.Add(team, takeaways);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamTurnovers(PlayerTeam team, string dataStr) {
            int turnovers = int.Parse(dataStr);
            if (_teamTurnovers.TryGetValue(team, out int _)) {
                _teamTurnovers[team] = turnovers;
            } else {
                _teamTurnovers.Add(team, turnovers);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamExits(PlayerTeam team, string dataStr) {
            int exits = int.Parse(dataStr);
            if (_teamExits.TryGetValue(team, out int _)) {
                _teamExits[team] = exits;
            } else {
                _teamExits.Add(team, exits);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamEntries(PlayerTeam team, string dataStr) {
            int entries = int.Parse(dataStr);
            if (_teamEntries.TryGetValue(team, out int _)) {
                _teamEntries[team] = entries;
            } else {
                _teamEntries.Add(team, entries);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamPossessionTime(PlayerTeam team, string dataStr) {
            if (!PossessionLedger.TryDecode(dataStr, out double possessionTime)) return;
            if (_teamPossessionTime.TryGetValue(team, out double _)) {
                _teamPossessionTime[team] = possessionTime;
            } else {
                _teamPossessionTime.Add(team, possessionTime);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamPuckBattleWins(PlayerTeam team, string dataStr) {
            int wins = int.Parse(dataStr);
            if (_teamPuckBattleWins.TryGetValue(team, out int _)) {
                _teamPuckBattleWins[team] = wins;
            } else {
                _teamPuckBattleWins.Add(team, wins);
            }
            QueueClientExport();
        }

        private static void ReceiveData_TeamPuckBattleLosses(PlayerTeam team, string dataStr) {
            int losses = int.Parse(dataStr);
            if (_teamPuckBattleLosses.TryGetValue(team, out int _)) {
                _teamPuckBattleLosses[team] = losses;
            } else {
                _teamPuckBattleLosses.Add(team, losses);
            }
            QueueClientExport();
        }

        /// <summary>
        /// Writes all team-level stats to a single client-side CSV when LogClientSideStats is enabled.
        /// Includes goals (from game score) and saves (sum of goalie saves per team).
        /// </summary>
        private static bool _clientExportPending;
        private static readonly Dictionary<string, string> _lastOverlay = new Dictionary<string, string>();

        private static void QueueClientExport() {
            if (!_clientConfig.LogClientSideStats) return;
            _clientExportPending = true;
            EnsureClientClockExportLoop();
            if (!_clientClockExportLoopActive) WriteClientTeamStatsToFile();
        }

        private static void WriteOverlay(string path, string content) {
            if (_lastOverlay.TryGetValue(path, out string saved) && saved == content && File.Exists(path)) return;
            File.WriteAllText(path, content);
            _lastOverlay[path] = content;
        }

        private static void WriteClientTeamStatsToFile() {
            if (!_clientConfig.LogClientSideStats)
                return;
            try {
                int blueGoals = 0, redGoals = 0;
                if (StatsLive.Game != null) {
                    blueGoals = StatsLive.Game.BlueScore;
                    redGoals = StatsLive.Game.RedScore;
                }
                // Sum saves from all positions (so pulled goalie / backup goalie / skater saves count)
                int blueSaves = 0, redSaves = 0;
                if (true) {
                    foreach (Player p in PlayerRegistry.GetPlayers().ToList()) {
                        if (p == null || !p)
                            continue;
                        string steamId = p.SteamId;
                        if (!_savePerc.TryGetValue(steamId, out var sp))
                            continue;
                        if (p.Team == PlayerTeam.Blue)
                            blueSaves += sp.Saves;
                        else if (p.Team == PlayerTeam.Red)
                            redSaves += sp.Saves;
                    }
                }
                string statsFolderPath = Path.Combine(Path.GetFullPath("."), "stats");
                if (!Directory.Exists(statsFolderPath))
                    Directory.CreateDirectory(statsFolderPath);
                int blueShots = _teamShots.TryGetValue(PlayerTeam.Blue, out int bs) ? bs : 0;
                int redShots = _teamShots.TryGetValue(PlayerTeam.Red, out int rs) ? rs : 0;
                int bluePasses = _teamPasses.TryGetValue(PlayerTeam.Blue, out int bp) ? bp : 0;
                int redPasses = _teamPasses.TryGetValue(PlayerTeam.Red, out int rp) ? rp : 0;
                int blueFaceoffWins = _teamFaceoffWins.TryGetValue(PlayerTeam.Blue, out int bfw) ? bfw : 0;
                int redFaceoffWins = _teamFaceoffWins.TryGetValue(PlayerTeam.Red, out int rfw) ? rfw : 0;
                int blueExits = _teamExits.TryGetValue(PlayerTeam.Blue, out int be) ? be : 0;
                int redExits = _teamExits.TryGetValue(PlayerTeam.Red, out int re) ? re : 0;
                int blueEntries = _teamEntries.TryGetValue(PlayerTeam.Blue, out int ben) ? ben : 0;
                int redEntries = _teamEntries.TryGetValue(PlayerTeam.Red, out int ren) ? ren : 0;
                double bluePossession = _teamPossessionTime.TryGetValue(PlayerTeam.Blue, out double bpt) ? bpt : 0;
                double redPossession = _teamPossessionTime.TryGetValue(PlayerTeam.Red, out double rpt) ? rpt : 0;
                string path = Path.Combine(statsFolderPath, "PHL_stats_team.csv");
                var sb = new StringBuilder();
                sb.AppendLine("team,shots,shotAttempts,homePlateSogs,passes,faceoffWins,faceoffTotal,takeaways,turnovers,exits,entries,possessionTime,puckBattleWins,puckBattleLosses,goals,saves");
                foreach (PlayerTeam team in new[] { PlayerTeam.Blue, PlayerTeam.Red }) {
                    int shots = team == PlayerTeam.Blue ? blueShots : redShots;
                    int shotAttempts = _teamShotAttempts.TryGetValue(team, out int sa) ? sa : 0;
                    int homePlateSogs = _teamHomePlateSogs.TryGetValue(team, out int hps) ? hps : 0;
                    int passes = team == PlayerTeam.Blue ? bluePasses : redPasses;
                    int faceoffWins = team == PlayerTeam.Blue ? blueFaceoffWins : redFaceoffWins;
                    int faceoffTotal = _teamFaceoffTotal.TryGetValue(team, out int ft) ? ft : 0;
                    int takeaways = _teamTakeaways.TryGetValue(team, out int tk) ? tk : 0;
                    int turnovers = _teamTurnovers.TryGetValue(team, out int to) ? to : 0;
                    int exits = team == PlayerTeam.Blue ? blueExits : redExits;
                    int entries = team == PlayerTeam.Blue ? blueEntries : redEntries;
                    double possessionTime = team == PlayerTeam.Blue ? bluePossession : redPossession;
                    int puckBattleWins = _teamPuckBattleWins.TryGetValue(team, out int pbw) ? pbw : 0;
                    int puckBattleLosses = _teamPuckBattleLosses.TryGetValue(team, out int pbl) ? pbl : 0;
                    int goals = team == PlayerTeam.Blue ? blueGoals : redGoals;
                    int saves = team == PlayerTeam.Blue ? blueSaves : redSaves;
                    sb.AppendLine($"{team},{shots},{shotAttempts},{homePlateSogs},{passes},{faceoffWins},{faceoffTotal},{takeaways},{turnovers},{exits},{entries},{possessionTime.ToString("R", CultureInfo.InvariantCulture)},{puckBattleWins},{puckBattleLosses},{goals},{saves}");
                }
                WriteOverlay(path, sb.ToString());
                // Individual text files per stat per team for OBS/overlays
                WriteOverlay(Path.Combine(statsFolderPath, "bluegoals.txt"), blueGoals.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "redgoals.txt"), redGoals.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "blueshots.txt"), blueShots.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "redshots.txt"), redShots.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "bluefaceoffwins.txt"), blueFaceoffWins.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "redfaceoffwins.txt"), redFaceoffWins.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "blueexits.txt"), blueExits.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "redexits.txt"), redExits.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "blueentries.txt"), blueEntries.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "redentries.txt"), redEntries.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "bluepossession.txt"), bluePossession.ToString("R", CultureInfo.InvariantCulture));
                WriteOverlay(Path.Combine(statsFolderPath, "redpossession.txt"), redPossession.ToString("R", CultureInfo.InvariantCulture));
                WriteOverlay(Path.Combine(statsFolderPath, "bluepasses.txt"), bluePasses.ToString());
                WriteOverlay(Path.Combine(statsFolderPath, "redpasses.txt"), redPasses.ToString());
                WriteClientPeriodAndClockToFile(statsFolderPath);
                _clientExportPending = false;
                EnsureClientClockExportLoop();
            }
            catch (Exception ex) {
                Logging.LogError($"Error writing client team stats file: {ex}", _clientConfig);
            }
        }

        /// <summary>
        /// Writes period.txt and gameclock.txt for OBS/overlays when LogClientSideStats is enabled.
        /// Period is the current period number; gameclock is the in-game countdown as M:SS.
        /// </summary>
        private static void WriteClientPeriodAndClockToFile(string statsFolderPath = null) {
            if (!_clientConfig.LogClientSideStats)
                return;
            try {
                if (string.IsNullOrEmpty(statsFolderPath)) {
                    statsFolderPath = Path.Combine(Path.GetFullPath("."), "stats");
                    if (!Directory.Exists(statsFolderPath))
                        Directory.CreateDirectory(statsFolderPath);
                }

                int period = 0;
                int tickRemaining = 0;
                if (StatsLive.Game != null) {
                    period = StatsLive.Game.Period;
                    tickRemaining = Math.Max(0, StatsLive.Game.Tick);
                }

                string periodPath = Path.Combine(statsFolderPath, "period.txt");
                string clockPath = Path.Combine(statsFolderPath, "gameclock.txt");
                if (period == _lastExportedPeriod && tickRemaining == _lastExportedClockTick
                    && File.Exists(periodPath) && File.Exists(clockPath))
                    return;

                int minutes = tickRemaining / 60;
                int seconds = tickRemaining % 60;
                string clock = $"{minutes}:{seconds:D2}";

                File.WriteAllText(periodPath, period.ToString());
                File.WriteAllText(clockPath, clock);
                _lastExportedPeriod = period;
                _lastExportedClockTick = tickRemaining;
            }
            catch (Exception ex) {
                Logging.LogError($"Error writing client period/gameclock files: {ex}", _clientConfig);
            }
        }

        /// <summary>
        /// Starts a recurring client-side write of period/gameclock so OBS overlays stay live.
        /// Team-stat batches alone are too infrequent for a ticking clock.
        /// </summary>
        private static void EnsureClientClockExportLoop() {
            if (!_clientConfig.LogClientSideStats || _clientClockExportLoopActive || ServerFunc.IsDedicatedServer())
                return;

            VisualElement schedulerRoot = null;
            try {
                UIGameState gameStatePanel = StatsLive.GameStateUi;
                schedulerRoot = gameStatePanel?.View;
                if (schedulerRoot == null) {
                    var scoreboard = StatsLive.Scoreboard;
                    if (scoreboard != null)
                        schedulerRoot = SystemFunc.GetPrivateField<VisualElement>(typeof(UIScoreboard), scoreboard, "scoreboard");
                }
            }
            catch { }

            if (schedulerRoot == null)
                return;

            _clientClockExportLoopActive = true;
            void TickClockExport() {
                if (!_clientConfig.LogClientSideStats || !_clientClockExportLoopActive || !_logic) {
                    _clientClockExportLoopActive = false;
                    return;
                }
                if (_clientExportPending) WriteClientTeamStatsToFile();
                else WriteClientPeriodAndClockToFile();
                schedulerRoot.schedule.Execute(TickClockExport).ExecuteLater(500);
            }
            schedulerRoot.schedule.Execute(TickClockExport).ExecuteLater(500);
        }

        private static void StopClientClockExportLoop() {
            _clientClockExportLoopActive = false;
            _lastExportedPeriod = int.MinValue;
            _lastExportedClockTick = int.MinValue;
        }

        private static void ReceiveData_StickSaves(string playerSteamId, string dataStr) {
            int stickSaves = int.Parse(dataStr);
            if (_stickSaves.TryGetValue(playerSteamId, out int _)) {
                _stickSaves[playerSteamId] = stickSaves;
            } else {
                _stickSaves.Add(playerSteamId, stickSaves);
            }
        }

        private static void ReceiveData_BodySaves(string playerSteamId, string dataStr) {
            int bodySaves = int.Parse(dataStr);
            if (_bodySaves.TryGetValue(playerSteamId, out int _)) {
                _bodySaves[playerSteamId] = bodySaves;
            } else {
                _bodySaves.Add(playerSteamId, bodySaves);
            }
        }

        private static void ReceiveData_HomePlateSaves(string playerSteamId, string dataStr) {
            int hpSaves = int.Parse(dataStr);
            if (_homePlateSaves.TryGetValue(playerSteamId, out int _)) {
                _homePlateSaves[playerSteamId] = hpSaves;
            } else {
                _homePlateSaves.Add(playerSteamId, hpSaves);
            }
        }

        private static void ReceiveData_HomePlateShotsFaced(string playerSteamId, string dataStr) {
            int hpShots = int.Parse(dataStr);
            if (_homePlateShots.TryGetValue(playerSteamId, out int _)) {
                _homePlateShots[playerSteamId] = hpShots;
            } else {
                _homePlateShots.Add(playerSteamId, hpShots);
            }
        }

        private static void UnregisterPlayerTooltipPointerHandlers(string id) {
            if (string.IsNullOrEmpty(id) || !_playerTooltipPointerHandlers.TryGetValue(id, out var handlers)) return;
            handlers.Restore();
            handlers.Row.UnregisterCallback(handlers.Enter);
            handlers.Row.UnregisterCallback(handlers.Leave);
            handlers.Row.UnregisterCallback(handlers.Detach);
            _playerTooltipPointerHandlers.Remove(id);
            if (visibleCard is PlayerBox card && card.Id == id) CloseCard();
        }

        private static void EnsurePlayerScoreboardRow(Player player, VisualElement rowElement, VisualElement scoreboardContainer) {
            if (player == null || !player || rowElement == null || scoreboardContainer == null)
                return;

            string playerSteamId = player.SteamId;
            if (string.IsNullOrEmpty(playerSteamId))
                return;

            if (!ShowStats || scoreHover == null) return;
            if (_playerTooltipPointerHandlers.TryGetValue(playerSteamId, out var previous) &&
                ReferenceEquals(previous.Row, rowElement) && ReferenceEquals(previous.Owner, player)) {
                previous.Sync(playerSteamId);
                return;
            }

            UnregisterPlayerTooltipPointerHandlers(playerSteamId);
            var row = rowElement;
            row.pickingMode = PickingMode.Position;
            var hooks = new PlayerTooltipPointerHandlers {
                Owner = player, Row = row,
                Shots = row.Q("ShotsOnGoal")?.Q<Label>(),
                SavePercentage = row.Q("SavePercentage")?.Q<Label>(),
                Enter = _ => {
                    if (player && ShowStats && StatsLive.Scoreboard && StatsLive.Scoreboard.IsVisible)
                        scoreHover?.ShowPlayer(playerSteamId, player);
                },
                Leave = _ => {
                    if (visibleCard is PlayerBox box && box.Id == playerSteamId) CloseCard();
                },
                Detach = _ => UnregisterPlayerTooltipPointerHandlers(playerSteamId)
            };
            _playerTooltipPointerHandlers[playerSteamId] = hooks;
            hooks.Sync(playerSteamId);
            row.RegisterCallback(hooks.Enter);
            row.RegisterCallback(hooks.Leave);
            row.RegisterCallback(hooks.Detach);
        }

        private static void StyleScoreboard(UIScoreboard scoreboard) {
            if (!ShowStats || !scoreboard) return;
            var scoreboardContainer = StatsLive.ScoreboardWindow(scoreboard);
            if (scoreboardContainer == null) return;
            UpdateShield(scoreboardContainer);
            BindScoreHover(scoreboardContainer);
            var rows = StatsLive.ScoreboardRows(scoreboard);
            if (rows == null) return;
            var players = PlayerRegistry.GetPlayers();
            for (int i=0; i<players.Count; ++i) {
                var player=players[i];
                if (!player || !rows.TryGetRow(player, out var row)) continue;
                EnsurePlayerScoreboardRow(player, row, scoreboardContainer);
                string id = player.SteamId;
                if (_stars.Count != 0 && !string.IsNullOrEmpty(id) && _stars.Values.Contains(id))
                    ApplyScoreboardStarTag(row.Query<Label>("UsernameLabel"), id);
            }
            ReorderScoreboardPlayers(scoreboardContainer);
        }

        private static void ScoreboardModifications(bool enable) {
            if (!enable) {
                StopClientClockExportLoop();
                ReleaseScoreHover();
                _sog.Clear();
                _savePerc.Clear();
                return;
            }
            if (!ShowStats || !StatsLive.Scoreboard) return;
            StyleScoreboard(StatsLive.Scoreboard);
            if (_clientConfig.LogClientSideStats) {
                WriteClientPeriodAndClockToFile();
                EnsureClientClockExportLoop();
            }
        }

        /// <summary>
        /// Preserve existing custom player colors.
        /// </summary>
        private static Color GetColorFromSteamId(string steamId) {
            if (string.IsNullOrEmpty(steamId))
                return new Color(0.1f, 0.1f, 0.1f, 0.95f); // Default dark gray

            // Trim whitespace for comparison
            string trimmedSteamId = steamId.Trim();

            // Preserve the custom pink background for selected players.
            if (trimmedSteamId == "76561198050995236" ||
                trimmedSteamId == "76561198068597258" ||
                trimmedSteamId == "76561198022179232" ||
                trimmedSteamId == "76561198155889632" ||
                trimmedSteamId == "76561198980346669" ||
                trimmedSteamId == "76561199122116162") {
                return new Color(0.8f, 0.4f, 0.7f, 0.95f); // Pink color
            }

            // Default dark gray for all other SteamIDs
            return new Color(0.1f, 0.1f, 0.1f, 0.95f);
        }

        /// <summary>
        /// Reverse exactly the stop attached to the scoring flight.
        /// </summary>
        private static void ReverseSavePart(PlayByPlayEvent stop) {
            bool stick = stop.Flags?.Contains("Stick") == true;
            var tally = stick ? _stickSaves : _bodySaves;
            string id = stop.PlayerSteamId;
            if (!tally.TryGetValue(id, out int count) || count <= 0) return;
            tally[id] = count - 1;
            if (LegacyPeers.Count != 0) QueueStatUpdate((stick ? Codebase.Constants.STICK_SAVES :
                Codebase.Constants.BODY_SAVES) + id, (count - 1).ToString());
        }

        /// <summary>
        /// Calculates current star points for a player based on current game stats.
        /// </summary>
        private static double CalculateCurrentStarPoints(string playerSteamId, Player player) {
            if (player == null || !player)
                return 0.0;
            // Puck's client does not receive the server's scoring log. The
            // server knows the winning goal and each player's primary role.
            if (checkDisplay && Board.Rows.TryGetValue(playerSteamId, out var row) &&
                row[BoardWire.FinalPoints] != 0)
                return BoardWire.DecodePoints(row[BoardWire.FinalPoints]);
            return PlayerRating(player, "", PlayerTeam.None, false);
        }


        private static void UpdateTooltipPosition(PlayerBox tip) {
            if (tip.parent == null || tip.panel == null || tip != visibleCard) return;
            var board = tip.parent.worldBound;
            var screen = tip.panel.visualTree.worldBound;
            float height = tip.resolvedStyle.height;
            if (!(board.width > 0 && height > 0 && screen.width > 0)) return;

            float x = board.xMax + 12;
            if (x + StatBox.Width > screen.xMax - 8 && board.xMin >= screen.xMin + StatBox.Width + 20)
                x = board.xMin - StatBox.Width - 12;
            x = Mathf.Clamp(x, screen.xMin + 8, screen.xMax - StatBox.Width - 8);
            float y = Mathf.Clamp(board.center.y - height / 2, screen.yMin + 8, screen.yMax - height - 8);
            var point = tip.parent.WorldToLocal(new Vector2(x, y));
            tip.style.left = point.x;
            tip.style.top = point.y;
            tip.style.visibility = Visibility.Visible;
        }

        /// <summary>
        /// Function that sends and sets the SOG for a player when a goal is scored.
        /// </summary>
        /// <param name="player">Player, player that scored.</param>
        /// <returns>Bool, true if it was already sent and set.</returns>
        private static void SendSOGDuringGoal(string id, PlayerTeam team, Player player, Vector3 position, float time) {
            // Only the stop from the same flight can be reversed on a late goal.
            var stop = _savedStop;
            var shot = _savedShot;
            _flight.Reset();
            if (stop != null && stop.Outcome == "successful" && shot != null &&
                shot.PlayerSteamId == id && shot.PlayerTeam == (int)team) {
                shot.Outcome = "goal";
                stop.Outcome = "failed";
                ReverseSavePart(stop);
                if (shot.Flags == "HomePlate" && _homePlateSaves.TryGetValue(stop.PlayerSteamId, out int hp) && hp > 0) {
                    _homePlateSaves[stop.PlayerSteamId] = hp - 1;
                    if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.HOME_PLATE_SAVES + stop.PlayerSteamId, (hp - 1).ToString());
                }
                if (_savePerc.TryGetValue(stop.PlayerSteamId, out var sv)) {
                    _savePerc[stop.PlayerSteamId] = (Math.Max(0, sv.Saves - 1), Math.Max(0, sv.Shots - 1));
                    if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.SAVEPERC + stop.PlayerSteamId,
                        _savePerc[stop.PlayerSteamId].ToString());
                }
                return;
            }
            RestoreScoringFlight(id,team);
            Player goalie = PlayerFunc.GetOtherTeamGoalie(team);
            RecordOnTargetShot(id, team, goalie ? goalie.SteamId : null, "goal", time,
                position, Vector3.zero, player);
        }

        private static void ResetScoring() {
            goalRecorded = false;
            _trackingFaceoffOutcome = false;
            _pendingBlueFaceoffOutcome = _pendingRedFaceoffOutcome = null;
            _drawTouch = null;
            _awaitingDrawTouch = false;
            _lastScoredShotId = -1;
            ResetPuckWasSavedOrBlockedChecks();
        }

        private static void ResetPuckWasSavedOrBlockedChecks() {
            originPuck = null;
            _stopPending = false;
            _flight.Reset();
            ResetSequence();
            _savedShot = null;
            _savedStop = null;
            // Reset puck was saved states.
            foreach (PlayerTeam key in PlayLogicTeams)
                if (_checkIfPuckWasSaved[key].HasToCheck) _checkIfPuckWasSaved[key] = new SaveCheck();

        }

        /// <summary>
        /// Who was in net for the defending team when this goal was scored (from live role + PBP roster snapshot).
        /// Empty net goals return isEmptyNet=true and no goalie steam id.
        /// </summary>
        private static (string goalieSteamId, bool isEmptyNet) ResolveDefendingGoalieForGoal(PlayByPlayEvent goalPbp, PlayerTeam scoringTeam) {
            Player defendingGoalie = PlayerFunc.GetOtherTeamGoalie(scoringTeam);
            string roleGoalieId = defendingGoalie != null && defendingGoalie ? defendingGoalie.SteamId : "";

            string rosterGoalieId = "";
            if (goalPbp != null) {
                var rosterIds = ExtractSteamIdsFromRosterField(goalPbp.EventType == PlayByPlayEventType.OwnGoal
                    ? goalPbp.TeamGoalieSteamID : goalPbp.OpposingTeamGoalieSteamID);
                if (rosterIds.Count > 0)
                    rosterGoalieId = rosterIds.First();
            }

            if (string.IsNullOrEmpty(roleGoalieId) && string.IsNullOrEmpty(rosterGoalieId))
                return ("", true);

            if (!string.IsNullOrEmpty(roleGoalieId))
                return (roleGoalieId, false);

            return (rosterGoalieId, false);
        }

        /// <summary>
        /// Resolves defending goalie for a stored goal (supports legacy goals recorded before per-goalie attribution).
        /// </summary>
        private static string ResolveDefendingGoalieSteamIdForGoal(GoalInfo goal) {
            if (goal == null)
                return "";
            if (goal.IsEmptyNet)
                return "";
            if (!string.IsNullOrEmpty(goal.DefendingGoalieSteamId))
                return goal.DefendingGoalieSteamId;

            PlayByPlayEvent pbpGoal = _playByPlayEvents.FirstOrDefault(e =>
                e.EventType == PlayByPlayEventType.Goal &&
                e.PlayerSteamId == goal.Scorer &&
                e.Period == goal.Period &&
                Math.Abs(e.GameTime - goal.GameTime) < 1.0f);

            if (pbpGoal == null)
                return "";

            var rosterIds = ExtractSteamIdsFromRosterField(pbpGoal.OpposingTeamGoalieSteamID);
            return rosterIds.Count > 0 ? rosterIds.First() : "";
        }

        private static bool IsGoalEmptyNet(GoalInfo goal) {
            if (goal == null)
                return false;
            if (goal.IsEmptyNet)
                return true;
            if (!string.IsNullOrEmpty(goal.DefendingGoalieSteamId))
                return false;
            return string.IsNullOrEmpty(ResolveDefendingGoalieSteamIdForGoal(goal));
        }

        /// <summary>
        /// Goals charged to a specific goalie (excludes empty-net and other goalies' stints).
        /// </summary>
        private static int CountGoalsAllowedForGoalie(string goalieSteamId) {
            if (string.IsNullOrEmpty(goalieSteamId))
                return 0;

            int count = 0;
            foreach (GoalInfo g in _goals) {
                if (IsGoalEmptyNet(g))
                    continue;
                if (ResolveDefendingGoalieSteamIdForGoal(g) == goalieSteamId)
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Enforces shots faced = saves + goals allowed. Fixes phantom ++shots on _savePerc
        /// that never became a save or goal (e.g. blocked shots, legacy SOG stat triggers).
        /// </summary>
        private static void ReconcileGoalieShotsFaced(string goalieSteamId) {
            if (string.IsNullOrEmpty(goalieSteamId) || !ServerFunc.IsDedicatedServer())
                return;

            int goalsAllowed = CountGoalsAllowedForGoalie(goalieSteamId);
            if (!_savePerc.TryGetValue(goalieSteamId, out var v)) {
                _savePerc.Add(goalieSteamId, (0, goalsAllowed));
                if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.SAVEPERC + goalieSteamId, _savePerc[goalieSteamId].ToString());
                return;
            }

            int canonicalShots = v.Saves + goalsAllowed;
            if (v.Shots == canonicalShots)
                return;

            _savePerc[goalieSteamId] = (v.Saves, canonicalShots);
            if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.SAVEPERC + goalieSteamId, _savePerc[goalieSteamId].ToString());
            if (TraceCounters) LogSavePerc(goalieSteamId, v.Saves, canonicalShots);
        }

        /// <summary>
        /// Method that logs the save percentage of a goalie.
        /// </summary>
        /// <param name="goaliePlayerSteamId">String, steam Id of the goalie.</param>
        /// <param name="saves">Int, number of saves.</param>
        /// <param name="sog">Int, number of shots on goal on the goalie.</param>
        private static void LogSavePerc(string goaliePlayerSteamId, int saves, int sog) {
            Logging.Log($"playerSteamId:{goaliePlayerSteamId},saveperc:{GetGoalieSavePerc(saves, sog)},saves:{saves},sog:{sog}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the stick saves of a goalie.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="stickSaves">Int, number of stick saves.</param>
        private static void LogStickSave(string playerSteamId, int stickSaves) {
            Logging.Log($"playerSteamId:{playerSteamId},sticksv:{stickSaves}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the shots on goal of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="sog">Int, number of shots on goal.</param>
        private static void LogSOG(string playerSteamId, int sog) {
            Logging.Log($"playerSteamId:{playerSteamId},sog:{sog}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the blocked shots of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="block">Int, number of blocked shots.</param>
        private static void LogBlock(string playerSteamId, int block) {
            Logging.Log($"playerSteamId:{playerSteamId},block:{block}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the hits of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="hit">Int, number of hits.</param>
        private static void LogHit(string playerSteamId, int hit) {
            Logging.Log($"playerSteamId:{playerSteamId},hit:{hit}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the takeaways of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="takeaway">Int, number of takeaways.</param>
        private static void LogTakeaways(string playerSteamId, int takeaway) {
            Logging.Log($"playerSteamId:{playerSteamId},takeaway:{takeaway}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the turnovers of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="turnover">Int, number of turnovers.</param>
        private static void LogTurnovers(string playerSteamId, int turnover) {
            Logging.Log($"playerSteamId:{playerSteamId},turnover:{turnover}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the passes of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="pass">Int, number of passes.</param>
        private static void LogPass(string playerSteamId, int pass) {
            Logging.Log($"playerSteamId:{playerSteamId},pass:{pass}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the puck touches of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="puckTouch">Int, number of puck touches.</param>
        private static void LogPuckTouch(string playerSteamId, int puckTouch) {
            Logging.Log($"playerSteamId:{playerSteamId},pucktouch:{puckTouch}", ModServerConfig);
        }

        /// <summary>
        /// Method that logs the game winning goal of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        private static void LogGWG(string playerSteamId) {
            Logging.Log($"playerSteamId:{playerSteamId},gwg:1", ModServerConfig);
        }

        /// <summary>
        /// Rank the same rows as the box score, including players who have left.
        /// </summary>
        private static LockDictionary<int, string> ComputeAndSetStars(List<Dictionary<string, object>> playersList,
            string gwgSteamId, PlayerTeam winner, bool publish) {
            try {
                string winningTeam = winner.ToString();

                var starPoints = new Dictionary<string, double>();

                foreach (var p in playersList) {
                    string steamId  = p.TryGetValue("steamId",  out object sid)  ? (string)sid  : "";
                    string team     = p.TryGetValue("team",     out object tm)   ? (string)tm   : "";
                    string position = p.TryGetValue("position", out object pos)  ? (string)pos  : "";

                    if (string.IsNullOrEmpty(steamId) || team == "spectator")
                        continue;

                    int goals    = p.TryGetValue("goals",     out object g)  ? (int)g  : 0;
                    int assists  = p.TryGetValue("assists",   out object a)  ? (int)a  : 0;
                    int sog      = p.TryGetValue("sog",       out object s)  ? (int)s  : 0;
                    int passes   = p.TryGetValue("passes",    out object pa) ? (int)pa : 0;
                    int blocks   = p.TryGetValue("blocks",    out object bl) ? (int)bl : 0;
                    int hits     = p.TryGetValue("hits",      out object h)  ? (int)h  : 0;
                    int takeaways= p.TryGetValue("takeaways", out object ta) ? (int)ta : 0;
                    int turnovers= p.TryGetValue("turnovers", out object to) ? (int)to : 0;
                    int exits    = p.TryGetValue("exits",     out object ex) ? (int)ex : 0;
                    int entries  = p.TryGetValue("entries",   out object en) ? (int)en : 0;

                    int saves = p.TryGetValue("saves", out object sv) ? (int)sv : 0;
                    int ga = p.TryGetValue("goalsAllowed", out object allowed) ? (int)allowed : 0;
                    starPoints[steamId] = ScoringRules.Rating(position == "G", goals, assists, sog,
                        passes, blocks, hits, takeaways, turnovers, exits, entries, saves, ga,
                        gwgSteamId == steamId, winningTeam == team, true);
                }
                return SetStars(starPoints, publish);
            }
            catch (Exception ex) {
                Logging.LogError($"Error computing stars: {ex.Message}", ModServerConfig);
                throw;
            }
        }

        /// <summary>
        /// Method that logs the match star of a player.
        /// </summary>
        /// <param name="playerSteamId">String, steam Id of the player.</param>
        /// <param name="starIndex">Int, star number of the player (1 is first star, etc.).</param>
        private static void LogStar(string playerSteamId, int starIndex) {
            Logging.Log($"playerSteamId:{playerSteamId},star:{starIndex}", ModServerConfig);
        }

        #region Play-by-Play Methods
        /// <summary>
        /// Records a play-by-play event as part of unified stat tracking system
        /// This is called from the same places where stats are updated, ensuring chronological logging
        /// </summary>
        private static void RecordPlayByPlayEventInternal(PlayByPlayEventType eventType, Player player, Vector3 position, Vector3 velocity, string outcome = "successful", string flags = "", float? playerSpeedOverride = null, bool skipPossessionReset = false, float? gameTimeOverride = null, string teamInPossessionOverride = null, int? periodOverride = null, string subjectId = null, PlayerTeam subjectTeam = PlayerTeam.None) {
            if (!ServerFunc.IsDedicatedServer() || !StatsLive.Game || !_logic)
                return;
            var phase = StatsLive.Game.Phase;
            if (phase != GamePhase.Play && !(periodOverride.HasValue && gameTimeOverride.HasValue &&
                (eventType == PlayByPlayEventType.Shot || eventType == PlayByPlayEventType.Save) &&
                (phase == GamePhase.GameOver || phase == GamePhase.Intermission))) return;
            if (!player && subjectTeam == PlayerTeam.None)
                return;

            // Initialize game tracking if not already initialized (handles single-player scenarios)
            if (_gameStartTime == 0f) {
                _gameStartTime = Time.time;
            }
            if (string.IsNullOrEmpty(_currentGameReferenceId)) {
                _currentGameReferenceId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            }

            try {
                string playerSteamId = subjectId ?? player.SteamId;
                if (string.IsNullOrEmpty(playerSteamId) && eventType != PlayByPlayEventType.OwnGoal)
                    return;

                Vector3 local = RinkSpace.ToLocal(position);
                PlayerTeam eventTeam = subjectTeam == PlayerTeam.None ? player.Team : subjectTeam;
                EventZone zone = LocalZone(local, eventTeam);
                float gameTime = gameTimeOverride ?? GetCurrentGameTime();
                int period = periodOverride ?? GetCurrentPeriod();
                // Contact alone is not evidence of a change in control. Only
                // confirmed plays advance the sequence. Annotations inherit it.
                if (!skipPossessionReset && (eventType == PlayByPlayEventType.Shot ||
                    eventType == PlayByPlayEventType.Goal)) AdvanceSequence(eventTeam);
                string finalOutcome = (eventType == PlayByPlayEventType.PuckBattle) ? "neutral" : outcome;
                string finalFlags = flags ?? "";
                
                var pbpEvent = new PlayByPlayEvent {
                    EventId = _nextPlayByPlayEventId++,
                    EventType = eventType,
                    GameTime = gameTime,
                    Period = period,
                    PlayerSteamId = playerSteamId,
                    PlayerName = player ? player.Username : "",
                    PlayerTeam = (int)eventTeam,
                    PlayerPosition = player ? GetPlayerPosition(player) : "",
                    PlayerJersey = player ? player.Number : 0,
                    PlayerSpeed = playerSpeedOverride ?? (player ? GetPlayerSpeed(player) : 0f),
                    Zone = zone,
                    Position = position,
                    Velocity = velocity,
                    ForceMagnitude = velocity.magnitude,
                    Outcome = finalOutcome,
                    Flags = finalFlags,
                    Team = eventTeam == PlayerTeam.Blue ? "Blue" : "Red", // Team of the player performing the event
                    TeamInPossession = teamInPossessionOverride ?? SequenceTeam(),
                    CurrentPlayInPossession = (eventType == PlayByPlayEventType.Takeaway ||
                        eventType == PlayByPlayEventType.Turnover) ? "0" : _currentPlayInPossession.ToString(),
                    ScoreState = GetScoreState(eventTeam),
                    Timestamp = DateTime.UtcNow
                };

                pbpEvent.SheetOffset = position - local;
                CaptureTeamRosterData(pbpEvent);
                if (eventType == PlayByPlayEventType.StickCheck) {
                    pendingCheck = pbpEvent;
                    return;
                }
                if (eventType == PlayByPlayEventType.PokeCheck || eventType == PlayByPlayEventType.PassBreakup) {
                    feedRows.Add(pbpEvent);
                    return;
                }
                if (eventType == PlayByPlayEventType.PuckBattle) {
                    battleRows.Add(pbpEvent);
                    return;
                }
                
                // If gameTimeOverride is provided, insert at the correct position based on GameTime
                // Otherwise, append to the end
                if (gameTimeOverride.HasValue) {
                    // Delayed saves usually belong near the tail. Keep the original
                    // shot ahead of its save on equal timestamps.
                    int insertIndex = _playByPlayEvents.Count;
                    while (insertIndex > 0 && _playByPlayEvents[insertIndex - 1].GameTime > gameTime)
                        insertIndex--;
                    _playByPlayEvents.Insert(insertIndex, pbpEvent);
                } else {
                    _playByPlayEvents.Add(pbpEvent);
                }
                
                _lastEvent = pbpEvent; // Preserve the event chain used to identify completed passes.
#if DEBUG_MODE
                // Log key event types (not every touch ? that would be thousands of lines)
                if (eventType == PlayByPlayEventType.Goal || eventType == PlayByPlayEventType.OwnGoal ||
                    eventType == PlayByPlayEventType.Shot || eventType == PlayByPlayEventType.Save ||
                    eventType == PlayByPlayEventType.Block || eventType == PlayByPlayEventType.Faceoff ||
                    eventType == PlayByPlayEventType.Takeaway || eventType == PlayByPlayEventType.Turnover) {
                    DebugTrace.Write("PBP", $"Event #{_playByPlayEvents.Count} {eventType} player={pbpEvent.PlayerName} outcome={outcome} period={period} gameTime={gameTime:F1}s");
                }
#endif
                // If this is a shot event, check if we need to cancel any recent turnovers
            }
            catch (Exception ex) {
                Logging.LogError($"Error recording play-by-play event: {ex}", ModServerConfig);
            }
        }

        /// <summary>
        /// Records a Faceoff event when Playing phase begins
        /// </summary>
        private static void BeginDraw() {
            if (!ServerFunc.IsDedicatedServer() || StatsLive.Game == null || !_logic)
                return;

            goalRecorded = false;
            _faceoffRecordedForCurrentPeriod = true;
            ++drawNumber;
            ResetSequence();
            _lastScoredShotId = _nextPlayByPlayEventId - 1;
            rosterSnapshot = null;
            _awaitingDrawTouch = true;
            drawArea = true;
            _drawTouch = null;
            try {
                // Resolve any pending faceoff before creating a new one
                ResolvePendingFaceoffOnTrackingStop();


                float gameTime = GetCurrentGameTime();
                int period = GetCurrentPeriod();
                Vector3 centerIce = Vector3.zero; // Faceoff at center ice

                // Create faceoff event with blank player data
                var faceoffEvent = new PlayByPlayEvent {
                    EventId = _nextPlayByPlayEventId++,
                    EventType = PlayByPlayEventType.Faceoff,
                    GameTime = gameTime,
                    Period = period,
                    PlayerSteamId = "", // Blank
                    PlayerName = "", // Blank
                    PlayerTeam = 0, // None
                    PlayerPosition = "", // Blank
                    PlayerJersey = 0, // Blank
                    PlayerSpeed = 0f, // Blank
                    Zone = EventZone.Neutral,
                    Position = centerIce,
                    Velocity = Vector3.zero,
                    ForceMagnitude = 0f,
                    Outcome = "", // Blank
                    Team = "", // Faceoff has no team
                    TeamInPossession = "", // Blank
                    CurrentPlayInPossession = "0",
                    ScoreState = GetScoreState(PlayerTeam.None), // Default to 0-0 for faceoff
                    Timestamp = DateTime.UtcNow
                };

                CaptureTeamRosterData(faceoffEvent);
                _playByPlayEvents.Add(faceoffEvent);

                // Keep the two center rows adjacent to the draw, even if control takes several seconds.
                _pendingBlueFaceoffOutcome = RecordFaceoffOutcomePlaceholder(PlayerTeam.Blue, gameTime, period, centerIce);
                _pendingRedFaceoffOutcome = RecordFaceoffOutcomePlaceholder(PlayerTeam.Red, gameTime, period, centerIce);
                _trackingFaceoffOutcome = true;

                // Reset possession/event logic on faceoff
                _currentTeamInPossession = PlayerTeam.None;
                _currentPlayInPossession = 0;
                _lastEvent = faceoffEvent; // Set last event to faceoff to prevent takeaways
            }
            catch (Exception ex) {
                Logging.LogError($"Error recording faceoff event: {ex}", ModServerConfig);
            }
        }

        /// <summary>
        /// Records placeholder FaceoffOutcome events immediately after faceoff (will be updated when outcome is determined)
        /// </summary>
        private static PlayByPlayEvent RecordFaceoffOutcomePlaceholder(PlayerTeam team, float gameTime, int period, Vector3 centerIce) {
            var spot = PlayerRegistry.GetPlayerPosition(team, "C");
            Player center = spot && spot.IsClaimed ? spot.ClaimedByPlayer : null;

            PlayByPlayEvent outcomeEvent;
            if (center != null) {
                outcomeEvent = new PlayByPlayEvent {
                    EventId = _nextPlayByPlayEventId++,
                    EventType = PlayByPlayEventType.FaceoffOutcome,
                    GameTime = gameTime,
                    Period = period,
                    PlayerSteamId = center.SteamId,
                    PlayerName = center.Username,
                    PlayerTeam = (int)team,
                    PlayerPosition = "C",
                    PlayerJersey = center.Number,
                    PlayerSpeed = GetPlayerSpeed(center),
                    Zone = EventZone.Neutral,
                    Position = centerIce,
                    Velocity = Vector3.zero,
                    ForceMagnitude = 0f,
                    Outcome = "pending", // Will be updated when outcome is determined
                    Team = team == PlayerTeam.Blue ? "Blue" : "Red", // Team of the center
                    TeamInPossession = "", // Will be updated when outcome is determined (team that won)
                    CurrentPlayInPossession = "0",
                    ScoreState = GetScoreState(team),
                    Timestamp = DateTime.UtcNow
                };
            }
            else {
                // No center - record with blank player data
                outcomeEvent = new PlayByPlayEvent {
                    EventId = _nextPlayByPlayEventId++,
                    EventType = PlayByPlayEventType.FaceoffOutcome,
                    GameTime = gameTime,
                    Period = period,
                    PlayerSteamId = "", // Blank
                    PlayerName = "", // Blank
                    PlayerTeam = (int)team,
                    PlayerPosition = "", // Blank
                    PlayerJersey = 0, // Blank
                    PlayerSpeed = 0f, // Blank
                    Zone = EventZone.Neutral,
                    Position = centerIce,
                    Velocity = Vector3.zero,
                    ForceMagnitude = 0f,
                    Outcome = "pending", // Will be updated when outcome is determined
                    Team = team == PlayerTeam.Blue ? "Blue" : "Red", // Team of the center
                    TeamInPossession = "", // Will be updated when outcome is determined (team that won)
                    CurrentPlayInPossession = "0",
                    ScoreState = GetScoreState(team),
                    Timestamp = DateTime.UtcNow
                };
            }

            CaptureTeamRosterData(outcomeEvent);
            _playByPlayEvents.Add(outcomeEvent);
            return outcomeEvent;
        }

        private static void ResolvePendingFaceoffOnTrackingStop() => SettleDraw(PlayerTeam.None);

        private static void SettleDraw(PlayerTeam winner) {
            if (!_trackingFaceoffOutcome) return;
            _trackingFaceoffOutcome = false;
            foreach (var row in new[] { _pendingBlueFaceoffOutcome, _pendingRedFaceoffOutcome }) {
                if (row == null) continue;
                row.Outcome = ScoringRules.DrawOutcome((PlayerTeam)row.PlayerTeam, winner);
                row.TeamInPossession = winner == PlayerTeam.None ? "" : winner.ToString();
            }
            _pendingBlueFaceoffOutcome = _pendingRedFaceoffOutcome = null;
            if (winner == PlayerTeam.None) return;
            IncrementCount(_teamFaceoffWins, winner, Codebase.Constants.TEAM_FACEOFF_WINS);
            foreach (PlayerTeam side in PlayLogicTeams)
                IncrementCount(_teamFaceoffTotal, side, Codebase.Constants.TEAM_FACEOFF_TOTAL);
        }

        /// <summary>
        /// Determines which zone an event occurred in
        /// </summary>
        private static EventZone DetermineEventZone(Vector3 position, PlayerTeam playerTeam) {
            return LocalZone(RinkSpace.ToLocal(position), playerTeam);
        }

        private static EventZone LocalZone(Vector3 position, PlayerTeam playerTeam) {
            int zone = ScoringRules.Zone(position.z, playerTeam);
            return zone < 0 ? EventZone.Defensive : zone > 0 ? EventZone.Offensive : EventZone.Neutral;
        }

        /// <summary>
        /// Gets the current game time in seconds with decimal precision (actual game clock time, pauses during stoppages)
        /// </summary>
        private static float GetCurrentGameTime() {
            var game = StatsLive.Game;
            if (game && game.Phase == GamePhase.Play)
                MatchClock.Observe(game.Period, game.Tick, Time.timeAsDouble);
            return MatchClock.EventTime(Time.timeAsDouble);
        }

        /// <summary>
        /// Gets the current score state from the perspective of the team in possession
        /// </summary>
        private static string GetScoreState(PlayerTeam teamInPossession) {
            if (StatsLive.Game == null)
                return "0-0";

            try {
                int blueScore = StatsLive.Game.BlueScore;
                int redScore = StatsLive.Game.RedScore;

                // Format score from the perspective of the team in possession
                if (teamInPossession == PlayerTeam.Blue) {
                    return $"{blueScore}-{redScore}";
                }
                else if (teamInPossession == PlayerTeam.Red) {
                    return $"{redScore}-{blueScore}";
                }
                else {
                    // No team in possession, default to Blue perspective
                    return $"{blueScore}-{redScore}";
                }
            }
            catch {
                return "0-0";
            }
        }

        /// <summary>
        /// Gets the current period
        /// </summary>
        private static int GetCurrentPeriod() {
            if (StatsLive.Game == null)
                return 0;

            try {
                int period = StatsLive.Game.Period;
                if (period > 0)
                    return period;
            }
            catch (Exception ex) {
                Logging.LogError($"Error in GetCurrentPeriod: {ex}", ModServerConfig);
            }

            return 0;
        }

        /// <summary>
        /// Gets player position string
        /// </summary>
        private static string GetPlayerPosition(Player player) {
            if (player == null || !player)
                return "";

            try {
                if (PlayerFunc.IsGoalie(player))
                    return PlayerFunc.GOALIE_POSITION;

                // Player.PlayerPosition is a PlayerPosition NetworkBehaviour; Name holds "C", "LW", etc.
                PlayerPosition positionComponent = player.PlayerPosition;
                if (positionComponent != null && !string.IsNullOrEmpty(positionComponent.Name))
                    return positionComponent.Name;
            }
            catch { }

            return "";
        }

        /// <summary>
        /// Gets the position order priority for sorting (lower number = appears first)
        /// </summary>
        private static int GetPositionOrderPriority(string position, PlayerTeam team) {
            // Position order: C, LW, RW, LD, RD, G, N/A (empty)
            // Red team appears first, then Blue team
            int teamOffset = team == PlayerTeam.Red ? 0 : 1000; // Red team first
            
            switch (position) {
                case "C": return teamOffset + 1;
                case "LW": return teamOffset + 2;
                case "RW": return teamOffset + 3;
                case "LD": return teamOffset + 4;
                case "RD": return teamOffset + 5;
                case "G": return teamOffset + 6;
                default: return teamOffset + 7; // N/A or empty position
            }
        }

        private static void ScheduleScoreboardReorder(VisualElement scoreboardContainer) {
            if (scoreboardContainer == null)
                return;

            scoreboardContainer.schedule.Execute(() => ReorderScoreboardPlayers(scoreboardContainer)).ExecuteLater(0);
        }

        /// <summary>
        /// Reorders players in the scoreboard by position: C, LW, RW, LD, RD, G, N/A
        /// Red team first, then Blue team
        /// </summary>
        private static void ReorderScoreboardPlayers(VisualElement scoreboardContainer) {
            UIScoreboard scoreboard = StatsLive.Scoreboard;
            if (scoreboard == null)
                return;

            try {
                StatsLive.SortScoreboard(scoreboard, (a, b) => {
                    int priorityA = GetPositionOrderPriority(GetPlayerPosition(a), a.Team);
                    int priorityB = GetPositionOrderPriority(GetPlayerPosition(b), b.Team);
                    return priorityA.CompareTo(priorityB);
                });
            }
            catch (Exception ex) {
                Logging.LogError($"Error reordering scoreboard players: {ex}", _clientConfig);
            }
        }

        /// <summary>
        /// Gets player speed in m/s
        /// </summary>
        private static float GetPlayerSpeed(Player player) {
            if (player == null || !player)
                return 0f;

            try {
                // Access rigidbody through PlayerBody property
                if (player.PlayerBody != null && player.PlayerBody.Rigidbody != null) {
                    return player.PlayerBody.Rigidbody.linearVelocity.magnitude;
                }
            }
            catch { }

            return 0f;
        }

        /// <summary>
        /// Captures team roster data at the time of an event
        /// </summary>
        private static void CaptureTeamRosterData(PlayByPlayEvent gameEvent) {
            try {
                PlayerTeam playerTeam = (PlayerTeam)gameEvent.PlayerTeam;
                
                // For Faceoff and GameEnd events (PlayerTeam = None), use Red as "team" and Blue as "opposing"
                // This ensures all players are captured in roster data
                if (playerTeam == PlayerTeam.None && 
                    (gameEvent.EventType == PlayByPlayEventType.Faceoff || 
                     gameEvent.EventType == PlayByPlayEventType.FaceoffOutcome ||
                     gameEvent.EventType == PlayByPlayEventType.GameEnd)) {
                    playerTeam = PlayerTeam.Red;
                }

                // Paired callbacks in one physics step share the same skaters. Goals and
                // game boundaries always take a fresh snapshot.
                double step = Time.fixedTimeAsDouble;
                bool fresh = gameEvent.EventType == PlayByPlayEventType.Faceoff ||
                    gameEvent.EventType == PlayByPlayEventType.GameEnd ||
                    gameEvent.EventType == PlayByPlayEventType.Goal ||
                    gameEvent.EventType == PlayByPlayEventType.OwnGoal;
                if (!fresh && rosterSnapshot != null && rosterStep == step) {
                    CopyRoster(gameEvent, rosterSnapshot, rosterSide != playerTeam);
                    return;
                }
                // Snapshot roles once per player. Preserve the historical
                // semicolon-delimited roster fields and side ordering.
                for (int f = 0; f < lines.Length; ++f) lines[f].Start();
                var skaters = PlayerRegistry.GetPlayers();
                for (int i = 0; i < skaters.Count; ++i) {
                    Player p = skaters[i];
                    if (!p || !p.IsCharacterSpawned) continue;
                    var team = p.Team;
                    if (!PlayerUtils.IsPlayingTeam(team)) continue;
                    int offset = team == PlayerTeam.Blue ? 0 : 3;
                    switch (GetPlayerPosition(p)) {
                        case "C": case "LW": case "RW": lines[offset].Add(p.SteamId); break;
                        case "LD": case "RD": lines[offset + 1].Add(p.SteamId); break;
                        case "G": lines[offset + 2].Add(p.SteamId); break;
                    }
                }
                int us = playerTeam == PlayerTeam.Blue ? 0 : 3;
                int them = 3 - us;
                gameEvent.TeamForwardsSteamID = lines[us].Finish();
                gameEvent.TeamDefencemenSteamID = lines[us + 1].Finish();
                gameEvent.TeamGoalieSteamID = lines[us + 2].Finish();
                gameEvent.OpposingTeamForwardsSteamID = lines[them].Finish();
                gameEvent.OpposingTeamDefencemenSteamID = lines[them + 1].Finish();
                gameEvent.OpposingTeamGoalieSteamID = lines[them + 2].Finish();
                rosterSnapshot = gameEvent;
                rosterStep = step;
                rosterSide = playerTeam;
            }
            catch (Exception ex) {
                Logging.LogError($"Error capturing team roster data: {ex}", ModServerConfig);
            }
        }

        // ==================== EARLY DATA EXPORT - FOR USE IN CASE OF FF ====================
        // This method allows exporting both JSON and CSV early via /endgame command (for forfeits)
        /// <summary>
        /// Exports play-by-play data to CSV (internal method, can be called from GameOver)
        /// </summary>
        private static bool ExportPlayByPlayCSVInternal(string gameReferenceId, string exportBase) {
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(exportBase));
                string csvPath = exportBase + "_playbyplay.csv";

                var csv = new StringBuilder();
                csv.AppendLine("sep=,");
                csv.AppendLine("gameReferenceId,id,period,gameTime,team,teamInPossession,currentPlayInPossession,scoreState,name,zone,outcome,flags,xCoord,yCoord,zCoord,playerJersey,playerPosition,playerName,forcemagnitude,PlayerSpeed,PuckVelocity,playerReferenceSteamID,teamForwardsSteamID,teamDefencemenSteamID,teamGoalieSteamID,opposingTeamForwardsSteamID,opposingTeamDefencemenSteamID,opposingTeamGoalieSteamID,localX,localZ,vx,vy,vz,nativeControl,lossReason,sourceGameTime");

                int eventId = 0;
                double shiftEnd = MatchClock.Read(Time.timeAsDouble);
                foreach (var (gameEvent, elapsed) in OrderedExport()) {
                    string original = PlayClock.Original(gameEvent.ExportTime,elapsed);
                    if (gameEvent is ControlEvent span) {
                        bool open = ReferenceEquals(span, currentInterval);
                        string type = span.Shift != null ? "shift" :
                            span.EventType == PlayByPlayEventType.TeamTravel ? "teamtravel" : "control";
                        double seconds = open ? Time.timeAsDouble - span.Started :
                            span.Shift?.Seconds(shiftEnd) ?? span.Duration;
                        float until = open ? GetCurrentGameTime() :
                            span.Shift == null ? span.Until : (float)Math.Min(span.Shift.Stop,shiftEnd);
                        csv.AppendLine(ControlInterval.Csv(gameReferenceId, eventId++, span.Period, elapsed,
                            until, seconds, span.Team, CsvEscape(span.PlayerSteamId),
                            open ? "Snapshot" : span.LossReason, original, type, span.PlayerPosition, span.To));
                        continue;
                    }
                    if (gameEvent is ImpactEvent hit) {
                        csv.AppendLine(hit.Contact.Csv(gameReferenceId, eventId++, hit.Period, elapsed, hit.Shared, hit.Scored, original));
                        continue;
                    }
                    Vector3 pos = gameEvent.ExportPosition;
                    Vector3 offset = gameEvent.SheetOffset;
                    gameEvent.CsvId = eventId;
                    string flags = gameEvent.EventType == PlayByPlayEventType.GameEnd ? EndFlags() :
                        gameEvent.FeedSource == null ? gameEvent.Flags :
                        gameEvent.Flags + "|from=" + gameEvent.FeedSource.CsvId;
                    bool vector = gameEvent.FeedSource != null || gameEvent.EventType == PlayByPlayEventType.PassAttempt ||
                        gameEvent.EventType == PlayByPlayEventType.Shot ||
                        gameEvent.EventType == PlayByPlayEventType.Pass ||
                        gameEvent.EventType == PlayByPlayEventType.Block ||
                        gameEvent.EventType == PlayByPlayEventType.Save ||
                        (gameEvent.Released && gameEvent.LossReason != null);
                    csv.AppendLine(string.Join(",",
                        gameReferenceId,                                    // gameReferenceId
                        eventId++,                                         // id
                        gameEvent.Period,                                  // period
                        elapsed.ToString("F3", System.Globalization.CultureInfo.InvariantCulture),                 // gameTime
                        CsvEscape(gameEvent.Team),                          // team (team of player performing event)
                        CsvEscape(gameEvent.TeamInPossession),              // teamInPossession (team with puck possession)
                        CsvEscape(gameEvent.CurrentPlayInPossession),     // currentPlayInPossession
                        CsvEscape(gameEvent.ScoreState),                   // scoreState
                        GetEventName(gameEvent.EventType),                 // name
                        GetEventZoneString(gameEvent.IsPassRelease ? LocalZone(pos - offset, (PlayerTeam)gameEvent.PlayerTeam) : gameEvent.Zone),                  // zone
                        CsvEscape(gameEvent.Outcome),                       // outcome
                        CsvEscape(flags),                         // flags (moved to after outcome, before coordinates)
                        pos.x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture),                // xCoord
                        pos.y.ToString("F1", System.Globalization.CultureInfo.InvariantCulture),               // yCoord
                        pos.z.ToString("F1", System.Globalization.CultureInfo.InvariantCulture),               // zCoord
                        gameEvent.PlayerJersey.ToString(),                 // playerJersey
                        CsvEscape(gameEvent.PlayerPosition),                // playerPosition
                        CsvEscape(gameEvent.PlayerName),                   // playerName
                        gameEvent.ForceMagnitude.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),            // forcemagnitude
                        (gameEvent.PlayerSpeed * 3.6f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture),     // PlayerSpeed (km/h)
                        gameEvent.Velocity.magnitude.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),        // PuckVelocity (magnitude in m/s)
                        CsvEscape(gameEvent.PlayerSteamId),                 // playerReferenceSteamID
                        gameEvent.TeamForwardsSteamID,                      // teamForwardsSteamID
                        gameEvent.TeamDefencemenSteamID,                    // teamDefencemenSteamID
                        gameEvent.TeamGoalieSteamID,                        // teamGoalieSteamID
                        gameEvent.OpposingTeamForwardsSteamID,              // opposingTeamForwardsSteamID
                        gameEvent.OpposingTeamDefencemenSteamID,            // opposingTeamDefencemenSteamID
                        gameEvent.OpposingTeamGoalieSteamID,
                        offset.x == 0 ? "" : DecimalText(pos.x - offset.x),
                        offset.z == 0 ? "" : DecimalText(pos.z - offset.z),
                        vector ? DecimalText(gameEvent.Velocity.x) : "",
                        vector ? DecimalText(gameEvent.Velocity.y) : "",
                        vector ? DecimalText(gameEvent.Velocity.z) : "",
                        gameEvent.NativeControl ? "1" : "", gameEvent.LossReason ?? "", original
                    ));
                }

                File.WriteAllText(csvPath, csv.ToString(), Encoding.UTF8);
                Logging.Log($"Play-by-play data exported to {csvPath} with {eventId} events", ModServerConfig);
                return true;
            }
            catch (Exception ex) {
                Logging.LogError($"Could not write the play-by-play CSV.\n{ex}", ModServerConfig);
                return false;
            }
        }

        private static string WriteGameStats(string gwgSteamId, PlayerTeam winningTeam, bool publish,
            int uniquePlayerCount, int eventCount) {
            List<Dictionary<string, object>> playersList = new List<Dictionary<string, object>>();

            // Read Puck's ice time once for the official time and primary role.
            var primaryRoles = new Dictionary<string, (PlayerTeam Team, bool Goalie, double Seconds)>();
            var usage = new Dictionary<string, IceTime>();
            var nativeRows = ModServerConfig.SaveEOGJSON && ModServerConfig.SaveGameStatsJSON
                ? new List<PlayerResult>(uniquePlayerCount) : null;
            CalculateTimeOnIce(primaryRoles,usage,nativeRows);

            // Calculate Plus/Minus from goal events
            CalculatePlusMinus();

            // Calculate player-level faceoff stats from play-by-play events
            Dictionary<string, int> playerFaceoffWins = new Dictionary<string, int>();
            Dictionary<string, int> playerFaceoffLosses = new Dictionary<string, int>();

            var faceoffOutcomeEvents = _playByPlayEvents
                .Where(e => e.EventType == PlayByPlayEventType.FaceoffOutcome && !string.IsNullOrEmpty(e.PlayerSteamId))
                .ToList();

            foreach (var faceoffEvent in faceoffOutcomeEvents) {
                string playerSteamId = faceoffEvent.PlayerSteamId;

                if (faceoffEvent.Outcome == "successful") {
                    if (!playerFaceoffWins.TryGetValue(playerSteamId, out int _))
                        playerFaceoffWins.Add(playerSteamId, 0);
                    playerFaceoffWins[playerSteamId]++;
                }
                else if (faceoffEvent.Outcome == "failed") {
                    if (!playerFaceoffLosses.TryGetValue(playerSteamId, out int _))
                        playerFaceoffLosses.Add(playerSteamId, 0);
                    playerFaceoffLosses[playerSteamId]++;
                }
            }

            // Calculate player-level goals and assists from goal info
            Dictionary<string, int> playerGoals = new Dictionary<string, int>();
            Dictionary<string, int> playerAssists = new Dictionary<string, int>();

            foreach (GoalInfo goal in _goals) {
                // Count goals
                if (!string.IsNullOrEmpty(goal.Scorer)) {
                    if (!playerGoals.TryGetValue(goal.Scorer, out int _))
                        playerGoals.Add(goal.Scorer, 0);
                    playerGoals[goal.Scorer]++;
                }

                // Count assists
                if (!string.IsNullOrEmpty(goal.PrimaryAssist)) {
                    if (!playerAssists.TryGetValue(goal.PrimaryAssist, out int _))
                        playerAssists.Add(goal.PrimaryAssist, 0);
                    playerAssists[goal.PrimaryAssist]++;
                }
                if (!string.IsNullOrEmpty(goal.SecondaryAssist)) {
                    if (!playerAssists.TryGetValue(goal.SecondaryAssist, out int _))
                        playerAssists.Add(goal.SecondaryAssist, 0);
                    playerAssists[goal.SecondaryAssist]++;
                }
            }

            // Collect all unique SteamIDs (same logic as game end handler)
            HashSet<string> allPlayerSteamIds = new HashSet<string>();
            foreach (string steamId in _sog.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _passes.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _puckTouches.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _turnovers.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _takeaways.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _exits.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _entries.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _hits.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _possessionTimeSeconds.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (string steamId in _timeOnIceSeconds.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            foreach (GoalInfo goal in _goals) {
                if (!string.IsNullOrEmpty(goal.Scorer)) allPlayerSteamIds.Add(goal.Scorer);
                if (!string.IsNullOrEmpty(goal.PrimaryAssist)) allPlayerSteamIds.Add(goal.PrimaryAssist);
                if (!string.IsNullOrEmpty(goal.SecondaryAssist)) allPlayerSteamIds.Add(goal.SecondaryAssist);
            }
            foreach (string steamId in _plusMinus.Keys) { if (!string.IsNullOrEmpty(steamId)) allPlayerSteamIds.Add(steamId); }
            var roles = new Dictionary<string, RosterRole>();
            int blueTeamBlocks = 0, redTeamBlocks = 0, blueHits = 0, redHits = 0;
            foreach (var pbpEvent in _playByPlayEvents) {
                // Score the event for its original side. A late goal can
                // retract a block even after the defender has changed teams.
                if (pbpEvent.Retracted) continue;
                if (pbpEvent.Outcome == "successful") {
                    bool blue = pbpEvent.PlayerTeam == (int)PlayerTeam.Blue;
                    bool red = pbpEvent.PlayerTeam == (int)PlayerTeam.Red;
                    if (pbpEvent.EventType == PlayByPlayEventType.Block) {
                        if (blue) ++blueTeamBlocks;
                        if (red) ++redTeamBlocks;
                    } else if (pbpEvent.EventType == PlayByPlayEventType.Hit) {
                        if (blue) ++blueHits;
                        if (red) ++redHits;
                    }
                }
                string id = pbpEvent.PlayerSteamId;
                if (string.IsNullOrEmpty(id)) continue;
                if (pbpEvent.EventType == PlayByPlayEventType.Pass && pbpEvent.PlayerPosition == "G") {
                    if (!usage.TryGetValue(id,out var goalie)) usage.Add(id,goalie = new IceTime());
                    ++goalie.GoaliePasses;
                }
                allPlayerSteamIds.Add(id);
                if (!roles.TryGetValue(id, out var role)) roles[id] = role = new RosterRole();
                role.Observe((PlayerTeam)pbpEvent.PlayerTeam, pbpEvent.PlayerPosition, pbpEvent.GameTime, pbpEvent.PlayerName);
            }

            // Build player stats (simplified - using same logic as game end handler)
            foreach (string playerSteamId in allPlayerSteamIds) {
                Player player = PlayerRegistry.GetPlayerBySteamId(playerSteamId);

                roles.TryGetValue(playerSteamId, out var role);
                usage.TryGetValue(playerSteamId, out var ice);
                double timeOnIce = _timeOnIceSeconds.TryGetValue(playerSteamId, out var seconds) ? seconds : 0;
                string playerName = player ? player.Username : role?.LastName ?? playerSteamId;
                bool native = primaryRoles.TryGetValue(playerSteamId, out var primary);
                var team = native ? primary.Team : role?.Team ?? PlayerTeam.None;
                string teamString = timeOnIce > 0 && PlayerUtils.IsPlayingTeam(team) ? team.ToString() : "spectator";
                string position = native && primary.Goalie ? "G" : role?.Position(native) ?? "";
                if (position.Length == 0 && player) position = GetPlayerPosition(player) ?? "";
                bool isGoalie = native ? primary.Goalie : position == "G";
                if (!isGoalie && position == "G") position = "";

                Dictionary<string, object> playerStats = new Dictionary<string, object> {
                    { "steamId", playerSteamId },
                    { "name", playerName },
                    { "team", teamString },
                    { "position", position },
                    { "goals", playerGoals.TryGetValue(playerSteamId, out int goals) ? goals : 0 },
                    { "assists", playerAssists.TryGetValue(playerSteamId, out int assists) ? assists : 0 },
                    { "sog", _sog.TryGetValue(playerSteamId, out int sog) ? sog : 0 },
                    { "shotAttempts", CountOf(_shotAttempts,playerSteamId) },
                    { "homePlateSogs", CountOf(_homePlateSogs,playerSteamId) },
                    { "puckBattleWins", CountOf(_puckBattleWins,playerSteamId) },
                    { "puckBattleLosses", CountOf(_puckBattleLosses,playerSteamId) },
                    { "passes", CountOf(_passes,playerSteamId) },
                    { "passAttempts", CountOf(_passes,playerSteamId) + CountOf(byPlayer.Misses,playerSteamId) },
                    { "passBreakups", CountOf(byPlayer.Breakups,playerSteamId) },
                    { "pokeChecks", CountOf(byPlayer.Pokes,playerSteamId) },
                    { "stickChecks", CountOf(stickChecks,playerSteamId) },
                    { "exits", _exits.TryGetValue(playerSteamId, out int exits) ? exits : 0 },
                    { "entries", _entries.TryGetValue(playerSteamId, out int entries) ? entries : 0 },
                    { "hits", _hits.TryGetValue(playerSteamId, out int hits) ? hits : 0 },
                    { "blocks", _blocks.TryGetValue(playerSteamId, out int blocks) ? blocks : 0 },
                    { "turnovers", _turnovers.TryGetValue(playerSteamId, out int turnovers) ? turnovers : 0 },
                    { "takeaways", _takeaways.TryGetValue(playerSteamId, out int takeaways) ? takeaways : 0 },
                    { "puckTouches", _puckTouches.TryGetValue(playerSteamId, out int puckTouches) ? puckTouches : 0 },
                    { "possessionTimeSeconds", Math.Round(_possessionTimeSeconds.TryGetValue(playerSteamId, out double possessionTime) ? possessionTime : 0.0, 1) },
                    { "timeOnIce", Math.Round(timeOnIce, 1) },
                    { "faceoffWins", playerFaceoffWins.TryGetValue(playerSteamId, out int fw) ? fw : 0 },
                    { "faceoffLosses", playerFaceoffLosses.TryGetValue(playerSteamId, out int fl) ? fl : 0 }
                };

                if (ice?.HasNative == true) {
                    playerStats["distanceSkated"] = Math.Round(ice.Distance,2);
                    if (ice.GoalieDistance > 0 || ice.GoalieSeconds > 0)
                        playerStats["goalieDistanceSkated"] = Math.Round(ice.GoalieDistance,2);
                }
                if (timeOnIce > 0 && ice?.HasShifts != true)
                    playerStats["timeOnIceSource"] = ice?.HasNative == true ? "native" : "roster";
                // Preserve a skater stint even when goalie is the primary role.
                if (!isGoalie || _plusMinus.ContainsKey(playerSteamId)) {
                    playerStats["plusMinus"] = _plusMinus.TryGetValue(playerSteamId, out int pm) ? pm : 0;
                }

                if (isGoalie || _savePerc.ContainsKey(playerSteamId) || ice?.GoalieSeconds > 0) {
                    if (ice?.HasShifts == true || ice?.HasNative == true)
                        playerStats["goalieTimeOnIce"] = Math.Round(Math.Min(timeOnIce,ice.GoalieSeconds),1);
                    playerStats["goaliePasses"] = ice?.GoaliePasses ?? 0;
                    playerStats["goaliePossessionTimeSeconds"] = Math.Round(ice?.GoalieControl ?? 0,1);
                    int shotsFaced = 0;
                    int saves = 0;
                    if (_savePerc.TryGetValue(playerSteamId, out var savePercValue)) {
                        shotsFaced = savePercValue.Shots;
                        saves = savePercValue.Saves;
                    }

                    // goalsAllowed = goals scored while this specific goalie was in net (excludes empty net / other stints)
                    int goalsAllowedFromList = CountGoalsAllowedForGoalie(playerSteamId);
                    shotsFaced = saves + goalsAllowedFromList;
                    if (_savePerc.TryGetValue(playerSteamId, out var spAfterExport))
                        _savePerc[playerSteamId] = (saves, shotsFaced);
                    playerStats["shotsFaced"] = shotsFaced;
                    playerStats["saves"] = saves;
                    playerStats["goalsAllowed"] = goalsAllowedFromList;
                    playerStats["saveperc"] = shotsFaced > 0 ? (double)saves / shotsFaced : 0.0;
                    playerStats["bodySaves"] = _bodySaves.TryGetValue(playerSteamId, out int bodySaves) ? bodySaves : 0;
                    playerStats["stickSaves"] = CountOf(_stickSaves,playerSteamId);
                    playerStats["homePlateShotsFaced"] = CountOf(_homePlateShots,playerSteamId);
                    playerStats["homePlateSaves"] = CountOf(_homePlateSaves,playerSteamId);
                }

                playersList.Add(playerStats);
            }

            // Calculate team stats
            int blueTeamSogs = _teamShots.TryGetValue(PlayerTeam.Blue, out int bs) ? bs : 0;
            int redTeamSogs = _teamShots.TryGetValue(PlayerTeam.Red, out int rs) ? rs : 0;
            int blueTeamPasses = _teamPasses.TryGetValue(PlayerTeam.Blue, out int bp) ? bp : 0;
            int redTeamPasses = _teamPasses.TryGetValue(PlayerTeam.Red, out int rp) ? rp : 0;
            double blueTeamPossessionTime = _teamPossessionTime.TryGetValue(PlayerTeam.Blue, out double bpt) ? bpt : 0.0;
            double redTeamPossessionTime = _teamPossessionTime.TryGetValue(PlayerTeam.Red, out double rpt) ? rpt : 0.0;
            int blueTeamTakeaways = _teamTakeaways.TryGetValue(PlayerTeam.Blue, out int btk) ? btk : 0;
            int redTeamTakeaways = _teamTakeaways.TryGetValue(PlayerTeam.Red, out int rtk) ? rtk : 0;
            int blueTeamTurnovers = _teamTurnovers.TryGetValue(PlayerTeam.Blue, out int bto) ? bto : 0;
            int redTeamTurnovers = _teamTurnovers.TryGetValue(PlayerTeam.Red, out int rto) ? rto : 0;
            int blueTeamDZExits = _teamExits.TryGetValue(PlayerTeam.Blue, out int bte) ? bte : 0;
            int redTeamDZExits = _teamExits.TryGetValue(PlayerTeam.Red, out int rte) ? rte : 0;
            int blueTeamOZEntries = _teamEntries.TryGetValue(PlayerTeam.Blue, out int bten) ? bten : 0;
            int redTeamOZEntries = _teamEntries.TryGetValue(PlayerTeam.Red, out int rten) ? rten : 0;
            int blueFaceoffWins = _teamFaceoffWins.TryGetValue(PlayerTeam.Blue, out int bfw) ? bfw : 0;
            int redFaceoffWins = _teamFaceoffWins.TryGetValue(PlayerTeam.Red, out int rfw) ? rfw : 0;
            int blueFaceoffTotal = _teamFaceoffTotal.TryGetValue(PlayerTeam.Blue, out int bft) ? bft : 0;
            int redFaceoffTotal = _teamFaceoffTotal.TryGetValue(PlayerTeam.Red, out int rft) ? rft : 0;

            // Calculate actual game time from events
            // This reflects the true game duration, including early endings (forfeits)
            // Prefer GameEnd event's GameTime if available, otherwise use max from all events
            var gameEndEvent = _playByPlayEvents.FirstOrDefault(e => e.EventType == PlayByPlayEventType.GameEnd);
            float totalGameTimeSeconds;
            if (gameEndEvent != null) {
                // The closing clock also handles early finishes and overtime.
                totalGameTimeSeconds = gameEndEvent.GameTime;
            } else {
                // Fallback: use max from all events if GameEnd doesn't exist
                totalGameTimeSeconds = _playByPlayEvents.Count > 0 ? _playByPlayEvents.Max(e => e.GameTime) : 0f;
            }

            double totalGameTimeMinutes = MatchClock.MatchLength(totalGameTimeSeconds) / 60.0;

            Dictionary<string, object> jsonDict = new Dictionary<string, object> {
                { "players", playersList },
                { "teamStats", new Dictionary<string, object> {
                    { "blueTeamSogs", blueTeamSogs },
                    { "blueTeamSogsAg", redTeamSogs },
                    { "blueTeamPasses", blueTeamPasses },
                    { "bluePassAttempts", blueTeamPasses + FeedTotals<PlayerTeam>.Get(bySide.Misses,PlayerTeam.Blue) },
                    { "bluePassBreakups", FeedTotals<PlayerTeam>.Get(bySide.Breakups,PlayerTeam.Blue) },
                    { "bluePokeChecks", FeedTotals<PlayerTeam>.Get(bySide.Pokes,PlayerTeam.Blue) },
                    { "blueStickChecks", FeedTotals<PlayerTeam>.Get(teamChecks,PlayerTeam.Blue) },
                    { "blueTeamPassesAg", redTeamPasses },
                    { "blueFaceoffsWon", blueFaceoffWins },
                    { "blueFaceoffsLost", blueFaceoffTotal > 0 ? blueFaceoffTotal - blueFaceoffWins : 0 },
                    { "blueTakeaways", blueTeamTakeaways },
                    { "blueTurnovers", blueTeamTurnovers },
                    { "blueBlocks", blueTeamBlocks },
                    { "blueShotAttempts", _teamShotAttempts.TryGetValue(PlayerTeam.Blue, out int attemptsBlue) ? attemptsBlue : 0 },
                    { "blueHomePlateSogs", _teamHomePlateSogs.TryGetValue(PlayerTeam.Blue, out int slotBlue) ? slotBlue : 0 },
                    { "blueHits", blueHits },
                    { "bluePuckBattleWins", _teamPuckBattleWins.TryGetValue(PlayerTeam.Blue, out int battlesBlue) ? battlesBlue : 0 },
                    { "blueDZExits", blueTeamDZExits },
                    { "blueDZExitsAllowed", redTeamDZExits },
                    { "blueOZEntries", blueTeamOZEntries },
                    { "blueOZEntriesAllowed", redTeamOZEntries },
                    { "blueTeamPossessionTime", blueTeamPossessionTime },
                    { "blueTeamPossessionTimeAg", redTeamPossessionTime },
                    { "redTeamSogs", redTeamSogs },
                    { "redTeamSogsAg", blueTeamSogs },
                    { "redTeamPasses", redTeamPasses },
                    { "redPassAttempts", redTeamPasses + FeedTotals<PlayerTeam>.Get(bySide.Misses,PlayerTeam.Red) },
                    { "redPassBreakups", FeedTotals<PlayerTeam>.Get(bySide.Breakups,PlayerTeam.Red) },
                    { "redPokeChecks", FeedTotals<PlayerTeam>.Get(bySide.Pokes,PlayerTeam.Red) },
                    { "redStickChecks", FeedTotals<PlayerTeam>.Get(teamChecks,PlayerTeam.Red) },
                    { "redTeamPassesAg", blueTeamPasses },
                    { "redFaceoffsWon", redFaceoffWins },
                    { "redFaceoffsLost", redFaceoffTotal > 0 ? redFaceoffTotal - redFaceoffWins : 0 },
                    { "redTakeaways", redTeamTakeaways },
                    { "redTurnovers", redTeamTurnovers },
                    { "redBlocks", redTeamBlocks },
                    { "redShotAttempts", _teamShotAttempts.TryGetValue(PlayerTeam.Red, out int attemptsRed) ? attemptsRed : 0 },
                    { "redHomePlateSogs", _teamHomePlateSogs.TryGetValue(PlayerTeam.Red, out int slotRed) ? slotRed : 0 },
                    { "redHits", redHits },
                    { "redPuckBattleWins", _teamPuckBattleWins.TryGetValue(PlayerTeam.Red, out int battlesRed) ? battlesRed : 0 },
                    { "redDZExits", redTeamDZExits },
                    { "redDZExitsAllowed", blueTeamDZExits },
                    { "redOZEntries", redTeamOZEntries },
                    { "redOZEntriesAllowed", blueTeamOZEntries },
                    { "redTeamPossessionTime", redTeamPossessionTime },
                    { "redTeamPossessionTimeAg", blueTeamPossessionTime },
                    { "goals", _goals.OrderBy(g => g.GameTime).Select(g => new {
                        gameTime = MatchClock.Display(g.Period,g.GameTime),
                        period = g.Period,
                        team = g.Team,
                        scorer = g.Scorer,
                        primaryAssist = g.PrimaryAssist,
                        secondaryAssist = g.SecondaryAssist,
                        goalieId = g.DefendingGoalieSteamId,
                        emptyNet = g.IsEmptyNet,
                        gwg = g.GWG
                    }).ToList() },
                    { "gwg", gwgSteamId },
                    { "stars", ComputeAndSetStars(playersList, gwgSteamId, winningTeam, publish) },
                    { "gameTimeMinutes", totalGameTimeMinutes },
                    { "modVersion", MOD_VERSION },
                    { "gameReferenceId", _currentGameReferenceId }
                }}
            };
            if (finalResult != null) {
                var summary = (Dictionary<string,object>)jsonDict["teamStats"];
                summary["result"] = new { winner = finalResult.winningTeam.ToString(),
                    finalResult.blueScore, finalResult.redScore, finalResult.forfeit };
            }

            string gameReferenceId = _currentGameReferenceId;
            string exportBase = Path.Combine(Path.GetFullPath("."), "stats",
                StripHtmlTags(ModServerConfig.FileHeaderName) + "_" + gameReferenceId);
            Logging.Log($"Stats export includes {playersList.Count} players and {_playByPlayEvents.Count} events.", ModServerConfig);
            bool jsonOk = true;
            string suffix = "_playbyplay";
            if (ModServerConfig.SaveEOGJSON) {
                try {
                    Directory.CreateDirectory(Path.GetDirectoryName(exportBase));
                    string jsonPath = exportBase + "_stats.json";
                    string jsonContent = JsonConvert.SerializeObject(jsonDict, Formatting.Indented);
                    File.WriteAllText(jsonPath, jsonContent);
                    suffix = "_stats";
                    Logging.Log($"JSON exported: {uniquePlayerCount} unique players, {eventCount} events", ModServerConfig);
#if DEBUG_MODE
                    DebugTrace.Write("EXPORT", $"JSON written OK ? {jsonPath}  ({jsonContent.Length} bytes)");
#endif
                }
                catch (Exception ex) {
                    jsonOk = false;
                    Logging.LogError($"Could not write the stats JSON.\n{ex}", ModServerConfig);
#if DEBUG_MODE
                    DebugTrace.Write("EXPORT", $"JSON write FAILED: {ex.Message}");
#endif
                }
            }
#if DEBUG_MODE
            else {
                DebugTrace.Write("EXPORT", "JSON export skipped ? SaveEOGJSON=false in server config.");
            }
#endif
            bool csvOk = ExportPlayByPlayCSVInternal(gameReferenceId, exportBase);
            if (jsonOk && csvOk && nativeRows != null) {
                try {
                    GameStatsExport.Write(exportBase, gameReferenceId, MOD_VERSION, !publish, finalResult, nativeRows);
                } catch (Exception ex) {
                    // A failed comparison must never retry the podium or invalidate the official pair.
                    Logging.LogError($"Could not save Puck comparison for {gameReferenceId}. {ex.Message}", ModServerConfig);
                }
            }
#if DEBUG_MODE
            DebugTrace.Flush();
#endif
            return jsonOk && csvOk ? Path.GetFileName(exportBase) + suffix : null;
        }

        /// <summary>
        /// Chat command handler for server chat commands.
        /// Postfix handles /statsversion and /endgame on Client_SendChatMessageRpc.
        /// Chat output Prefixes suppress any stray "Unknown command" broadcast (async fallback).
        /// </summary>
        [HarmonyPatch(typeof(ChatManager), "Client_SendChatMessageRpc")]
        public static class ChatManager_Client_SendChatMessageRpc_Patch {
            [HarmonyPrefix]
            public static void Prefix(string content, bool isQuickChat, bool isTeamChat, Unity.Netcode.RpcParams rpcParams) {
                if (!ServerFunc.IsDedicatedServer() || !_logic)
                    return;

                if (IsStatsModChatCommand(content))
                    MarkSuppressUnknownChatCommand();
            }

            [HarmonyPostfix]
            public static void Postfix(string content, bool isQuickChat, bool isTeamChat, Unity.Netcode.RpcParams rpcParams) {
                try {
                    if (!ServerFunc.IsDedicatedServer() || !_logic)
                        return;

                    TryHandleStatsModChatCommand(content, rpcParams);
                }
                catch (Exception ex) {
                    Logging.LogError($"Error in chat command handler: {ex}", ModServerConfig);
                }
            }
        }

        [HarmonyPatch(typeof(ChatManager), nameof(ChatManager.Server_BroadcastChatMessage), typeof(string), typeof(string))]
        public static class ChatManager_SuppressUnknownCommandBroadcast_Patch {
            [HarmonyPrefix]
            public static bool Prefix(string content, string color) {
                return !ShouldSuppressUnknownChatOutput(content);
            }
        }

        [HarmonyPatch(typeof(ChatManager), nameof(ChatManager.Server_BroadcastChatMessage), typeof(ChatMessage))]
        public static class ChatManager_SuppressUnknownCommandBroadcastChatMessage_Patch {
            [HarmonyPrefix]
            public static bool Prefix(ChatMessage chatMessage) {
                return !ShouldSuppressUnknownChatOutput(GetChatMessageText(chatMessage));
            }
        }

        [HarmonyPatch(typeof(ChatManager), nameof(ChatManager.Server_SendChatMessage), typeof(string), typeof(string), typeof(ulong[]))]
        public static class ChatManager_SuppressUnknownCommandSend_Patch {
            [HarmonyPrefix]
            public static bool Prefix(string content, string color, ulong[] clientIds) {
                return !ShouldSuppressUnknownChatOutput(content);
            }
        }

        [HarmonyPatch(typeof(ChatManager), nameof(ChatManager.Server_SendChatMessage), typeof(ChatMessage), typeof(ulong[]))]
        public static class ChatManager_SuppressUnknownCommandSendChatMessage_Patch {
            [HarmonyPrefix]
            public static bool Prefix(ChatMessage chatMessage, ulong[] clientIds) {
                return !ShouldSuppressUnknownChatOutput(GetChatMessageText(chatMessage));
            }
        }

        private static void MarkSuppressUnknownChatCommand() {
            _suppressUnknownChatCommandUntil = Time.time + 2f;
        }

        private static bool ShouldSuppressUnknownChatOutput(string content) {
            if (Time.time > _suppressUnknownChatCommandUntil || !IsUnknownCommandBroadcast(content))
                return false;

            _suppressUnknownChatCommandUntil = 0f;
            return true;
        }

        private static string GetChatMessageText(object chatMessage) {
            if (chatMessage == null)
                return "";

            if (chatMessage is ChatMessage typed)
                return typed.Content.ToString();

            try {
                FieldInfo contentField = chatMessage.GetType().GetField("Content");
                return contentField?.GetValue(chatMessage)?.ToString() ?? "";
            }
            catch {
                return "";
            }
        }

        private static bool IsStatsModChatCommand(string msg) {
            if (string.IsNullOrEmpty(msg))
                return false;

            msg = msg.Trim();
            return msg.Equals("/statsversion", StringComparison.OrdinalIgnoreCase)
                || msg.StartsWith("/endgame", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsUnknownCommandBroadcast(string content) {
            return !string.IsNullOrEmpty(content)
                && content.Trim().Equals("Unknown command", StringComparison.OrdinalIgnoreCase);
        }

        private static void TryHandleStatsModChatCommand(string content, Unity.Netcode.RpcParams rpcParams) {
            if (string.IsNullOrEmpty(content))
                return;

            string msg = content;

            if (msg.Trim().Equals("/statsversion", StringComparison.OrdinalIgnoreCase)) {
                if (StatsLive.Chat != null) {
                    ulong senderClientId = rpcParams.Receive.SenderClientId;
                    Player senderPlayer = PlayerRegistry.GetPlayerByClientId(senderClientId);
                    string senderName = (senderPlayer != null && !string.IsNullOrEmpty(senderPlayer.Username))
                        ? senderPlayer.Username
                        : $"Client {senderClientId}";

                    string senderVersionDisplay = "unknown";
                    bool versionOk = false;
                    if (_clientReportedModVersions.TryGetValue(senderClientId, out string reportedVersion)) {
                        senderVersionDisplay = FormatReportedClientModVersion(reportedVersion);
                        versionOk = IsClientModVersionCompatible(reportedVersion, MOD_VERSION);
                    }

                    string status = versionOk ? "✅" : "❌";
                    StatsLive.Chat.Server_BroadcastChatMessage(
                        $"Stats mod server version: {MOD_VERSION}. {senderName} is using {senderVersionDisplay} {status}");
                }
                return;
            }

            if (msg.StartsWith("/endgame", StringComparison.OrdinalIgnoreCase)) {
                ulong senderClientId = rpcParams.Receive.SenderClientId;
                Player senderPlayer = PlayerRegistry.GetPlayerByClientId(senderClientId);
                string senderSteamId = senderPlayer?.SteamId ?? "";
                bool isAdmin = !string.IsNullOrEmpty(senderSteamId) &&
                               StatsLive.Admin != null &&
                               StatsLive.Admin.IsServerAdmin(senderClientId, senderSteamId);
                if (!isAdmin) {
                    Logging.Log($"/endgame denied for client {senderClientId} (steamId={senderSteamId}) ? not an admin", ModServerConfig);
                    return;
                }

                if (StatsLive.Game != null && StatsLive.Game.Phase == GamePhase.Warmup) {
                    Logging.Log("Early game end export command received during warmup - no game to export", ModServerConfig);
                    if (StatsLive.Chat != null) {
                        StatsLive.Chat.Server_BroadcastChatMessage("Cannot export stats during warmup - no game has started yet.");
                    }
                    return;
                }

                var export = ExportGameStats(forceExport: true);
                AnnounceResult(export.Saved ? $"Game stats exported early - {export.Detail}" :
                    $"Cannot export stats - {export.Detail}");
            }
        }
        // ==================== END DEBUG SECTION ====================

        /// <summary>
        /// Escapes CSV values
        /// </summary>
        private static string CsvEscape(string value) {
            if (string.IsNullOrEmpty(value))
                return "";

            // Use Excel formula format for SteamIDs (long numeric strings) to prevent truncation
            if (value.Length >= 15 && value.All(char.IsDigit)) {
                return "=\"" + value + "\"";
            }

            // Quote values that contain special characters
            if (value.Contains(",") || value.Contains("\"") || value.Contains("\n") || value.Contains("\r")) {
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }

            return value;
        }

        /// <summary>
        /// Gets the event name string
        /// </summary>
        private static string GetEventName(PlayByPlayEventType eventType) {
            switch (eventType) {
                case PlayByPlayEventType.PassAttempt: return "passattempt";
                case PlayByPlayEventType.PassBreakup: return "passbreakup";
                case PlayByPlayEventType.PokeCheck: return "pokecheck";
                case PlayByPlayEventType.StickCheck: return "stickcheck";
                case PlayByPlayEventType.RinkImpact:
                    return "rinkimpact";
                case PlayByPlayEventType.Touch:
                    return "touch";
                case PlayByPlayEventType.Takeaway:
                    return "takeaway";
                case PlayByPlayEventType.Turnover:
                    return "turnover";
                case PlayByPlayEventType.Pass:
                    return "pass";
                case PlayByPlayEventType.Shot:
                    return "shot";
                case PlayByPlayEventType.Save:
                    return "save";
                case PlayByPlayEventType.Goal:
                    return "goal";
                case PlayByPlayEventType.OwnGoal:
                    return "owngoal";
                case PlayByPlayEventType.Hit:
                    return "hit";
                case PlayByPlayEventType.Block:
                    return "block";
                case PlayByPlayEventType.PuckBattle:
                    return "puckbattle";
                case PlayByPlayEventType.Faceoff:
                    return "faceoff";
                case PlayByPlayEventType.FaceoffOutcome:
                    return "faceoffoutcome";
                case PlayByPlayEventType.DZExit:
                    return "dzexit";
                case PlayByPlayEventType.OZEntry:
                    return "ozentry";
                case PlayByPlayEventType.GameEnd:
                    return "gameend";
                default:
                    return "touch";
            }
        }

        /// <summary>
        /// Gets the event zone string
        /// </summary>
        private static string GetEventZoneString(EventZone zone) {
            switch (zone) {
                case EventZone.Neutral:
                    return "nz";
                case EventZone.Defensive:
                    return "dz";
                case EventZone.Offensive:
                    return "oz";
                default:
                    return "nz";
            }
        }
        #endregion


        /// <summary>
        /// Queues a stat update to be sent in the next batch.
        /// </summary>
        /// <param name="dataName">String, name of the data.</param>
        /// <param name="dataStr">String, value of the data.</param>
        private static void QueueStatUpdate(string dataName, string dataStr) {
            _pendingStatUpdates[dataName] = dataStr;
        }

        /// <summary>
        /// Sends all queued stat updates to all clients in batched format.
        /// </summary>
        /// <summary>
        /// Validates a string before sending to network to prevent segfaults.
        /// Returns true if safe to send, false otherwise.
        /// </summary>
        private static bool ValidateStringForNetwork(string data, string dataName, out string error) {
            error = null;
            
            if (data == null) {
                error = "Data is null";
                return false;
            }
            
            if (dataName == null) {
                error = "Data name is null";
                return false;
            }
            
            // Check dataName size first
            int dataNameByteSize = Encoding.UTF8.GetByteCount(dataName);
            if (dataNameByteSize > 1024) {
                error = $"Data name size ({dataNameByteSize} bytes) exceeds limit";
                return false;
            }
            
            // Check UTF-8 byte size - limit to 48KB to prevent MemCpy issues
            // Account for dataName size + sizeof(ulong) overhead (8 bytes) that NetworkCommunication.SendDataToAll adds
            const int MAX_SAFE_BYTES = 49152;
            int dataByteSize = Encoding.UTF8.GetByteCount(data);
            int totalByteSize = dataNameByteSize + sizeof(ulong) + dataByteSize;
            
            if (totalByteSize > MAX_SAFE_BYTES) {
                error = $"Total size ({totalByteSize} bytes = {dataNameByteSize} name + 8 overhead + {dataByteSize} data) exceeds safe limit ({MAX_SAFE_BYTES} bytes)";
                return false;
            }
            
            // Also check data size alone as a secondary safety check
            if (dataByteSize > 48000) {
                error = $"Data size ({dataByteSize} bytes) exceeds safe limit (48000 bytes)";
                return false;
            }
            
            // Check for extremely long strings (character count sanity check)
            if (data.Length > 100000) {
                error = $"Data length ({data.Length} characters) exceeds sanity limit";
                return false;
            }
            
            return true;
        }
        
        /// <summary>
        /// Safely sends data to all clients with validation and error handling.
        /// Returns true if successful, false if failed.
        /// </summary>
        private static bool SafeSendDataToAll(string dataName, string dataValue, NetworkDelivery networkDelivery = NetworkDelivery.ReliableFragmentedSequenced) {
            if (!ValidateStringForNetwork(dataValue, dataName, out string validationError)) {
                Logging.LogError($"Validation failed for {dataName}: {validationError}", ModServerConfig);
                return false;
            }
            // Avoid calling into network layer when manager is null (e.g. shutdown) to prevent MemCpy segfault
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.CustomMessagingManager == null) {
                Logging.LogError("SafeSendDataToAll: NetworkManager not ready, skipping send", ModServerConfig);
                return false;
            }
            try {
                if (dataName == RESET_ALL || dataName == STAR) {
                    NetworkCommunication.SendDataToAll(dataName, dataValue, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig, networkDelivery);
                } else {
                    foreach (var peer in LegacyPeers)
                        NetworkCommunication.SendData(dataName, dataValue, peer, Constants.FROM_SERVER_TO_CLIENT, ModServerConfig, networkDelivery);
                }
                return true;
            }
            catch (Exception ex) {
                Logging.LogError($"Error sending data {dataName}: {ex}", ModServerConfig);
                return false;
            }
        }
        
        private static void SendBatchedStatUpdates() {
            // Check circuit breaker - if batching is disabled, skip silently
            DateTime now = DateTime.UtcNow;
            if (_batchingDisabled) {
                // Check if we should re-enable batching
                if ((now - _lastBatchingFailureTime).TotalSeconds >= BATCHING_DISABLE_DURATION_SECONDS) {
                    _batchingDisabled = false;
                    _batchingFailureCount = 0;
                    Logging.Log("Batching re-enabled after cooldown period", ModServerConfig);
                }
                else {
                    // Silently skip batching - game continues without stat updates
                    return;
                }
            }
            
            if (_pendingStatUpdates.Count == 0) {
                _lastStatBatchSendTime = now;
                return;
            }
            // Don't touch network when manager isn't ready (avoids MemCpy segfault in SendDataToAll)
            if (NetworkManager.Singleton == null || NetworkManager.Singleton.CustomMessagingManager == null)
                return;
            
            // Wrap entire method in try-catch to prevent server crashes
            try {
            // Create a snapshot of pending updates to avoid thread safety issues during iteration
            // LockDictionary's enumerator doesn't maintain lock during iteration, so we need a snapshot
            Dictionary<string, string> updatesSnapshot = new Dictionary<string, string>();
            foreach (var kvp in _pendingStatUpdates) {
                updatesSnapshot[kvp.Key] = kvp.Value;
            }
            
            // Check if reset happened while taking snapshot (reset clears _pendingStatUpdates)
            // If so, discard the stale snapshot to prevent sending old data after RESET_ALL
            if (_pendingStatUpdates.Count == 0 && updatesSnapshot.Count > 0) {
                // Reset cleared pending updates - don't send stale batches
                return;
            }
            
            // Group updates by stat type for batching
            Dictionary<string, List<(string Key, string Value)>> batchedUpdates = new Dictionary<string, List<(string, string)>>();

            // Process updates from snapshot - safe to iterate
            foreach (var kvp in updatesSnapshot) {
                string dataName = kvp.Key;
                string dataValue = kvp.Value;
                
                // Skip null or empty values to prevent crashes
                if (string.IsNullOrEmpty(dataName) || dataValue == null)
                    continue;

                // Determine batch type based on data name prefix - use more efficient string operations
                string batchKey = null;
                string extractedId = null;
                
                if (dataName.StartsWith(Codebase.Constants.SOG)) {
                    batchKey = BATCH_SOG;
                    extractedId = dataName.Substring(Codebase.Constants.SOG.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.SAVEPERC)) {
                    batchKey = BATCH_SAVEPERC;
                    extractedId = dataName.Substring(Codebase.Constants.SAVEPERC.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.BLOCK)) {
                    batchKey = BATCH_BLOCK;
                    extractedId = dataName.Substring(Codebase.Constants.BLOCK.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.HIT)) {
                    batchKey = BATCH_HIT;
                    extractedId = dataName.Substring(Codebase.Constants.HIT.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TAKEAWAY)) {
                    batchKey = BATCH_TAKEAWAY;
                    extractedId = dataName.Substring(Codebase.Constants.TAKEAWAY.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TURNOVER)) {
                    batchKey = BATCH_TURNOVER;
                    extractedId = dataName.Substring(Codebase.Constants.TURNOVER.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.PASS)) {
                    batchKey = BATCH_PASS;
                    extractedId = dataName.Substring(Codebase.Constants.PASS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.PUCK_TOUCH)) {
                    batchKey = BATCH_PUCK_TOUCH;
                    extractedId = dataName.Substring(Codebase.Constants.PUCK_TOUCH.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.EXIT)) {
                    batchKey = BATCH_EXIT;
                    extractedId = dataName.Substring(Codebase.Constants.EXIT.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.ENTRY)) {
                    batchKey = BATCH_ENTRY;
                    extractedId = dataName.Substring(Codebase.Constants.ENTRY.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.POSSESSION_TIME)) {
                    batchKey = BATCH_POSSESSION_TIME;
                    extractedId = dataName.Substring(Codebase.Constants.POSSESSION_TIME.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.PUCK_BATTLE_WINS)) {
                    batchKey = BATCH_PUCK_BATTLE_WINS;
                    extractedId = dataName.Substring(Codebase.Constants.PUCK_BATTLE_WINS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.PUCK_BATTLE_LOSSES)) {
                    batchKey = BATCH_PUCK_BATTLE_LOSSES;
                    extractedId = dataName.Substring(Codebase.Constants.PUCK_BATTLE_LOSSES.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.SHOT_ATTEMPTS)) {
                    batchKey = BATCH_SHOT_ATTEMPTS;
                    extractedId = dataName.Substring(Codebase.Constants.SHOT_ATTEMPTS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_SHOTS)) {
                    batchKey = BATCH_TEAM_SHOTS;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_SHOTS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_SHOT_ATTEMPTS)) {
                    batchKey = BATCH_TEAM_SHOT_ATTEMPTS;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_SHOT_ATTEMPTS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.HOME_PLATE_SOGS)) {
                    batchKey = BATCH_HOME_PLATE_SOGS;
                    extractedId = dataName.Substring(Codebase.Constants.HOME_PLATE_SOGS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_HOME_PLATE_SOGS)) {
                    batchKey = BATCH_TEAM_HOME_PLATE_SOGS;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_HOME_PLATE_SOGS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_PASSES)) {
                    batchKey = BATCH_TEAM_PASSES;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_PASSES.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_FACEOFF_WINS)) {
                    batchKey = BATCH_TEAM_FACEOFF_WINS;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_FACEOFF_WINS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_FACEOFF_TOTAL)) {
                    batchKey = BATCH_TEAM_FACEOFF_TOTAL;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_FACEOFF_TOTAL.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_TAKEAWAYS)) {
                    batchKey = BATCH_TEAM_TAKEAWAYS;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_TAKEAWAYS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_TURNOVERS)) {
                    batchKey = BATCH_TEAM_TURNOVERS;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_TURNOVERS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_EXITS)) {
                    batchKey = BATCH_TEAM_EXITS;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_EXITS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_ENTRIES)) {
                    batchKey = BATCH_TEAM_ENTRIES;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_ENTRIES.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_POSSESSION_TIME)) {
                    batchKey = BATCH_TEAM_POSSESSION_TIME;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_POSSESSION_TIME.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_PUCK_BATTLE_WINS)) {
                    batchKey = BATCH_TEAM_PUCK_BATTLE_WINS;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_PUCK_BATTLE_WINS.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.TEAM_PUCK_BATTLE_LOSSES)) {
                    batchKey = BATCH_TEAM_PUCK_BATTLE_LOSSES;
                    extractedId = dataName.Substring(Codebase.Constants.TEAM_PUCK_BATTLE_LOSSES.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.STICK_SAVES)) {
                    batchKey = BATCH_STICK_SAVES;
                    extractedId = dataName.Substring(Codebase.Constants.STICK_SAVES.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.BODY_SAVES)) {
                    batchKey = BATCH_BODY_SAVES;
                    extractedId = dataName.Substring(Codebase.Constants.BODY_SAVES.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.HOME_PLATE_SAVES)) {
                    batchKey = BATCH_HOME_PLATE_SAVES;
                    extractedId = dataName.Substring(Codebase.Constants.HOME_PLATE_SAVES.Length);
                }
                else if (dataName.StartsWith(Codebase.Constants.HOME_PLATE_SHOTS_FACED)) {
                    batchKey = BATCH_HOME_PLATE_SHOTS_FACED;
                    extractedId = dataName.Substring(Codebase.Constants.HOME_PLATE_SHOTS_FACED.Length);
                }
                else {
                    // For any other stat types, send immediately (like STAR, RESET_ALL, etc.)
                    SafeSendDataToAll(dataName, dataValue);
                    continue;
                }

                // Add to batch - validate data to prevent crashes
                if (batchKey != null && !string.IsNullOrEmpty(extractedId) && dataValue != null) {
                    if (!batchedUpdates.TryGetValue(batchKey, out var batchList)) {
                        batchList = new List<(string, string)>();
                        batchedUpdates[batchKey] = batchList;
                    }
                    batchList.Add((extractedId, dataValue));
                }
            }

            // Send all batched updates using StringBuilder for better performance
            foreach (var batch in batchedUpdates) {
                string batchDataName = batch.Key;
                var updates = batch.Value;
                
                if (updates.Count > 0) {
                    // Conservative limit: 48KB UTF-8 bytes to leave room for dataName and other overhead
                    // NetworkCommunication.SendDataToAll adds dataName + sizeof(ulong) (8 bytes) to the data size
                    // So we need to account for that in our batch size limit
                    int batchDataNameByteSize = Encoding.UTF8.GetByteCount(batchDataName);
                    const int OVERHEAD_BYTES = sizeof(ulong); // 8 bytes
                    const int MAX_SAFE_TOTAL_BYTES = 49152; // 48KB total limit
                    int MAX_BATCH_BYTES = MAX_SAFE_TOTAL_BYTES - batchDataNameByteSize - OVERHEAD_BYTES; // Reserve space for dataName and overhead
                    
                    // Safety check: ensure we don't go negative (shouldn't happen, but defensive)
                    if (MAX_BATCH_BYTES < 1024) {
                        Logging.LogError($"Batch data name too large ({batchDataNameByteSize} bytes) for {batchDataName}, using minimum batch size", ModServerConfig);
                        MAX_BATCH_BYTES = 1024; // Use minimum safe size
                    }
                    
                    // Build batches, splitting if they exceed the byte limit
                    List<string> batchChunks = new List<string>();
                    StringBuilder currentBatchBuilder = new StringBuilder();
                    int currentBatchByteSize = 0;
                    
                    foreach (var update in updates) {
                        // Validate data to prevent null reference or memory issues
                        string key = update.Key ?? "";
                        string value = update.Value ?? "";
                        
                        // Skip entries with invalid data
                        if (string.IsNullOrEmpty(key))
                            continue;
                        
                        // Calculate the size of this entry in UTF-8 bytes
                        string entry = key + ";" + value + ";";
                        int entryByteSize = Encoding.UTF8.GetByteCount(entry);
                        
                        // If adding this entry would exceed the limit, finalize current batch and start a new one
                        if (currentBatchByteSize > 0 && currentBatchByteSize + entryByteSize > MAX_BATCH_BYTES) {
                            // Remove trailing semicolon and add to chunks
                            if (currentBatchBuilder.Length > 0) {
                                currentBatchBuilder.Length--;
                                string batchData = currentBatchBuilder.ToString();
                                if (!string.IsNullOrEmpty(batchData)) {
                                    batchChunks.Add(batchData);
                                }
                            }
                            // Start new batch
                            currentBatchBuilder.Clear();
                            currentBatchByteSize = 0;
                        }
                        
                        // Add entry to current batch
                        currentBatchBuilder.Append(entry);
                        currentBatchByteSize += entryByteSize;
                    }
                    
                    // Add final batch if it has content
                    if (currentBatchBuilder.Length > 0) {
                        currentBatchBuilder.Length--; // Remove trailing semicolon
                        string batchData = currentBatchBuilder.ToString();
                        if (!string.IsNullOrEmpty(batchData)) {
                            batchChunks.Add(batchData);
                        }
                    }
                    
                    // Send all chunks
                    foreach (string batchData in batchChunks) {
                        if (!string.IsNullOrEmpty(batchData)) {
                            // Double-check total byte size before sending as a final safety measure
                            // Account for dataName + sizeof(ulong) overhead that NetworkCommunication adds
                            int batchDataByteSize = Encoding.UTF8.GetByteCount(batchData);
                            int totalSize = batchDataNameByteSize + OVERHEAD_BYTES + batchDataByteSize;
                            
                            if (totalSize > MAX_SAFE_TOTAL_BYTES) {
                                Logging.LogError($"Batch data still too large ({totalSize} total bytes = {batchDataNameByteSize} name + {OVERHEAD_BYTES} overhead + {batchDataByteSize} data) for {batchDataName} after splitting, skipping", ModServerConfig);
                                continue;
                            }
                            
                            if (batchDataByteSize > MAX_BATCH_BYTES) {
                                Logging.LogError($"Batch data still too large ({batchDataByteSize} bytes) for {batchDataName} after splitting, skipping", ModServerConfig);
                                continue;
                            }
                            
                            // Use safe send method
                            if (!SafeSendDataToAll(batchDataName, batchData)) {
                                // Track failure for circuit breaker
                                _batchingFailureCount++;
                                _lastBatchingFailureTime = now;
                                if (_batchingFailureCount >= MAX_BATCHING_FAILURES) {
                                    _batchingDisabled = true;
                                    Logging.LogError($"Batching disabled after {_batchingFailureCount} failures. Will re-enable after {BATCHING_DISABLE_DURATION_SECONDS} seconds.", ModServerConfig);
                                    // Clear pending updates to prevent accumulation
                                    _pendingStatUpdates.Clear();
                                    return;
                                }
                            }
                            else {
                                // Reset failure count on successful send
                                _batchingFailureCount = 0;
                            }
                        }
                    }
                    
                    if (batchChunks.Count > 1) {
                        Logging.Log($"Split {batchDataName} batch into {batchChunks.Count} chunks due to size limit", ModServerConfig);
                    }
                }
            }

            // Clear pending updates
            _pendingStatUpdates.Clear();
            _lastStatBatchSendTime = now;
            }
            catch (Exception ex) {
                // Catch any unexpected exceptions to prevent server crash
                // Log the error but allow the game to continue
                _batchingFailureCount++;
                _lastBatchingFailureTime = now;
                
                Logging.LogError($"Critical error in SendBatchedStatUpdates: {ex}. Batching will be disabled if this happens {MAX_BATCHING_FAILURES} times.", ModServerConfig);
                
                if (_batchingFailureCount >= MAX_BATCHING_FAILURES) {
                    _batchingDisabled = true;
                    Logging.LogError($"Batching permanently disabled after {_batchingFailureCount} critical failures. Will re-enable after {BATCHING_DISABLE_DURATION_SECONDS} seconds.", ModServerConfig);
                    // Clear pending updates to prevent accumulation
                    _pendingStatUpdates.Clear();
                }
                
                // Don't rethrow - allow game to continue without stat updates
            }
        }

        private static string FormatReportedClientModVersion(string reportedVersion) {
            if (string.IsNullOrEmpty(reportedVersion) || reportedVersion == "1")
                return "unknown";
            return reportedVersion;
        }

        /// <summary>
        /// True when the client mod is the same version or newer than the server (e.g. client 1.3 on server 1.1).
        /// </summary>
        private static bool IsClientModVersionCompatible(string clientVersion, string serverVersion) {
            if (string.IsNullOrEmpty(clientVersion) || clientVersion == "1")
                return false;
            if (clientVersion == serverVersion)
                return true;
            if (Version.TryParse(clientVersion, out Version client) && Version.TryParse(serverVersion, out Version server))
                return client >= server;
            return false;
        }

        /// <summary>
        /// True only when the client mod is older than the server requires — not when the client is ahead.
        /// </summary>
        private static bool IsClientModVersionOutdated(string clientVersion, string serverRequiredVersion) {
            if (string.IsNullOrEmpty(clientVersion) || clientVersion == "1")
                return true;
            if (clientVersion == serverRequiredVersion)
                return false;
            if (Version.TryParse(clientVersion, out Version client) && Version.TryParse(serverRequiredVersion, out Version required))
                return client < required;
            return clientVersion != serverRequiredVersion;
        }

        private static string GetGoalieSavePerc(int saves, int shots) {
            if (shots == 0)
                return "--";

            double pct = ((double)saves / (double)shots) * 100.0;
            return pct.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        private static string GetStarTagForChat(string playerSteamId) {
            if (_stars[1] == playerSteamId)
                return $"{MEDAL_GOLD} ";
            if (_stars[2] == playerSteamId)
                return $"{MEDAL_SILVER} ";
            if (_stars[3] == playerSteamId)
                return $"{MEDAL_BRONZE} ";
            return "";
        }

        private static string GetStarTagForScoreboard(string playerSteamId) {
            if (_stars[1] == playerSteamId)
                return $"<color=#FFD700FF><b>{STAR_GLYPH}</b></color> ";
            if (_stars[2] == playerSteamId)
                return $"<color=#C0C0C0FF><b>{STAR_GLYPH}</b></color> ";
            if (_stars[3] == playerSteamId)
                return $"<color=#CD7F32FF><b>{STAR_GLYPH}</b></color> ";
            return "";
        }

        private static void ApplyScoreboardStarTag(Label label, string playerSteamId) {
            if (label == null || string.IsNullOrEmpty(playerSteamId) || !_stars.Values.Contains(playerSteamId))
                return;
            label.enableRichText = true;
            string baseText = StripStarTags(label.text);
            label.text = GetStarTagForScoreboard(playerSteamId) + baseText;
        }

        /// <summary>
        /// Strips HTML/rich text tags (anything between &lt; and &gt; brackets) from a string
        /// </summary>
        private static string StripHtmlTags(string text) {
            if (string.IsNullOrEmpty(text))
                return text;

            // Remove all content between < and > brackets (including the brackets themselves)
            while (text.Contains("<") && text.Contains(">")) {
                int startIndex = text.IndexOf("<");
                int endIndex = text.IndexOf(">", startIndex);
                
                if (startIndex >= 0 && endIndex > startIndex) {
                    text = text.Remove(startIndex, endIndex - startIndex + 1);
                } else {
                    break; // Invalid tag structure, stop processing
                }
            }

            return text;
        }

        private static string StripStarTags(string text) {
            if (string.IsNullOrEmpty(text))
                return text;

            text = text.Replace($"{MEDAL_GOLD} ", "");
            text = text.Replace($"{MEDAL_SILVER} ", "");
            text = text.Replace($"{MEDAL_BRONZE} ", "");

            text = text.Replace($"<color=#FFD700FF><b>{STAR_GLYPH}</b></color> ", "");
            text = text.Replace($"<color=#C0C0C0FF><b>{STAR_GLYPH}</b></color> ", "");
            text = text.Replace($"<color=#CD7F32FF><b>{STAR_GLYPH}</b></color> ", "");
            text = text.Replace("? ", "");
            text = text.Replace("<color=#FFD700FF><b>?</b></color> ", "");
            text = text.Replace("<color=#C0C0C0FF><b>?</b></color> ", "");
            text = text.Replace("<color=#CD7F32FF><b>?</b></color> ", "");

            return text;
        }

        private static void Client_ResetSOG() {
            _sog.Clear();
        }

        private static void Client_ResetSavePerc() {
            foreach (string key in new List<string>(_savePerc.Keys))
                _savePerc[key] = (0, 0);
        }

        private static void Client_ResetPasses() {
            foreach (string key in new List<string>(_passes.Keys))
                _passes[key] = 0;
        }

        private static void Client_ResetBlocks() {
            foreach (string key in new List<string>(_blocks.Keys))
                _blocks[key] = 0;
        }

        private static void Client_ResetHits() {
            foreach (string key in new List<string>(_hits.Keys))
                _hits[key] = 0;
        }

        private static void Client_ResetTakeaways() {
            foreach (string key in new List<string>(_takeaways.Keys))
                _takeaways[key] = 0;
        }

        private static void Client_ResetTurnovers() {
            foreach (string key in new List<string>(_turnovers.Keys))
                _turnovers[key] = 0;
        }

        private static void Client_ResetExits() {
            foreach (string key in new List<string>(_exits.Keys))
                _exits[key] = 0;
        }

        private static void Client_ResetEntries() {
            foreach (string key in new List<string>(_entries.Keys))
                _entries[key] = 0;
        }

        private static void Client_ResetShotAttempts() {
            foreach (string key in new List<string>(_shotAttempts.Keys))
                _shotAttempts[key] = 0;
        }


        private static void Client_ResetHomePlateSogs() {
            foreach (string key in new List<string>(_homePlateSogs.Keys))
                _homePlateSogs[key] = 0;
        }

        private static void Client_ResetPuckTouches() {
            foreach (string key in new List<string>(_puckTouches.Keys))
                _puckTouches[key] = 0;
        }

        private static void Client_ResetPossessionTime() {
            foreach (string key in new List<string>(_possessionTimeSeconds.Keys))
                _possessionTimeSeconds[key] = 0.0;
            ResetScoring();
        }

        private static void Client_ResetPuckBattles() {
            foreach (string key in new List<string>(_puckBattleWins.Keys))
                _puckBattleWins[key] = 0;
            foreach (string key in new List<string>(_puckBattleLosses.Keys))
                _puckBattleLosses[key] = 0;
        }

        private static void Client_ResetStickSaves() {
            foreach (string key in new List<string>(_stickSaves.Keys))
                _stickSaves[key] = 0;
        }

        private static void Client_ResetBodySaves() {
            foreach (string key in new List<string>(_bodySaves.Keys))
                _bodySaves[key] = 0;
        }

        private static void Client_ResetHomePlateSaves() {
            foreach (string key in new List<string>(_homePlateSaves.Keys))
                _homePlateSaves[key] = 0;
        }

        private static void Client_ResetHomePlateShots() {
            foreach (string key in new List<string>(_homePlateShots.Keys))
                _homePlateShots[key] = 0;
        }

        private static void Client_ResetTeamStats() {
            ResetBoardGame();
            _teamShots.Clear();
            _teamShotAttempts.Clear();
            _teamHomePlateSogs.Clear();
            _teamPasses.Clear();
            _teamPossessionTime.Clear();
            _teamPuckBattleWins.Clear();
            _teamPuckBattleLosses.Clear();
            _teamFaceoffWins.Clear();
            _teamFaceoffTotal.Clear();
            _teamTakeaways.Clear();
            _teamTurnovers.Clear();
            _teamExits.Clear();
            _teamEntries.Clear();
            // Wipe client team stats file when stats reset (same logic as tooltip UI reset on RESET_ALL)
            _lastOverlay.Clear();
            _clientExportPending = false;
            if (_clientConfig.LogClientSideStats)
                WriteClientTeamStatsToFile();
        }

        private static void Client_RefreshTooltipsAndLabelsAfterReset() {
            try {
                if (StatsLive.Scoreboard && StatsLive.Scoreboard.IsVisible) {
                    ScoreboardModifications(true);
                    visibleCard?.Refresh();
                }
            } catch (Exception ex) {
                Logging.LogError($"Error in Client_RefreshTooltipsAndLabelsAfterReset: {ex}", _clientConfig);
            }
        }
        #endregion

        #region Classes
        internal abstract class Check {
            internal bool HasToCheck { get; set; } = false;
            internal int FramesChecked { get; set; } = 0;
        }
        internal class SaveCheck : Check {
            internal int Period;
            internal Puck Puck;
            internal Player Goalie;
            internal double ImpactTime;
            internal int ImpactOrder;
            internal float GameTime;
            internal Vector3 Position;
            internal Vector3 Velocity;
            internal string ShooterSteamId { get; set; } = "";
            internal PlayerTeam ShooterTeam { get; set; } = PlayerTeam.Blue;
            internal bool HitStick { get; set; } = false;
        }

        
        #endregion

        #region Play-by-Play Classes
        /// <summary>
        /// Represents a goal with all associated information
        /// </summary>
        internal class GoalInfo {
            public float GameTime { get; set; }
            public int Period { get; set; }
            public string Team { get; set; } = "";
            public string Scorer { get; set; } = "";
            public string PrimaryAssist { get; set; } = null;
            public string SecondaryAssist { get; set; } = null;
            public bool GWG { get; set; } = false;
            /// <summary>Defending goalie in net when scored; empty if empty net.</summary>
            public string DefendingGoalieSteamId { get; set; } = "";
            public bool IsEmptyNet { get; set; } = false;
        }

        /// <summary>
        /// Represents a play-by-play event for CSV export
        /// </summary>
        internal class PlayByPlayEvent {
            internal int Draw = drawNumber;
            internal int Order = captureOrder++;
            internal int ReleaseOrder;
            internal float ReleaseTime;
            internal Vector3 SheetOffset, ReleasePosition;
            internal bool NativeControl, Released;
            internal int? EndZone;
            internal string LossReason;
            internal PlayByPlayEvent MissedFeed, FeedSource, Disruption;
            internal bool Retracted;
            internal int CsvId;
            internal PlayByPlayEvent CopyRelease() {
                var copy = (PlayByPlayEvent)MemberwiseClone();
                copy.EventType = PlayByPlayEventType.PassAttempt;
                copy.Outcome = "failed";
                copy.Flags = "";
                return copy;
            }
            internal bool IsPassRelease => Released && (EventType == PlayByPlayEventType.Pass ||
                EventType == PlayByPlayEventType.PassAttempt);
            internal float ExportTime => IsPassRelease ? ReleaseTime : GameTime;
            internal Vector3 ExportPosition => IsPassRelease ? ReleasePosition : Position;
            // The play phase can arrive just before puck spawn. At an equal
            // time the draw marker must still precede its opening shifts.
            internal int ExportIndex => EventType == PlayByPlayEventType.Faceoff ? int.MinValue :
                IsPassRelease ? ReleaseOrder : Order;
            public int EventId { get; set; }
            public PlayByPlayEventType EventType { get; set; }
            public float GameTime { get; set; }
            public int Period { get; set; }
            public string PlayerSteamId { get; set; } = "";
            public string PlayerName { get; set; } = "";
            public int PlayerTeam { get; set; }
            public string PlayerPosition { get; set; } = "";
            public int PlayerJersey { get; set; }
            public float PlayerSpeed { get; set; }
            public EventZone Zone { get; set; }
            public Vector3 Position { get; set; }
            public Vector3 Velocity { get; set; }
            public float ForceMagnitude { get; set; }
            public string Outcome { get; set; } = "successful";
            public string Flags { get; set; } = ""; // "Carry" or "Pass" for exits/entries
            public string Team { get; set; } = ""; // Team of the player performing the event (regardless of possession)
            public string TeamInPossession { get; set; } = ""; // Team that has possession of the puck
            public string CurrentPlayInPossession { get; set; } = "";
            public string ScoreState { get; set; } = "";
            public string TeamForwardsSteamID { get; set; } = "";
            public string TeamDefencemenSteamID { get; set; } = "";
            public string TeamGoalieSteamID { get; set; } = "";
            public string OpposingTeamForwardsSteamID { get; set; } = "";
            public string OpposingTeamDefencemenSteamID { get; set; } = "";
            public string OpposingTeamGoalieSteamID { get; set; } = "";
            public DateTime Timestamp { get; set; }
        }

        /// <summary>
        /// Play-by-play event types
        /// </summary>
        internal enum PlayByPlayEventType {
            Touch,
            Takeaway,
            Turnover,
            Pass,
            Reception,
            Shot,
            Save,
            Goal,
            OwnGoal,
            Hit,
            Block,
            PuckBattle,
            Faceoff,
            FaceoffOutcome,
            DZExit,
            OZEntry,
            GameEnd,
            RinkImpact,
            PassAttempt,
            PassBreakup,
            PokeCheck,
            StickCheck,
            Control,
            TeamTravel,
            Shift
        }

        /// <summary>
        /// Event zones on the rink
        /// </summary>
        internal enum EventZone {
            Defensive,   // DZ - zone with your net
            Neutral,     // NZ - center ice middle area
            Offensive    // OZ - zone with opponent's net
        }
        #endregion

#if PUCK_API_DUMP
        // =====================================================================
        // PUCK API DUMP  — runtime reflection of all loaded game assemblies.
        // Writes puck_api_dump.txt next to the server executable.
        // Disable by commenting out #define PUCK_API_DUMP at the top of the file.
        // =====================================================================
        private static void DumpGameAPI() {
            try {
                var sb = new StringBuilder();
                sb.AppendLine("=================================================================");
                sb.AppendLine($"  PUCK API DUMP  —  generated {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC");
                sb.AppendLine("=================================================================");
                sb.AppendLine();

                // Collect every type from every loaded assembly
                var allTypes = new List<Type>();
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies()) {
                    try {
                        foreach (Type t in asm.GetTypes())
                            allTypes.Add(t);
                    } catch (ReflectionTypeLoadException rtle) {
                        foreach (Type t in rtle.Types)
                            if (t != null) allTypes.Add(t);
                    } catch { }
                }

                // ---- 1. KEY GAME TYPES (classes we interact with directly) ----
                string[] keyNames = {
                    "GameManager","ServerManager","PlayerManager","PuckManager","UIManager",
                    "ChatManager","UIScoreboard","UIGameboard","UIGameState","UIChat",
                    "UIChatController","EventManager","ModManager","NetworkManager",
                    "Player","PlayerTeam","GameState","GamePhase","PlayByPlayEventType",
                    "ServerConfig","ClientConfig","IPuckPlugin","IGameMode",
                    "MonoBehaviourSingleton","NetworkBehaviourSingleton",
                    "SystemFunc","ServerFunc","Logging","NetworkCommunication",
                };

                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                sb.AppendLine("  SECTION 1 — KEY GAME TYPES");
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                foreach (string name in keyNames) {
                    var matches = allTypes.Where(t => t.Name == name || t.Name.StartsWith(name + "`")).ToList();
                    foreach (Type t in matches) {
                        sb.AppendLine();
                        sb.AppendLine($"  [{t.FullName}]  in {t.Assembly.GetName().Name}");
                        sb.AppendLine($"    Base: {t.BaseType?.FullName ?? "none"}");
                        string ifaces = string.Join(", ", t.GetInterfaces().Select(i => i.Name));
                        if (!string.IsNullOrEmpty(ifaces))
                            sb.AppendLine($"    Interfaces: {ifaces}");

                        // Fields
                        var fields = t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                                      .OrderBy(f => f.Name).ToList();
                        if (fields.Count > 0) {
                            sb.AppendLine("    FIELDS:");
                            foreach (var f in fields)
                                sb.AppendLine($"      {(f.IsPublic ? "pub" : f.IsPrivate ? "prv" : "prt")} {(f.IsStatic ? "static " : "")}{f.FieldType.Name} {f.Name}");
                        }

                        // Properties
                        var props = t.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                                     .OrderBy(p => p.Name).ToList();
                        if (props.Count > 0) {
                            sb.AppendLine("    PROPERTIES:");
                            foreach (var p in props)
                                sb.AppendLine($"      {p.PropertyType.Name} {p.Name}  get={p.CanRead} set={p.CanWrite}");
                        }

                        // Methods
                        var methods = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
                                       .Where(m => !m.IsSpecialName)
                                       .OrderBy(m => m.Name).ToList();
                        if (methods.Count > 0) {
                            sb.AppendLine("    METHODS:");
                            foreach (var m in methods) {
                                string parms = string.Join(", ", m.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"));
                                sb.AppendLine($"      {(m.IsPublic ? "pub" : m.IsPrivate ? "prv" : "prt")} {(m.IsStatic ? "static " : "")}{m.ReturnType.Name} {m.Name}({parms})");
                            }
                        }
                    }
                }

                // ---- 2. ALL HARMONY-PATCHABLE TYPES (have methods we might target) ----
                sb.AppendLine();
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                sb.AppendLine("  SECTION 2 — ALL PUBLIC TYPES IN GAME ASSEMBLIES");
                sb.AppendLine("  (assemblies: Puck, Assembly-CSharp, Assembly-CSharp-firstpass)");
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                var gameAssemblies = new HashSet<string> { "Puck", "Assembly-CSharp", "Assembly-CSharp-firstpass" };
                var gameTypes = allTypes
                    .Where(t => gameAssemblies.Contains(t.Assembly.GetName().Name) && t.IsPublic)
                    .OrderBy(t => t.FullName)
                    .ToList();

                foreach (Type t in gameTypes) {
                    sb.AppendLine();
                    sb.AppendLine($"  [{t.FullName}]");
                    if (t.BaseType != null && t.BaseType != typeof(object))
                        sb.AppendLine($"    : {t.BaseType.FullName}");

                    var pubMethods = t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                                      .Where(m => !m.IsSpecialName).OrderBy(m => m.Name).ToList();
                    foreach (var m in pubMethods) {
                        string parms = string.Join(", ", m.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"));
                        sb.AppendLine($"    {(m.IsStatic ? "static " : "")}{m.ReturnType.Name} {m.Name}({parms})");
                    }

                    var pubFields = t.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                                     .OrderBy(f => f.Name).ToList();
                    foreach (var f in pubFields)
                        sb.AppendLine($"    field: {(f.IsStatic ? "static " : "")}{f.FieldType.Name} {f.Name}");
                }

                // ---- 3. ENUMS ----
                sb.AppendLine();
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                sb.AppendLine("  SECTION 3 — ENUMS IN GAME ASSEMBLIES");
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                var enumTypes = allTypes
                    .Where(t => gameAssemblies.Contains(t.Assembly.GetName().Name) && t.IsEnum)
                    .OrderBy(t => t.FullName).ToList();
                foreach (Type t in enumTypes) {
                    sb.AppendLine($"  enum {t.FullName}: {string.Join(", ", Enum.GetNames(t))}");
                }

                // ---- 4. EVENT NAMES (EventManager listeners) ----
                sb.AppendLine();
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                sb.AppendLine("  SECTION 4 — EVENTMANAGER EVENT NAMES (via reflection)");
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                try {
                    Type emType = allTypes.FirstOrDefault(t => t.Name == "EventManager");
                    if (emType != null) {
                        // Try to find a dictionary of registered events
                        var dictField = emType.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                            .FirstOrDefault(f => f.FieldType.IsGenericType &&
                                f.FieldType.GetGenericTypeDefinition() == typeof(Dictionary<,>));
                        if (dictField != null) {
                            var dict = dictField.GetValue(null);
                            if (dict != null) {
                                var keys = (dict as System.Collections.IDictionary)?.Keys;
                                if (keys != null)
                                    foreach (var k in keys)
                                        sb.AppendLine($"  event: {k}");
                            }
                        } else {
                            sb.AppendLine("  (EventManager fields not accessible via reflection)");
                        }
                    }
                } catch (Exception ex) {
                    sb.AppendLine($"  ERROR: {ex.Message}");
                }

                // ---- 5. MOD CONFIG FIELDS ----
                sb.AppendLine();
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                sb.AppendLine("  SECTION 5 — MOD CONFIG FIELDS");
                sb.AppendLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
                try {
                    Type modCfgType = allTypes.FirstOrDefault(t => t.Name == "ModConfig" || t.Name == "IModConfig");
                    if (modCfgType != null) {
                        foreach (var p in modCfgType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                            sb.AppendLine($"  {p.PropertyType.Name} {p.Name}");
                        foreach (var f in modCfgType.GetFields(BindingFlags.Public | BindingFlags.Instance))
                            sb.AppendLine($"  field: {f.FieldType.Name} {f.Name}");
                    } else {
                        sb.AppendLine("  (ModConfig type not found)");
                    }
                } catch (Exception ex) {
                    sb.AppendLine($"  ERROR: {ex.Message}");
                }

                // Write output
                string outPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "puck_api_dump.txt");
                File.WriteAllText(outPath, sb.ToString(), Encoding.UTF8);
                Logging.Log($"API dump written to: {outPath}", ModServerConfig);
            } catch (Exception ex) {
                Logging.LogError($"DumpGameAPI failed: {ex}", ModServerConfig);
            }
        }
#endif

    }
}
