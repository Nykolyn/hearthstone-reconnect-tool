using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using HsReconnectorApp;
using ReconnectorCore;

// Plain asserts: one line per check, exit code 1 on failure.
// "--replay <session folder>" runs a real log session through the parser instead (read only).
internal static class Program
{
    private static int _failed;

    private static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--replay")
            return Replay(args[1]);

        var temp = Path.Combine(Path.GetTempPath(), "HsReconnectorChecks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temp);
        try
        {
            foreach (var group in new Action[]
                     { Parser, Blind, Reconnecting, () => Tail(temp), () => Session(temp), Ini, () => Config(temp), Options, Overlay,
                         Releases, () => Swapping(temp), Installing })
            {
                try { group(); }
                catch (Exception e) { Check("no exception: " + e, false); }
            }
        }
        finally { Directory.Delete(temp, true); }

        Console.WriteLine(_failed == 0 ? "All checks passed." : _failed + " check(s) FAILED.");
        return _failed == 0 ? 0 : 1;
    }

    private static void Check(string name, bool ok)
    {
        if (!ok) _failed++;
        Console.WriteLine((ok ? "ok   " : "FAIL ") + name);
    }

    // --- log lines ----------------------------------------------------------------
    private static readonly DateTime Now = new DateTime(2026, 12, 29, 20, 0, 0);

    private static string Stamp(DateTime t) => t.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
    private static string Power(DateTime t, string body) => "D " + Stamp(t) + " GameState.DebugPrintPower() - " + body;
    private static string Change(DateTime t, string tag) => Power(t, "    TAG_CHANGE Entity=GameEntity tag=" + tag + " ");
    private static string Create(DateTime t) => Power(t, "CREATE_GAME");
    private static string GameType(DateTime t, string type) => "D " + Stamp(t) + " GameState.DebugPrintGame() - GameType=" + type;
    private static string Left(DateTime t) => "I " + Stamp(t) + " Network.DisconnectFromGameServer() - Reason: EndGameScreen ";

    private static string Connect(DateTime t) => "I " + Stamp(t) + " Network.GotoGameServe() - address= 192.0.2.1:3724, game=1, client=1";

    private static MatchParser Parse(params string[] lines)
    {
        var p = new MatchParser();
        foreach (var line in lines) p.Feed(line, Now);
        return p;
    }

    /// <summary>A match whose combat for <paramref name="turn"/> started at <paramref name="at"/>.</summary>
    private static MatchParser Fight(DateTime at, int turn, string type = "GT_BATTLEGROUNDS") => Parse(
        Create(at.AddMinutes(-5)), GameType(at.AddMinutes(-5), type),
        Change(at.AddSeconds(-30), "TURN value=" + (turn - 1)),
        Change(at, "TURN value=" + turn),
        Change(at, "1882 value=4"),
        Change(at, "BACON_IN_COMBAT_PHASE value=1"));

