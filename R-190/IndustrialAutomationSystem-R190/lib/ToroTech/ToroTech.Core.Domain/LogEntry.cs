using System;

namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Log severity level.
    /// </summary>
    public enum LogLevel
    {
        Trace = 0,
        Debug,
        Info,
        Warning,
        Error,
        Fatal
    }

    /// <summary>
    /// Structured log entry for motion/operation logging.
    /// </summary>
    public class LogEntry
    {
        public DateTime Timestamp { get; }
        public LogLevel Level { get; }
        public string Source { get; }
        public string Message { get; }
        public string Exception { get; }

        public LogEntry(LogLevel level, string source, string message, string exception = null)
        {
            Timestamp = DateTime.Now;
            Level = level;
            Source = source;
            Message = message;
            Exception = exception;
        }

        public override string ToString()
        {
            return string.Format("[{0:yyyy-MM-dd HH:mm:ss.fff}] [{1}] [{2}] {3}", Timestamp, Level, Source, Message);
        }
    }
}
