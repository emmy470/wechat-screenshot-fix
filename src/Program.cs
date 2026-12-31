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
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            StartupOptions options;
            string error;
            if (!StartupOptions.TryParse(args, out options, out error))
            {
                MessageBox.Show(error + "\r\n\r\n" + StartupOptions.Usage, Application.ProductName,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
            }

            if (options.HelpRequested)
            {
                MessageBox.Show(StartupOptions.Usage, Application.ProductName,
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            bool createdNew;
            using (var instanceMutex = new Mutex(false, @"Local\WeChatShotFix.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                WeixinSettings settings = WeixinSettings.CreateDefault();
                var launcher = new WeixinLauncher(options.ExplicitWeixinPath, settings: settings);
                using (var context = new TrayApplicationContext(launcher, settings))
                {
                    context.LaunchAtStartup();
                    Application.Run(context);
                }
            }

            return 0;
        }
    }
}
