using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace HsReconnectorApp
{
    internal static class Program
    {
        private const uint LOAD_LIBRARY_SEARCH_SYSTEM32 = 0x00000800;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetDefaultDllDirectories(uint directoryFlags);

        [STAThread]
        private static void Main(string[] args)
        {
            // The app runs elevated and is often started straight from the Downloads folder. By
            // default Windows looks for a DLL next to the exe before System32, so a DLL dropped
            // there (uxtheme.dll, dwmapi.dll, ...) would run with administrator rights. From here
            // on, every DLL that is not already loaded comes from System32 only. Failure is not
            // fatal: the call exists on every supported Windows version.
            SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32);

            if (args.Length == 2 && args[0] == "--after-update" && int.TryParse(args[1], out int pid)) WaitForExit(pid);
            Updater.DeleteOld(Updater.ExePath);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());

            Monitor.Enter(Updater.SwapLock);   // never released: a swap finishes, a new one cannot begin
        }

        // The old copy still holds the single-instance mutex and its own file.
        private static void WaitForExit(int pid)
        {
            try
            {
                using (var old = Process.GetProcessById(pid)) old.WaitForExit(10000);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is Win32Exception) { }
        }
    }
}
