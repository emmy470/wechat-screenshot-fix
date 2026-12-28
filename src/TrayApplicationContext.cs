using System;
using System.Drawing;
using System.Windows.Forms;

namespace StartWechatTray
{
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private const string AppTitle = "截图隐藏取消程序";
        private readonly IWeixinLauncher launcher;
        private readonly NotifyIcon notifyIcon;
        private readonly ContextMenuStrip trayMenu;
        private readonly ToolStripMenuItem launchItem;
        private readonly ToolStripMenuItem exitItem;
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

            trayMenu = new ContextMenuStrip();
            launchItem = new ToolStripMenuItem("启动微信");
            exitItem = new ToolStripMenuItem("退出");
            launchItem.Click += LaunchItemClick;
            exitItem.Click += ExitItemClick;
            trayMenu.Items.Add(launchItem);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add(exitItem);
            trayMenu.Opening += TrayMenuOpening;

            notifyIcon = new NotifyIcon();
            notifyIcon.Icon = ownedIcon;
            notifyIcon.Text = AppTitle;
            notifyIcon.ContextMenuStrip = trayMenu;
            notifyIcon.Visible = true;
        }

        internal void LaunchAtStartup()
        {
            ShowResult(launcher.Launch(), false);
        }

        internal void RequestExit()
        {
            ExitThread();
        }

        internal string LaunchMenuText
        {
            get { return launchItem.Text; }
        }

        internal string ApplicationTitle
        {
            get { return AppTitle; }
        }

        internal string ExitMenuText
        {
            get { return exitItem.Text; }
        }

        internal bool IsTrayVisible
        {
            get { return !disposed && notifyIcon.Visible; }
        }

        private void TrayMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            launchItem.Enabled = !launcher.IsRunning();
        }

        private void LaunchItemClick(object sender, EventArgs e)
        {
            ShowResult(launcher.Launch(), true);
        }

        private void ExitItemClick(object sender, EventArgs e)
        {
            ExitThread();
        }

        private void ShowResult(LaunchResult result, bool userInitiated)
        {
            switch (result.Outcome)
            {
                case LaunchOutcome.AlreadyRunning:
                    launchItem.Enabled = false;
                    return;

                case LaunchOutcome.Started:
                    launchItem.Enabled = false;
                    if (userInitiated)
                    {
                        notifyIcon.ShowBalloonTip(
                            2500,
                            AppTitle,
                            "微信已启动，本程序会继续驻留托盘。",
                            ToolTipIcon.Info);
                    }
                    return;

                default:
                    launchItem.Enabled = !launcher.IsRunning();
                    MessageBox.Show(
                        result.ErrorMessage,
                        AppTitle,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
            }
        }

        protected override void ExitThreadCore()
        {
            DisposeResources();
            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                DisposeResources();
            }

            base.Dispose(disposing);
        }

        private void DisposeResources()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            notifyIcon.Visible = false;
            notifyIcon.ContextMenuStrip = null;
            notifyIcon.Icon = null;
            notifyIcon.Dispose();
            trayMenu.Dispose();
            ownedIcon.Dispose();
        }
    }
}
