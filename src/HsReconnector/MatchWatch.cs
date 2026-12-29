using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using ReconnectorCore;

namespace HsReconnectorApp
{
    // Follows the match: hides the compact button outside it, reconnects by itself, counts down.
    public partial class MainForm
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int processId);

        private static readonly int OwnPid = Process.GetCurrentProcess().Id;

        private readonly Timer _matchTimer = new Timer { Interval = 250 };
        private int[] _gamePids = new int[0];
        private Task _logCheck;        // the first look at the log settings of this game run
        private Task _logRetry;
        private int _logRetries;
        private DateTime _reconnectedAt;
        private bool _autoHidden;      // the compact button is the active view, but hidden by UpdateOverlay
        private bool _shownByHand;     // from the tray or by switching the view: stays until the rule would show it anyway
        private bool _hideExplained, _restartAsked;

        private bool CompactActive => _compact != null && (_compact.Visible || _autoHidden);
        private bool NeedsLogs => _view.Options.HideOutside || _view.Options.Auto;
        private bool LogsReady => GameLogConfig.ReadyForGame() && !MatchTracker.Blind;
        private bool LogsMissing => _logCheck.IsCompleted && !LogsReady;

        internal static bool OverlayVisible(bool hideOutside, bool gameRunning, bool ourOrGameForeground,
            bool logsReady, bool inMatch) =>
            !hideOutside || (gameRunning && ourOrGameForeground && (!logsReady || inMatch));

        // A fight that began before the last reconnect is used up, even if its log line was
        // read only later or the game took longer than the cooldown to come back.
        // shortcut: a clock set back pauses this until it catches up, count fights if that matters.
        internal static bool AutoFires(MatchState s, int fromFight, DateTime reconnectedAt, bool buttonEnabled,
            DateTime now) =>
            buttonEnabled && s.FightStarted > reconnectedAt && MatchTracker.ShouldReconnect(s, fromFight, now);

        internal static string AutoCaption(MatchState s, int fromFight, DateTime now)
        {
            int byHand = fromFight - s.Fight - 1;   // fights still to come before the first automatic one
            if (byHand > 0)
                return s.InMatch ? $"AUTO IN {byHand} TURN{(byHand == 1 ? "" : "S")}" : $"AUTO FROM TURN {fromFight}";
            if (s.NextFight <= now) return "AUTO";
            int left = (int)Math.Ceiling((s.NextFight - now).TotalSeconds);
            return $"AUTO {left / 60}:{left % 60:00}";
        }

        /// <summary>Every 2 s: is the game running, and does it write the logs we need?</summary>
        private void WatchGame()
        {
            var pids = Reconnect.HearthstonePids();
            bool changed = _logCheck == null || !pids.SequenceEqual(_gamePids);
            _gamePids = pids;
            if (changed)
            {
                _logCheck = _logRetry = Task.Run(() => GameLogConfig.EnsureForGame());
                _logRetries = 5;
            }
            // A file may have been busy. After a few tries only a restart of the game can help.
            else if (pids.Length > 0 && LogsMissing && _logRetry.IsCompleted && _logRetries-- > 0)
                _logRetry = Task.Run(() => GameLogConfig.EnsureForGame());
        }

        /// <summary>Every 250 ms.</summary>
        private void WatchMatch()
        {
            if (Disposing || IsDisposed) return;
            // Not LogsReady: a blind tracker must go on reading to notice when that changes.
            bool tracking = _gamePids.Length > 0 && NeedsLogs && GameLogConfig.ReadyForGame();
            if (tracking) MatchTracker.BeginPoll();
            // Until the first look at the logs is over nothing is known, so nothing changes.
            if (!_logCheck.IsCompleted || (tracking && !MatchTracker.CaughtUp)) return;

            if (tracking && _view.Options.Auto && AutoFires(MatchTracker.Current, _view.Options.AutoFrom,
                _reconnectedAt, _reconnectButton.Enabled, DateTime.Now))
                DoReconnect();
            ShowIdleCaption();
            UpdateOverlay();
        }

        private void ShowIdleCaption()
        {
            if (!_reconnectButton.Enabled) return;   // WORKING…, FAILED and so on stay for the cooldown
            var match = MatchTracker.Current;
            string idle = _view.Options.Auto && _gamePids.Length > 0 && LogsReady && !match.Duos
                ? AutoCaption(match, _view.Options.AutoFrom, DateTime.Now) : "RECONNECT";
            if (idle != _captionSource) CaptionText = idle;
        }

        private void UpdateOverlay()
        {
            if (!CompactActive || _editing || _switching || _hiddenView != null) return;
            var window = GetForegroundWindow();
            if (window == IntPtr.Zero) return;   // focus is just moving
            GetWindowThreadProcessId(window, out int pid);
            if (OverlayVisible(_view.Options.HideOutside, _gamePids.Length > 0,
                pid == OwnPid || _gamePids.Contains(pid), LogsReady, MatchTracker.Current.InMatch))
            {
                _shownByHand = false;
                if (!_autoHidden) return;
                _compact.ShowQuietly();
                _autoHidden = !_compact.Visible;
            }
            else if (!_autoHidden && !_shownByHand)
            {
                _autoHidden = true;   // before Hide, which calls SyncShell
                _compact.Hide();
                if (_hideExplained) return;
                _hideExplained = true;
                ShowBalloon(L("The button appears during a Battlegrounds match.",
                    "Кнопка появится во время матча на Поле боя."));
            }
        }

        private void ShowBalloon(string text)
        {
            if (_tray != null && _tray.Visible) _tray.ShowBalloonTip(5000, Text, text, ToolTipIcon.Info);
        }
    }
}
