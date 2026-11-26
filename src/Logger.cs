// ADLdapEventAnalyzer - Logger.cs
// Project: ADLdapEventAnalyzer | Author: Jinish Kunjilikkattil | https://adinternalshub.com/ | MIT License
// Thread-safe run log: writes to a file and raises an event for the GUI or the console.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ADLdapEventAnalyzer
{
    public class LogLine
    {
        public DateTime Time;
        public LogLevel Level;
        public string Text;
        public override string ToString()
        {
            return Time.ToString("HH:mm:ss.fff") + " " + Tag(Level) + "  " + Text;
        }
        public static string Tag(LogLevel l)
        {
            switch (l)
            {
                case LogLevel.Error: return "ERROR";
                case LogLevel.Warn: return "WARN ";
                case LogLevel.Info: return "INFO ";
                case LogLevel.Verbose: return "VERB ";
                default: return "DEBUG";
            }
        }
    }

    public class Logger
    {
        readonly object gate = new object();
        StreamWriter writer;
        public LogLevel Level = LogLevel.Verbose;
        public string FilePath = "";
        public readonly List<LogLine> Lines = new List<LogLine>();
        public event Action<LogLine> Written;

        public void OpenFile(string path)
        {
            lock (gate)
            {
                CloseFile();
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    writer = new StreamWriter(path, false, new UTF8Encoding(true));
                    writer.AutoFlush = true;
                    FilePath = path;
                    foreach (var l in Lines) writer.WriteLine(l.ToString());
                }
                catch (Exception ex)
                {
                    writer = null;
                    FilePath = "";
                    Lines.Add(new LogLine { Time = DateTime.Now, Level = LogLevel.Warn, Text = "Could not open log file " + path + ": " + ex.Message });
                }
            }
        }

        public void CloseFile()
        {
            lock (gate)
            {
                if (writer != null) { try { writer.Dispose(); } catch { } writer = null; }
            }
        }

        public void Clear() { lock (gate) { Lines.Clear(); } }

        public void Write(LogLevel level, string text)
        {
            if (level > Level) return;
            var line = new LogLine { Time = DateTime.Now, Level = level, Text = text };
            lock (gate)
            {
                Lines.Add(line);
                if (writer != null) { try { writer.WriteLine(line.ToString()); } catch { } }
            }
            var h = Written;
            if (h != null) { try { h(line); } catch { } }
        }

        public void Error(string t) { Write(LogLevel.Error, t); }
        public void Warn(string t) { Write(LogLevel.Warn, t); }
        public void Info(string t) { Write(LogLevel.Info, t); }
        public void Verbose(string t) { Write(LogLevel.Verbose, t); }
        public void Debug(string t) { Write(LogLevel.Debug, t); }
    }
}
