using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

internal static class SteamPuckButton
{
    private const int DigcfPresent = 0x00000002;
    private const int DigcfDeviceInterface = 0x00000010;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private const uint FileFlagOverlapped = 0x40000000;
    private const int ErrorIoPending = 997;
    private const int HidpStatusSuccess = 0x00110000;

    private const uint ButtonSteam = 0x00010000;
    // Touch and grip bits stay set while the controller is simply held.
    private const uint IgnoredButtons = 0x33100000;
    private const int StickChordDelta = 12000;
    private const int MinPressMs = 40;
    private const int MaxPressMs = 900;
    private const int DisconnectMs = 2000;
    private const string Version = "1.0.0";

    private static readonly string AppDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SteamPuckButton");
    private static readonly string LogPath = Path.Combine(AppDir, "SteamPuckButton.log");
    private static readonly object LogLock = new object();

    [STAThread]
    private static int Main(string[] args)
    {
        Directory.CreateDirectory(AppDir);
        if (args.Length > 0 && string.Equals(args[0], "--stop", StringComparison.OrdinalIgnoreCase))
        {
            StopExisting();
            return 0;
        }

        bool created;
        using (var mutex = new Mutex(true, @"Local\SteamPuckButton", out created))
        {
            if (!created)
            {
                Log("already running");
                return 0;
            }

            using (var stop = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\SteamPuckButtonStop"))
            {
                Log("started " + Version);
                Run(stop);
                Log("stopped");
            }
        }
        return 0;
    }

    private static void StopExisting()
    {
        try
        {
            using (var stop = EventWaitHandle.OpenExisting(@"Local\SteamPuckButtonStop"))
            {
                stop.Set();
            }
        }
        catch (WaitHandleCannotBeOpenedException)
        {
        }
    }

    private static void Run(EventWaitHandle stop)
    {
        var readers = new List<HidReader>();
        var press = new PressState();
        DateTime lastReportUtc = DateTime.MinValue;
        DateTime lastLaunchUtc = DateTime.MinValue;
        DateTime nextScanUtc = DateTime.MinValue;
        bool steamWasRunning = false;
        bool loggedFirstReport = false;

        while (!stop.WaitOne(0))
        {
            bool steamRunning = IsSteamRunning();
            if (steamRunning)
            {
                if (!steamWasRunning)
                {
                    CloseAll(readers);
                    press.Reset();
                    Log("Steam is running, puck handles released");
                }
                steamWasRunning = true;
                stop.WaitOne(400);
                continue;
            }

            if (steamWasRunning)
            {
                steamWasRunning = false;
                nextScanUtc = DateTime.MinValue;
                Log("Steam exited, listening for the Steam button again");
            }

            if (readers.Count == 0 && DateTime.UtcNow >= nextScanUtc)
            {
                OpenPuckSlots(readers);
                nextScanUtc = DateTime.UtcNow.AddSeconds(2);
                if (readers.Count == 0) Log("puck not found");
            }

            bool sawReport = false;
            for (int i = readers.Count - 1; i >= 0; i--)
            {
                byte[] report;
                int length;
                ReadResult result = readers[i].Poll(out report, out length);
                if (result == ReadResult.Failed)
                {
                    readers[i].Dispose();
                    readers.RemoveAt(i);
                    continue;
                }
                if (result != ReadResult.Report || length < 6) continue;
                if (report[0] != 0x42 && report[0] != 0x45) continue;

                sawReport = true;
                lastReportUtc = DateTime.UtcNow;
                if (!loggedFirstReport)
                {
                    loggedFirstReport = true;
                    Log("receiving controller state reports");
                }
                uint buttons = BitConverter.ToUInt32(report, 2);
                short lx = length >= 12 ? BitConverter.ToInt16(report, 10) : (short)0;
                short ly = length >= 14 ? BitConverter.ToInt16(report, 12) : (short)0;
                short rx = length >= 16 ? BitConverter.ToInt16(report, 14) : (short)0;
                short ry = length >= 18 ? BitConverter.ToInt16(report, 16) : (short)0;

                if (press.Update(buttons, lx, ly, rx, ry))
                {
                    if ((DateTime.UtcNow - lastLaunchUtc).TotalSeconds >= 3)
                    {
                        lastLaunchUtc = DateTime.UtcNow;
                        CloseAll(readers);
                        LaunchSteam();
                    }
                }
            }

            if (!sawReport && lastReportUtc != DateTime.MinValue &&
                (DateTime.UtcNow - lastReportUtc).TotalMilliseconds > DisconnectMs)
            {
                press.Reset();
                lastReportUtc = DateTime.MinValue;
            }

            stop.WaitOne(8);
        }

        CloseAll(readers);
    }

    private static void LaunchSteam()
    {
        string steamExe = FindSteamExe();
        if (steamExe == null)
        {
            Log("steam.exe not found");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = steamExe,
                Arguments = "-bigpicture",
                UseShellExecute = true
            });
            Log("launched " + steamExe + " -bigpicture");
        }
        catch (Exception ex)
        {
            Log("launch failed: " + ex.Message);
        }
    }

    private static string FindSteamExe()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            {
                if (key != null)
                {
                    string exe = key.GetValue("SteamExe") as string;
                    if (!string.IsNullOrEmpty(exe) && File.Exists(exe)) return exe;
                    string dir = key.GetValue("SteamPath") as string;
                    if (!string.IsNullOrEmpty(dir))
                    {
                        string candidate = Path.Combine(dir, "steam.exe");
                        if (File.Exists(candidate)) return candidate;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log("registry lookup failed: " + ex.Message);
        }

        string fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Steam\steam.exe");
        return File.Exists(fallback) ? fallback : null;
    }

    private static bool IsSteamRunning()
    {
        Process[] processes = Process.GetProcessesByName("steam");
        bool running = processes.Length > 0;
        foreach (Process process in processes) process.Dispose();
        return running;
    }

    private static void OpenPuckSlots(List<HidReader> readers)
    {
        foreach (string path in EnumerateSlotPaths())
        {
            HidReader reader = HidReader.Open(path);
            if (reader != null) readers.Add(reader);
        }
        if (readers.Count > 0) Log("opened " + readers.Count + " puck slot(s)");
    }

    private static void CloseAll(List<HidReader> readers)
    {
        foreach (HidReader reader in readers) reader.Dispose();
        readers.Clear();
    }

    private static List<string> EnumerateSlotPaths()
    {
        var paths = new List<string>();
        Guid hidGuid;
        HidD_GetHidGuid(out hidGuid);
        IntPtr set = SetupDiGetClassDevs(ref hidGuid, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (set == new IntPtr(-1)) return paths;

        try
        {
            for (int index = 0; ; index++)
            {
                var iface = new SpDeviceInterfaceData();
                iface.CbSize = Marshal.SizeOf(typeof(SpDeviceInterfaceData));
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hidGuid, index, ref iface)) break;

                int required;
                SetupDiGetDeviceInterfaceDetail(set, ref iface, IntPtr.Zero, 0, out required, IntPtr.Zero);
                if (required <= 0) continue;

                IntPtr detail = Marshal.AllocHGlobal(required);
                try
                {
                    Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
                    if (!SetupDiGetDeviceInterfaceDetail(set, ref iface, detail, required, out required, IntPtr.Zero)) continue;
                    string path = Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
                    if (path == null || path.IndexOf("vid_28de&pid_1304", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (IsControllerSlot(path)) paths.Add(path);
                }
                finally
                {
                    Marshal.FreeHGlobal(detail);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
        return paths;
    }

    private static bool IsControllerSlot(string path)
    {
        using (SafeFileHandle handle = CreateFile(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero))
        {
            if (handle.IsInvalid) return false;
            IntPtr preparsed;
            if (!HidD_GetPreparsedData(handle, out preparsed)) return false;
            try
            {
                HidpCaps caps;
                if (HidP_GetCaps(preparsed, out caps) != HidpStatusSuccess) return false;
                return caps.UsagePage == 0xFF00 && caps.Usage == 0x0001;
            }
            finally
            {
                HidD_FreePreparsedData(preparsed);
            }
        }
    }

    private static void Log(string message)
    {
        try
        {
            lock (LogLock)
            {
                var info = new FileInfo(LogPath);
                if (info.Exists && info.Length > 256 * 1024)
                {
                    File.WriteAllText(LogPath, string.Empty);
                }
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
        }
    }

    private sealed class PressState
    {
        private bool seenReleased;
        private bool steamDown;
        private bool chord;
        private DateTime pressedUtc;
        private short lx, ly, rx, ry;

        public void Reset()
        {
            seenReleased = false;
            steamDown = false;
            chord = false;
        }

        // Returns true when a short, unmodified Steam-button tap was released.
        public bool Update(uint buttons, short leftX, short leftY, short rightX, short rightY)
        {
            bool steam = (buttons & ButtonSteam) != 0;
            uint other = buttons & ~(ButtonSteam | IgnoredButtons);

            if (!steam)
            {
                bool fire = false;
                if (steamDown && seenReleased && !chord)
                {
                    double heldMs = (DateTime.UtcNow - pressedUtc).TotalMilliseconds;
                    fire = heldMs >= MinPressMs && heldMs <= MaxPressMs;
                }
                seenReleased = true;
                steamDown = false;
                chord = false;
                return fire;
            }

            if (!steamDown)
            {
                steamDown = true;
                chord = !seenReleased || other != 0;
                pressedUtc = DateTime.UtcNow;
                lx = leftX;
                ly = leftY;
                rx = rightX;
                ry = rightY;
            }
            else
            {
                if (other != 0) chord = true;
                if (Math.Abs(leftX - lx) > StickChordDelta || Math.Abs(leftY - ly) > StickChordDelta ||
                    Math.Abs(rightX - rx) > StickChordDelta || Math.Abs(rightY - ry) > StickChordDelta)
                {
                    chord = true;
                }
                if ((DateTime.UtcNow - pressedUtc).TotalMilliseconds > MaxPressMs) chord = true;
            }
            return false;
        }
    }

    private enum ReadResult { None, Report, Failed }

    private sealed class HidReader : IDisposable
    {
        private readonly SafeFileHandle handle;
        private readonly byte[] buffer;
        private readonly GCHandle pinned;
        private readonly EventWaitHandle done;
        private readonly IntPtr overlapPtr;
        private bool pending;

        private HidReader(SafeFileHandle handle, int inputLength)
        {
            this.handle = handle;
            buffer = new byte[Math.Max(inputLength, 64)];
            pinned = GCHandle.Alloc(buffer, GCHandleType.Pinned);
            done = new EventWaitHandle(false, EventResetMode.ManualReset);
            overlapPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeOverlapped)));
        }

        public static HidReader Open(string path)
        {
            SafeFileHandle handle = CreateFile(path, GenericRead | GenericWrite, FileShareRead | FileShareWrite, IntPtr.Zero, OpenExisting, FileFlagOverlapped, IntPtr.Zero);
            if (handle.IsInvalid) return null;

            int inputLength = 64;
            IntPtr preparsed;
            if (HidD_GetPreparsedData(handle, out preparsed))
            {
                try
                {
                    HidpCaps caps;
                    if (HidP_GetCaps(preparsed, out caps) == HidpStatusSuccess && caps.InputReportByteLength > 0)
                    {
                        inputLength = caps.InputReportByteLength;
                    }
                }
                finally
                {
                    HidD_FreePreparsedData(preparsed);
                }
            }

            var reader = new HidReader(handle, inputLength);
            if (!reader.BeginRead())
            {
                reader.Dispose();
                return null;
            }
            return reader;
        }

        public ReadResult Poll(out byte[] report, out int length)
        {
            report = null;
            length = 0;
            if (!pending) return BeginRead() ? ReadResult.None : ReadResult.Failed;
            if (!done.WaitOne(0)) return ReadResult.None;

            int read;
            if (!GetOverlappedResult(handle, overlapPtr, out read, false) || read <= 0)
            {
                pending = false;
                return ReadResult.Failed;
            }

            pending = false;
            report = buffer;
            length = read;
            if (!BeginRead()) return ReadResult.Failed;
            return ReadResult.Report;
        }

        private bool BeginRead()
        {
            done.Reset();
            var overlap = new NativeOverlapped();
            overlap.EventHandle = done.SafeWaitHandle.DangerousGetHandle();
            Marshal.StructureToPtr(overlap, overlapPtr, false);

            int read;
            bool ok = ReadFile(handle, pinned.AddrOfPinnedObject(), buffer.Length, out read, overlapPtr);
            if (ok)
            {
                // Completed synchronously. Mark the event so Poll can collect it.
                pending = true;
                done.Set();
                return true;
            }

            if (Marshal.GetLastWin32Error() == ErrorIoPending)
            {
                pending = true;
                return true;
            }
            pending = false;
            return false;
        }

        public void Dispose()
        {
            if (pending)
            {
                CancelIo(handle);
                done.WaitOne(200);
                pending = false;
            }
            if (handle != null && !handle.IsInvalid) handle.Dispose();
            if (pinned.IsAllocated) pinned.Free();
            if (overlapPtr != IntPtr.Zero) Marshal.FreeHGlobal(overlapPtr);
            done.Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDeviceInterfaceData
    {
        public int CbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HidpCaps
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    [DllImport("hid.dll")]
    private static extern void HidD_GetHidGuid(out Guid hidGuid);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_GetPreparsedData(SafeFileHandle handle, out IntPtr preparsed);

    [DllImport("hid.dll", SetLastError = true)]
    private static extern bool HidD_FreePreparsedData(IntPtr preparsed);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr preparsed, out HidpCaps caps);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwnd, int flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, int memberIndex, ref SpDeviceInterfaceData deviceInterfaceData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SpDeviceInterfaceData deviceInterfaceData, IntPtr detailData, int detailSize, out int requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(SafeFileHandle handle, IntPtr buffer, int bytesToRead, out int bytesRead, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetOverlappedResult(SafeFileHandle handle, IntPtr overlapped, out int bytesTransferred, bool wait);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CancelIo(SafeFileHandle handle);
}
