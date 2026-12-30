using System;
using System.IO;

namespace RailLoader.SDK
{
    // RailLoader\RailLoader.log, started fresh with each game start.
    internal static class LogFile
    {
        private static string path;
        private static readonly object sync = new object();

        public static void Init(string file)
        {
            path = file;
            try { File.WriteAllText(path, ""); } catch { }
        }

        public static void Info(string text) => Write("INFO ", null, text);
        public static void Error(string text) => Write("ERROR", null, text);

        public static void Write(string level, string source, string text)
        {
            if (path == null) return;
            lock (sync)
            {
                try { File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss") + " " + level + " " + (source == null ? "" : "[" + source + "] ") + text + Environment.NewLine); }
                catch { } // a locked log must never stop the game
            }
        }
    }
}
