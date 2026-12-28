using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace StartWechatTray
{
    internal interface IWeixinLauncher
    {
        bool IsRunning();

        LaunchResult Launch();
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
        internal LaunchResult(LaunchOutcome outcome, string executablePath, string errorMessage)
        {
            Outcome = outcome;
            ExecutablePath = executablePath;
            ErrorMessage = errorMessage;
        }

        internal LaunchOutcome Outcome { get; private set; }

        internal string ExecutablePath { get; private set; }

        internal string ErrorMessage { get; private set; }
    }

    internal sealed class WeixinLauncher : IWeixinLauncher
    {
        private const string ProcessName = "Weixin";
        private readonly string explicitPath;
        private readonly WeixinLocator locator;
        private readonly Func<bool> runningProbe;

        internal WeixinLauncher(string explicitPath, WeixinLocator locator)
            : this(explicitPath, locator, null)
        {
        }

        internal WeixinLauncher(string explicitPath, WeixinLocator locator, Func<bool> runningProbe)
        {
            this.explicitPath = explicitPath;
            this.locator = locator;
            this.runningProbe = runningProbe;
        }

        public bool IsRunning()
        {
            if (runningProbe != null)
            {
                return runningProbe();
            }

            Process[] processes;
            try
            {
                processes = Process.GetProcessesByName(ProcessName);
            }
            catch (InvalidOperationException)
            {
                return false;
            }

            try
            {
                return processes.Length > 0;
            }
            finally
            {
                foreach (Process process in processes)
                {
                    process.Dispose();
                }
            }
        }

        public LaunchResult Launch()
        {
            if (IsRunning())
            {
                return new LaunchResult(LaunchOutcome.AlreadyRunning, null, null);
            }

            string executablePath = null;
            if (explicitPath != null)
            {
                if (!WeixinLocator.TryNormalizeExecutablePath(explicitPath, out executablePath))
                {
                    return new LaunchResult(
                        LaunchOutcome.InvalidPath,
                        null,
                        "指定的微信程序无效：\r\n" + explicitPath +
                        "\r\n\r\n请确认路径存在，且文件名是 Weixin.exe。\r\n" +
                        "也可以通过 START_WECHAT_TRAY_WEIXIN 环境变量指定安装路径。");
                }
            }
            else
            {
                try
                {
                    if (!locator.TryFind(out executablePath))
                    {
                        return new LaunchResult(
                            LaunchOutcome.NotFound,
                            null,
                            "没有找到已安装的微信 4.x（Weixin.exe）。\r\n\r\n" +
                            "请先安装微信，或带 --wechat 参数启动本应用并指定 Weixin.exe 的完整路径。\r\n" +
                            "程序会继续留在托盘，可右键退出。");
                    }
                }
                catch (Exception exception)
                {
                    return new LaunchResult(
                        LaunchOutcome.Failed,
                        null,
                        "查找微信安装位置时出错：\r\n" + exception.Message);
                }
            }

            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = executablePath;
                startInfo.WorkingDirectory = Path.GetDirectoryName(executablePath);
                startInfo.UseShellExecute = true;

                Process process = Process.Start(startInfo);
                if (process == null)
                {
                    return new LaunchResult(
                        LaunchOutcome.Failed,
                        executablePath,
                        "Windows 没有返回已启动的微信进程。\r\n\r\n" + executablePath);
                }

                process.Dispose();
                return new LaunchResult(LaunchOutcome.Started, executablePath, null);
            }
            catch (Exception exception)
            {
                if (exception is Win32Exception ||
                    exception is InvalidOperationException ||
                    exception is FileNotFoundException ||
                    exception is UnauthorizedAccessException)
                {
                    return new LaunchResult(
                        LaunchOutcome.Failed,
                        executablePath,
                        "启动微信失败：\r\n" + exception.Message + "\r\n\r\n" + executablePath);
                }

                throw;
            }
        }
    }
}
