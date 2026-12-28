using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace StartWechatTray
{
    internal static class WeixinLocator
    {
        private const string ExecutableName = "Weixin.exe";
        private const string WindowsKeys = @"Software\Microsoft\Windows\CurrentVersion\";
        private static readonly RegistryHive[] Hives = { RegistryHive.CurrentUser, RegistryHive.LocalMachine };
        private static readonly RegistryView[] Views = { RegistryView.Registry64, RegistryView.Registry32 };

        internal static string Find()
        {
            return SearchRegistry(WindowsKeys + @"App Paths\" + ExecutableName,
                    key => ResolveFile(key.GetValue(null) as string, automatic: true))
                ?? SearchRegistry(@"Software\Tencent\Weixin",
                    key => ResolveDirectory(key.GetValue("InstallPath") as string))
                ?? SearchRegistry(WindowsKeys + "Uninstall", SearchUninstallEntries)
                ?? FindInProgramFolders();
        }

        internal static string ResolveFile(string value, bool automatic = false)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            try
            {
                string path = Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
                if (automatic && !IsDrivePath(path))
                {
                    return null;
                }

                if (!string.Equals(Path.GetFileName(path), ExecutableName, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                string fullPath = Path.GetFullPath(path);
                return File.Exists(fullPath) ? fullPath : null;
            }
            catch (Exception exception)
            {
                if (exception is ArgumentException || exception is NotSupportedException || IsReadFailure(exception))
                {
                    return null;
                }

                throw;
            }
        }

        private static bool IsDrivePath(string path)
        {
            return path.Length >= 3 && path[1] == ':' && (path[2] == '\\' || path[2] == '/');
        }

        private static string ResolveDirectory(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            string directory = value.Trim().Trim('"').TrimEnd('\\', '/');
            return ResolveFile(directory + @"\" + ExecutableName, automatic: true);
        }

        private static string SearchRegistry(string path, Func<RegistryKey, string> find)
        {
            foreach (RegistryHive hive in Hives)
            {
                foreach (RegistryView view in Views)
                {
                    using (RegistryKey root = RegistryKey.OpenBaseKey(hive, view))
                    {
                        string result = ReadKey(root, path, find);
                        if (result != null)
                        {
                            return result;
                        }
                    }
                }
            }

            return null;
        }

        private static string ReadKey(RegistryKey parent, string name, Func<RegistryKey, string> read)
        {
            try
            {
                using (RegistryKey key = parent.OpenSubKey(name))
                {
                    return key == null ? null : read(key);
                }
            }
            catch (Exception exception)
            {
                if (IsReadFailure(exception))
                {
                    return null;
                }

                throw;
            }
        }

        private static bool IsReadFailure(Exception exception)
        {
            return exception is UnauthorizedAccessException || exception is SecurityException || exception is IOException;
        }

        private static string SearchUninstallEntries(RegistryKey uninstall)
        {
            foreach (string name in uninstall.GetSubKeyNames())
            {
                string path = ReadKey(uninstall, name, ReadUninstallEntry);
                if (path != null)
                {
                    return path;
                }
            }

            return null;
        }

        private static string ReadUninstallEntry(RegistryKey entry)
        {
            string path = ResolveDisplayIcon(entry.GetValue("DisplayIcon") as string);
            if (path != null)
            {
                return path;
            }

            string name = entry.Name.Substring(entry.Name.LastIndexOf('\\') + 1);
            if (IsWeixinEntry(name) || IsWeixinEntry(entry.GetValue("DisplayName") as string))
            {
                return ResolveDirectory(entry.GetValue("InstallLocation") as string);
            }

            return null;
        }

        internal static string ResolveDisplayIcon(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            int separator = value.LastIndexOf(',');
            int iconIndex;
            if (separator >= 0 && int.TryParse(value.Substring(separator + 1), out iconIndex))
            {
                value = value.Substring(0, separator);
            }

            return ResolveFile(value, automatic: true);
        }

        private static bool IsWeixinEntry(string name)
        {
            return !string.IsNullOrEmpty(name) &&
                (name.StartsWith("Weixin", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith("WeChat", StringComparison.OrdinalIgnoreCase) ||
                 name.StartsWith("微信", StringComparison.Ordinal));
        }

        private static string FindInProgramFolders()
        {
            Environment.SpecialFolder[] folders = {
                Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.LocalApplicationData
            };

            foreach (Environment.SpecialFolder folder in folders)
            {
                string path = ResolveDirectory(Path.Combine(Environment.GetFolderPath(folder), @"Tencent\Weixin"));
                if (path != null)
                {
                    return path;
                }
            }

            return null;
        }
    }
}
