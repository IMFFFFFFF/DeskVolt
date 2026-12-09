using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace DeskVolt
{
    public enum AutoStartStatus
    {
        Disabled,
        Enabled,
        OtherPath,
        DisabledBySystem
    }

    public static class StartupManager
    {
        public const string AutoStartArg = "--autostart";
        public const string MinimizedArg = "--minimized";

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        public static bool IsAutoStartFlag(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return false;
            return string.Equals(arg, AutoStartArg, StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, MinimizedArg, StringComparison.OrdinalIgnoreCase);
        }

        public static bool HasAutoStartFlag(string[] args)
        {
            if (args == null) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (IsAutoStartFlag(args[i])) return true;
            }
            return false;
        }

        public static string[] StripAutoStartFlags(string[] args)
        {
            if (args == null || args.Length == 0) return new string[0];
            var list = new List<string>(args.Length);
            for (int i = 0; i < args.Length; i++)
            {
                if (!IsAutoStartFlag(args[i])) list.Add(args[i]);
            }
            return list.ToArray();
        }

        public static string GetCurrentExePath()
        {
            try
            {
                string loc = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(loc)) return NormalizePath(loc);
            }
            catch { }
            try
            {
                using (Process proc = Process.GetCurrentProcess())
                {
                    if (proc.MainModule != null && !string.IsNullOrEmpty(proc.MainModule.FileName))
                        return NormalizePath(proc.MainModule.FileName);
                }
            }
            catch { }
            return "";
        }

        public static string BuildCommandLine(string exePath)
        {
            string normalized = NormalizePath(exePath);
            if (string.IsNullOrEmpty(normalized)) return "";
            return "\"" + normalized + "\" " + AutoStartArg;
        }

        public static string ExtractExecutablePath(string commandLine)
        {
            if (string.IsNullOrWhiteSpace(commandLine)) return "";
            string s = commandLine.Trim();
            if (s[0] == '"')
            {
                int end = s.IndexOf('"', 1);
                if (end <= 1) return "";
                return s.Substring(1, end - 1).Trim();
            }

            int exeIdx = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            while (exeIdx >= 0)
            {
                int after = exeIdx + 4;
                if (after == s.Length || char.IsWhiteSpace(s[after]))
                    return s.Substring(0, after).Trim();
                exeIdx = s.IndexOf(".exe", after, StringComparison.OrdinalIgnoreCase);
            }

            int space = -1;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsWhiteSpace(s[i])) { space = i; break; }
            }
            return space > 0 ? s.Substring(0, space).Trim() : s;
        }

        public static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "";
            string trimmed = path.Trim().Trim('"').Trim();
            if (string.IsNullOrEmpty(trimmed)) return "";
            string full = trimmed;
            try
            {
                full = Path.GetFullPath(trimmed);
            }
            catch
            {
                full = trimmed;
            }
            if (full.Length > 3 && (full.EndsWith("\\", StringComparison.Ordinal) || full.EndsWith("/", StringComparison.Ordinal)))
            {
                full = full.TrimEnd('\\', '/');
            }
            return full;
        }

        public static bool IsPathMatch(string registeredCommandLine, string currentExePath)
        {
            string registered = NormalizePath(ExtractExecutablePath(registeredCommandLine));
            string current = NormalizePath(currentExePath);
            if (string.IsNullOrEmpty(registered) || string.IsNullOrEmpty(current)) return false;
            return string.Equals(registered, current, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsApprovedDisabled(byte[] raw)
        {
            // Windows StartupApproved\Run stores a 12-byte REG_BINARY where an odd first byte
            // (commonly 0x03) marks the entry as disabled by Task Manager / Settings.
            return raw != null && raw.Length > 0 && (raw[0] & 0x01) != 0;
        }

        public static AutoStartStatus GetStatus()
        {
            try
            {
                string registered = null;
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath))
                {
                    if (key != null) registered = key.GetValue(Program.AppName) as string;
                }
                if (string.IsNullOrWhiteSpace(registered)) return AutoStartStatus.Disabled;

                string current = GetCurrentExePath();
                if (!IsPathMatch(registered, current)) return AutoStartStatus.OtherPath;

                try
                {
                    using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(ApprovedRunKeyPath))
                    {
                        if (approved != null)
                        {
                            byte[] raw = approved.GetValue(Program.AppName) as byte[];
                            if (IsApprovedDisabled(raw)) return AutoStartStatus.DisabledBySystem;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Debug("StartupApproved read failed: " + ex.Message);
                }

                return AutoStartStatus.Enabled;
            }
            catch (Exception ex)
            {
                Log.Debug("Auto-start status check failed: " + ex.Message);
                return AutoStartStatus.Disabled;
            }
        }

        public static bool SetEnabled(bool enabled, out string error)
        {
            error = null;
            try
            {
                if (enabled)
                {
                    string exePath = GetCurrentExePath();
                    if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                    {
                        error = "无法定位当前程序文件";
                        return false;
                    }
                    string cmd = BuildCommandLine(exePath);
                    using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                    {
                        if (key == null)
                        {
                            error = "无法写入开机启动项";
                            return false;
                        }
                        key.SetValue(Program.AppName, cmd, RegistryValueKind.String);
                    }
                    ClearApprovedDisabled();
                    Log.Info("Auto-start enabled: " + cmd);
                    return true;
                }
                else
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                    {
                        if (key != null) key.DeleteValue(Program.AppName, false);
                    }
                    ClearApprovedEntry();
                    Log.Info("Auto-start disabled");
                    return true;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Auto-start update failed: " + ex);
                error = ex.Message;
                return false;
            }
        }

        private static void ClearApprovedDisabled()
        {
            try
            {
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(ApprovedRunKeyPath, true))
                {
                    if (approved == null) return;
                    byte[] raw = approved.GetValue(Program.AppName) as byte[];
                    if (IsApprovedDisabled(raw)) approved.DeleteValue(Program.AppName, false);
                }
            }
            catch (Exception ex)
            {
                Log.Debug("StartupApproved clear failed: " + ex.Message);
            }
        }

        private static void ClearApprovedEntry()
        {
            try
            {
                using (RegistryKey approved = Registry.CurrentUser.OpenSubKey(ApprovedRunKeyPath, true))
                {
                    if (approved != null) approved.DeleteValue(Program.AppName, false);
                }
            }
            catch (Exception ex)
            {
                Log.Debug("StartupApproved cleanup failed: " + ex.Message);
            }
        }
    }
}
