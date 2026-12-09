using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace DS4EmulatorConfig
{
    /// <summary>
    /// Runs the embedded native emulator as a hidden child process.
    /// The child is placed in a Job Object with KILL_ON_JOB_CLOSE, so it can never outlive this app,
    /// and it also watches this app's PID and a named stop event to exit gracefully (restoring the cursor).
    /// </summary>
    public sealed class EngineHost : IDisposable
    {
        public event Action<string> Output;
        public event Action Exited;

        private readonly string _configDir;
        private readonly IntPtr _job;
        private Process _process;
        private EventWaitHandle _stopEvent;
        private bool _stopping;

        public EngineHost(string configDir)
        {
            _configDir = configDir.TrimEnd('\\', '/');
            _job = CreateKillOnCloseJob();
        }

        public bool IsRunning
        {
            get { try { return _process != null && !_process.HasExited; } catch { return false; } }
        }

        public void Start()
        {
            if (IsRunning) return;
            string exe = ExtractEngine();
            EnsureFile("EmptyCursor.cur");

            string stopName = "Local\\DS4EmulatorStop_" + Process.GetCurrentProcess().Id + "_" + Environment.TickCount;
            _stopEvent?.Dispose();
            _stopEvent = new EventWaitHandle(false, EventResetMode.ManualReset, stopName);

            var psi = new ProcessStartInfo(exe,
                "--dir \"" + _configDir + "\" --stop-event " + stopName + " --parent " + Process.GetCurrentProcess().Id)
            {
                WorkingDirectory = _configDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (s, e) => { if (e.Data != null) Output?.Invoke(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) Output?.Invoke(e.Data); };
            p.Exited += (s, e) =>
            {
                RestoreSystemCursors();
                if (!_stopping) Output?.Invoke("[Emulador encerrado, código " + SafeExitCode(p) + "]");
                Exited?.Invoke();
            };
            _stopping = false;
            p.Start();
            if (_job != IntPtr.Zero) AssignProcessToJobObject(_job, p.Handle);
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            _process = p;
        }

        /// <summary>Asks the engine to exit (cursor restored by it); kills it if it doesn't within the timeout.</summary>
        public void Stop(int timeoutMs = 3000)
        {
            var p = _process;
            if (p == null) return;
            _stopping = true;
            try
            {
                if (!p.HasExited)
                {
                    _stopEvent?.Set();
                    if (!p.WaitForExit(timeoutMs)) { p.Kill(); p.WaitForExit(2000); }
                }
            }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
            RestoreSystemCursors();
            Output?.Invoke("[Emulador parado]");
        }

        public void Dispose()
        {
            Stop(2000);
            _stopEvent?.Dispose();
            if (_job != IntPtr.Zero) CloseHandle(_job);
        }

        private static string SafeExitCode(Process p)
        {
            try { return p.ExitCode.ToString(); } catch { return "?"; }
        }

        private void EnsureFile(string name)
        {
            string path = Path.Combine(_configDir, name);
            if (File.Exists(path)) return;
            using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (res == null) return;
                try { using (var fs = File.Create(path)) res.CopyTo(fs); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static string ExtractEngine()
        {
            byte[] data;
            using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("DS4EmulatorEngine.exe"))
            {
                if (res == null) throw new InvalidOperationException("Motor do emulador não encontrado dentro do executável.");
                using (var ms = new MemoryStream()) { res.CopyTo(ms); data = ms.ToArray(); }
            }
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(data), 0, 6).Replace("-", "").ToLowerInvariant();

            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DS4Emulator", "engine");
            Directory.CreateDirectory(dir);
            string exe = Path.Combine(dir, "DS4EmulatorEngine-" + hash + ".exe");
            if (!File.Exists(exe) || new FileInfo(exe).Length != data.Length)
            {
                string tmp = exe + ".tmp";
                File.WriteAllBytes(tmp, data);
                if (File.Exists(exe)) File.Delete(exe);
                File.Move(tmp, exe);
            }
            foreach (string old in Directory.GetFiles(dir, "DS4EmulatorEngine-*.exe"))
                if (!string.Equals(old, exe, StringComparison.OrdinalIgnoreCase))
                    try { File.Delete(old); } catch { /* in use or locked: ignore */ }
            return exe;
        }

        public static void RestoreSystemCursors() => SystemParametersInfo(SPI_SETCURSORS, 0, IntPtr.Zero, 0);

        private static IntPtr CreateKillOnCloseJob()
        {
            IntPtr job = CreateJobObject(IntPtr.Zero, null);
            if (job == IntPtr.Zero) return IntPtr.Zero;
            var info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            info.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;
            int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(info, ptr, false);
                if (!SetInformationJobObject(job, JobObjectExtendedLimitInformation, ptr, (uint)size))
                {
                    CloseHandle(job);
                    return IntPtr.Zero;
                }
            }
            finally { Marshal.FreeHGlobal(ptr); }
            return job;
        }

        private const uint SPI_SETCURSORS = 0x0057;
        private const int JobObjectExtendedLimitInformation = 9;
        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
            public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(IntPtr hJob, int infoClass, IntPtr lpInfo, uint cbInfo);

        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr h);

        [DllImport("user32.dll")]
        private static extern bool SystemParametersInfo(uint action, uint param, IntPtr vparam, uint winIni);
    }
}
