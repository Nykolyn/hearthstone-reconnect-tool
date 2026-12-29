using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ReconnectorCore
{
    /// <summary>What Hearthstone's logs say about the current match. Immutable; times are local.</summary>
    public sealed class MatchState
    {
        /// <summary>Battlegrounds (solo or Duos) and not left yet.</summary>
        public readonly bool InMatch;
        public readonly bool Duos;
        /// <summary>Number of the current or last fight, 0 before the first.</summary>
        public readonly int Fight;
        /// <summary>MinValue when no live fight is known.</summary>
        public readonly DateTime FightStarted;
        /// <summary>The server has finished computing the fight.</summary>
        public readonly bool FightDone;
        /// <summary>Estimated start of the next fight, MinValue when unknown.</summary>
        public readonly DateTime NextFight;

        internal static readonly MatchState None = new MatchState(false, false, 0, DateTime.MinValue, false, DateTime.MinValue);

        internal MatchState(bool inMatch, bool duos, int fight, DateTime fightStarted, bool fightDone, DateTime nextFight)
        {
            InMatch = inMatch;
            Duos = duos;
            Fight = fight;
            FightStarted = fightStarted;
            FightDone = fightDone;
            NextFight = nextFight;
        }
    }

    /// <summary>
    /// Turns lines of Power.log and GameNetLogger.log into a <see cref="MatchState"/>. No I/O.
    /// The two files may be fed in any order relative to each other.
    /// </summary>
    public sealed class MatchParser
    {
        // shortcut: round lengths measured in December 2026, re-measure when they change.
        private static readonly int[] RoundSeconds = { 42, 57, 77, 90, 132, 115, 128, 169, 150, 150, 158, 155, 146, 134 };

        // "D 23:01:59.5286558 " - the message of every line starts here.
        private const int Body = 19;

        private DateTime _connected, _created, _left;   // _connected: the first connection only
        private bool _battlegrounds, _duos, _fightDone, _inGameEntity;
        private int _fight, _turn;
        private DateTime _turnAt, _fightStarted, _nextFight;

        public MatchState State { get; private set; } = MatchState.None;

        public void Feed(string line, DateTime now)
        {
            // The backlog can be 190 MB: everything else is rejected by these ordinal compares.
            var i = Body;
            DateTime at;
            if (Skip(line, ref i, "GameState.DebugPrintPower() - "))
            {
                while (i < line.Length && line[i] == ' ') i++;
                if (Skip(line, ref i, "tag="))
                {
                    // Reconnect snapshot. Player entities carry their own TURN, so only GameEntity's counts.
                    int turn;
                    if (!_inGameEntity || !Skip(line, ref i, "TURN value=") || !TryNumber(line, i, out turn))
                        return;
                    Turn(turn);
                }
                else
                {
                    _inGameEntity = Skip(line, ref i, "GameEntity EntityID=");
                    if (_inGameEntity)
                        return;

                    if (Skip(line, ref i, "CREATE_GAME"))
                    {
                        if (!TryTime(line, now, out at)) return;
                        // The GameType line comes later. Until then a reconnect keeps the old type.
                        if (_created < _left)
                        {
                            ClearMatch();
                            _battlegrounds = _duos = false;
                        }
                        _created = at;
                        _fight = 0;   // a reconnect snapshot brings the turn back
                        _fightDone = false;
                        _fightStarted = DateTime.MinValue;
                        _turnAt = DateTime.MinValue;
                    }
                    else if (Skip(line, ref i, "TAG_CHANGE Entity=GameEntity tag="))
                    {
                        if (Skip(line, ref i, "TURN value="))
                        {
                            int turn;
                            if (!TryNumber(line, i, out turn) || !TryTime(line, now, out at)) return;
                            _turn = turn;
                            _turnAt = at;
                            if (turn % 2 != 0 && _fight > 0) _fightDone = true;
                            if (turn == 1) Turn(turn);
                        }
                        else if (Skip(line, ref i, "BACON_IN_COMBAT_PHASE value=1"))
                        {
                            // A fight starts only when TURN turned even at the very same moment.
                            if (!TryTime(line, now, out at) || at != _turnAt || _turn < 2 || _turn % 2 != 0) return;
                            _fight = _turn / 2;
                            _fightStarted = at;
                            _fightDone = false;
                            _nextFight = at.AddSeconds(RoundSeconds[Math.Min(_fight, RoundSeconds.Length) - 1]);
                        }
                        else if (Skip(line, ref i, "STATE value=COMPLETE"))
                            _fightDone = true;
                        else
                            return;
                    }
                    else
                        return;
                }
            }
            else if (Skip(line, ref i, "GameState.DebugPrintGame() - GameType="))
            {
                _battlegrounds = Skip(line, ref i, "GT_BATTLEGROUNDS");
                _duos = _battlegrounds && Skip(line, ref i, "_DUO");
            }
            else if (Skip(line, ref i, "Network.DisconnectFromGameServer()"))
            {
                if (!TryTime(line, now, out at) || at <= _left) return;
                _left = at;
                if (_left > _created) ClearMatch();
            }
            else
            {
                if (_connected == DateTime.MinValue && Skip(line, ref i, "Network.GotoGameServe") && TryTime(line, now, out at))
                    _connected = at;
                return;
            }

            var inMatch = _battlegrounds && _created > _left;
            State = inMatch
                ? new MatchState(true, _duos, _fight, _fightStarted, _fightDone, _nextFight)
                : MatchState.None;
        }

        /// <summary>A turn read from a snapshot, or the first turn of a match.</summary>
        private void Turn(int turn)
        {
            if (turn == 1) _nextFight = DateTime.MinValue;
            _fight = turn / 2;
        }

        private void ClearMatch()
        {
            _fight = 0;
            _fightStarted = _nextFight = DateTime.MinValue;
            _fightDone = false;
        }

        /// <summary>
        /// The running game connected to a match but wrote no Power.log about it. That takes up to
        /// 13 s. Until a new game has made its log folder, the lines still come from an older game.
        /// </summary>
        internal bool Blind(DateTime gameStarted, DateTime now) =>
            _created == DateTime.MinValue && _connected > gameStarted && now - _connected > TimeSpan.FromSeconds(60);

        private static bool Skip(string line, ref int i, string word)
        {
            if (line.Length - i < word.Length || string.CompareOrdinal(line, i, word, 0, word.Length) != 0)
                return false;
            i += word.Length;
            return true;
        }

        private static bool TryNumber(string line, int i, out int value) =>
            int.TryParse(line.Substring(i), NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out value)
            && value < 1000;

        /// <summary>Lines carry only a time of day: a time far ahead of now was written yesterday.</summary>
        private static bool TryTime(string line, DateTime now, out DateTime at)
        {
            TimeSpan time;
            at = DateTime.MinValue;
            if (!TimeSpan.TryParseExact(line.Substring(2, Body - 3), @"hh\:mm\:ss\.fffffff",
                    CultureInfo.InvariantCulture, out time))
                return false;
            at = now.Date + time;
            if (at - now > TimeSpan.FromHours(1)) at = at.AddDays(-1);
            return true;
        }
    }

    /// <summary>Follows the newest log session and publishes the match state.</summary>
    public static class MatchTracker
    {
        private static readonly TimeSpan FolderInterval = TimeSpan.FromSeconds(3);

        private static volatile MatchState _current = MatchState.None;
        private static volatile bool _blind;
        private static volatile bool _caughtUp;
        private static DateTime _polledUtc;
        private static int _polling;

        // Touched only by the one running poll.
        private static DateTime _folderCheckedUtc;
        private static string _session;
        private static MatchParser _parser;
        private static LogTail _power, _net;

        /// <summary>Last published state. Never blocks.</summary>
        public static MatchState Current => _current;

        /// <summary>False until the logs were read, at first and after a pause: <see cref="Current"/> says nothing yet.</summary>
        public static bool CaughtUp => _caughtUp;

        /// <summary>The game plays a match but writes no Power.log, whatever its settings say.</summary>
        public static bool Blind => _blind;

        /// <summary>Reads what the logs gained, in the background. Returns at once.</summary>
        public static void BeginPoll()
        {
            if (Interlocked.CompareExchange(ref _polling, 1, 0) != 0)
                return;

            if (DateTime.UtcNow - _polledUtc >= FolderInterval)
                _caughtUp = false;

            Task.Run(() =>
            {
                try { Poll(); }
                catch { /* log reading is best effort; the next poll tries again */ }
                finally
                {
                    _polledUtc = DateTime.UtcNow;
                    _caughtUp = true;
                    Interlocked.Exchange(ref _polling, 0);
                }
            });
        }

        private static void Poll()
        {
            if (DateTime.UtcNow - _folderCheckedUtc >= FolderInterval)
            {
                _folderCheckedUtc = DateTime.UtcNow;
                var session = GameServerLocator.FindSessionDirectory();
                if (session != _session)
                {
                    _session = session;
                    _parser = new MatchParser();
                    _power = session == null ? null : new LogTail(Path.Combine(session, "Power.log"));
                    _net = session == null ? null : new LogTail(Path.Combine(session, "GameNetLogger.log"));
                }
            }

            if (_parser == null)
                return;
            var parser = _parser;
            _power?.Read(line => parser.Feed(line, DateTime.Now));
            _net?.Read(line => parser.Feed(line, DateTime.Now));

            // Published only once caught up, so a backlog never shows an old fight as current.
            _current = parser.State;
            _blind = parser.Blind(GameLogConfig.GameStartedAt, DateTime.Now);
        }

        public static bool ShouldReconnect(MatchState s, int fromFight, DateTime now)
        {
            if (!s.InMatch || s.Duos || s.FightStarted == DateTime.MinValue || s.Fight < fromFight)
                return false;
            var age = (now - s.FightStarted).TotalSeconds;
            return ((s.FightDone && age >= 2) || age >= 6) && age <= 15;
        }
    }

    /// <summary>Hands out the complete lines a growing log file gained since the last call.</summary>
    internal sealed class LogTail
    {
        private const int ChunkBytes = 1024 * 1024;

        private readonly string _path;
        private long _position;
        private byte[] _buffer;

        internal LogTail(string path)
        {
            _path = path;
        }

        internal void Read(Action<string> onLine)
        {
            try
            {
                using (var fs = new FileStream(_path, FileMode.Open, FileAccess.Read,
                           FileShare.ReadWrite | FileShare.Delete))
                {
                    if (fs.Length < _position)
                        _position = 0;
                    if (fs.Length == _position)
                        return;

                    var buffer = _buffer ?? (_buffer = new byte[ChunkBytes]);
                    int length;
                    do
                    {
                        fs.Position = _position;
                        length = 0;
                        int n;
                        while (length < buffer.Length && (n = fs.Read(buffer, length, buffer.Length - length)) > 0)
                            length += n;

                        var start = 0;
                        int end;
                        while ((end = Array.IndexOf(buffer, (byte)'\n', start, length - start)) >= 0)
                        {
                            var count = end - start;
                            if (count > 0 && buffer[end - 1] == '\r') count--;
                            onLine(Encoding.UTF8.GetString(buffer, start, count));
                            start = end + 1;
                        }

                        // shortcut: a line longer than a chunk is dropped; real log lines are far shorter.
                        if (start == 0 && length == buffer.Length)
                            start = length;
                        _position += start;
                    }
                    while (length == buffer.Length);
                }
            }
            catch (IOException) { /* not there yet, or renamed: try again later */ }
            catch (UnauthorizedAccessException) { }
        }
    }
}
