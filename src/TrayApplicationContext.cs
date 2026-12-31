using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace StartWechatTray
{
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly IWeixinLauncher launcher;
        private readonly WdaCaptureFix captureFix;
        private readonly WeixinSettings settings;
        private readonly ContextMenuStrip trayMenu;
        private readonly ToolStripMenuItem launchItem;
        private readonly ToolStripMenuItem settingsItem;
        private readonly ToolStripMenuItem clearSettingsItem;
        private readonly ToolStripMenuItem autoFixItem;
        private readonly Icon ownedIcon;
        private bool disposed;

        internal TrayApplicationContext(IWeixinLauncher launcher, WeixinSettings settings)
        {
            if (launcher == null)
            {
                throw new ArgumentNullException("launcher");
            }

            this.launcher = launcher;
            this.settings = settings;
            captureFix = new WdaCaptureFix();
            ownedIcon = TrayIconFactory.Create();
            launchItem = new ToolStripMenuItem("启动微信", null, LaunchItemClick);
            settingsItem = new ToolStripMenuItem("设置微信路径...", null, SettingsItemClick);
            clearSettingsItem = new ToolStripMenuItem("恢复自动查找", null, ClearSettingsItemClick)
            {
                Enabled = false
            };
            autoFixItem = new ToolStripMenuItem("自动清除截图隐藏", null, AutoFixItemClick)
            {
                Checked = true,
                CheckOnClick = false
            };
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add(launchItem);
            trayMenu.Items.Add(settingsItem);
            trayMenu.Items.Add(clearSettingsItem);
            trayMenu.Items.Add("关于与免责声明", null, ShowAbout);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(autoFixItem);
            trayMenu.Items.Add("立即清除一次", null, FixNowItemClick);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出", null, ExitItemClick);
            trayMenu.Opening += TrayMenuOpening;

            TrayIcon = new NotifyIcon
            {
                Text = Application.ProductName,
                Icon = ownedIcon,
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            captureFix.Start();
        }

        internal NotifyIcon TrayIcon { get; private set; }

        internal void LaunchAtStartup()
        {
            LaunchWeixin(false);
        }

        private void TrayMenuOpening(object sender, CancelEventArgs args)
        {
            launchItem.Enabled = launcher.GetState() != WeixinState.Running;
            clearSettingsItem.Enabled = settings != null && settings.LoadWeixinPath() != null;
        }

        private void LaunchItemClick(object sender, EventArgs args)
        {
            LaunchWeixin(true);
        }

        private void LaunchWeixin(bool userInitiated)
        {
            LaunchResult result = launcher.Launch();
            launchItem.Enabled = result.ErrorMessage != null;
            if (result.ErrorMessage != null)
            {
                MessageBox.Show(result.ErrorMessage, Application.ProductName,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (userInitiated && result.Outcome == LaunchOutcome.Started)
            {
                TrayIcon.ShowBalloonTip(2500, Application.ProductName, "已启动微信。", ToolTipIcon.Info);
            }
        }

        private void AutoFixItemClick(object sender, EventArgs args)
        {
            autoFixItem.Checked = !autoFixItem.Checked;
            captureFix.Enabled = autoFixItem.Checked;
        }

        private void FixNowItemClick(object sender, EventArgs args)
        {
            int count = captureFix.ClearOnce();
            string message = count > 0
                ? "已清除 " + count + " 个微信窗口的截图隐藏。"
                : "当前没有需要清除的微信窗口。";
            TrayIcon.ShowBalloonTip(2500, Application.ProductName, message, ToolTipIcon.Info);
        }

        private static void ShowAbout(object sender, EventArgs args)
        {
            string message = Application.ProductName + "  v" + Application.ProductVersion + "\r\n" +
                "第三方开源工具：自动或手动清除微信窗口的截图排除标志（WDA_EXCLUDEFROMCAPTURE），并支持启动微信和管理托盘。\r\n\r\n" +
                "请在获得授权的设备和账号上使用，仅用于截取本人聊天内容；绕过微信防护策略存在触发风控的风险，请自行评估并遵守微信服务协议。\r\n\r\n" +
                "软件按原样提供。系统或微信更新可能影响兼容性。在适用法律允许的范围内，作者及版权人依 MIT 许可证免于承担担保和赔偿责任。\r\n\r\n" +
                "MIT License  © 2026 Kingsley";
            MessageBox.Show(message, "关于与免责声明", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void SettingsItemClick(object sender, EventArgs args)
        {
            if (settings == null)
            {
                return;
            }

            string saved = settings.LoadWeixinPath();
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "选择 Weixin.exe";
                dialog.Filter = "微信主程序 (Weixin.exe)|Weixin.exe|可执行文件 (*.exe)|*.exe";
                dialog.CheckFileExists = true;
                dialog.CheckPathExists = true;
                dialog.Multiselect = false;
                string initialDirectory = FindInitialDirectory(saved);
                if (initialDirectory != null)
                {
                    dialog.InitialDirectory = initialDirectory;
                }

                if (!string.IsNullOrEmpty(saved))
                {
                    dialog.FileName = saved;
                }

                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                string resolved = WeixinLocator.ResolveFile(dialog.FileName);
                if (resolved == null)
                {
                    MessageBox.Show("请选择名为 Weixin.exe 的文件。", Application.ProductName,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                try
                {
                    settings.SaveWeixinPath(resolved);
                }
                catch (IOException exception)
                {
                    ShowSettingsError(exception);
                    return;
                }
                catch (UnauthorizedAccessException exception)
                {
                    ShowSettingsError(exception);
                    return;
                }

                string message = "已保存微信路径。";
                string environmentPath = Environment.GetEnvironmentVariable(StartupOptions.PathVariable);
                if (!string.IsNullOrWhiteSpace(environmentPath))
                {
                    message += "当前环境变量 " + StartupOptions.PathVariable + " 已设置，其优先级高于此处保存的路径。";
                }

                TrayIcon.ShowBalloonTip(2500, Application.ProductName, message, ToolTipIcon.Info);
            }
        }

        private void ClearSettingsItemClick(object sender, EventArgs args)
        {
            if (settings == null)
            {
                return;
            }

            try
            {
                settings.ClearWeixinPath();
            }
            catch (IOException exception)
            {
                ShowSettingsError(exception);
                return;
            }
            catch (UnauthorizedAccessException exception)
            {
                ShowSettingsError(exception);
                return;
            }

            string message = "已恢复自动查找微信路径。";
            string environmentPath = Environment.GetEnvironmentVariable(StartupOptions.PathVariable);
            if (!string.IsNullOrWhiteSpace(environmentPath))
            {
                message = "已清除保存的路径；当前环境变量 " + StartupOptions.PathVariable + " 仍然生效。";
            }

            TrayIcon.ShowBalloonTip(2500, Application.ProductName, message, ToolTipIcon.Info);
        }

        private static string FindInitialDirectory(string savedPath)
        {
            if (!string.IsNullOrEmpty(savedPath))
            {
                string directory = Path.GetDirectoryName(savedPath);
                if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
                {
                    return directory;
                }
            }

            string fallback = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Tencent\Weixin");
            return Directory.Exists(fallback) ? fallback : null;
        }

        private static void ShowSettingsError(Exception exception)
        {
            MessageBox.Show("保存微信路径失败。\r\n" + exception.Message, Application.ProductName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ExitItemClick(object sender, EventArgs args)
        {
            TrayIcon.Visible = false;
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !disposed)
            {
                disposed = true;
                captureFix.Dispose();
                TrayIcon.Visible = false;
                TrayIcon.Dispose();
                trayMenu.Dispose();
                ownedIcon.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
