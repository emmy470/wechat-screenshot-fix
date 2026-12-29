using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace StartWechatTray
{
    /// <summary>
    /// 清除微信顶层窗口的 WDA_EXCLUDEFROMCAPTURE (0x11) 截图排除标志。
    /// 外部进程直接调用 SetWindowDisplayAffinity 会被系统拒绝（ERROR_ACCESS_DENIED 5），
    /// 因此通过远程线程在窗口所属进程内执行一段 x64 代码清除标志。
    /// </summary>
    internal sealed class WdaCaptureFix : IDisposable
    {
        private const uint ProcessCreateThread = 0x0002;
        private const uint ProcessVmOperation = 0x0008;
        private const uint ProcessVmWrite = 0x0020;
        private const uint MemCommit = 0x1000;
        private const uint MemRelease = 0x8000;
        private const uint PageExecuteReadwrite = 0x40;
        private const uint WaitTimeoutMs = 3000;

        private Timer timer;
        private int ticking;
        private int clearedCount;

        internal WdaCaptureFix()
        {
            Enabled = true;
        }

        internal bool Enabled { get; set; }

        internal int ClearedCount
        {
            get { return Interlocked.CompareExchange(ref clearedCount, 0, 0); }
        }

        internal void Start()
        {
            if (timer == null)
            {
                timer = new Timer(TimerTick, null, TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(500));
            }
        }

        internal void Stop()
        {
            if (timer != null)
            {
                timer.Dispose();
                timer = null;
            }
        }

        internal int ClearOnce()
        {
            HashSet<uint> processIds = GetWeixinProcessIds();
            if (processIds.Count == 0)
            {
                return 0;
            }

            List<IntPtr> candidates = FindExcludedWindows(processIds);
            int count = 0;
            foreach (IntPtr hwnd in candidates)
            {
                try
                {
                    if (ClearWindow(hwnd))
                    {
                        count++;
                        Interlocked.Increment(ref clearedCount);
                    }
                }
                catch
                {
                    // 窗口关闭或权限不足时跳过该窗口，不影响其他窗口。
                }
            }

            return count;
        }

        internal static bool IsTargetWindowClass(string className)
        {
            return !string.IsNullOrEmpty(className)
                && className.StartsWith("Qt", StringComparison.Ordinal)
                && className.IndexOf("QWindowIcon", StringComparison.Ordinal) >= 0;
        }

        internal static byte[] BuildPayload(IntPtr functionAddress)
        {
            byte[] address = BitConverter.GetBytes(functionAddress.ToInt64());
            return new byte[]
            {
                0x48, 0xB8, address[0], address[1], address[2], address[3],
                address[4], address[5], address[6], address[7],
                0x31, 0xD2,
                0x48, 0x83, 0xEC, 0x28,
                0xFF, 0xD0,
                0x48, 0x83, 0xC4, 0x28,
                0xC3
            };
        }

        private void TimerTick(object state)
        {
            if (!Enabled || Interlocked.CompareExchange(ref ticking, 1, 0) != 0)
            {
                return;
            }

            try
            {
                ClearOnce();
            }
            catch
            {
                // 巡检为后台任务，吞掉瞬态异常。
            }
            finally
            {
                Interlocked.Exchange(ref ticking, 0);
            }
        }

        private static HashSet<uint> GetWeixinProcessIds()
        {
            HashSet<uint> ids = new HashSet<uint>();
            Process[] processes = Process.GetProcessesByName("Weixin");
            try
            {
                foreach (Process process in processes)
                {
                    ids.Add((uint)process.Id);
                }
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }

            return ids;
        }

        private static List<IntPtr> FindExcludedWindows(HashSet<uint> processIds)
        {
            List<IntPtr> result = new List<IntPtr>();
            EnumWindowsProc callback = delegate(IntPtr hWnd, IntPtr lParam)
            {
                uint processId;
                GetWindowThreadProcessId(hWnd, out processId);
                if (!processIds.Contains(processId) || !IsTargetWindowClass(GetWindowClassName(hWnd)))
                {
                    return true;
                }

                uint affinity;
                if (GetWindowDisplayAffinity(hWnd, out affinity) && affinity != 0)
                {
                    result.Add(hWnd);
                }

                return true;
            };

            EnumWindows(callback, IntPtr.Zero);
            GC.KeepAlive(callback);
            return result;
        }

        private static string GetWindowClassName(IntPtr hWnd)
        {
            StringBuilder builder = new StringBuilder(256);
            GetClassNameW(hWnd, builder, builder.Capacity);
            return builder.ToString();
        }

        private static bool ClearWindow(IntPtr hWnd)
        {
            IntPtr module = GetModuleHandleW("user32.dll");
            IntPtr function = module == IntPtr.Zero
                ? IntPtr.Zero
                : GetProcAddress(module, "SetWindowDisplayAffinity");
            if (function == IntPtr.Zero)
            {
                return false;
            }

            byte[] payload = BuildPayload(function);
            IntPtr process = OpenProcess(ProcessCreateThread | ProcessVmOperation | ProcessVmWrite, false, GetWindowProcessId(hWnd));
            if (process == IntPtr.Zero)
            {
                return false;
            }

            IntPtr memory = IntPtr.Zero;
            IntPtr thread = IntPtr.Zero;
            try
            {
                memory = VirtualAllocEx(process, IntPtr.Zero, (IntPtr)payload.Length, MemCommit, PageExecuteReadwrite);
                if (memory == IntPtr.Zero)
                {
                    return false;
                }

                IntPtr written;
                if (!WriteProcessMemory(process, memory, payload, payload.Length, out written) || written.ToInt64() != payload.Length)
                {
                    return false;
                }

                uint threadId;
                thread = CreateRemoteThread(process, IntPtr.Zero, UIntPtr.Zero, memory, hWnd, 0, out threadId);
                if (thread == IntPtr.Zero)
                {
                    return false;
                }

                if (WaitForSingleObject(thread, WaitTimeoutMs) != 0)
                {
                    return false;
                }

                uint exitCode;
                if (!GetExitCodeThread(thread, out exitCode) || exitCode == 0)
                {
                    return false;
                }

                uint affinity;
                return GetWindowDisplayAffinity(hWnd, out affinity) && affinity == 0;
            }
            finally
            {
                if (thread != IntPtr.Zero)
                {
                    CloseHandle(thread);
                }
                if (memory != IntPtr.Zero)
                {
                    VirtualFreeEx(process, memory, UIntPtr.Zero, MemRelease);
                }
                CloseHandle(process);
            }
        }

        private static uint GetWindowProcessId(IntPtr hWnd)
        {
            uint processId;
            GetWindowThreadProcessId(hWnd, out processId);
            return processId;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowDisplayAffinity(IntPtr hWnd, out uint dwAffinity);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr GetModuleHandleW(string lpModuleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, IntPtr dwSize, uint flAllocationType, uint flProtect);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out IntPtr lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateRemoteThread(IntPtr hProcess, IntPtr lpThreadAttributes, UIntPtr dwStackSize,
            IntPtr lpStartAddress, IntPtr lpParameter, uint dwCreationFlags, out uint lpThreadId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr hHandle, uint dwMilliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeThread(IntPtr hThread, out uint lpExitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool VirtualFreeEx(IntPtr hProcess, IntPtr lpAddress, UIntPtr dwSize, uint dwFreeType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        public void Dispose()
        {
            Stop();
        }
    }
}