    private static void Parser()
    {
        var at = Now.AddSeconds(-10);
        var p = Fight(at, 10);
        var s = p.State;
        Check("live fight", s.InMatch && !s.Duos && s.Fight == 5 && s.FightStarted == at && !s.FightDone);
        Check("next fight estimate", s.NextFight == at.AddSeconds(132));

        p.Feed(Change(at.AddSeconds(2), "TURN value=11").Replace("GameState.", "PowerTaskList."), Now);
        p.Feed(Create(at.AddSeconds(2)).Replace("GameState.", "PowerTaskList."), Now);
        Check("PowerTaskList copies change nothing", ReferenceEquals(p.State, s));

        p.Feed(Change(at.AddSeconds(2), "TURN value=11"), Now);
        Check("odd turn: fight done", p.State.FightDone && p.State.Fight == 5);

        var again = at.AddSeconds(5);
        p.Feed(Create(again), Now);
        s = p.State;
        Check("reconnect, game type not read yet: still in match, no live fight",
            s.InMatch && !s.Duos && s.FightStarted == DateTime.MinValue && !s.FightDone);
        foreach (var line in new[]
                 {
                     GameType(again, "GT_BATTLEGROUNDS"),
                     Power(again, "    GameEntity EntityID=22"),
                     Power(again, "        tag=CARDTYPE value=GAME"),
                     Power(again, "        tag=TURN value=17"),
                     Power(again, "        tag=BACON_IN_COMBAT_PHASE value=1"),
                     Power(again, "    Player EntityID=2 PlayerID=1"),
                     Power(again, "        tag=TURN value=5"),
                 })
            p.Feed(line, Now);
        s = p.State;
        Check("reconnect snapshot: no fight start", s.InMatch && s.Fight == 8 && s.FightStarted == DateTime.MinValue && !s.FightDone);
        var next = Fight(at, 10);   // the end of a match is read later than the start of the next one
        next.Feed(Create(again), Now);
        next.Feed(GameType(again, "GT_BATTLEGROUNDS"), Now);
        Check("a new match does not show the last match's turn", next.State.InMatch && next.State.Fight == 0);
        Check("reconnect snapshot keeps the estimate", s.NextFight == at.AddSeconds(132));

        p.Feed(Change(again, "TURN value=1"), Now);
        Check("turn 1 clears fight and estimate", p.State.Fight == 0 && p.State.NextFight == DateTime.MinValue);

        p = Fight(at, 10);
        p.Feed(Power(at.AddSeconds(3), "TAG_CHANGE Entity=GameEntity tag=STATE value=COMPLETE "), Now);
        Check("COMPLETE: done, still in match", p.State.FightDone && p.State.InMatch);
        p.Feed(Left(at.AddSeconds(8)), Now);
        s = p.State;
        Check("disconnect leaves the match", !s.InMatch && s.Fight == 0 && s.NextFight == DateTime.MinValue);
        p.Feed(Create(at.AddSeconds(9)), Now);
        Check("next game, type not read yet: not in match", !p.State.InMatch);
        p.Feed(GameType(at.AddSeconds(9), "GT_BATTLEGROUNDS"), Now);
        Check("next match starts clean", p.State.InMatch && p.State.Fight == 0 && p.State.NextFight == DateTime.MinValue);

        p = Fight(at, 10);
        p.Feed(Left(at.AddMinutes(-20)), Now);
        Check("older disconnect read later: still in match", p.State.InMatch && p.State.Fight == 5);

        p = Parse(Left(at), Create(at.AddMinutes(-9)), GameType(at.AddMinutes(-9), "GT_BATTLEGROUNDS"));
        Check("newer disconnect read first: not in match", !p.State.InMatch);

        Check("GT_RANKED is not a match", !Fight(at, 10, "GT_RANKED").State.InMatch);
        s = Fight(at, 10, "GT_BATTLEGROUNDS_DUO").State;
        Check("Duos", s.InMatch && s.Duos);

        var late = new MatchParser();
        var readAt = new DateTime(2026, 12, 29, 0, 0, 3);
        var before = new DateTime(2026, 12, 28, 23, 59, 58);
        foreach (var line in new[] { Create(before), GameType(before, "GT_BATTLEGROUNDS"),
                     Change(before, "TURN value=2"), Change(before, "BACON_IN_COMBAT_PHASE value=1") })
            late.Feed(line, readAt);
        Check("23:59:58 read after midnight is yesterday", late.State.FightStarted == before);

        var junk = new MatchParser();
        foreach (var line in new[] { "", "D ", "D xx:yy GameState.DebugPrintPower() - CREATE_GAME",
                     "D 99:99:99.9999999 GameState.DebugPrintPower() - CREATE_GAME",
                     Change(at, "TURN value="), Change(at, "TURN value=99999999999"),
                     Change(at, "TURN value=2000000000"), Change(at, "BACON_IN_COMBAT_PHASE value=1") })
            junk.Feed(line, Now);
        Check("garbage lines are ignored", !junk.State.InMatch);
    }

    private static void Blind()
    {
        var at = Now.AddMinutes(-5);
        var p = Parse(Connect(at));
        Func<double, bool> blind = age => p.Blind(at.AddMinutes(-1), at.AddSeconds(age));
        Check("connected, no CREATE_GAME: blind only after 60 s", !blind(60) && blind(60.1));
        Check("a connection made before the game started does not count", !p.Blind(at.AddSeconds(1), Now));
        p.Feed(Left(at.AddSeconds(90)), Now);
        p.Feed(Connect(at.AddSeconds(100)), Now);
        Check("still blind in the next match", blind(101));
        p.Feed(Create(at.AddSeconds(102)), Now);
        Check("CREATE_GAME ends it", !blind(102) && !blind(1000));

        p = Parse(Create(at.AddSeconds(5)), GameType(at.AddSeconds(5), "GT_RANKED"), Connect(at), Left(at.AddSeconds(90)));
        Check("never blind with CREATE_GAME, in any mode and reading order", !blind(1000));
        p = Parse(Left(at));
        Check("no connection: not blind", !blind(1000));
    }

    private static void Reconnecting()
    {
        var at = Now.AddMinutes(-1);
        var p = Fight(at, 10);
        Func<double, int, bool> should = (age, from) => MatchTracker.ShouldReconnect(p.State, from, at.AddSeconds(age));
        Check("not done: 2.0 s waits", !should(2.0, 5));
        Check("not done: 5.9 s waits", !should(5.9, 5));
        Check("not done: 6.0 s fires", should(6.0, 5));
        Check("15.0 s fires", should(15.0, 5));
        Check("15.1 s is too late", !should(15.1, 5));
        Check("fight 5 with from 6 waits", !should(6.0, 6));
        p.Feed(Change(at.AddSeconds(1), "TURN value=11"), Now);
        Check("done: 1.9 s waits", !should(1.9, 5));
        Check("done: 2.0 s fires", should(2.0, 5));

        p = Fight(at, 8);
        Check("fight 4 with from 5 waits", !should(6.0, 5));
        p = Fight(at, 10, "GT_BATTLEGROUNDS_DUO");
        Check("Duos never fires", !should(6.0, 1));
        p = Fight(at, 10);
        p.Feed(Left(at.AddSeconds(1)), Now);
        Check("not in match never fires", !should(6.0, 1));
        p = Fight(at, 10);
        p.Feed(Create(at.AddSeconds(3)), Now);
        p.Feed(GameType(at.AddSeconds(3), "GT_BATTLEGROUNDS"), Now);
        Check("after a reconnect there is no live fight", !should(6.0, 1));
    }

