using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace StartWechatTray
{
    internal sealed class WeixinLocator
    {
        private const string ExecutableName = "Weixin.exe";

        private static readonly RegistryHive[] UninstallHives =
        {
            RegistryHive.CurrentUser,
            RegistryHive.LocalMachine
        };

        private static readonly RegistryView[] UninstallViews =
        {
            RegistryView.Registry64,
            RegistryView.Registry32
        };

        internal bool TryFind(out string executablePath)
        {
            executablePath = null;
            HashSet<string> checkedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (RegistryHive hive in UninstallHives)
            {
                foreach (RegistryView view in UninstallViews)
                {
                    string appPath = ReadAppPath(hive, view);
                    if (IsCandidate(appPath) && checkedPaths.Add(appPath))
                    {
                        executablePath = appPath;
                        return true;
                    }
                }
            }

            foreach (RegistryHive hive in UninstallHives)
            {
                foreach (RegistryView view in UninstallViews)
                {
                    foreach (string candidate in ReadUninstallCandidates(hive, view))
                    {
                        if (IsCandidate(candidate) && checkedPaths.Add(candidate))
                        {
                            executablePath = candidate;
                            return true;
                        }
                    }
                }
            }

            foreach (string directory in GetCommonInstallDirectories())
            {
                string candidate = SafeCombine(directory, "Tencent", "Weixin", ExecutableName);
                if (IsCandidate(candidate) && checkedPaths.Add(candidate))
                {
                    executablePath = candidate;
                    return true;
                }
            }

            return false;
        }

        internal static bool TryNormalizeExecutablePath(string path, out string normalizedPath)
        {
            normalizedPath = null;
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            try
            {
                string trimmed = path.Trim().Trim('"');
                string fullPath = Path.GetFullPath(trimmed);
                if (!Path.GetFileName(fullPath).Equals(ExecutableName, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                if (!File.Exists(fullPath))
                {
                    return false;
                }

                normalizedPath = fullPath;
                return true;
            }
            catch (Exception exception)
            {
                if (exception is ArgumentException ||
                    exception is NotSupportedException ||
                    exception is PathTooLongException ||
                    exception is System.Security.SecurityException)
                {
                    return false;
                }

                throw;
            }
        }

        private static string ReadAppPath(RegistryHive hive, RegistryView view)
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (RegistryKey key = baseKey.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\App Paths\" + ExecutableName))
                {
                    if (key == null)
                    {
                        return null;
                    }

                    return key.GetValue(string.Empty) as string;
                }
            }
            catch (Exception exception)
            {
                if (IsRegistryReadFailure(exception))
                {
                    return null;
                }

                throw;
            }
        }

        private static IEnumerable<string> ReadUninstallCandidates(RegistryHive hive, RegistryView view)
        {
            List<string> candidates = new List<string>();
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (RegistryKey uninstall = baseKey.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                {
                    if (uninstall == null)
                    {
                        return candidates;
                    }

                    foreach (string subkeyName in uninstall.GetSubKeyNames())
                    {
                        try
                        {
                            using (RegistryKey entry = uninstall.OpenSubKey(subkeyName))
                            {
                                if (entry == null)
                                {
                                    continue;
                                }

                                string displayIcon = entry.GetValue("DisplayIcon") as string;
                                string iconPath = ExtractExecutablePath(displayIcon);
                                if (iconPath != null)
                                {
                                    candidates.Add(iconPath);
                                }

                                string installLocation = entry.GetValue("InstallLocation") as string;
                                if (!string.IsNullOrWhiteSpace(installLocation))
                                {
                                    string executablePath = SafeCombine(
                                        installLocation.Trim().Trim('"'),
                                        ExecutableName);
                                    if (executablePath != null)
                                    {
                                        candidates.Add(executablePath);
                                    }
                                }
                            }
                        }
                        catch (Exception exception)
                        {
                            if (!IsRegistryReadFailure(exception))
                            {
                                throw;
                            }
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                if (!IsRegistryReadFailure(exception))
                {
                    throw;
                }
            }

            return candidates;
        }

        private static string ExtractExecutablePath(string displayIcon)
        {
            if (string.IsNullOrWhiteSpace(displayIcon))
            {
                return null;
            }

            string expanded = Environment.ExpandEnvironmentVariables(displayIcon.Trim());
            if (expanded.StartsWith("\"", StringComparison.Ordinal))
            {
                int closingQuote = expanded.IndexOf('"', 1);
                return closingQuote > 1 ? expanded.Substring(1, closingQuote - 1) : null;
            }

            int executableEnd = expanded.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return executableEnd >= 0 ? expanded.Substring(0, executableEnd + 4) : expanded;
        }

        private static IEnumerable<string> GetCommonInstallDirectories()
        {
            yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }

        private static string SafeCombine(params string[] parts)
        {
            foreach (string part in parts)
            {
                if (string.IsNullOrWhiteSpace(part))
                {
                    return null;
                }
            }

            try
            {
                return Path.GetFullPath(Path.Combine(parts));
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (NotSupportedException)
            {
                return null;
            }
            catch (PathTooLongException)
            {
                return null;
            }
        }

        private static bool IsCandidate(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            try
            {
                string trimmedPath = path.Trim().Trim('"');
                return Path.GetFileName(trimmedPath).Equals(ExecutableName, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(trimmedPath);
            }
            catch (Exception exception)
            {
                if (exception is ArgumentException ||
                    exception is NotSupportedException ||
                    exception is PathTooLongException ||
                    exception is System.Security.SecurityException ||
                    exception is UnauthorizedAccessException ||
                    exception is IOException)
                {
                    return false;
                }

                throw;
            }
        }

        private static bool IsRegistryReadFailure(Exception exception)
        {
            return exception is UnauthorizedAccessException ||
                exception is System.Security.SecurityException ||
                exception is IOException;
        }
    }
}
