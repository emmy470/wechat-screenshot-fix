using System;

namespace StartWechatTray
{
    internal sealed class StartupOptions
    {
        internal const string Usage =
            "用法：\r\n" +
            "  StartWechatTray.exe\r\n" +
            "  StartWechatTray.exe --wechat \"D:\\Apps\\Weixin\\Weixin.exe\"\r\n\r\n" +
            "不带参数时自动查找已安装的微信 4.x（Weixin.exe）。\r\n" +
            "也可以把安装路径保存为 START_WECHAT_TRAY_WEIXIN 环境变量。";

        private StartupOptions()
        {
        }

        internal string ExplicitWeixinPath { get; private set; }

        internal bool HelpRequested { get; private set; }

        internal static bool TryParse(string[] args, out StartupOptions options, out string error)
        {
            options = new StartupOptions();
            error = null;

            if (args == null)
            {
                return true;
            }

            for (int index = 0; index < args.Length; index++)
            {
                string argument = args[index] ?? string.Empty;
                if (argument == "--help" || argument == "-h" || argument == "/?")
                {
                    options.HelpRequested = true;
                    return true;
                }

                string path = null;
                if (argument.Equals("--wechat", StringComparison.OrdinalIgnoreCase))
                {
                    if (index + 1 >= args.Length)
                    {
                        error = "--wechat 后缺少 Weixin.exe 的路径。";
                        return false;
                    }

                    path = args[++index];
                }
                else if (argument.StartsWith("--wechat=", StringComparison.OrdinalIgnoreCase))
                {
                    path = argument.Substring("--wechat=".Length);
                }
                else
                {
                    error = "无法识别参数：" + argument;
                    return false;
                }

                if (string.IsNullOrWhiteSpace(path))
                {
                    error = "--wechat 的路径不能为空。";
                    return false;
                }

                if (options.ExplicitWeixinPath != null)
                {
                    error = "--wechat 只能指定一次。";
                    return false;
                }

                options.ExplicitWeixinPath = path;
            }

            if (options.ExplicitWeixinPath == null)
            {
                options.ExplicitWeixinPath = Environment.GetEnvironmentVariable("START_WECHAT_TRAY_WEIXIN");
            }

            return true;
        }
    }
}
