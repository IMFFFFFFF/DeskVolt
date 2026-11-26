using System;
using System.IO;
using System.Text;

namespace DeskVolt
{
    public static class Log
    {
        private const long MaxFileBytes = 1024 * 1024;
        private static readonly object Gate = new object();
        private static string DirectoryPath;
        private static string FilePath;
        private static string InitError;
        private static long CurrentSize;

        static Log()
        {
            string local = "";
            try { local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); }
            catch { }

            string temp = "";
            try { temp = Path.GetTempPath(); }
            catch { }

            string[] candidates = new string[]
            {
                string.IsNullOrEmpty(local) ? null : Path.Combine(local, Program.AppName, "logs"),
                string.IsNullOrEmpty(temp) ? null : Path.Combine(temp, Program.AppName, "logs")
            };

            foreach (string candidate in candidates)
            {
                if (string.IsNullOrEmpty(candidate)) continue;
                try
                {
                    Directory.CreateDirectory(candidate);
                    string file = Path.Combine(candidate, "app.log");
                    if (File.Exists(file) && new FileInfo(file).Length > MaxFileBytes)
                    {
                        string old = Path.Combine(candidate, "app.old.log");
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(file, old);
                    }
                    string startLine = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [INFO] log started" + Environment.NewLine;
                    File.AppendAllText(file, startLine, Encoding.UTF8);
                    DirectoryPath = candidate;
                    FilePath = file;
                    try { CurrentSize = new FileInfo(file).Length; } catch { CurrentSize = Encoding.UTF8.GetByteCount(startLine); }
                    return;
                }
                catch (Exception ex)
                {
                    InitError = (InitError ?? "") + candidate + ": " + ex.Message + "; ";
                }
            }
        }

        public static string LogPath { get { return FilePath; } }
        public static string LogDirectory { get { return DirectoryPath; } }
        public static string InitializationError { get { return InitError; } }

        public static void Info(string message) { Write("INFO", message); }
        public static void Debug(string message) { Write("DEBUG", message); }
        public static void Error(string message) { Write("ERROR", message); }

        private static void Write(string level, string message)
        {
            if (FilePath == null) return;
            try
            {
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " [" + level + "] " + message + Environment.NewLine;
                int bytes = Encoding.UTF8.GetByteCount(line);
                lock (Gate)
                {
                    if (CurrentSize + bytes > MaxFileBytes) RotateLocked();
                    File.AppendAllText(FilePath, line, Encoding.UTF8);
                    CurrentSize += bytes;
                }
            }
            catch
            {
            }
        }

        private static void RotateLocked()
        {
            try
            {
                if (string.IsNullOrEmpty(DirectoryPath) || string.IsNullOrEmpty(FilePath)) return;
                string old = Path.Combine(DirectoryPath, "app.old.log");
                if (File.Exists(old)) File.Delete(old);
                if (File.Exists(FilePath)) File.Move(FilePath, old);
                CurrentSize = 0;
            }
            catch
            {
            }
        }
    }
}
