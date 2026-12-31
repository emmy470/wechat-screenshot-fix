using System;

namespace StartWechatTray
{
    internal sealed class StartupOptions
    {
        internal const string PathVariable = "START_WECHAT_TRAY_WEIXIN";

        internal static string Usage
        {
            get
            {
                string executable = AppDomain.CurrentDomain.FriendlyName;
                return "双击程序可自动查找并启动微信。可在托盘菜单「设置微信路径...」中选择 Weixin.exe，也可以手动指定\r\n\r\n" +
                    "  & \".\\" + executable + "\" --wechat \"C:\\Program Files\\Tencent\\Weixin\\Weixin.exe\"\r\n\r\n" +
                    "也可以通过环境变量 " + PathVariable + " 指定 Weixin.exe。\r\n" +
                    "优先级：--wechat > 环境变量 > 托盘菜单保存的路径 > 自动查找。\r\n" +
                    "更改命令行参数或环境变量后，请先退出托盘程序再重新启动。";
            }
        }

        private StartupOptions()
        {
        }

        internal string ExplicitWeixinPath { get; private set; }
        internal bool HelpRequested { get; private set; }

        internal static bool TryParse(string[] args, out StartupOptions options, out string error)
        {
            options = new StartupOptions();
            error = null;
            args = args ?? new string[0];

            for (int index = 0; index < args.Length; index++)
            {
                string argument = args[index] ?? string.Empty;
                if (IsHelp(argument))
                {
                    options.HelpRequested = true;
                    return true;
                }

                string path;
                if (argument.Equals("--wechat", StringComparison.OrdinalIgnoreCase))
                {
                    string next = index + 1 < args.Length ? args[index + 1] : null;
                    if (next == null || IsHelp(next) || next.StartsWith("--", StringComparison.Ordinal))
                    {
                        error = "--wechat 后缺少 Weixin.exe 的路径。";
                        return false;
                    }

                    path = next;
                    index++;
                }
                else if (argument.StartsWith("--wechat=", StringComparison.OrdinalIgnoreCase))
                {
                    path = argument.Substring("--wechat=".Length);
                }
                else
                {
                    error = "无法识别参数 " + argument;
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
                string configured = Environment.GetEnvironmentVariable(PathVariable);
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    options.ExplicitWeixinPath = configured;
                }
            }

            return true;
        }

        private static bool IsHelp(string argument)
        {
            return argument == "--help" || argument == "-h" || argument == "/?";
        }
    }
}