    private static void Tail(string temp)
    {
        var path = Path.Combine(temp, "tail.log");
        var got = new List<string>();
        var tail = new LogTail(path);
        tail.Read(got.Add);
        Check("missing file is silent", got.Count == 0);

        File.WriteAllText(path, "one\r\nhal");
        tail.Read(got.Add);
        Check("half line waits", got.SequenceEqual(new[] { "one" }));
        File.AppendAllText(path, "f\r\n");
        tail.Read(got.Add);
        tail.Read(got.Add);
        Check("half line delivered once", got.SequenceEqual(new[] { "one", "half" }));

        got.Clear();
        File.AppendAllText(path, "two\nтри\n");
        using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
            tail.Read(got.Add);
        Check("appended lines only, while being written", got.SequenceEqual(new[] { "two", "три" }));

        got.Clear();
        File.WriteAllText(path, "new\n");
        tail.Read(got.Add);
        Check("shrunken file restarts", got.SequenceEqual(new[] { "new" }));

        var many = Enumerable.Range(0, 100000).Select(i => "line " + i + " " + new string('x', 40)).ToArray();
        File.WriteAllText(path, string.Join("\n", many) + "\n");
        got.Clear();
        new LogTail(path).Read(got.Add);
        Check("file larger than one chunk", got.SequenceEqual(many));

        File.WriteAllText(path, new string('x', 3 * 1024 * 1024) + "\nafter\n");
        got.Clear();
        new LogTail(path).Read(got.Add);
        Check("an endless line does not stall the reader", got.LastOrDefault() == "after");
    }

