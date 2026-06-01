using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace OneClickMemoryCleaner;

internal static class Program
{
    private const string AppTitle = "\u4e00\u952e\u91ca\u653e\u5185\u5b58";
    private const uint ProcessSetQuota = 0x0100;
    private const uint ProcessQueryInformation = 0x0400;
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint MessageBoxOk = 0x00000000;
    private const uint MessageBoxIconInformation = 0x00000040;
    private const uint MessageBoxIconError = 0x00000010;
    private const uint MessageBoxSetForeground = 0x00010000;
    private const long BytesPerMb = 1024L * 1024L;

    private static readonly HashSet<string> CoreProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Idle",
        "System",
        "Registry",
        "Memory Compression",
        "Secure System",
        "smss",
        "csrss",
        "wininit",
        "winlogon",
        "services",
        "lsass",
        "svchost",
        "fontdrvhost",
        "dwm",
        "sihost",
        "ctfmon",
        "explorer",
        "audiodg",
        "spoolsv",
        "WmiPrvSE",
        "SearchIndexer",
        "RuntimeBroker",
        "StartMenuExperienceHost",
        "ShellExperienceHost",
        "SecurityHealthService",
        "SecurityHealthSystray",
        "MsMpEng",
        "NisSrv",
        "dllhost",
        "conhost",
        "taskhostw"
    };

    [STAThread]
    private static int Main(string[] args)
    {
        var options = Options.Parse(args);

        try
        {
            var before = GetMemorySnapshot();
            var trimResult = TrimProcesses(options);
            Thread.Sleep(900);
            var after = GetMemorySnapshot();
            var message = BuildResultMessage(before, after, trimResult, options);

            TryWriteLog(message);

            if (!options.Silent)
            {
                MessageBoxW(IntPtr.Zero, message, AppTitle, MessageBoxOk | MessageBoxIconInformation | MessageBoxSetForeground);
            }

            return 0;
        }
        catch (Exception ex)
        {
            var message = "内存清理失败。\n\n" + ex.Message;
            TryWriteLog(message);

            if (!options.Silent)
            {
                MessageBoxW(IntPtr.Zero, message, AppTitle, MessageBoxOk | MessageBoxIconError | MessageBoxSetForeground);
            }

            return 1;
        }
    }

    private static TrimResult TrimProcesses(Options options)
    {
        var result = new TrimResult();
        var currentPid = Environment.ProcessId;
        var currentSessionId = SafeSessionId(Process.GetCurrentProcess());
        var minWorkingSetBytes = (options.Aggressive ? 16L : 64L) * BytesPerMb;

        foreach (var process in Process.GetProcesses().OrderByDescending(SafeWorkingSet))
        {
            try
            {
                var pid = process.Id;
                var workingSet = SafeWorkingSet(process);

                if (ShouldSkipProcess(process, currentPid, currentSessionId, minWorkingSetBytes, options, workingSet))
                {
                    result.Skipped++;
                    continue;
                }

                if (options.DryRun)
                {
                    result.Trimmed++;
                    result.RequestedWorkingSetBytes += workingSet;
                    continue;
                }

                if (TrimProcessWorkingSet(pid))
                {
                    result.Trimmed++;
                    result.RequestedWorkingSetBytes += workingSet;
                }
                else
                {
                    result.Failed++;
                }
            }
            catch
            {
                result.Failed++;
            }
            finally
            {
                process.Dispose();
            }
        }

        return result;
    }

    private static bool ShouldSkipProcess(
        Process process,
        int currentPid,
        int currentSessionId,
        long minWorkingSetBytes,
        Options options,
        long workingSet)
    {
        if (process.Id <= 4 || process.Id == currentPid)
        {
            return true;
        }

        if (workingSet < minWorkingSetBytes)
        {
            return true;
        }

        if (!options.Aggressive && CoreProcessNames.Contains(process.ProcessName))
        {
            return true;
        }

        if (!options.Aggressive)
        {
            var sessionId = SafeSessionId(process);
            if (sessionId == 0 || (currentSessionId >= 0 && sessionId != currentSessionId))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TrimProcessWorkingSet(int pid)
    {
        var handle = OpenProcess(ProcessSetQuota | ProcessQueryLimitedInformation, false, (uint)pid);
        if (handle == IntPtr.Zero)
        {
            handle = OpenProcess(ProcessSetQuota | ProcessQueryInformation, false, (uint)pid);
        }

        if (handle == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return EmptyWorkingSet(handle);
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static MemorySnapshot GetMemorySnapshot()
    {
        var status = new MemoryStatusEx();
        if (!GlobalMemoryStatusEx(status))
        {
            throw new InvalidOperationException("GlobalMemoryStatusEx failed. Win32 error: " + Marshal.GetLastWin32Error());
        }

        return new MemorySnapshot(
            TotalMb: status.ullTotalPhys / (double)BytesPerMb,
            AvailableMb: status.ullAvailPhys / (double)BytesPerMb,
            MemoryLoadPercent: status.dwMemoryLoad);
    }

    private static string BuildResultMessage(MemorySnapshot before, MemorySnapshot after, TrimResult result, Options options)
    {
        var gainedMb = after.AvailableMb - before.AvailableMb;
        var shownGainMb = Math.Max(0, gainedMb);
        var mode = options.Aggressive ? "强力" : "安全";
        if (options.DryRun)
        {
            mode += " 模拟运行";
        }

        var builder = new StringBuilder();
        builder.AppendLine("一键释放内存已完成。");
        builder.AppendLine();
        builder.AppendLine("模式：" + mode);
        builder.AppendLine("已请求回收的进程：" + result.Trimmed.ToString("N0"));
        builder.AppendLine("已跳过的进程：" + result.Skipped.ToString("N0"));
        builder.AppendLine("无权限访问的进程：" + result.Failed.ToString("N0"));
        builder.AppendLine("请求回收的工作集：" + (result.RequestedWorkingSetBytes / (double)BytesPerMb).ToString("N0") + " MB");
        builder.AppendLine();
        builder.AppendLine("回收前可用内存：" + before.AvailableMb.ToString("N0") + " MB");
        builder.AppendLine("回收后可用内存：" + after.AvailableMb.ToString("N0") + " MB");
        builder.AppendLine("可见释放：" + shownGainMb.ToString("N0") + " MB");
        builder.AppendLine("内存占用：" + before.MemoryLoadPercent + "% -> " + after.MemoryLoadPercent + "%");
        builder.AppendLine();
        builder.AppendLine("没有关闭任何程序。切回大型软件时，Windows 可能会重新加载部分数据。");
        builder.AppendLine("如果电脑仍然卡顿，请关闭占内存较高的软件或重启。");
        return builder.ToString();
    }

    private static long SafeWorkingSet(Process process)
    {
        try
        {
            return process.WorkingSet64;
        }
        catch
        {
            return 0;
        }
    }

    private static int SafeSessionId(Process process)
    {
        try
        {
            return process.SessionId;
        }
        catch
        {
            return -1;
        }
    }

    private static void TryWriteLog(string message)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OneClickMemoryCleaner");
            Directory.CreateDirectory(dir);
            File.WriteAllText(
                Path.Combine(dir, "last-run.txt"),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + message,
                Encoding.UTF8);
        }
        catch
        {
            // Logging must never block the cleanup action.
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EmptyWorkingSet(IntPtr processHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatusEx buffer);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    private sealed class Options
    {
        public bool Aggressive { get; private init; }
        public bool Silent { get; private init; }
        public bool DryRun { get; private init; }

        public static Options Parse(string[] args)
        {
            return new Options
            {
                Aggressive = args.Any(IsAggressiveArg),
                Silent = args.Any(IsSilentArg),
                DryRun = args.Any(IsDryRunArg)
            };
        }

        private static bool IsAggressiveArg(string arg)
        {
            return string.Equals(arg, "/aggressive", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "--aggressive", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsSilentArg(string arg)
        {
            return string.Equals(arg, "/silent", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "--silent", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsDryRunArg(string arg)
        {
            return string.Equals(arg, "/dry-run", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "--dry-run", StringComparison.OrdinalIgnoreCase);
        }
    }

    private sealed class TrimResult
    {
        public int Trimmed { get; set; }
        public int Skipped { get; set; }
        public int Failed { get; set; }
        public long RequestedWorkingSetBytes { get; set; }
    }

    private readonly record struct MemorySnapshot(double TotalMb, double AvailableMb, uint MemoryLoadPercent);

    [StructLayout(LayoutKind.Sequential)]
    private sealed class MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;

        public MemoryStatusEx()
        {
            dwLength = (uint)Marshal.SizeOf(typeof(MemoryStatusEx));
        }
    }
}
