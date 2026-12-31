using System;
using System.IO;
using System.Text;

namespace StartWechatTray
{
    /// <summary>Per-user settings stored in %APPDATA%\WeChatShotFix\settings.ini.</summary>
    internal sealed class WeixinSettings
    {
        private const string WeixinPathKey = "WeixinPath=";
        private readonly string filePath;

        internal WeixinSettings(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("A settings file path is required.", "filePath");
            }

            this.filePath = filePath;
        }

        internal static WeixinSettings CreateDefault()
        {
            string directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "WeChatShotFix");
            return new WeixinSettings(Path.Combine(directory, "settings.ini"));
        }

        internal string FilePath
        {
            get { return filePath; }
        }

        /// <summary>Returns the saved Weixin.exe path, or null when none is saved.</summary>
        internal string LoadWeixinPath()
        {
            try
            {
                if (!File.Exists(filePath))
                {
                    return null;
                }

                foreach (string line in File.ReadAllLines(filePath, Encoding.UTF8))
                {
                    string trimmed = line.Trim();
                    if (!trimmed.StartsWith(WeixinPathKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string value = trimmed.Substring(WeixinPathKey.Length).Trim().Trim('"');
                    return value.Length == 0 ? null : value;
                }

                return null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        internal void SaveWeixinPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A Weixin.exe path is required.", "path");
            }

            string directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string content = "# WeChatShotFix settings" + Environment.NewLine +
                WeixinPathKey + path.Trim() + Environment.NewLine;
            string temporaryPath = filePath + ".tmp";
            File.WriteAllText(temporaryPath, content, new UTF8Encoding(false));
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            File.Move(temporaryPath, filePath);
        }

        internal void ClearWeixinPath()
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }
}
