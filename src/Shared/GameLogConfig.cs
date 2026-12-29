using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace ReconnectorCore
{
    /// <summary>
    /// The two settings Hearthstone needs to write a complete Power.log. The game reads both
    /// files at start only.
    /// </summary>
    public static class GameLogConfig
    {
        private static readonly string[][] LogSettings =
        {
            new[] { "LogLevel", "1" },
            new[] { "FilePrinting", "True" },
            new[] { "ConsolePrinting", "False" },
            new[] { "ScreenPrinting", "False" },
            new[] { "Verbose", "True" },
        };

        private static readonly string[][] ClientSettings = { new[] { "FileSizeLimit.Int", "-1" } };

        // Latin-1 maps every byte to one char and back, so whatever we do not change survives.
        private static readonly Encoding Bytes = Encoding.GetEncoding(28591);
        private const string Bom = "\u00EF\u00BB\u00BF";

        private static readonly object Sync = new object();
        private static volatile bool _readyForGame;

        /// <summary>Start of the running game as of the last <see cref="EnsureForGame"/>, MaxValue without one.</summary>
        internal static DateTime GameStartedAt { get; private set; }

        /// <summary>Returns <paramref name="text"/> unchanged when the key already has the value.</summary>
        internal static string SetIni(string text, string section, string key, string value)
        {
            var newLine = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            var lines = new List<string>(text.Split('\n'));   // each keeps its '\r'
            var cr = newLine == "\r\n" ? "\r" : "";
            bool inSection = false, found = false, changed = false;
            var insertAt = -1;

            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.StartsWith("["))
                    inSection = line.Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase);
                if (!inSection || line.Length == 0)
                    continue;

                insertAt = i + 1;
                var eq = line.IndexOf('=');
                if (eq < 0 || !line.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    continue;

                found = true;
                if (line.Substring(eq + 1).Trim().Equals(value, StringComparison.OrdinalIgnoreCase))
                    continue;
                lines[i] = key + "=" + value + (lines[i].EndsWith("\r") ? "\r" : "");
                changed = true;
            }

            if (found)
                return changed ? string.Join("\n", lines) : text;

            var entry = key + "=" + value;
            if (insertAt < 0)
            {
                var head = text.Length == 0 || text.EndsWith("\n") ? text : text + newLine;
                return head + "[" + section + "]" + newLine + entry + newLine;
            }
            if (insertAt == lines.Count)
                return text + newLine + entry + newLine;
            lines.Insert(insertAt, entry + cr);
            return string.Join("\n", lines);
        }

        /// <summary>Writes the settings that are missing. False when a file could not be set up.</summary>
        public static bool Ensure(string logConfigPath, string clientConfigPath)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logConfigPath));
                Apply(logConfigPath, "Power", LogSettings);

                // Never create a Hearthstone folder that is not there.
                if (!Directory.Exists(Path.GetDirectoryName(clientConfigPath)))
                    return false;
                Apply(clientConfigPath, "Log", ClientSettings);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>True when a game started at <paramref name="gameStarted"/> has read the right settings.</summary>
        public static bool Ready(string logConfigPath, string clientConfigPath, DateTime gameStarted)
        {
            try
            {
                var started = gameStarted.ToUniversalTime();
                return ReadBy(logConfigPath, "Power", LogSettings, started)
                    && ReadBy(clientConfigPath, "Log", ClientSettings, started);
            }
            catch
            {
                return false;
            }
        }

        /// <summary><see cref="Ensure"/> with the real paths; also refreshes <see cref="ReadyForGame"/>.</summary>
        public static bool EnsureForGame()
        {
            lock (Sync)
            {
                try
                {
                    var game = GameServerLocator.FindHearthstoneDirectory();
                    if (game == null)
                    {
                        _readyForGame = false;
                        return false;
                    }

                    var log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"Blizzard\Hearthstone\log.config");
                    var client = Path.Combine(game, "client.config");

                    var ensured = Ensure(log, client);
                    var started = GameStarted();
                    GameStartedAt = started ?? DateTime.MaxValue;
                    _readyForGame = started != null && Ready(log, client, started.Value);
                    return ensured;
                }
                catch
                {
                    _readyForGame = false;
                    return false;
                }
            }
        }

        /// <summary>Cached answer of the last <see cref="EnsureForGame"/>: the running game writes full logs.</summary>
        public static bool ReadyForGame() => _readyForGame;

        private static DateTime? GameStarted()
        {
            DateTime? started = null;
            foreach (var p in Process.GetProcessesByName(Reconnect.HsProcessName))
            {
                using (p)
                {
                    try { started = p.StartTime; }
                    catch { /* exited meanwhile */ }
                }
            }
            return started;
        }

        private static string Read(string path)
        {
            if (!File.Exists(path))
                return "";
            // These are a few hundred bytes; anything huge is not a config we should rewrite.
            if (new FileInfo(path).Length > 1024 * 1024)
                throw new IOException("Config file is too large.");
            return Bytes.GetString(File.ReadAllBytes(path));
        }

        private static string Set(string text, string section, string[][] settings)
        {
            var bom = text.StartsWith(Bom, StringComparison.Ordinal) ? Bom : "";
            return bom + settings.Aggregate(text.Substring(bom.Length), (t, s) => SetIni(t, section, s[0], s[1]));
        }

        private static void Apply(string path, string section, string[][] settings)
        {
            // Swapped in as a whole: a crash half way must not lose the user's other settings.
            // A replace that breaks can leave no file at path, then temp is the only copy of them.
            var temp = path + ".tmp";
            if (!File.Exists(path) && File.Exists(temp))
                File.Move(temp, path);

            var text = Read(path);
            var wanted = Set(text, section, settings);
            if (wanted == text)
                return;

            var complete = false;
            try
            {
                File.WriteAllBytes(temp, Bytes.GetBytes(wanted));
                complete = true;
                if (File.Exists(path)) File.Replace(temp, path, null, true);
            }
            finally
            {
                if (complete && !File.Exists(path)) File.Move(temp, path);
                else File.Delete(temp);
            }
        }

        private static bool ReadBy(string path, string section, string[][] settings, DateTime startedUtc)
        {
            var text = Read(path);
            return File.Exists(path) && Set(text, section, settings) == text && File.GetLastWriteTimeUtc(path) <= startedUtc;
        }
    }
}
