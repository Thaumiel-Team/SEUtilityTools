// -----------------------------------------------------------------------
// <copyright file="CrashWatchdog.cs" company="Thaumiel Team">
// Copyright (c) Thaumiel Team. All rights reserved.
// Licensed under the GNU General Public License v3.0 (GPL-3.0).
// </copyright>
// -----------------------------------------------------------------------

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace SEUtilityTools.API.Helpers
{
    public static partial class CrashWatchdog
    {
        private const string UploadEndpoint = "https://selogs.thaumiel-servers.workers.dev/error";
        private const string StateRootName = "SEUtilityTools";
        private const int MaxWatchdogLogBytes = 1024 * 1024;
        private const int MaxSessionLogBytes = 500_000;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        private static string? _stateDir;
        private static int _watchdogPid = -1;

        public static int WatchdogProcessId => _watchdogPid;

        public static bool IsWatchdogRunning
        {
            get
            {
                if (_watchdogPid <= 0 || _stateDir is null)
                    return false;

                if (!File.Exists(Path.Combine(_stateDir, "watchdog.json")))
                    return false;

                try
                {
                    using Process process = Process.GetProcessById(_watchdogPid);
                    return !process.HasExited;
                }
                catch
                {
                    return false;
                }
            }
        }

        [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
        private static partial int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        private const uint MB_OK = 0x00000000;
        private const uint MB_YESNO = 0x00000004;
        private const uint MB_ICONERROR = 0x00000010;
        private const uint MB_ICONQUESTION = 0x00000020;
        private const uint MB_ICONWARNING = 0x00000030;
        private const uint MB_DEFBUTTON2 = 0x00000100;
        private const uint MB_TOPMOST = 0x00040000;
        private const uint MB_SETFOREGROUND = 0x00010000;
        private const int IDYES = 6;

        public static bool IsWatchdogArgs(string[] args) =>
            args.Any(a => a.Equals("--watchdog", StringComparison.OrdinalIgnoreCase));

        public static void StartForCurrentProcess()
        {
            if (_stateDir is not null)
                return;

            if (Debugger.IsAttached)
                return;

            try
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                {
                    TryAppendFallbackLog("Could not start crash watchdog: executable path is unavailable.");
                    return;
                }

                int pid = Environment.ProcessId;
                string session = Guid.NewGuid().ToString("N");
                string baseDir = AppContext.BaseDirectory;
                string stateDir = Path.Combine(Path.GetTempPath(), StateRootName, $"{pid}_{session}");
                Directory.CreateDirectory(stateDir);

                _stateDir = stateDir;

                RunningInfo running = new()
                {
                    Pid = pid,
                    Session = session,
                    BaseDirectory = baseDir,
                    Executable = exePath,
                    StartedUtc = TryGetCurrentProcessStartTime() ?? DateTime.UtcNow
                };

                File.WriteAllText(
                    Path.Combine(stateDir, "running.json"),
                    JsonSerializer.Serialize(running, JsonOptions)
                );

                ProcessStartInfo psi = new()
                {
                    FileName = exePath,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = baseDir
                };

                psi.ArgumentList.Add("--watchdog");
                psi.ArgumentList.Add("--parent");
                psi.ArgumentList.Add(pid.ToString());
                psi.ArgumentList.Add("--session");
                psi.ArgumentList.Add(session);
                psi.ArgumentList.Add("--basedir");
                psi.ArgumentList.Add(baseDir);
                psi.ArgumentList.Add("--exe");
                psi.ArgumentList.Add(exePath);

                using Process? watchdog = Process.Start(psi);
                _watchdogPid = watchdog?.Id ?? -1;

                if (_watchdogPid <= 0)
                    TryAppendFallbackLog("Crash watchdog process could not be started.");
            }
            catch (Exception ex)
            {
                TryAppendFallbackLog($"Failed to start crash watchdog: {ex}");
            }
        }

        public static void HandleFatalException(Exception ex, string source)
        {
            CrashInfo info = BuildCrashInfo(ex, source);

            try
            {
                WriteCrashMarker(info);
            }
            catch
            {
                // A crash report can still be produced below.
            }

            try
            {
                LogManager.Critical($"Unhandled exception ({source}): {ex}");
                LogManager.SaveLogs();
            }
            catch
            {
                // Never let logging prevent the watchdog from seeing the exit.
            }

            if (!IsWatchdogRunning && !Debugger.IsAttached)
            {
                MarkHandled();

                string reportPath = CreateCrashReport(
                    info,
                    null,
                    Environment.ProcessId,
                    AppContext.BaseDirectory,
                    "Unhandled exception (watchdog unavailable)"
                );

                ShowAlert(
                    "SEUtilityTools Crash",
                    $"SEUtilityTools has crashed and the crash watchdog could not be started.\n\n" +
                    $"A report was saved to:\n{reportPath}\n\n" +
                    "Please attach it to a GitHub issue.",
                    error: true
                );
            }

            Environment.Exit(1);
        }

        public static void MarkCleanShutdown()
        {
            try
            {
                if (_stateDir is null)
                    return;

                if (File.Exists(Path.Combine(_stateDir, "crash.json")))
                    return;

                File.WriteAllText(Path.Combine(_stateDir, "clean"), DateTime.UtcNow.ToString("o"));
                File.WriteAllText(Path.Combine(_stateDir, "shutdown"), DateTime.UtcNow.ToString("o"));
            }
            catch
            {
                // Best effort.
            }
        }

        public static void StopForShutdown(int timeoutMs = 3000)
        {
            MarkCleanShutdown();

            if (_watchdogPid > 0)
            {
                try
                {
                    using Process process = Process.GetProcessById(_watchdogPid);
                    if (!process.WaitForExit(timeoutMs))
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch { }

                        try
                        {
                            process.WaitForExit(1000);
                        }
                        catch { }
                    }
                }
                catch
                {
                    // Already exited.
                }
            }

            try
            {
                if (_stateDir is not null && Directory.Exists(_stateDir))
                    Directory.Delete(_stateDir, recursive: true);
            }
            catch
            {
                // The updater only cares that the exe is no longer in use.
            }

            _stateDir = null;
            _watchdogPid = -1;
        }

        public static async Task<int> RunWatchdogAsync(string[] args)
        {
            int parentPid = ParseIntArg(args, "--parent", -1);
            string session = ParseStringArg(args, "--session", string.Empty);
            string baseDir = ParseStringArg(args, "--basedir", AppContext.BaseDirectory);
            string exePath = ParseStringArg(args, "--exe", Environment.ProcessPath ?? string.Empty);

            if (parentPid <= 0 || string.IsNullOrWhiteSpace(session))
                return 2;

            string stateDir = Path.Combine(Path.GetTempPath(), StateRootName, $"{parentPid}_{session}");
            try
            {
                Directory.CreateDirectory(stateDir);
            }
            catch
            {
                // The report has a temp fallback later.
            }

            AppendWatchdogLog(baseDir, $"Watchdog started (pid {Environment.ProcessId}) for parent {parentPid}.");
            try
            {
                File.WriteAllText(
                    Path.Combine(stateDir, "watchdog.json"),
                    JsonSerializer.Serialize(new WatchdogInfo
                    {
                        Pid = Environment.ProcessId,
                        StartedUtc = DateTime.UtcNow
                    }, JsonOptions)
                );
            }
            catch
            {
                // The main process will fall back to its in process dialog.
            }

            int? exitCode = WaitForParentExit(parentPid, stateDir);
            await Task.Delay(1000).ConfigureAwait(false);

            bool handled = File.Exists(Path.Combine(stateDir, "handled"));
            bool clean = File.Exists(Path.Combine(stateDir, "clean"));
            bool hasCrashMarker = File.Exists(Path.Combine(stateDir, "crash.json"));
            CrashInfo? crash = TryReadCrashInfo(stateDir);
            RunningInfo? running = TryReadRunningInfo(stateDir);

            if (handled)
            {
                AppendWatchdogLog(baseDir, $"Crash for parent {parentPid} was already handled in-process. Watchdog exiting.");
                Cleanup(stateDir);
                return 0;
            }

            if (!hasCrashMarker && clean)
            {
                AppendWatchdogLog(baseDir, $"Parent {parentPid} exited cleanly (exit code {FormatExitCode(exitCode)}).");
                Cleanup(stateDir);
                return 0;
            }

            if (!hasCrashMarker && exitCode == 0)
            {
                AppendWatchdogLog(baseDir, $"Parent {parentPid} exited with code 0 but left no clean marker; treating as clean.");
                Cleanup(stateDir);
                return 0;
            }

            string reason = hasCrashMarker && crash is not null
                ? crash.Source
                : exitCode.HasValue
                    ? $"Process exited unexpectedly with code {exitCode.Value}"
                    : "Process exited unexpectedly";

            CrashInfo effective = crash ?? new CrashInfo
            {
                Pid = parentPid,
                TimestampUtc = DateTime.UtcNow,
                Source = reason,
                Version = Program.Version.ToString(3),
                Os = Environment.OSVersion.ToString(),
                Clr = Environment.Version.ToString(),
                BaseDirectory = baseDir,
                Executable = running?.Executable ?? exePath,
                StartedUtc = running?.StartedUtc,
                SessionLog = LogManager.FindLatestSessionLog(baseDir)
            };

            if (string.IsNullOrWhiteSpace(effective.SessionLog))
                effective.SessionLog = LogManager.FindLatestSessionLog(baseDir);

            AppendWatchdogLog(baseDir, $"Crash detected for parent {parentPid}: {reason}");
            string reportPath = CreateCrashReport(effective, exitCode, parentPid, baseDir, reason);
            AppendWatchdogLog(baseDir, $"Crash report written to {reportPath}");

            bool upload = AskYesNo(
                "SEUtilityTools Crash",
                $"SEUtilityTools has crashed.\n\n" +
                $"Reason: {reason}\n\n" +
                $"A crash report was saved to:\n{reportPath}\n\n" +
                "Upload this report to help improve the tool?",
                defaultYes: true
            );

            string uploadResult = "The crash report was not uploaded.";
            if (upload)
            {
                (bool ok, string detail) = await UploadReportAsync(reportPath, effective, exitCode, parentPid, baseDir).ConfigureAwait(false);
                uploadResult = ok ? "The crash report was uploaded." : $"Upload failed: {detail}\nThe report is still saved locally.";
                AppendWatchdogLog(baseDir, uploadResult);
            }

            bool restart = AskYesNo(
                "SEUtilityTools Crash",
                $"{uploadResult}\n\nDo you want to restart SEUtilityTools?",
                defaultYes: true
            );

            if (restart)
            {
                if (TryRestart(effective.Executable ?? exePath, baseDir, out string restartError))
                {
                    AppendWatchdogLog(baseDir, "Application restarted.");
                    Cleanup(stateDir);
                    return 0;
                }

                AppendWatchdogLog(baseDir, $"Restart failed: {restartError}");
                ShowAlert(
                    "SEUtilityTools Crash",
                    $"Could not restart SEUtilityTools:\n{restartError}\n\n" +
                    $"The crash report is at:\n{reportPath}",
                    error: true
                );
            }

            Cleanup(stateDir);
            return 0;
        }

        private static CrashInfo BuildCrashInfo(Exception ex, string source)
        {
            return new CrashInfo
            {
                Pid = Environment.ProcessId,
                TimestampUtc = DateTime.UtcNow,
                Source = source,
                ExceptionType = ex.GetType().FullName ?? ex.GetType().Name,
                Message = ex.Message,
                StackTrace = ex.StackTrace ?? string.Empty,
                InnerException = ex.InnerException?.ToString() ?? string.Empty,
                Version = Program.Version.ToString(3),
                Os = Environment.OSVersion.ToString(),
                Clr = Environment.Version.ToString(),
                BaseDirectory = AppContext.BaseDirectory,
                Executable = Environment.ProcessPath,
                StartedUtc = TryGetCurrentProcessStartTime(),
                SessionLog = LogManager.CurrentSessionLogPath ?? LogManager.FindLatestSessionLog(AppContext.BaseDirectory)
            };
        }

        private static void WriteCrashMarker(CrashInfo info)
        {
            if (_stateDir is null)
                return;

            File.WriteAllText(
                Path.Combine(_stateDir, "crash.json"),
                JsonSerializer.Serialize(info, JsonOptions));
        }

        private static void MarkHandled()
        {
            try
            {
                if (_stateDir is not null)
                    File.WriteAllText(Path.Combine(_stateDir, "handled"), DateTime.UtcNow.ToString("o"));
            }
            catch
            {
                // Best effort.
            }
        }

        private static int? WaitForParentExit(int parentPid, string stateDir)
        {
            try
            {
                using Process parent = Process.GetProcessById(parentPid);

                while (!parent.HasExited)
                {
                    if (File.Exists(Path.Combine(stateDir, "shutdown")))
                        return null;

                    parent.WaitForExit(250);
                }

                return parent.ExitCode;
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch
            {
                return null;
            }
        }

        private static string CreateCrashReport(CrashInfo? info, int? exitCode, int parentPid, string baseDir, string reason)
        {
            string fileName = $"crash_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}_pid{parentPid}.txt";
            string content = BuildReportContent(info, exitCode, parentPid, baseDir, reason);

            foreach (string? directory in GetReportDirectories(baseDir))
            {
                try
                {
                    Directory.CreateDirectory(directory);
                    string path = Path.Combine(directory, fileName);
                    File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                    return path;
                }
                catch
                {
                    // Try the next location.
                }
            }

            return "(could not write crash report)";
        }

        private static IEnumerable<string> GetReportDirectories(string baseDir)
        {
            yield return Path.Combine(baseDir, "logs", "crashes");
            yield return Path.Combine(Path.GetTempPath(), StateRootName, "logs", "crashes");
        }

        private static string BuildReportContent(CrashInfo? info, int? exitCode, int parentPid, string baseDir, string reason)
        {
            StringBuilder sb = new();

            sb.AppendLine("============================================================");
            sb.AppendLine(" SEUtilityTools Crash Report");
            sb.AppendLine("============================================================");
            sb.AppendLine($"Generated (UTC): {DateTime.UtcNow:o}");
            sb.AppendLine($"Reason:          {reason}");
            sb.AppendLine($"Process ID:      {parentPid}");
            sb.AppendLine($"Exit code:       {FormatExitCode(exitCode)}");
            sb.AppendLine($"Version:         {info?.Version ?? Program.Version.ToString(3)}");
            sb.AppendLine($"Started (UTC):   {info?.StartedUtc?.ToString("o") ?? "unknown"}");
            sb.AppendLine($"OS:              {info?.Os ?? Environment.OSVersion.ToString()}");
            sb.AppendLine($"CLR:             {info?.Clr ?? Environment.Version.ToString()}");
            sb.AppendLine($"Base directory:  {info?.BaseDirectory ?? baseDir}");
            sb.AppendLine($"Executable:      {info?.Executable ?? "unknown"}");
            sb.AppendLine();

            sb.AppendLine("--- Exception ---");
            if (!string.IsNullOrWhiteSpace(info?.ExceptionType))
            {
                sb.AppendLine($"Type:    {info.ExceptionType}");
                sb.AppendLine($"Source:  {info.Source}");
                sb.AppendLine($"Message: {info.Message}");
                sb.AppendLine();
                sb.AppendLine("Stack trace:");
                sb.AppendLine(string.IsNullOrWhiteSpace(info.StackTrace) ? "(none)" : info.StackTrace);

                if (!string.IsNullOrWhiteSpace(info.InnerException))
                {
                    sb.AppendLine();
                    sb.AppendLine("Inner exception:");
                    sb.AppendLine(info.InnerException);
                }
            }
            else
            {
                sb.AppendLine("No managed exception was recorded.");
                sb.AppendLine("The process probably terminated abruptly (native crash, forced kill,");
                sb.AppendLine("fail-fast, or stack overflow). See the session log below.");
            }

            sb.AppendLine();
            sb.AppendLine("--- Session log (tail) ---");

            string? sessionLog = info?.SessionLog;
            if (string.IsNullOrWhiteSpace(sessionLog) || !File.Exists(sessionLog))
                sessionLog = LogManager.FindLatestSessionLog(baseDir);

            if (!string.IsNullOrWhiteSpace(sessionLog) && File.Exists(sessionLog))
            {
                sb.AppendLine($"File: {sessionLog}");
                sb.AppendLine();
                sb.AppendLine(ReadLogTail(sessionLog));
            }
            else
            {
                sb.AppendLine("(no session log found)");
            }

            sb.AppendLine();
            sb.AppendLine("============================================================");
            sb.AppendLine(" Attach this file to a GitHub issue to help reproduce the crash.");
            sb.AppendLine("============================================================");

            return sb.ToString();
        }

        private static string ReadLogTail(string path)
        {
            try
            {
                using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                long bytesToRead = Math.Min(stream.Length, MaxSessionLogBytes);
                stream.Seek(-bytesToRead, SeekOrigin.End);

                using StreamReader reader = new(stream, Encoding.UTF8);
                string text = reader.ReadToEnd();

                if (text.Length > MaxSessionLogBytes)
                    text = "...[truncated]\n" + text[^MaxSessionLogBytes..];

                return text;
            }
            catch (Exception ex)
            {
                return $"(could not read session log: {ex.Message})";
            }
        }

        private static async Task<(bool ok, string detail)> UploadReportAsync(string reportPath, CrashInfo info, int? exitCode, int parentPid, string baseDir)
        {
            try
            {
                string body;
                try
                {
                    body = File.ReadAllText(reportPath);
                }
                catch (Exception ex)
                {
                    return (false, ex.Message);
                }

                DateTime started = info.StartedUtc ?? info.TimestampUtc;
                int uptimeSeconds = Math.Max(0, (int)(info.TimestampUtc - started).TotalSeconds);

                Dictionary<string, string> query = new()
                {
                    ["version"] = info.Version,
                    ["timestamp"] = info.TimestampUtc.ToString("o"),
                    ["exception_type"] = string.IsNullOrWhiteSpace(info.ExceptionType) ? "UnexpectedProcessExit" : info.ExceptionType,
                    ["exception_message"] = Truncate(info.Message, 4000),
                    ["stack_trace"] = Truncate(info.StackTrace, 8000),
                    ["inner_exception"] = Truncate(info.InnerException, 8000),
                    ["context"] = Truncate($"watchdog;source={info.Source};pid={parentPid};exit={FormatExitCode(exitCode)};baseDir={baseDir}", 4000),
                    ["os_version"] = info.Os,
                    ["clr_version"] = info.Clr,
                    ["is_64bit"] = Environment.Is64BitOperatingSystem.ToString(),
                    ["uptime_seconds"] = uptimeSeconds.ToString()
                };

                string queryString = string.Join("&", query.Select(kvp => $"{Uri.EscapeDataString(kvp.Key)}={Uri.EscapeDataString(kvp.Value)}"));

                using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) };
                using StringContent content = new(body, Encoding.UTF8, "text/plain");
                using HttpResponseMessage response = await http.PutAsync($"{UploadEndpoint}?{queryString}", content).ConfigureAwait(false);

                string responseText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return response.IsSuccessStatusCode
                    ? (true, $"{(int)response.StatusCode} {response.StatusCode}")
                    : (false, $"{(int)response.StatusCode} {response.StatusCode} {responseText}".Trim());
            }
            catch (Exception ex)
            {
                return (false, ex.Message);
            }
        }

        private static bool TryRestart(string? exePath, string baseDir, out string error)
        {
            error = string.Empty;

            try
            {
                if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                    exePath = Environment.ProcessPath;

                if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                {
                    error = "The application executable could not be found.";
                    return false;
                }

                string workingDirectory = Directory.Exists(baseDir) ? baseDir : Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory;

                ProcessStartInfo psi = new()
                {
                    FileName = exePath,
                    WorkingDirectory = workingDirectory,
                    UseShellExecute = false
                };

                using Process? process = Process.Start(psi);
                if (process is null)
                {
                    error = "The operating system did not start a new process.";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool AskYesNo(string title, string message, bool defaultYes)
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    uint flags = MB_YESNO | MB_ICONQUESTION | MB_TOPMOST | MB_SETFOREGROUND;
                    if (!defaultYes)
                        flags |= MB_DEFBUTTON2;

                    int result = MessageBoxW(IntPtr.Zero, message, title, flags);
                    if (result != 0)
                        return result == IDYES;
                }
                else if (OperatingSystem.IsLinux())
                {
                    bool? result = RunLinuxDialog(
                        "zenity",
                        [
                            "--question",
                            $"--title={title}",
                            $"--text={message}",
                            "--width=520"
                        ]
                    );

                    if (result.HasValue)
                        return result.Value;

                    result = RunLinuxDialog(
                        "kdialog",
                        [
                            "--title",
                            title,
                            "--yesno",
                            message,
                            defaultYes ? "--defaultyes" : "--defaultno"
                        ]
                    );

                    if (result.HasValue)
                        return result.Value;
                }
            }
            catch
            {
                // Fall through to the console.
            }

            return AskConsole(title, message, defaultYes);
        }

        private static void ShowAlert(string title, string message, bool error)
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    uint flags = MB_OK | MB_TOPMOST | MB_SETFOREGROUND | (error ? MB_ICONERROR : MB_ICONWARNING);
                    int result = MessageBoxW(IntPtr.Zero, message, title, flags);
                    if (result != 0)
                        return;
                }
                else if (OperatingSystem.IsLinux())
                {
                    bool? result = RunLinuxDialog(
                        "zenity",
                        [
                            error ? "--error" : "--warning",
                            $"--title={title}",
                            $"--text={message}",
                            "--width=520"
                        ]
                    );

                    if (result.HasValue)
                        return;

                    result = RunLinuxDialog(
                        "kdialog",
                        [
                            error ? "--error" : "--sorry",
                            title,
                            message
                        ]
                    );

                    if (result.HasValue)
                        return;
                }
            }
            catch
            {
                // Fall through to the console.
            }

            try
            {
                Console.WriteLine($"[{title}] {message}");
            }
            catch
            {
                // No console available.
            }
        }

        private static bool? RunLinuxDialog(string fileName, string[] arguments)
        {
            try
            {
                ProcessStartInfo psi = new()
                {
                    FileName = fileName,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                foreach (string argument in arguments)
                    psi.ArgumentList.Add(argument);

                using Process? process = Process.Start(psi);
                if (process is null)
                    return null;

                if (!process.WaitForExit(120_000))
                {
                    try
                    {
                        process.Kill();
                    }
                    catch { }

                    return false;
                }

                return process.ExitCode == 0;
            }
            catch
            {
                return null;
            }
        }

        private static bool AskConsole(string title, string message, bool defaultYes)
        {
            try
            {
                if (Console.IsInputRedirected || !Environment.UserInteractive)
                    return false;

                Console.WriteLine();
                Console.WriteLine($"[{title}] {message}");
                Console.Write(defaultYes ? " [Y/n]: " : " [y/N]: ");

                string? answer = Console.ReadLine();
                if (answer is null)
                    return false;

                if (answer.Length == 0)
                    return defaultYes;

                return answer.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return defaultYes;
            }
        }

        private static void AppendWatchdogLog(string baseDir, string message)
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}";

            try
            {
                Console.WriteLine($"[watchdog] {message}");
            }
            catch { }

            foreach (string directory in new[]
            {
                Path.Combine(baseDir, "logs"),
                Path.Combine(Path.GetTempPath(), StateRootName, "logs")
            })
            {
                try
                {
                    Directory.CreateDirectory(directory);
                    string path = Path.Combine(directory, "watchdog.log");

                    if (File.Exists(path) && new FileInfo(path).Length > MaxWatchdogLogBytes)
                        File.Move(path, Path.Combine(directory, "watchdog.old.log"), overwrite: true);

                    File.AppendAllText(path, line);
                    return;
                }
                catch
                {
                    // Try the fallback directory.
                }
            }
        }

        private static void TryAppendFallbackLog(string message)
        {
            try
            {
                string directory = Path.Combine(Path.GetTempPath(), StateRootName, "logs");
                Directory.CreateDirectory(directory);
                File.AppendAllText(
                    Path.Combine(directory, "watchdog.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {message}{Environment.NewLine}"
                );
            }
            catch
            {
                // Nothing else we can do.
            }
        }

        private static CrashInfo? TryReadCrashInfo(string stateDir)
        {
            try
            {
                string path = Path.Combine(stateDir, "crash.json");
                return File.Exists(path) ? JsonSerializer.Deserialize<CrashInfo>(File.ReadAllText(path), JsonOptions) : null;
            }
            catch
            {
                return null;
            }
        }

        private static RunningInfo? TryReadRunningInfo(string stateDir)
        {
            try
            {
                string path = Path.Combine(stateDir, "running.json");
                return File.Exists(path) ? JsonSerializer.Deserialize<RunningInfo>(File.ReadAllText(path), JsonOptions) : null;
            }
            catch
            {
                return null;
            }
        }

        private static DateTime? TryGetCurrentProcessStartTime()
        {
            try
            {
                return Process.GetCurrentProcess().StartTime.ToUniversalTime();
            }
            catch
            {
                return null;
            }
        }

        private static void Cleanup(string stateDir)
        {
            try
            {
                if (Directory.Exists(stateDir))
                    Directory.Delete(stateDir, recursive: true);
            }
            catch { }
        }

        private static string FormatExitCode(int? exitCode) =>
            exitCode.HasValue ? exitCode.Value.ToString() : "unknown";

        private static string Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            return value.Length <= maxLength ? value : value[..maxLength] + "...[truncated]";
        }

        private static int ParseIntArg(string[] args, string name, int fallback)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length && int.TryParse(args[i + 1], out int value))
                    return value;

                if (args[i].StartsWith(name + "=", StringComparison.OrdinalIgnoreCase) && int.TryParse(args[i][(name.Length + 1)..], out int inlineValue))
                    return inlineValue;
            }

            return fallback;
        }

        private static string ParseStringArg(string[] args, string name, string fallback)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i].Equals(name, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    return args[i + 1].Trim('"');

                if (args[i].StartsWith(name + "=", StringComparison.OrdinalIgnoreCase))
                    return args[i][(name.Length + 1)..].Trim('"');
            }

            return fallback;
        }

        private sealed class RunningInfo
        {
            public int Pid { get; set; }
            public string Session { get; set; } = string.Empty;
            public string BaseDirectory { get; set; } = string.Empty;
            public string Executable { get; set; } = string.Empty;
            public DateTime StartedUtc { get; set; }
        }

        private sealed class WatchdogInfo
        {
            public int Pid { get; set; }
            public DateTime StartedUtc { get; set; }
        }

        private sealed class CrashInfo
        {
            public int Pid { get; set; }
            public DateTime TimestampUtc { get; set; }
            public string Source { get; set; } = string.Empty;
            public string ExceptionType { get; set; } = string.Empty;
            public string Message { get; set; } = string.Empty;
            public string StackTrace { get; set; } = string.Empty;
            public string InnerException { get; set; } = string.Empty;
            public string Version { get; set; } = string.Empty;
            public string Os { get; set; } = string.Empty;
            public string Clr { get; set; } = string.Empty;
            public string BaseDirectory { get; set; } = string.Empty;
            public string? Executable { get; set; }
            public DateTime? StartedUtc { get; set; }
            public string? SessionLog { get; set; }
        }
    }
}