// -----------------------------------------------------------------------
// <copyright file="ErrorRequest.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;

namespace SEUtilityTools.API.NET
{
    public class ErrorRequest : NetworkRequest
    {
        public ErrorRequest(string context, Exception? exception = null)
        {
            Context = context;
            SourceException = exception;
            Payload = BuildPayload();
        }

        public string Context { get; }

        public Exception? SourceException { get; }

        public override string Name => nameof(ErrorRequest);

        public override RequestType Method => RequestType.Post;

        public override string DefaultEndpoint => "https://selogs.thaumiel-servers.workers.dev/";

        public override string Endpoint => "error";

        private Dictionary<string, object?> BuildPayload()
        {
            int uptimeSeconds = 0;
            long memoryUsageMb = 0;
            int threadCount = 0;

            try
            {
                using Process process = Process.GetCurrentProcess();
                uptimeSeconds = GetUptimeSeconds(process);
                memoryUsageMb = GetWorkingSetMb(process);
                threadCount = GetThreadCount(process);
            }
            catch
            {
                // Process metrics are best-effort; still send the report.
            }

            return new Dictionary<string, object?>
            {
                ["version"] = Program.Version.ToString(3),
                ["timestamp"] = DateTime.UtcNow.ToString("o"),
                ["exception_type"] = SourceException?.GetType().FullName ?? "Unknown",
                ["exception_message"] = SourceException?.Message ?? "No exception provided",
                ["stack_trace"] = SourceException?.StackTrace ?? string.Empty,
                ["inner_exception"] = SourceException?.InnerException?.ToString() ?? string.Empty,
                ["context"] = Context,
                ["os_version"] = Environment.OSVersion.ToString(),
                ["clr_version"] = Environment.Version.ToString(),
                ["is_64bit"] = Environment.Is64BitOperatingSystem,
                ["uptime_seconds"] = uptimeSeconds,
                ["memory_usage_mb"] = memoryUsageMb,
                ["thread_count"] = threadCount
            };
        }

        private static int GetUptimeSeconds(Process process)
        {
            try
            {
                return Math.Max(0, (int)(DateTime.Now - process.StartTime).TotalSeconds);
            }
            catch
            {
                return 0;
            }
        }

        private static long GetWorkingSetMb(Process process)
        {
            try
            {
                return process.WorkingSet64 / 1024 / 1024;
            }
            catch
            {
                return 0;
            }
        }

        private static int GetThreadCount(Process process)
        {
            try
            {
                return process.Threads.Count;
            }
            catch
            {
                return 0;
            }
        }
    }
}