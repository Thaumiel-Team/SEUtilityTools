using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;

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
        private static readonly HttpClient _httpClient = new();
        private static readonly string LogDirectory = "logs";

        public static IReadOnlyList<Log> Logs => _logs.ToArray();

        private static void EnqueueLog(Log log)
        {
            _logs.Enqueue(log);
            while (_logs.Count > MaxLogCount && _logs.TryDequeue(out _)) { }
        }

        public static void Info(string message)
        {
            EnqueueLog(new(message, LogSeverity.Info, DateTime.Now));
            WriteConsole($"{DateTime.Now:HH:mm:ss} [INFO] {message}", ConsoleColor.Cyan);
        }

        public static void Warn(string message)
        {
            EnqueueLog(new(message, LogSeverity.Warning, DateTime.Now));
            WriteConsole($"{DateTime.Now:HH:mm:ss} [WARN] {message}", ConsoleColor.Yellow);
        }

        public static void Error(string message)
        {
            EnqueueLog(new(message, LogSeverity.Error, DateTime.Now));
            WriteConsole($"{DateTime.Now:HH:mm:ss} [ERROR] {message}", ConsoleColor.Red);
        }

        public static void Debug(string message)
        {
            EnqueueLog(new(message, LogSeverity.Debug, DateTime.Now));
            if (Program.Config.Debug)
                WriteConsole($"{DateTime.Now:HH:mm:ss} [DEBUG] {message}", ConsoleColor.Green);
        }

        public static void Critical(string message)
        {
            EnqueueLog(new(message, LogSeverity.Critical, DateTime.Now));
            WriteConsole($"{DateTime.Now:HH:mm:ss} [CRITICAL] {message}", ConsoleColor.DarkRed);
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

        internal static async Task<(HttpStatusCode statusCode, string responseBody)> ShareLogsAsync(string data, Exception? ex = null, CancellationToken ct = default)
        {
            try
            {
                Dictionary<string, string> crashData = new()
                {
                    ["version"] = Program.Version.ToString(3),
                    ["timestamp"] = DateTime.UtcNow.ToString("o"),
                    ["exception_type"] = ex?.GetType().FullName ?? "Unknown",
                    ["exception_message"] = ex?.Message ?? "No exception provided",
                    ["stack_trace"] = ex?.StackTrace ?? "",
                    ["inner_exception"] = ex?.InnerException?.ToString() ?? "",
                    ["context"] = data,
                    ["os_version"] = Environment.OSVersion.ToString(),
                    ["clr_version"] = Environment.Version.ToString(),
                    ["is_64bit"] = Environment.Is64BitOperatingSystem.ToString(),
                    ["uptime_seconds"] = ((int)(DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds).ToString(),
                    ["memory_usage_mb"] = (Process.GetCurrentProcess().WorkingSet64 / 1024 / 1024).ToString(),
                    ["thread_count"] = Process.GetCurrentProcess().Threads.Count.ToString(),
                };

                string queryString = string.Join("&", crashData.Select(kvp => $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));
                string url = $"https://selogs.thaumiel-servers.workers.dev/error?{queryString}";

                using StringContent content = new(data, Encoding.UTF8, "text/plain");
                using HttpResponseMessage response = await _httpClient.PutAsync(url, content, ct).ConfigureAwait(false);

                string responseString = response.Content is not null ? await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false) : string.Empty;
                return (response.StatusCode, responseString);
            }
            catch (HttpRequestException) { throw; }
            catch (TaskCanceledException) { throw; }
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
                (HttpStatusCode statusCode, string _) = await ShareLogsAsync(formattedContent, ct: ct).ConfigureAwait(false);
                return (statusCode, readableSize);
            }
            catch (HttpRequestException ex)
            {
                Error($"HTTP error during log upload: {ex.Message}");
                return (HttpStatusCode.ServiceUnavailable, readableSize)!;
            }
            catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
            {
                Error("Log upload timed out");
                return (HttpStatusCode.RequestTimeout, readableSize)!;
            }
            catch (Exception ex)
            {
                Error($"Unexpected error during log upload: {ex.Message}");
                return (HttpStatusCode.InternalServerError, readableSize)!;
            }
        }

        public static void SaveLogs()
        {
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