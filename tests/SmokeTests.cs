using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace StartWechatTray.Tests
{
    internal sealed class FakeLauncher : IWeixinLauncher
    {
        internal bool Running { get; set; }

        internal int LaunchCalls { get; private set; }

        public bool IsRunning()
        {
            return Running;
        }

        public LaunchResult Launch()
        {
            LaunchCalls++;
            if (Running)
            {
                return new LaunchResult(LaunchOutcome.AlreadyRunning, null, null);
            }

            Running = true;
            return new LaunchResult(LaunchOutcome.Started, @"C:\Test\Weixin.exe", null);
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
            Run("read environment override", TestEnvironmentOverride);
            Run("normalize explicit executable path", TestNormalizeExecutablePath);
            Run("launch explicit executable and honor running state", TestExplicitLaunch);
            Run("create tray icon", TestTrayIcon);
            Run("tray menu launches once and exit disposes icon", TestTrayLifecycle);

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
            Assert(StartupOptions.Usage.Contains("截图隐藏取消程序.exe"), "Usage does not show the product executable name.");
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
            Assert(!StartupOptions.TryParse(new string[] { "--wechat=" }, out options, out error), "Empty value accepted.");
            Assert(!StartupOptions.TryParse(new string[] { "--unknown" }, out options, out error), "Unknown option accepted.");
            Assert(!StartupOptions.TryParse(
                new string[] { "--wechat", @"C:\A\Weixin.exe", "--wechat", @"C:\B\Weixin.exe" },
                out options,
                out error), "Duplicate option accepted.");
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
            }
            finally
            {
                Environment.SetEnvironmentVariable("START_WECHAT_TRAY_WEIXIN", original);
            }
        }

        private static void TestNormalizeExecutablePath()
        {
            string directory = Path.Combine(Path.GetTempPath(), "StartWechatTrayTests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                string expected = Path.Combine(directory, "Weixin.exe");
                File.WriteAllBytes(expected, new byte[] { 0 });
                string normalized;
                Assert(WeixinLocator.TryNormalizeExecutablePath(" \"" + expected + "\" ", out normalized), "Valid path rejected.");
                Assert(string.Equals(normalized, expected, StringComparison.OrdinalIgnoreCase), "Path was not normalized.");

                string wrongName = Path.Combine(directory, "Other.exe");
                File.WriteAllBytes(wrongName, new byte[] { 0 });
                Assert(!WeixinLocator.TryNormalizeExecutablePath(wrongName, out normalized), "Wrong executable name accepted.");
                Assert(!WeixinLocator.TryNormalizeExecutablePath(Path.Combine(directory, "Missing.exe"), out normalized), "Missing file accepted.");
                Assert(!WeixinLocator.TryNormalizeExecutablePath("bad\0path", out normalized), "Invalid path accepted.");
            }
            finally
            {
                Directory.Delete(directory, true);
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

            WeixinLauncher launcher = new WeixinLauncher(
                fakeExecutable,
                new WeixinLocator(),
                delegate { return false; });
            LaunchResult started = launcher.Launch();
            Assert(started.Outcome == LaunchOutcome.Started, "Expected Started, got " + started.Outcome + ": " + started.ErrorMessage);

            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (!File.Exists(marker) && DateTime.UtcNow < deadline)
            {
                System.Threading.Thread.Sleep(50);
            }
            Assert(File.Exists(marker), "Fake Weixin.exe did not run.");

            WeixinLauncher running = new WeixinLauncher(
                Path.Combine(testDirectory, "missing.exe"),
                new WeixinLocator(),
                delegate { return true; });
            Assert(running.Launch().Outcome == LaunchOutcome.AlreadyRunning, "Running instance should prevent another launch.");

            WeixinLauncher invalid = new WeixinLauncher(
                Path.Combine(testDirectory, "missing.exe"),
                new WeixinLocator(),
                delegate { return false; });
            Assert(invalid.Launch().Outcome == LaunchOutcome.InvalidPath, "Missing explicit path should be rejected.");
        }

        private static void TestTrayLifecycle()
        {
            Application.EnableVisualStyles();
            FakeLauncher launcher = new FakeLauncher();
            TrayApplicationContext context = new TrayApplicationContext(launcher);
            Assert(context.IsTrayVisible, "Tray icon should be visible.");
            Assert(context.ApplicationTitle == "截图隐藏取消程序", "Application title differs.");
            Assert(context.LaunchMenuText == "启动微信", "Launch menu label differs.");
            Assert(context.ExitMenuText == "退出", "Exit menu label differs.");

            InvokePrivate(context, "LaunchItemClick");
            Assert(launcher.LaunchCalls == 1, "Launch menu did not call launcher.");
            Assert(launcher.Running, "Fake launcher should now be running.");

            InvokePrivate(context, "LaunchItemClick");
            Assert(launcher.LaunchCalls == 2, "Second click was not delegated.");
            Assert(launcher.IsRunning(), "Running instance should be detected.");

            InvokePrivate(context, "ExitItemClick");
            Assert(!context.IsTrayVisible, "Exit should hide and dispose the tray icon.");
            context.Dispose();
        }

        private static void InvokePrivate(object target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert(method != null, "Missing method: " + methodName);
            method.Invoke(target, new object[] { null, EventArgs.Empty });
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
                Exception cause = exception is TargetInvocationException && exception.InnerException != null
                    ? exception.InnerException
                    : exception;
                Console.WriteLine("[FAIL] " + name + ": " + cause.Message);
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
