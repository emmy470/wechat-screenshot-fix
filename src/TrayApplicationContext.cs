using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace StartWechatTray
{
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly IWeixinLauncher launcher;
        private readonly ContextMenuStrip trayMenu;
        private readonly ToolStripMenuItem launchItem;
        private readonly Icon ownedIcon;
        private bool disposed;

        internal TrayApplicationContext(IWeixinLauncher launcher)
        {
            if (launcher == null)
            {
                throw new ArgumentNullException("launcher");
            }

            this.launcher = launcher;
            ownedIcon = TrayIconFactory.Create();
            launchItem = new ToolStripMenuItem("启动微信", null, LaunchItemClick);
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add(launchItem);
            trayMenu.Items.Add("关于与免责声明", null, ShowAbout);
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
        }

        internal NotifyIcon TrayIcon { get; private set; }

        internal void LaunchAtStartup()
        {
            LaunchWeixin(false);
        }

        private void TrayMenuOpening(object sender, CancelEventArgs args)
        {
            launchItem.Enabled = launcher.GetState() != WeixinState.Running;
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

        private static void ShowAbout(object sender, EventArgs args)
        {
            string message = Application.ProductName + "  v" + Application.ProductVersion + "\r\n" +
                "第三方开源工具，功能限于启动微信和管理托盘。窗口能否出现在截图中由 Windows 和微信决定。\r\n\r\n" +
                "请在获得授权的设备和账号上使用，遵守适用法律和微信服务协议，尊重他人隐私。\r\n\r\n" +
                "软件按原样提供。系统或微信更新可能影响兼容性。在适用法律允许的范围内，作者及版权人依 MIT 许可证免于承担担保和赔偿责任。\r\n\r\n" +
                "MIT License  © 2026 Kingsley";
            MessageBox.Show(message, "关于与免责声明", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
                TrayIcon.Visible = false;
                TrayIcon.Dispose();
                trayMenu.Dispose();
                ownedIcon.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
