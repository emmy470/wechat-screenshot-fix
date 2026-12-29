using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace StartWechatTray.Tests
{
    internal sealed class FakeLauncher : IWeixinLauncher
    {
        internal bool Running { get; set; }

        internal int LaunchCalls { get; private set; }

        public WeixinState GetState()
        {
            return Running ? WeixinState.Running : WeixinState.Stopped;
        }

        public LaunchResult Launch()
        {
            LaunchCalls++;
            if (Running)
            {
                return new LaunchResult(LaunchOutcome.AlreadyRunning);
            }

            Running = true;
            return new LaunchResult(LaunchOutcome.Started);
        }
    }

    internal static class SmokeTests
    {
        private static int failureCount;

        [STAThread]
        private static int Main()
        {
            Run("parse separate --wechat value", TestParseSeparateValue);
            Run("parse --wechat=value", TestParseEqualsValue);
            Run("reject malformed arguments", TestRejectMalformedArguments);
            Run("help uses the running file name", TestHelp);
            Run("resolve command-line and environment priority", TestEnvironmentOverride);
            Run("normalize explicit executable path", TestNormalizeExecutablePath);
            Run("resolve registry paths with quotes, commas and icon indexes", TestRegistryPath);
            Run("launch explicit executable and honor running state", TestExplicitLaunch);
            Run("skip launch if Weixin starts during lookup", TestConcurrentStart);
            Run("retry after an unavailable process list", TestUnavailableStatus);
            Run("create tray icon", TestTrayIcon);
            Run("tray menu disables duplicate launches and offers the disclaimer", TestTrayLifecycle);
            Run("filter Qt windows and build capture-fix payload", TestCaptureFixPayload);

            Console.WriteLine();
            Console.WriteLine(failureCount == 0
                ? "All smoke tests passed."
                : failureCount + " smoke test(s) failed.");
            return failureCount == 0 ? 0 : 1;
        }

        private static void TestParseSeparateValue()
        {
            StartupOptions options;
            string error;
            string path = @"D:\Apps With Spaces\Weixin\Weixin.exe";
            Assert(StartupOptions.TryParse(new string[] { "--wechat", path }, out options, out error), error);
            Assert(options.ExplicitWeixinPath == path, "Path was not preserved.");
            Assert(!options.HelpRequested, "Help should not be requested.");
        }

        private static void TestParseEqualsValue()
        {
            StartupOptions options;
            string error;
            string path = @"C:\Apps\Weixin\Weixin.exe";
            Assert(StartupOptions.TryParse(new string[] { "--wechat=" + path }, out options, out error), error);
            Assert(options.ExplicitWeixinPath == path, "Path was not preserved.");
        }

        private static void TestRejectMalformedArguments()
        {
            StartupOptions options;
            string error;
            Assert(!StartupOptions.TryParse(new string[] { "--wechat" }, out options, out error), "Missing value accepted.");
            Assert(!StartupOptions.TryParse(new string[] { "--wechat", "--help" }, out options, out error), "Help parsed as a path.");
            Assert(!StartupOptions.TryParse(new string[] { "--wechat", "--wechat=example" }, out options, out error), "Option parsed as a path.");
            Assert(!StartupOptions.TryParse(new string[] { "--wechat=" }, out options, out error), "Empty value accepted.");
            Assert(!StartupOptions.TryParse(new string[] { "--unknown" }, out options, out error), "Unknown option accepted.");
            Assert(!StartupOptions.TryParse(
                new string[] { "--wechat", @"C:\A\Weixin.exe", "--wechat", @"C:\B\Weixin.exe" },
                out options,
                out error), "Duplicate option accepted.");
        }

        private static void TestHelp()
        {
            StartupOptions options;
            string error;
            foreach (string flag in new[] { "--help", "-h", "/?" })
            {
                Assert(StartupOptions.TryParse(new[] { flag }, out options, out error) && options.HelpRequested, flag);
            }

            Assert(StartupOptions.Usage.Contains(Path.GetFileName(Application.ExecutablePath)), "Wrong executable in help.");
        }

        private static void TestEnvironmentOverride()
        {
            string original = Environment.GetEnvironmentVariable("START_WECHAT_TRAY_WEIXIN");
            try
            {
                string path = @"C:\Env\Weixin.exe";
                Environment.SetEnvironmentVariable("START_WECHAT_TRAY_WEIXIN", path);
                StartupOptions options;
                string error;
                Assert(StartupOptions.TryParse(new string[0], out options, out error), error);
                Assert(options.ExplicitWeixinPath == path, "Environment override was not read.");
                string commandLine = @"D:\自定义 目录\Weixin.exe";
                Assert(StartupOptions.TryParse(new[] { "--wechat", commandLine }, out options, out error), error);
                Assert(options.ExplicitWeixinPath == commandLine, "Environment overrode the command line.");
                Environment.SetEnvironmentVariable(StartupOptions.PathVariable, "   ");
                Assert(StartupOptions.TryParse(new string[0], out options, out error), error);
                Assert(options.ExplicitWeixinPath == null, "Whitespace prevented automatic lookup.");
            }
            finally
            {
                Environment.SetEnvironmentVariable("START_WECHAT_TRAY_WEIXIN", original);
            }
        }

        private static void TestNormalizeExecutablePath()
        {
            string directory = AppDomain.CurrentDomain.BaseDirectory;
            string expected = Path.Combine(directory, "Weixin.exe");
            Assert(WeixinLocator.ResolveFile(" \"" + expected + "\" ") == expected, "Quoted path rejected.");
            Assert(WeixinLocator.ResolveFile(Application.ExecutablePath) == null, "Wrong executable name accepted.");
            Assert(WeixinLocator.ResolveFile(Path.Combine(directory, "missing", "Weixin.exe")) == null, "Missing file accepted.");
            Assert(WeixinLocator.ResolveFile("bad\0path") == null, "Invalid path accepted.");

            string previousDirectory = Environment.CurrentDirectory;
            try
            {
                Environment.CurrentDirectory = directory;
                Assert(WeixinLocator.ResolveFile("Weixin.exe") == expected, "Relative command-line path rejected.");
                Assert(WeixinLocator.ResolveFile("Weixin.exe", automatic: true) == null, "Relative registry path accepted.");
            }
            finally
            {
                Environment.CurrentDirectory = previousDirectory;
            }
        }

        private static void TestRegistryPath()
        {
            string directory = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "微信.exe, 目录");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "Weixin.exe");
            File.WriteAllBytes(path, new byte[0]);
            try
            {
                Assert(WeixinLocator.ResolveFile("\"" + path + "\"", automatic: true) == path, "Quoted App Paths value rejected.");
                Assert(WeixinLocator.ResolveDisplayIcon("\"" + path + "\",-10") == path, "Quoted icon path was truncated.");
                Assert(WeixinLocator.ResolveDisplayIcon(path + ", 0") == path, "Unquoted icon path was truncated.");
                Assert(WeixinLocator.ResolveDisplayIcon(path) == path, "Comma in directory was treated as an icon index.");
                Assert(WeixinLocator.ResolveDisplayIcon(path + ",other") == null, "Invalid icon suffix accepted.");
            }
            finally
            {
                File.Delete(path);
                Directory.Delete(directory);
            }
        }

        private static void TestTrayIcon()
        {
            using (Icon icon = TrayIconFactory.Create())
            {
                Assert(icon != null, "No icon returned.");
                Assert(icon.Width > 0 && icon.Height > 0, "Icon has no pixels.");
            }
        }

        private static void TestExplicitLaunch()
        {
            string testDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string fakeExecutable = Path.Combine(testDirectory, "Weixin.exe");
            string marker = Path.Combine(testDirectory, "fake-weixin-launched.marker");
            Assert(File.Exists(fakeExecutable), "Fake Weixin.exe was not built.");
            File.Delete(marker);

            WeixinLauncher launcher = new WeixinLauncher(fakeExecutable, () => false);
            LaunchResult started = launcher.Launch();
            Assert(started.Outcome == LaunchOutcome.Started, "Expected Started, got " + started.Outcome + ": " + started.ErrorMessage);

            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (!File.Exists(marker) && DateTime.UtcNow < deadline)
            {
                System.Threading.Thread.Sleep(50);
            }
            Assert(File.Exists(marker), "Fake Weixin.exe did not run.");

            WeixinLauncher running = new WeixinLauncher(Path.Combine(testDirectory, "missing.exe"), () => true);
            Assert(running.Launch().Outcome == LaunchOutcome.AlreadyRunning, "Running instance should prevent another launch.");

            WeixinLauncher invalid = new WeixinLauncher(Path.Combine(testDirectory, "missing.exe"), () => false);
            Assert(invalid.Launch().Outcome == LaunchOutcome.InvalidPath, "Missing explicit path should be rejected.");
        }

        private static void TestConcurrentStart()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Weixin.exe");
            int probes = 0;
            var launcher = new WeixinLauncher(path, () => ++probes > 1);
            Assert(launcher.Launch().Outcome == LaunchOutcome.AlreadyRunning, "Concurrent launch was ignored.");
        }

        private static void TestUnavailableStatus()
        {
            bool available = false;
            var launcher = new WeixinLauncher(null, delegate
            {
                if (!available)
                {
                    throw new InvalidOperationException();
                }

                return true;
            });
            Assert(launcher.Launch().Outcome == LaunchOutcome.Failed, "Unknown status should defer launch.");
            available = true;
            Assert(launcher.Launch().Outcome == LaunchOutcome.AlreadyRunning, "Retry did not refresh status.");
        }

        private static void TestTrayLifecycle()
        {
            Application.EnableVisualStyles();
            var launcher = new FakeLauncher { Running = true };
            using (var context = new TrayApplicationContext(launcher))
            {
                NotifyIcon tray = context.TrayIcon;
                ContextMenuStrip menu = tray.ContextMenuStrip;
                ToolStripItem launch = menu.Items[0];
                ToolStripItem exit = menu.Items[menu.Items.Count - 1];
                Assert(tray.Visible && tray.Text == "截图隐藏取消程序", "Unexpected tray icon or title.");
                Assert(launch.Text == "启动微信" && exit.Text == "退出", "Unexpected menu entries.");
                Assert(menu.Items[1].Text == "关于与免责声明", "Missing disclaimer.");

                context.LaunchAtStartup();
                Assert(!launch.Enabled, "Launch must be disabled while Weixin runs.");
                launch.PerformClick();
                Assert(launcher.LaunchCalls == 1, "A disabled menu item started Weixin.");

                launcher.Running = false;
                menu.Opening += (sender, args) => args.Cancel = true;
                menu.Show(Point.Empty);
                Assert(launch.Enabled, "Menu failed to refresh after Weixin exited.");
                launch.PerformClick();
                Assert(launcher.Running && launcher.LaunchCalls == 2 && !launch.Enabled, "Launch did not update the menu.");

                bool exited = false;
                context.ThreadExit += delegate { exited = true; };
                exit.PerformClick();
                Assert(exited && !tray.Visible, "Exit did not stop the context and hide the icon.");
            }
        }

        private static void TestCaptureFixPayload()
        {
            Assert(WdaCaptureFix.IsTargetWindowClass("Qt51514QWindowIcon"), "Main window class rejected.");
            Assert(WdaCaptureFix.IsTargetWindowClass("Qt51519QWindowIcon"), "Chat window class rejected.");
            Assert(!WdaCaptureFix.IsTargetWindowClass("Chrome_WidgetWin_1"), "Non-Qt window accepted.");
            Assert(!WdaCaptureFix.IsTargetWindowClass(null), "Null class accepted.");
            Assert(!WdaCaptureFix.IsTargetWindowClass("Base_PowerMessageWindow"), "Message window accepted.");

            IntPtr function = new IntPtr(0x1122334455667788L);
            byte[] payload = WdaCaptureFix.BuildPayload(function);
            Assert(payload.Length == 23, "Unexpected payload length.");
            Assert(payload[0] == 0x48 && payload[1] == 0xB8, "mov rax opcode missing.");
            for (int i = 0; i < 8; i++)
            {
                byte expected = (byte)((0x1122334455667788L >> (8 * i)) & 0xFF);
                Assert(payload[2 + i] == expected, "Function address byte mismatch at " + i);
            }
            Assert(payload[payload.Length - 1] == 0xC3, "ret instruction missing.");
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception exception)
            {
                failureCount++;
                Console.WriteLine("[FAIL] " + name + ": " + exception.Message);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message ?? "Assertion failed.");
            }
        }
    }
}