    private static void Session(string temp)
    {
        var logs = Path.Combine(temp, "Hearthstone", "Logs");
        Action<string, DateTime, string> write = (name, created, type) =>
        {
            var folder = Path.Combine(logs, name);
            Directory.CreateDirectory(folder);
            var at = DateTime.Now.AddMinutes(-1);
            File.WriteAllLines(Path.Combine(folder, "Power.log"), new[] { Create(at), GameType(at, type) });
            Directory.SetLastWriteTimeUtc(folder, created);
        };
        // The folder is looked up every 3 s.
        Func<bool, bool> becomes = inMatch =>
        {
            for (var watch = Stopwatch.StartNew(); watch.Elapsed < TimeSpan.FromSeconds(15); System.Threading.Thread.Sleep(50))
            {
                MatchTracker.BeginPoll();
                if (MatchTracker.CaughtUp && MatchTracker.Current.InMatch == inMatch) return true;
            }
            return false;
        };

        GameServerLocator.HearthstoneDirectoryHint = Path.GetDirectoryName(logs);
        try
        {
            write("Hearthstone_1", DateTime.UtcNow.AddHours(-1), "GT_BATTLEGROUNDS");
            Check("nothing read yet", !MatchTracker.CaughtUp && !MatchTracker.Current.InMatch);
            Check("session read", becomes(true));
            write("Hearthstone_2", DateTime.UtcNow, "GT_RANKED");
            Check("a new session folder replaces the old state", becomes(false));

            // Nobody polled for a while (options off), and a match began meanwhile.
            System.Threading.Thread.Sleep(3500);
            write("Hearthstone_3", DateTime.UtcNow.AddMinutes(1), "GT_BATTLEGROUNDS");
            var caughtUp = false;
            for (var watch = Stopwatch.StartNew(); !caughtUp && watch.Elapsed < TimeSpan.FromSeconds(15);)
            {
                MatchTracker.BeginPoll();
                caughtUp = MatchTracker.CaughtUp;
            }
            Check("after a pause: not caught up until the gap is read", caughtUp && MatchTracker.Current.InMatch);

            Action<string, int, int> connect = (name, minutesAgo, order) =>
            {
                var folder = Path.Combine(logs, name);
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "GameNetLogger.log"), Connect(DateTime.Now.AddMinutes(-minutesAgo)) + "\n");
                Directory.SetLastWriteTimeUtc(folder, DateTime.UtcNow.AddMinutes(order));
            };
            Func<bool, bool> blind = wanted =>
            {
                for (var watch = Stopwatch.StartNew(); watch.Elapsed < TimeSpan.FromSeconds(15); System.Threading.Thread.Sleep(50))
                {
                    MatchTracker.BeginPoll();
                    if (MatchTracker.CaughtUp && MatchTracker.Blind == wanted) return true;
                }
                return false;
            };
            Check("Power.log is written: not blind", !MatchTracker.Blind);
            connect("Hearthstone_4", 2, 2);
            Check("no Power.log in a match: blind", blind(true) && !MatchTracker.Current.InMatch);
            connect("Hearthstone_5", 0, 3);
            Check("a new session is not blind", blind(false));
        }
        finally { GameServerLocator.HearthstoneDirectoryHint = null; }
    }

    private static void Ini()
    {
        Func<string, string> set = t => GameLogConfig.SetIni(t, "Power", "Verbose", "True");
        Check("empty text", set("") == "[Power]\r\nVerbose=True\r\n");
        Check("missing section", set("[Zone]\r\nVerbose=False\r\n") == "[Zone]\r\nVerbose=False\r\n[Power]\r\nVerbose=True\r\n");
        Check("missing section, no final newline", set("[Zone]\nA=1") == "[Zone]\nA=1\n[Power]\nVerbose=True\n");
        Check("missing key", set("[Power]\nA=1\n\n[Zone]\nVerbose=False\n") == "[Power]\nA=1\nVerbose=True\n\n[Zone]\nVerbose=False\n");
        Check("missing key, no final newline", set("[Power]\r\nA=1") == "[Power]\r\nA=1\r\nVerbose=True\r\n");
        Check("different value, CRLF kept", set("[Zone]\r\nVerbose=False\r\n[Power]\r\nVerbose=False\r\nA=1\r\n")
                                            == "[Zone]\r\nVerbose=False\r\n[Power]\r\nVerbose=True\r\nA=1\r\n");
        Check("equal value in another case", set("[power]\nverbose = TRUE\n") == "[power]\nverbose = TRUE\n");
    }

    private static void Config(string temp)
    {
        var log = Path.Combine(temp, "Blizzard", "Hearthstone", "log.config");
        var game = Path.Combine(temp, "Game");
        var client = Path.Combine(game, "client.config");

        Check("no Hearthstone folder: not created", !GameLogConfig.Ensure(log, client) && !Directory.Exists(game));
        Directory.CreateDirectory(game);
        Check("Ensure creates both", GameLogConfig.Ensure(log, client)
            && File.ReadAllText(log).Contains("[Power]\r\nLogLevel=1\r\nFilePrinting=True\r\nConsolePrinting=False\r\nScreenPrinting=False\r\nVerbose=True")
            && File.ReadAllText(client) == "[Log]\r\nFileSizeLimit.Int=-1\r\n");

        var old = DateTime.UtcNow.AddHours(-2);
        File.SetLastWriteTimeUtc(log, old);
        File.SetLastWriteTimeUtc(client, old);
        Check("second call does not rewrite", GameLogConfig.Ensure(log, client)
            && File.GetLastWriteTimeUtc(log) == old && File.GetLastWriteTimeUtc(client) == old);

        Check("Ready when written before the game started", GameLogConfig.Ready(log, client, DateTime.Now.AddHours(-1)));
        Check("not Ready when written after", !GameLogConfig.Ready(log, client, DateTime.Now.AddHours(-3)));

        File.WriteAllText(client, "[Log]\r\nFileSizeLimit.Int=10000\r\n");
        File.SetLastWriteTimeUtc(client, old);
        Check("not Ready with a wrong value", !GameLogConfig.Ready(log, client, DateTime.Now));

        GameLogConfig.Ensure(log, client);
        Check("a rewrite counts as written now", GameLogConfig.Ready(log, client, DateTime.Now.AddSeconds(1))
            && !GameLogConfig.Ready(log, client, DateTime.Now.AddMinutes(-1)));

        // A BOM and bytes that are not UTF-8 must survive the rewrite.
        File.WriteAllBytes(log, new byte[] { 0xEF, 0xBB, 0xBF }.Concat(System.Text.Encoding.ASCII.GetBytes("[Power]\n;"))
            .Concat(new byte[] { 0xE9, (byte)'\n' }).ToArray());
        GameLogConfig.Ensure(log, client);
        var bytes = File.ReadAllBytes(log);
        Check("other bytes untouched", bytes.Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF })
            && bytes.Contains((byte)0xE9) && System.Text.Encoding.ASCII.GetString(bytes).Split('[').Length == 2);

        File.WriteAllText(client, "");
        File.SetAttributes(client, FileAttributes.ReadOnly);
        Check("I/O failure returns false", !GameLogConfig.Ensure(log, client));
        File.SetAttributes(client, FileAttributes.Normal);

        File.WriteAllText(client, "[Mine]\r\nA=1\r\n");
        using (var before = new StreamReader(new FileStream(client, FileMode.Open, FileAccess.Read,
                   FileShare.ReadWrite | FileShare.Delete)))
            Check("replaced as a whole, not written in place", GameLogConfig.Ensure(log, client)
                && before.ReadToEnd() == "[Mine]\r\nA=1\r\n" && File.ReadAllText(client).StartsWith("[Mine]\r\nA=1\r\n[Log]"));

        File.WriteAllText(client, "[Mine]\r\nA=1\r\n");
        using (new FileStream(client, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check("a file in use returns false", !GameLogConfig.Ensure(log, client));
        Check("and keeps its content", File.ReadAllText(client) == "[Mine]\r\nA=1\r\n");
        File.Move(client, client + ".tmp");
        Check("a swap that broke half way is finished, not started over", GameLogConfig.Ensure(log, client)
            && File.ReadAllText(client).StartsWith("[Mine]\r\nA=1\r\n[Log]"));
        Check("no temp file is left", Directory.GetFiles(game).Length == 1
            && Directory.GetFiles(Path.GetDirectoryName(log)).Length == 1);
        File.SetAttributes(log, FileAttributes.Normal);
    }

    private static void Options()
    {
        // As written by v1.1.0: two flags, two drag modifiers, seven bindings.
        const string old = "1,1,65536,262144,131195,0,131159,0,0,0,0";
        Func<UserOptions, bool> kept = o => o.CloseToTray && o.MinimizeToTray && (int)o.Move == 65536
            && (int)o.Resize == 262144 && (int)o.Bindings[0] == 131195 && (int)o.Bindings[1] == 0;
        Func<UserOptions, bool> defaults = o => o.HideOutside && !o.Auto && o.AutoFrom == 6 && o.AutoUpdate;

        var v1 = UserOptions.Decode(old);
        Check("v1.1.0 settings keep hotkeys, new fields default", kept(v1) && defaults(v1));
        Check("new fields are appended", v1.Encode() == old + ",1,0,6,1");

        v1.HideOutside = false; v1.Auto = true; v1.AutoFrom = 15; v1.AutoUpdate = false;
        var back = UserOptions.Decode(v1.Encode());
        Check("round trip of non-default values",
            kept(back) && !back.HideOutside && back.Auto && back.AutoFrom == 15 && !back.AutoUpdate);
        Check("AutoFrom 0 is accepted", UserOptions.Decode(old + ",1,0,0,1").AutoFrom == 0);

        foreach (var tail in new[] { "0,1,16,0", "0,1,x,0", "0,1,-1,0", "2,1,7,0", "0,2,7,0", "0,1,7,2" })
        {
            var o = UserOptions.Decode(old + "," + tail);
            Check("bad new fields " + tail + ": hotkeys kept, four defaults", kept(o) && defaults(o));
        }
        foreach (var bad in new[] { old + ",0", old + ",0,1,7", old + ",0,1,7,0,0" })
        {
            var o = UserOptions.Decode(bad);
            Check("wrong length " + bad.Split(',').Length + " gives defaults", !o.CloseToTray && defaults(o));
        }
    }

    private static void Overlay()
    {
        // hideOutside, gameRunning, ourOrGameForeground, logsReady, inMatch
        Check("option off: always visible", MainForm.OverlayVisible(false, false, false, false, false)
            && MainForm.OverlayVisible(false, true, false, true, false));
        Check("game not running: hidden", !MainForm.OverlayVisible(true, false, true, true, true)
            && !MainForm.OverlayVisible(true, false, true, false, false));
        Check("another program in front: hidden", !MainForm.OverlayVisible(true, true, false, true, true)
            && !MainForm.OverlayVisible(true, true, false, false, true));
        Check("logs not ready: visible", MainForm.OverlayVisible(true, true, true, false, false));
        Check("no match: hidden", !MainForm.OverlayVisible(true, true, true, true, false));
        Check("match: visible", MainForm.OverlayVisible(true, true, true, true, true));

        var began = Now.AddSeconds(-8);
        Func<DateTime, bool, bool> fires = (reconnected, enabled) => MainForm.AutoFires(
            new MatchState(true, false, 5, began, true, DateTime.MinValue), 5, reconnected, enabled, Now);
        Check("a new fight fires", fires(DateTime.MinValue, true) && fires(began.AddSeconds(-90), true));
        Check("a fight older than the last reconnect does not", !fires(began.AddMilliseconds(100), true));
        Check("the same fight after a slow reconnect does not", !fires(began.AddSeconds(2.5), true));
        Check("button disabled: does not fire", !fires(DateTime.MinValue, false));

        Func<DateTime, string> caption = next =>
            MainForm.AutoCaption(new MatchState(true, false, 5, DateTime.MinValue, false, next), 6, Now);
        Check("83 s", caption(Now.AddSeconds(83)) == "AUTO 1:23");
        Check("5 s", caption(Now.AddSeconds(5)) == "AUTO 0:05");
        Check("the last second is not 0:00", caption(Now.AddSeconds(0.4)) == "AUTO 0:01");
        Check("past", caption(Now) == "AUTO" && caption(Now.AddSeconds(-3)) == "AUTO");
        Check("unknown", caption(DateTime.MinValue) == "AUTO");

        Func<int, int, string> waiting = (fight, from) => MainForm.AutoCaption(
            new MatchState(true, false, fight, DateTime.MinValue, false, Now.AddSeconds(83)), from, Now);
        Check("turns before the first automatic fight", waiting(0, 6) == "AUTO IN 5 TURNS"
            && waiting(1, 6) == "AUTO IN 4 TURNS" && waiting(4, 6) == "AUTO IN 1 TURN" && waiting(5, 6) == "AUTO 1:23");
        Check("every fight: no wait", waiting(0, 0) == "AUTO 1:23" && waiting(0, 1) == "AUTO 1:23");
        Check("outside a match", MainForm.AutoCaption(MatchState.None, 6, Now) == "AUTO FROM TURN 6"
            && MainForm.AutoCaption(MatchState.None, 0, Now) == "AUTO");
        Check("Russian wait", UiLanguage.Display("AUTO IN 14 TURNS", true) == "АВТО ЧЕРЕЗ 14 БОЁВ"
            && UiLanguage.Display("AUTO IN 5 TURNS", true) == "АВТО ЧЕРЕЗ 5 БОЁВ"
            && UiLanguage.Display("AUTO IN 2 TURNS", true) == "АВТО ЧЕРЕЗ 2 БОЯ"
            && UiLanguage.Display("AUTO IN 1 TURN", true) == "АВТО ЧЕРЕЗ 1 БОЙ"
            && UiLanguage.Display("AUTO FROM TURN 6", true) == "АВТО С БОЯ 6");

        var timer = Enumerable.Range(0, 170).Select(s => $"AUTO {s / 60}:{s % 60:00}").ToArray();
        var turns = Enumerable.Range(1, 14).Select(fight => waiting(0, fight + 1)).ToArray();
        foreach (CompactForm.Skin skin in Enum.GetValues(typeof(CompactForm.Skin)))
            foreach (var size in new[] { new Size(375, 100), new Size(120, 40), new Size(200, 200) })
            {
                Func<string[], bool, bool> steady = (captions, ru) => captions
                    .Select(c => CompactForm.CaptionScale(UiLanguage.Display(c, ru), skin, size)).Distinct().Count() == 1;
                Check($"countdowns keep their font size: {skin}, {size.Width}x{size.Height}",
                    steady(timer, false) && steady(timer, true) && steady(turns, false) && steady(turns, true));
            }

        Check("Russian caption", UiLanguage.Display("AUTO 1:23", true) == "АВТО 1:23"
            && UiLanguage.Display("AUTO", true) == "АВТО" && UiLanguage.Display("AUTO 1:23", false) == "AUTO 1:23");
        Check("Russian status", UiLanguage.Display("Restart Hearthstone to enable match tracking", true)
            == "Перезапустите Hearthstone для слежения за матчем");
    }

    // --- updater --------------------------------------------------------------------
    private static void Releases()
    {
        const string page = "https://github.com/Nykolyn/hearthstone-reconnect-tool/releases/download/";
        var hash = string.Concat(Enumerable.Repeat("0123456789abcdeF", 4));
        Func<string, string, string, string> asset = (name, digest, url) =>
            "{\"name\":\"" + name + "\",\"digest\":" + digest + ",\"browser_download_url\":\"" + url + "\"}";
        Func<string, string, string> release = (tag, assets) =>
            "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"assets\":[" + assets + "]}";
        var zip = asset("HsReconnector-v1.2.0.zip", "\"sha256:" + new string('0', 64) + "\"", page + "v1.2.0/HsReconnector-v1.2.0.zip");
        Func<string, string, string> exe = (digest, url) => release("v1.2.0", zip + "," + asset("HsReconnector.exe", digest, url));
        var good = "\"sha256:" + hash + "\"";
        var link = page + "v1.2.0/HsReconnector.exe";

        var r = Updater.Parse(exe(good, link));
        Check("release: version, link and hash of the exe", r != null && r.Version == new Version(1, 2, 0)
            && r.Url == link && r.Sha256.Equals(hash, StringComparison.OrdinalIgnoreCase));

        Func<string, bool> refused = json => Updater.Parse(json) == null;
        Check("wrong host", refused(exe(good, link.Replace("github.com", "github.com.example.org"))));
        Check("wrong repository", refused(exe(good, link.Replace("Nykolyn", "Someone"))));
        Check("http", refused(exe(good, link.Replace("https:", "http:"))));
        Check("a link that climbs out of the repository", refused(exe(good, page + "../../../../Someone/x/HsReconnector.exe")));
        Check("missing digest", refused(exe("null", link))
            && refused(release("v1.2.0", "{\"name\":\"HsReconnector.exe\",\"browser_download_url\":\"" + link + "\"}")));
        Check("short digest", refused(exe("\"sha256:" + hash.Substring(1) + "\"", link)));
        Check("long digest, line break, other algorithm", refused(exe("\"sha256:" + hash + "0\"", link))
            && refused(exe("\"sha256:" + hash + "\\n\"", link)) && refused(exe("\"sha512:" + hash + "\"", link)));
        Check("missing asset", refused(release("v1.2.0", zip)) && refused(release("v1.2.0", ""))
            && refused("{\"tag_name\":\"v1.2.0\"}"));
        foreach (var tag in new[] { "v1.2", "1.2.0", "v1.2.0.0", "v1.2.0-beta", "v1.2.0\\n", "v1.2.99999999999" })
            Check("tag " + tag, refused(exe(good, link).Replace("\"v1.2.0\"", "\"" + tag + "\"")
                .Replace("/v1.2.0/", "/" + tag + "/")));
        foreach (var json in new[] { null, "", "null", "[]", "7", "<html></html>", "{", "{\"tag_name\":7,\"assets\":{}}", "{\"tag_name\":\"\\uZZZZ\"}",
                     "{\"tag_name\":\"v1.2.0\",\"assets\":[null,7,[]]}", new string('[', 5000) })
            Check("not a release: " + (json == null ? "(null)" : json.Substring(0, Math.Min(40, json.Length))), refused(json));
    }

    private static void Swapping(string temp)
    {
        var folder = Path.Combine(temp, "Мои программы (1)");
        Directory.CreateDirectory(folder);
        var exe = Path.Combine(folder, "HS Реконнектор.exe");
        string old = exe + ".old", fresh = exe + ".new";
        Action<string> swap = text => Updater.Swap(exe, Encoding.UTF8.GetBytes(text));
        Func<string, bool> fails = text =>
        {
            try { swap(text); return false; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return true; }
        };

        File.WriteAllText(exe, "1");
        swap("2");
        Check("swap: new content, the old file is kept", File.ReadAllText(exe) == "2" && File.ReadAllText(old) == "1"
            && !File.Exists(fresh));
        swap("3");
        Check("a second swap replaces .old", File.ReadAllText(exe) == "3" && File.ReadAllText(old) == "2");

        bool failed;
        using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read)) failed = fails("4");
        Check("exe locked: unchanged, no .new", failed && File.ReadAllText(exe) == "3" && !File.Exists(fresh));

        // Writable, but cannot be moved: the swap breaks after the exe has been moved away.
        // Windows allows the move if either the file or its folder does, so both must deny it.
        File.WriteAllText(fresh, "");
        var me = WindowsIdentity.GetCurrent().User;
        Action<AccessControlModification> deny = change =>
        {
            var inside = Directory.GetAccessControl(folder);
            inside.ModifyAccessRule(change, new FileSystemAccessRule(me,
                FileSystemRights.DeleteSubdirectoriesAndFiles, AccessControlType.Deny), out _);
            Directory.SetAccessControl(folder, inside);
            var file = File.GetAccessControl(fresh);
            file.ModifyAccessRule(change, new FileSystemAccessRule(me, FileSystemRights.Delete, AccessControlType.Deny), out _);
            File.SetAccessControl(fresh, file);
        };
        try
        {
            deny(AccessControlModification.Add);
            failed = fails("5");
        }
        finally { deny(AccessControlModification.Remove); }
        Check("last move fails: the exe is moved back", failed && File.Exists(exe) && File.ReadAllText(exe) == "3"
            && !File.Exists(old) && File.ReadAllText(fresh) == "5");

        File.Delete(fresh);
        Directory.CreateDirectory(fresh);
        Check(".new cannot be written: unchanged", fails("6") && File.ReadAllText(exe) == "3");
        Directory.Delete(fresh);

        swap("7");
        Updater.DeleteOld(exe);
        Check("DeleteOld removes .old only", !File.Exists(old) && File.ReadAllText(exe) == "7");
        Updater.DeleteOld(exe);
        Updater.DeleteOld(Path.Combine(folder, "no folder", "a.exe"));
        File.WriteAllText(old, "1");
        using (new FileStream(old, FileMode.Open, FileAccess.Read, FileShare.Read)) Updater.DeleteOld(exe);
        Check("DeleteOld is silent when the file is missing or locked", File.Exists(old));

        File.SetAttributes(exe, FileAttributes.ReadOnly);
        swap("8");
        swap("9");
        File.SetAttributes(old, FileAttributes.ReadOnly);
        Updater.DeleteOld(exe);
        Check("a read-only exe can be updated again and again", File.ReadAllText(exe) == "9" && !File.Exists(old));

        File.WriteAllText(old, "9");
        var locked = new FileStream(old, FileMode.Open, FileAccess.Read, FileShare.Read);
        Task.Delay(400).ContinueWith(_ => locked.Dispose());
        File.Delete(exe);
        Updater.MoveBack(old, exe);
        Check("moving back outlasts a short lock", File.ReadAllText(exe) == "9" && !File.Exists(old));

        File.Move(exe, old);
        swap("10");
        Check("exe missing after a failed swap: the next one repairs it, .old is kept",
            File.ReadAllText(exe) == "10" && File.ReadAllText(old) == "9");

        File.Delete(exe);
        File.Delete(old);
        Directory.CreateDirectory(exe);
        Check("nothing could be put in place: the new file is not deleted", fails("11") && File.ReadAllText(fresh) == "11");
        Directory.Delete(exe);

        File.WriteAllText(exe, "abc");
        const string abc = "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD";
        using (Updater.OpenVerified(exe, abc.ToLowerInvariant()))
            Check("installed file: hash matches, cannot be replaced while open", fails("12") && File.ReadAllText(exe) == "abc");
        File.WriteAllText(exe, "abd");
        foreach (var hash in new[] { abc, null })
        {
            var refused = false;
            try { Updater.OpenVerified(exe, hash).Dispose(); }
            catch (InvalidDataException) { refused = true; }
            File.WriteAllText(exe, "abd");   // throws if a handle was left open
            Check(hash == null ? "nothing installed: refused" : "installed file changed since: refused", refused);
        }
    }

    private static void Installing()
    {
        // Next to these checks lies a copy of the app: InstallAsync must leave it alone in all of them.
        var exe = typeof(Updater).Assembly.Location;
        var before = File.ReadAllBytes(exe);
        Func<bool> untouched = () => File.ReadAllBytes(exe).SequenceEqual(before) && !File.Exists(exe + ".new")
            && !File.Exists(exe + ".old") && Updater.Installed == Updater.Running;
        Check("three-part version", Updater.Running.ToString() == typeof(Updater).Assembly.GetName().Version.ToString(3));

        var closed = new Release { Url = "http://127.0.0.1:1/", Sha256 = new string('0', 64) };
        foreach (var version in new[] { Updater.Running, new Version(0, 9, 9) })
        {
            closed.Version = version;
            Check("version " + version + " over " + Updater.Running + ": no download, no downgrade",
                Updater.InstallAsync(closed).Wait(5000) && untouched());
        }

        var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var answer = Task.Run(() =>
        {
            using (var client = server.AcceptTcpClient())
            using (var stream = client.GetStream())
            {
                stream.Read(new byte[4096], 0, 4096);
                var bytes = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 3\r\nConnection: close\r\n\r\nbad");
                stream.Write(bytes, 0, bytes.Length);
            }
        });
        Exception error = null;
        try
        {
            Updater.InstallAsync(new Release { Version = new Version(999, 0, 0), Sha256 = new string('0', 64),
                Url = "http://127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port + "/" }).Wait(20000);
        }
        catch (AggregateException e) { error = e.InnerException; }
        finally { server.Stop(); }
        Check("hash mismatch throws and leaves the disk untouched", error is InvalidDataException && untouched()
            && answer.Wait(5000));
    }

    // --- replay of a real session -------------------------------------------------
    private static int Replay(string folder)
    {
        var power = Path.Combine(folder, "Power.log");
        if (!File.Exists(power)) power = Path.Combine(folder, "Power_old.log");
        var net = Path.Combine(folder, "GameNetLogger.log");
        var start = DateTime.ParseExact(Path.GetFileName(folder.TrimEnd('\\', '/')).Substring("Hearthstone_".Length),
            "yyyy_MM_dd_HH_mm_ss", CultureInfo.InvariantCulture);

        var parser = new MatchParser();
        var fired = new Dictionary<DateTime, double>();   // fight start -> age when it first fired
        var fights = new List<MatchState>();
        var done = new Dictionary<DateTime, double>();
        var now = start;
        var combats = 0;
        using (var a = Timed(power, start).GetEnumerator())
        using (var b = Timed(net, start).GetEnumerator())
        {
            bool hasA = a.MoveNext(), hasB = b.MoveNext();
            while (hasA || hasB)
            {
                var takeA = hasA && (!hasB || a.Current.Key <= b.Current.Key);
                var next = takeA ? a.Current : b.Current;

                // The app polls every 250 ms; idle gaps longer than the 15 s window are skipped.
                if (next.Key - now > TimeSpan.FromSeconds(20)) Tick(parser.State, now, now.AddSeconds(20), fired);
                else Tick(parser.State, now, next.Key, fired);
                now = next.Key;

                if (next.Value.Contains("GameState.") && next.Value.Contains("tag=BACON_IN_COMBAT_PHASE value=1")
                    && next.Value.Contains("TAG_CHANGE")) combats++;
                parser.Feed(next.Value, now);
                var s = parser.State;
                if (s.InMatch && s.FightStarted != DateTime.MinValue)
                {
                    if (!fights.Any(f => f.FightStarted == s.FightStarted)) fights.Add(s);
                    if (s.FightDone && !done.ContainsKey(s.FightStarted))
                        done[s.FightStarted] = (now - s.FightStarted).TotalSeconds;
                }

                if (takeA) hasA = a.MoveNext(); else hasB = b.MoveNext();
            }
        }

        foreach (var f in fights)
        {
            double age, finished;
            Console.WriteLine("{0:HH:mm:ss} fight {1,2}{2}  done {3}  reconnect {4}", f.FightStarted, f.Fight,
                f.Duos ? " duos" : "",
                done.TryGetValue(f.FightStarted, out finished) ? finished.ToString("0.0") : "never",
                fired.TryGetValue(f.FightStarted, out age) ? age.ToString("0.00") : "never");
        }

        var watch = Stopwatch.StartNew();
        var whole = new MatchParser();
        var lines = 0;
        new LogTail(power).Read(line => { lines++; whole.Feed(line, DateTime.Now); });
        watch.Stop();
        Console.WriteLine("combat lines {0}, fights {1}, fired {2}; {3:0.0} MB, {4} lines read in {5} ms",
            combats, fights.Count, fired.Count, new FileInfo(power).Length / 1048576.0, lines, watch.ElapsedMilliseconds);
        return 0;
    }

    private static void Tick(MatchState s, DateTime from, DateTime to, Dictionary<DateTime, double> fired)
    {
        for (var t = from; t < to; t = t.AddMilliseconds(250))
            if (!fired.ContainsKey(s.FightStarted) && MatchTracker.ShouldReconnect(s, 1, t))
                fired[s.FightStarted] = (t - s.FightStarted).TotalSeconds;
    }

    private static IEnumerable<KeyValuePair<DateTime, string>> Timed(string path, DateTime start)
    {
        var last = start;
        using (var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read,
                   FileShare.ReadWrite | FileShare.Delete)))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                TimeSpan time;
                if (line.Length < 19 || !TimeSpan.TryParseExact(line.Substring(2, 16), @"hh\:mm\:ss\.fffffff",
                        CultureInfo.InvariantCulture, out time))
                    continue;
                var at = last.Date + time;
                if (at < last.AddHours(-12)) at = at.AddDays(1);
                last = at;
                yield return new KeyValuePair<DateTime, string>(at, line);
            }
        }
    }
}
