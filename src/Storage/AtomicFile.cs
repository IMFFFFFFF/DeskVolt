using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace DeskVolt
{
    /// <summary>
    /// Writes text files atomically via a unique same-directory temporary file,
    /// full flush to disk, and bounded retry replace/move to prevent truncation
    /// or loss on forced exit, crash, or transient antivirus locks.
    /// </summary>
    internal static class AtomicFile
    {
        private static readonly int[] RetryDelaysMs = new int[] { 25, 60 };

        public static void WriteAllLines(string path, IEnumerable<string> lines, Encoding encoding)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Target file path is empty.", "path");
            if (lines == null) throw new ArgumentNullException("lines");
            Encoding enc = encoding ?? Encoding.UTF8;

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            string temp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            bool replaced = false;
            try
            {
                using (var fs = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(fs, enc))
                {
                    foreach (string line in lines) writer.WriteLine(line ?? "");
                    writer.Flush();
                    fs.Flush(true);
                }

                Exception lastError = null;
                for (int attempt = 0; attempt <= RetryDelaysMs.Length; attempt++)
                {
                    if (attempt > 0) Thread.Sleep(RetryDelaysMs[attempt - 1]);
                    try
                    {
                        ReplaceOrMove(temp, path);
                        replaced = true;
                        return;
                    }
                    catch (IOException ex)
                    {
                        lastError = ex;
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        lastError = ex;
                    }
                }
                if (lastError != null) throw lastError;
            }
            finally
            {
                if (!replaced)
                {
                    try { if (File.Exists(temp)) File.Delete(temp); }
                    catch { }
                }
            }
        }

        private static void ReplaceOrMove(string tempPath, string targetPath)
        {
            if (File.Exists(targetPath))
            {
                try
                {
                    File.Replace(tempPath, targetPath, null, true);
                    return;
                }
                catch (FileNotFoundException)
                {
                    // Target disappeared between Exists and Replace; fall through to Move.
                }
            }

            try
            {
                File.Move(tempPath, targetPath);
            }
            catch (IOException)
            {
                if (File.Exists(targetPath))
                {
                    File.Replace(tempPath, targetPath, null, true);
                    return;
                }
                throw;
            }
        }
    }
}
