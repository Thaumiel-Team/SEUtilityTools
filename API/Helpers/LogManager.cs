// -----------------------------------------------------------------------
// <copyright file="LogManager.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using SEUtilityTools.API.NET;

namespace SEUtilityTools.API.Helpers
{
    public static class LogManager
    {
        public class Log
        {
            public string Message { get; set; }
            public LogSeverity Level { get; set; }
            public DateTime TimeStamp { get; set; }

            public Log(string msg, LogSeverity level, DateTime timeStamp)
            {
                Message = msg;
                Level = level;
                TimeStamp = timeStamp;
            }

            public override string ToString()
                => $"[{TimeStamp:yyyy-MM-dd HH:mm:ss}]  {Level}  [SEUtilityTools] {Message}";
        }

        public enum LogSeverity
        {
            Info,
            Warning,
            Error,
            Debug,
            Critical,
            Silent
        }

        private const int MaxLogCount = 5000;
        private static readonly ConcurrentQueue<Log> _logs = new();
        private static readonly Lock _consoleLock = new();
        private static readonly string LogDirectory = "logs";

        private static readonly Lock _fileLock = new();
        private static string? _sessionLogPath;
        private static StreamWriter? _sessionWriter;
        private static int _errorUploadInFlight;

        public static void InitSessionLog()
        {
            try
            {
                string dir = Path.Combine(AppContext.BaseDirectory, LogDirectory);
                Directory.CreateDirectory(dir);
                _sessionLogPath = Path.Combine(dir, $"session_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}_{Environment.ProcessId}.txt");

                lock (_fileLock)
                {
                    _sessionWriter?.Dispose();
                    FileStream stream = new(_sessionLogPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
                    _sessionWriter = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
                    {
                        AutoFlush = true
                    };

                    _sessionWriter.WriteLine($"=== Session {DateTime.Now:yyyy-MM-dd HH:mm:ss} (pid {Environment.ProcessId}) ===");
                }
            }
            catch
            {
                _sessionLogPath = null;
                lock (_fileLock)
                {
                    try
                    {
                        _sessionWriter?.Dispose();
                    }
                    catch { }
                    
                    _sessionWriter = null;
                }
            }
        }

        public static string? CurrentSessionLogPath => _sessionLogPath;

        public static string? FindLatestSessionLog(string? baseDir = null)
        {
            try
            {
                string dir = Path.Combine(baseDir ?? AppContext.BaseDirectory, LogDirectory);
                if (!Directory.Exists(dir))
                    return null;

                string? newest = Directory.EnumerateFiles(dir, "session_*.txt")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault();

                return newest ?? Directory.EnumerateFiles(dir, "log_*.txt")
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .FirstOrDefault();
            }
            catch { return null; }
        }

        public static IReadOnlyList<Log> Logs => _logs.ToArray();

        private static void EnqueueLog(Log log)
        {
            _logs.Enqueue(log);
            while (_logs.Count > MaxLogCount && _logs.TryDequeue(out _)) { }
            AppendSessionFile(log.ToString());
        }

        private static void AppendSessionFile(string line)
        {
            if (_sessionLogPath is null)
                return;

            try
            {
                lock (_fileLock)
                {
                    _sessionWriter?.WriteLine(line);
                }
            }
            catch { }
        }

        public static void Info(string message, [CallerMemberName] string caller = "")
        {
            EnqueueLog(new(message, LogSeverity.Info, DateTime.Now));
            WriteConsole($"{DateTime.Now:HH:mm:ss} [INFO] {caller}: {message}", ConsoleColor.Cyan);
        }

        public static void Warn(string message, [CallerMemberName] string caller = "")
        {
            EnqueueLog(new(message, LogSeverity.Warning, DateTime.Now));
            WriteConsole($"{DateTime.Now:HH:mm:ss} [WARN] {caller}: {message}", ConsoleColor.Yellow);
        }

        public static void Error(string message, [CallerMemberName] string caller = "")
        {
            ErrorNoUpload(message, caller);

            if (!Program.Config.AutoErrorUpload)
                return;

            if (Interlocked.CompareExchange(ref _errorUploadInFlight, 1, 0) != 0)
                return;

            string context = string.IsNullOrEmpty(caller) ? message : $"{caller}: {message}";
            _ = UploadErrorReportAsync(context, caller);
        }

        internal static void ErrorNoUpload(string message, string caller = "")
        {
            EnqueueLog(new(message, LogSeverity.Error, DateTime.Now));
            string context = string.IsNullOrEmpty(caller) ? message : $"{caller}: {message}";
            WriteConsole($"{DateTime.Now:HH:mm:ss} [ERROR]  {context}", ConsoleColor.Red);
        }

        private static async Task UploadErrorReportAsync(string context, string caller)
        {
            try
            {
                await new ErrorRequest(context).SendRequestAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                ErrorNoUpload($"Failed to upload error report: {ex.Message}", caller);
            }
            finally
            {
                Interlocked.Exchange(ref _errorUploadInFlight, 0);
            }
        }

        public static void Debug(string message, [CallerMemberName] string caller = "")
        {
            EnqueueLog(new(message, LogSeverity.Debug, DateTime.Now));
            if (Program.Config.Debug)
                WriteConsole($"{DateTime.Now:HH:mm:ss} [DEBUG] {caller}: {message}", ConsoleColor.Green);
        }

        public static void Critical(string message, [CallerMemberName] string caller = "")
        {
            EnqueueLog(new(message, LogSeverity.Critical, DateTime.Now));
            WriteConsole($"{DateTime.Now:HH:mm:ss} [CRITICAL] {caller}: {message}", ConsoleColor.DarkRed);
        }

        public static void Silent(string message) =>
            EnqueueLog(new(message, LogSeverity.Silent, DateTime.Now));

        private static void WriteConsole(string message, ConsoleColor color)
        {
            lock (_consoleLock)
            {
                Console.ForegroundColor = color;
                Console.WriteLine(message);
                Console.ResetColor();
            }
        }

        public static async Task<(HttpStatusCode statusCode, string readableSize)> SendReportAsync(CancellationToken ct = default)
        {
            if (_logs.IsEmpty)
            {
                Warn("You have no logs!");
                return (HttpStatusCode.Forbidden, null)!;
            }

            Log[] snapshot = _logs.ToArray();

            string formattedContent = await Task.Run(() => FormatLogsForReport(snapshot), ct).ConfigureAwait(false);

            int byteSize = Encoding.UTF8.GetByteCount(formattedContent);
            string readableSize = byteSize switch
            {
                < 1024 => $"{byteSize} bytes",
                < 1024 * 1024 => $"{byteSize / 1024.0:F2} KB",
                _ => $"{byteSize / 1024.0 / 1024.0:F2} MB"
            };

            try
            {
                NetworkResponse response = await new ErrorRequest(formattedContent).SendAsync(ct).ConfigureAwait(false);

                if (response.Exception is OperationCanceledException)
                {
                    Error("Log upload timed out or was canceled");
                    return (HttpStatusCode.RequestTimeout, readableSize);
                }

                if (response.Exception is HttpRequestException httpException)
                {
                    Error($"HTTP error during log upload: {httpException.Message}");
                    return (HttpStatusCode.ServiceUnavailable, readableSize);
                }

                if (!response.IsSuccessStatusCode)
                {
                    Error($"Log upload failed: {response.Error ?? "Unknown error"}");
                    return (response.StatusCode ?? HttpStatusCode.ServiceUnavailable, readableSize);
                }

                return (response.StatusCode.GetValueOrDefault(HttpStatusCode.OK), readableSize);
            }
            catch (Exception ex)
            {
                Error($"Unexpected error during log upload: {ex.Message}");
                return (HttpStatusCode.InternalServerError, readableSize);
            }
        }

        public static void SaveLogs()
        {
            try
            {
                lock (_fileLock)
                    _sessionWriter?.Flush();
            }
            catch { }

            Log[] snapshot = _logs.ToArray();

            try
            {
                string dir = Path.Combine(AppContext.BaseDirectory, LogDirectory);
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                string filepath = Path.Combine(dir, $"log_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.txt");

                using StreamWriter writer = new(filepath);
                writer.WriteLine($"=== Log Session - {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===");
                writer.WriteLine();

                foreach (Log log in snapshot)
                {
                    writer.WriteLine($"[{log.TimeStamp:yyyy-MM-dd HH:mm:ss}] [{log.Level}] {log.Message}");
                }

                WriteConsole($"Logs saved to {filepath}", ConsoleColor.Green);
            }
            catch (Exception ex)
            {
                WriteConsole($"Failed to save logs: {ex.Message}", ConsoleColor.Red);
            }
        }

        private static string FormatLogsForReport(Log[] snapshot)
        {
            StringBuilder sb = new();

            sb.AppendLine("╔═══════════════════════════════════════════════════════════════════╗");
            sb.AppendLine("║                 Space Engineers Utility Tools                     ║");
            sb.AppendLine("║                           Log Report                              ║");
            sb.AppendLine("╚═══════════════════════════════════════════════════════════════════╝");
            sb.AppendLine();
            sb.AppendLine($"Generated: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
            sb.AppendLine($"Total Entries: {snapshot.Length}");

            Dictionary<LogSeverity, int> summary = snapshot.GroupBy(h => h.Level).ToDictionary(g => g.Key, g => g.Count());
            sb.AppendLine("Log Level Summary:");
            foreach (KeyValuePair<LogSeverity, int> kvp in summary.OrderByDescending(x => x.Value))
            {
                sb.AppendLine($"  • {kvp.Key}: {kvp.Value} entries");
            }

            sb.AppendLine();

            if (snapshot.Length > 0)
            {
                DateTimeOffset first = snapshot.First().TimeStamp;
                DateTimeOffset last = snapshot.Last().TimeStamp;
                sb.AppendLine($"Time Range: {first:yyyy-MM-dd HH:mm:ss} to {last:yyyy-MM-dd HH:mm:ss}");
                sb.AppendLine($"Duration: {last - first}");
                sb.AppendLine();
            }

            sb.AppendLine("═══════════════════════════════════════════════════════════════════");
            sb.AppendLine("                              LOG ENTRIES");
            sb.AppendLine("═══════════════════════════════════════════════════════════════════");
            sb.AppendLine();

            foreach (IGrouping<LogSeverity, Log>? group in snapshot.GroupBy(h => h.Level).OrderBy(g => GetLogLevelPriority(g.Key)))
            {
                sb.AppendLine($"┌─ {group.Key} LOGS ({group.Count()} entries) ─");
                sb.AppendLine();
                foreach (Log entry in group)
                {
                    sb.AppendLine(FormatLogEntry(entry));
                }

                sb.AppendLine();
            }

            sb.AppendLine("═══════════════════════════════════════════════════════════════════");
            sb.AppendLine("                            RAW LOGS");
            sb.AppendLine("═══════════════════════════════════════════════════════════════════");
            sb.AppendLine();

            foreach (Log element in snapshot)
            {
                sb.AppendLine(element.ToString());
            }

            sb.AppendLine();
            return sb.ToString();
        }

        private static int GetLogLevelPriority(LogSeverity level) => level switch
        {
            LogSeverity.Critical => 0,
            LogSeverity.Error => 1,
            LogSeverity.Warning => 2,
            LogSeverity.Info => 3,
            LogSeverity.Debug => 4,
            LogSeverity.Silent => 5,
            _ => 8
        };

        private static string FormatLogEntry(Log entry)
            => $" {entry.TimeStamp:HH:mm:ss.fff} │ {entry.Level}{entry.Message}";
    }
}