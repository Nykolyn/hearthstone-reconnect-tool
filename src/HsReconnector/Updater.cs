using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    internal sealed class Release
    {
        internal Version Version;
        internal string Url;
        internal string Sha256;
    }

    // Replaces the running exe with a newer GitHub release. Windows lets a running exe be renamed,
    // so no second program is needed.
    internal static class Updater
    {
        private const string Latest = "https://api.github.com/repos/Nykolyn/hearthstone-reconnect-tool/releases/latest";
        private const string Downloads = "https://github.com/Nykolyn/hearthstone-reconnect-tool/releases/download/";

        // The path the process was started from, also after the file has been renamed.
        internal static readonly string ExePath = typeof(Updater).Assembly.Location;
        internal static readonly Version Running = Version.Parse(typeof(Updater).Assembly.GetName().Version.ToString(3));

        // Held during a swap. Main takes it before the process ends, so a swap never stops half way.
        internal static readonly object SwapLock = new object();
        private static readonly SemaphoreSlim OneAtATime = new SemaphoreSlim(1);

        /// <summary>The version on disk: <see cref="Running"/>, or the one just swapped in.</summary>
        internal static Version Installed { get; private set; } = Running;
        private static string _installedSha256;

        /// <summary>Null when anything is missing or suspicious.</summary>
        internal static Release Parse(string json)
        {
            object root;
            try { root = new JavaScriptSerializer().DeserializeObject(json); }
            catch (Exception) { return null; }   // depends on where the text breaks: FormatException and others

            T Get<T>(object item, string key) where T : class =>
                item is Dictionary<string, object> map && map.TryGetValue(key, out object value) ? value as T : null;

            string tag = Get<string>(root, "tag_name") ?? "";
            if (!Regex.IsMatch(tag, @"^v[0-9]+\.[0-9]+\.[0-9]+\z") || !Version.TryParse(tag.Substring(1), out var version))
                return null;
            object exe = Get<object[]>(root, "assets")?.FirstOrDefault(a => Get<string>(a, "name") == "HsReconnector.exe");
            string url = Get<string>(exe, "browser_download_url"), digest = Get<string>(exe, "digest") ?? "";
            // The whole link is known. Comparing only its start would let "/../" lead to another repository.
            if (url != Downloads + tag + "/HsReconnector.exe" || !Regex.IsMatch(digest, @"^sha256:[0-9a-fA-F]{64}\z"))
                return null;
            return new Release { Version = version, Url = url, Sha256 = digest.Substring(7) };
        }

        internal static async Task<Release> CheckAsync()
        {
            byte[] json = await GetAsync(Latest, 1 << 20).ConfigureAwait(false);
            return Parse(Encoding.UTF8.GetString(json)) ?? throw new InvalidDataException("Unexpected release data.");
        }

        /// <summary>Does nothing when this version or a newer one is already installed.</summary>
        internal static async Task InstallAsync(Release release)
        {
            await OneAtATime.WaitAsync().ConfigureAwait(false);
            try
            {
                if (Installed >= release.Version) return;
                byte[] exe = await DownloadAsync(release).ConfigureAwait(false);
                lock (SwapLock)
                {
                    Swap(ExePath, exe);
                    _installedSha256 = release.Sha256;
                    Installed = release.Version;
                }
            }
            finally { OneAtATime.Release(); }
        }

        internal static async Task<byte[]> DownloadAsync(Release release)
        {
            byte[] exe = await GetAsync(release.Url, 20 << 20).ConfigureAwait(false);
            Verify(new MemoryStream(exe), release.Sha256);
            return exe;
        }

        private static async Task<byte[]> GetAsync(string url, int limit)
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = limit })
            {
                http.DefaultRequestHeaders.Add("User-Agent", "HsReconnector");
                return await http.GetByteArrayAsync(url).ConfigureAwait(false);
            }
        }

        /// <summary>The old file stays as .old, because a running exe can be renamed but not deleted.</summary>
        internal static void Swap(string exePath, byte[] data)
        {
            string fresh = exePath + ".new", old = exePath + ".old";
            try
            {
                using (var file = File.Create(fresh))
                {
                    file.Write(data, 0, data.Length);
                    file.Flush(true);   // on the disk before the working exe is moved away
                }
                if (File.Exists(exePath))   // missing only if an earlier swap could not be undone
                {
                    DeleteOld(exePath);
                    File.Move(exePath, old);
                }
                try { File.Move(fresh, exePath); }
                catch
                {
                    MoveBack(old, exePath);
                    throw;
                }
            }
            catch
            {
                if (File.Exists(exePath)) TryDelete(fresh);
                throw;
            }
        }

        // An antivirus may hold a file for a moment, and without this move there is no exe left.
        internal static void MoveBack(string old, string exePath)
        {
            for (int tries = 10; ; tries--)
            {
                try { File.Move(old, exePath); return; }
                catch (Exception ex) when (tries > 0 && File.Exists(old) &&
                    (ex is IOException || ex is UnauthorizedAccessException)) { Thread.Sleep(200); }
            }
        }

        /// <summary>Starts the installed exe and exits this one.</summary>
        internal static void Restart()
        {
            // The new process inherits the administrator rights without a prompt, and any program may
            // have replaced the file since the download. The open handle keeps it as it was checked.
            using (OpenVerified(ExePath, _installedSha256))
                Process.Start(new ProcessStartInfo(ExePath, "--after-update " + Process.GetCurrentProcess().Id)
                    { UseShellExecute = false });
            Application.Exit();
        }

        internal static FileStream OpenVerified(string path, string sha256)
        {
            var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            try
            {
                Verify(file, sha256);
                return file;
            }
            catch
            {
                file.Dispose();
                throw;
            }
        }

        private static void Verify(Stream data, string sha256)
        {
            using (var sha = SHA256.Create())
                if (!BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "")
                    .Equals(sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The file does not match the published SHA-256.");
        }

        internal static void DeleteOld(string exePath) => TryDelete(exePath + ".old");

        private static void TryDelete(string path)
        {
            try
            {
                File.SetAttributes(path, FileAttributes.Normal);   // a read-only exe leaves a read-only .old
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }
    }
}
