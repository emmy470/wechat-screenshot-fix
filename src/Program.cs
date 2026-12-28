using System;
using System.Threading;
using System.Windows.Forms;

namespace StartWechatTray
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            StartupOptions options;
            string error;
            if (!StartupOptions.TryParse(args, out options, out error))
            {
                MessageBox.Show(
                    error + "\r\n\r\n" + StartupOptions.Usage,
                    "截图隐藏取消程序",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 2;
            }

            if (options.HelpRequested)
            {
                MessageBox.Show(
                    StartupOptions.Usage,
                    "截图隐藏取消程序",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return 0;
            }

            bool createdNew;
            using (Mutex instanceMutex = new Mutex(
                true,
                @"Local\JietuYincangQuxiaoChengxu.SingleInstance",
                out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                WeixinLauncher launcher = new WeixinLauncher(
                    options.ExplicitWeixinPath,
                    new WeixinLocator());

                using (TrayApplicationContext context = new TrayApplicationContext(launcher))
                {
                    context.LaunchAtStartup();
                    Application.Run(context);
                }

                GC.KeepAlive(instanceMutex);
            }

            return 0;
        }
    }
}
