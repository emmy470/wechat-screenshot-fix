using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;

namespace StartWechatTray
{
    internal interface IWeixinLauncher
    {
        WeixinState GetState();
        LaunchResult Launch();
    }

    internal enum WeixinState
    {
        Stopped,
        Running,
        Unknown
    }

    internal enum LaunchOutcome
    {
        Started,
        AlreadyRunning,
        InvalidPath,
        NotFound,
        Failed
    }

    internal sealed class LaunchResult
    {
        internal LaunchResult(LaunchOutcome outcome, string errorMessage = null)
        {
            Outcome = outcome;
            ErrorMessage = errorMessage;
        }

        internal LaunchOutcome Outcome { get; private set; }
        internal string ErrorMessage { get; private set; }
    }

    internal sealed class WeixinLauncher : IWeixinLauncher
    {
        private readonly string explicitPath;
        private readonly Func<bool> runningProbe;
        private readonly WeixinSettings settings;

        internal WeixinLauncher(string explicitPath, Func<bool> runningProbe = null, WeixinSettings settings = null)
        {
            this.explicitPath = explicitPath;
            this.runningProbe = runningProbe ?? IsRunningInCurrentSession;
            this.settings = settings;
        }

        private static bool IsRunningInCurrentSession()
        {
            int sessionId;
            using (Process current = Process.GetCurrentProcess())
            {
                sessionId = current.SessionId;
            }

            Process[] processes = Process.GetProcessesByName("Weixin");
            try
            {
                return processes.Any(process => process.SessionId == sessionId);
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }
        }

        public WeixinState GetState()
        {
            try
            {
                return runningProbe() ? WeixinState.Running : WeixinState.Stopped;
            }
            catch (InvalidOperationException)
            {
                return WeixinState.Unknown;
            }
            catch (Win32Exception)
            {
                return WeixinState.Unknown;
            }
            catch (SecurityException)
            {
                return WeixinState.Unknown;
            }
        }

        private LaunchResult CheckRunning()
        {
            switch (GetState())
            {
                case WeixinState.Running:
                    return new LaunchResult(LaunchOutcome.AlreadyRunning);
                case WeixinState.Unknown:
                    return new LaunchResult(LaunchOutcome.Failed,
                        "暂时无法确认当前登录会话的微信状态。请稍后从托盘重试。");
                default:
                    return null;
            }
        }

        public LaunchResult Launch()
        {
            LaunchResult existing = CheckRunning();
            if (existing != null)
            {
                return existing;
            }

            // Precedence: --wechat or environment variable (folded into explicitPath by
            // StartupOptions), then the path saved from the tray menu, then auto-detection.
            string configuredPath = explicitPath;
            bool fromSettings = false;
            if (configuredPath == null && settings != null)
            {
                configuredPath = settings.LoadWeixinPath();
                fromSettings = configuredPath != null;
            }

            string executablePath = configuredPath == null
                ? WeixinLocator.Find()
                : WeixinLocator.ResolveFile(configuredPath);

            if (executablePath == null)
            {
                if (configuredPath != null)
                {
                    string guidance = fromSettings
                        ? "请在托盘菜单「设置微信路径...」中重新选择 Weixin.exe。"
                        : "请检查 --wechat 参数或环境变量，或在托盘菜单「设置微信路径...」中重新选择。";
                    return new LaunchResult(LaunchOutcome.InvalidPath,
                        "指定的微信路径无效。\r\n" + configuredPath +
                        "\r\n\r\n请确认文件名为 Weixin.exe。" + guidance);
                }

                return new LaunchResult(LaunchOutcome.NotFound,
                    "未找到微信。请安装微信后从托盘重试，或在托盘菜单「设置微信路径...」中选择 Weixin.exe，或使用 --wechat 指定 Weixin.exe 的完整路径。");
            }

            return CheckRunning() ?? Start(executablePath);
        }

        private static LaunchResult Start(string executablePath)
        {
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo(executablePath)
                {
                    WorkingDirectory = Path.GetDirectoryName(executablePath),
                    UseShellExecute = false
                };

                using (Process process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        return new LaunchResult(LaunchOutcome.Failed, "Windows 未返回微信启动结果。\r\n" + executablePath);
                    }
                }

                return new LaunchResult(LaunchOutcome.Started);
            }
            catch (Exception exception)
            {
                if (exception is Win32Exception || exception is InvalidOperationException ||
                    exception is IOException || exception is UnauthorizedAccessException || exception is SecurityException)
                {
                    return new LaunchResult(LaunchOutcome.Failed,
                        "微信启动失败。\r\n" + exception.Message + "\r\n\r\n" + executablePath);
                }

                throw;
            }
        }
    }
}
