using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using AvaloniaUI;

/// <summary>
/// Runtime tests for VideoPlayerSession pause/resume and teardown lifecycle.
/// Each scenario runs in its own child process so LibVLC's native stderr can be
/// captured and checked for decoder errors (get_buffer()/no frame!/thread_get).
/// The child uses an off-screen Avalonia window; no platform-specific APIs.
/// </summary>
class TestApp : Application {
    public static string Mode = string.Empty;
    public static string FilePath = string.Empty;
    private static int failures;

    public override void OnFrameworkInitializationCompleted () {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var win = new Window {
                Width = 480,
                Height = 300,
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Position = new PixelPoint(-3000, -3000),
                Title = "video-test",
            };
            desktop.MainWindow = win;
            win.Show();
            _ = RunAsync(desktop, win);
        }
        base.OnFrameworkInitializationCompleted();
    }

    static void Log (string message) {
        try {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {message}");
            Console.Out.Flush();
        } catch { }
    }

    static void Check (bool condition, string message) {
        if (condition) return;
        failures++;
        Log("TEST-ASSERT: " + message);
    }

    static async Task Wait (int milliseconds) => await Task.Delay(milliseconds);

    static void Stress () {
        for (int i = 0; i < 16; i++) {
            var block = new byte[1 << 20];
            block[0] = 1;
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
    }

    static async Task<bool> WaitUntil (Func<bool> predicate, int timeoutMs) {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline) {
            if (predicate()) return true;
            await Wait(40);
        }
        return predicate();
    }

    static VideoPlayerSession Create (Window win, string file) {
        var session = new VideoPlayerSession();
        session.Failed += message => Log("TEST-FAIL Failed event: " + message);
        win.Content = session.Surface;
        if (!session.Initialize(file, out string? error)) {
            Check(false, "Initialize failed: " + error);
        }
        return session;
    }

    static async Task PauseResume (Window win, string file) {
        for (int cycle = 0; cycle < 2; cycle++) {
            Log($"pause-resume cycle {cycle}");
            VideoPlayerSession session = Create(win, file);
            await Wait(200);
            session.Play();
            await Wait(850);
            Check(session.IsPlaying, "playing before pause");
            session.Pause();
            await Wait(150);
            Check(!session.IsPlaying, "paused state");
            long pausedAt = session.Time;
            session.Play();
            await Wait(250);
            Check(session.IsPlaying, "playing after resume");
            bool advanced = await WaitUntil(() => session.Time >= pausedAt + 80, 2000);
            Check(advanced, $"resume advanced from {pausedAt}ms to {session.Time}ms");
            session.Dispose();
            win.Content = null;
            Stress();
            await Wait(100);
        }
    }

    static async Task CloseOpen (Window win, string file) {
        for (int cycle = 0; cycle < 3; cycle++) {
            Log($"close-open cycle {cycle}");
            VideoPlayerSession first = Create(win, file);
            await Wait(150);
            first.Play();
            await Wait(750);
            Check(first.IsPlaying, "first session playing");
            Check(first.Time > 0, "first session progressed");
            first.Dispose();
            win.Content = null;
            Stress();
            await Wait(100);

            VideoPlayerSession second = Create(win, file);
            await Wait(150);
            second.Play();
            await Wait(800);
            Check(second.IsPlaying, "reopened session playing");
            bool advanced = await WaitUntil(() => second.Time >= 100, 2000);
            Check(advanced, $"reopened session progressed to {second.Time}ms");
            second.Dispose();
            win.Content = null;
            Stress();
            await Wait(100);
        }
    }

    static async Task Chaos (Window win, string file) {
        var rng = new Random(42);
        for (int cycle = 0; cycle < 3; cycle++) {
            Log($"chaos cycle {cycle}");
            VideoPlayerSession session = Create(win, file);
            await Wait(150 + rng.Next(0, 400));
            session.Play();
            await Wait(150 + rng.Next(0, 350));
            for (int step = 0; step < 10; step++) {
                session.TogglePlayPause();
                await Wait(rng.Next(0, 50));
                if (rng.Next(3) == 0) {
                    long half = Math.Max(1, session.Length / 2);
                    session.Time = rng.Next(0, (int)Math.Min(int.MaxValue, half + 1));
                }
                session.TogglePlayPause();
                await Wait(rng.Next(0, 70));
            }
            session.Pause();
            await Wait(rng.Next(0, 100));
            session.SeekPreview(500);
            session.Play();
            await Wait(300);
            Log($"chaos after time={session.Time} playing={session.IsPlaying}");
            session.Dispose();
            win.Content = null;
            Stress();
            await Wait(50);
        }
    }

    static async Task Parallel (Window win, string file) {
        for (int cycle = 0; cycle < 2; cycle++) {
            Log($"parallel cycle {cycle}");
            VideoPlayerSession a = Create(win, file);
            VideoPlayerSession b = Create(win, file);
            win.Content = a.Surface;
            a.Play();
            await Wait(250);
            win.Content = b.Surface;
            b.Play();
            await Wait(250);
            a.Pause();
            await Wait(30);
            b.Pause();
            await Wait(30);
            a.Play();
            b.Play();
            await Wait(400);
            Check(a.IsPlaying, "parallel session A playing");
            Check(b.IsPlaying, "parallel session B playing");
            a.Dispose();
            b.Dispose();
            win.Content = null;
            Stress();
            await Wait(50);
        }
    }

    static async Task RunAsync (IClassicDesktopStyleApplicationLifetime desktop, Window win) {
        try {
            Log($"scenario={Mode} file={FilePath}");
            switch (Mode) {
                case "pause-resume":
                    await PauseResume(win, FilePath);
                    break;
                case "close-open":
                    await CloseOpen(win, FilePath);
                    break;
                case "chaos":
                    await Chaos(win, FilePath);
                    break;
                case "parallel":
                    await Parallel(win, FilePath);
                    break;
                default:
                    Check(false, "unknown scenario: " + Mode);
                    break;
            }
        } catch (Exception ex) {
            failures++;
            Log("TEST-EXCEPTION: " + ex);
        }
        Log(failures == 0 ? "TEST-RESULT PASS" : $"TEST-RESULT FAIL ({failures})");
        if (failures != 0) Environment.ExitCode = 1;
        Log("DONE");
        await Wait(250);
        desktop.Shutdown(failures == 0 ? 0 : 1);
    }
}

class Program {
    static readonly Regex BadOutput = new(
        @"get_buffer\(\) failed|no frame!|thread_get_buffer|ExecutionEngineException|Unhandled exception|TEST-EXCEPTION|TEST-ASSERT|TEST-FAIL",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static string[] Scenarios => new[] { "pause-resume", "close-open", "chaos", "parallel" };

    static string ResolveMedia (string[] args) {
        if (args.Length > 0 && File.Exists(args[0])) return Path.GetFullPath(args[0]);
        return Path.Combine(AppContext.BaseDirectory, "Assets", "h264_720p.mp4");
    }

    static int RunChild (string[] args) {
        if (args.Length < 3) {
            Console.Error.WriteLine("Usage: --child <scenario> <file>");
            return 2;
        }
        TestApp.Mode = args[1];
        TestApp.FilePath = Path.GetFullPath(args[2]);
        return AppBuilder.Configure<TestApp>()
            .UsePlatformDetect()
            .StartWithClassicDesktopLifetime(Array.Empty<string>());
    }

    static (bool ok, StringBuilder report) RunScenario (string scenario, string media) {
        var report = new StringBuilder();
        var processPath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(processPath)) {
            report.AppendLine("Could not resolve test process path.");
            return (false, report);
        }

        var startInfo = new ProcessStartInfo {
            FileName = processPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        if (string.Equals(Path.GetFileNameWithoutExtension(processPath), "dotnet", StringComparison.OrdinalIgnoreCase)) {
            string? assembly = Assembly.GetEntryAssembly()?.Location;
            if (!string.IsNullOrEmpty(assembly)) startInfo.ArgumentList.Add(assembly);
        }
        startInfo.ArgumentList.Add("--child");
        startInfo.ArgumentList.Add(scenario);
        startInfo.ArgumentList.Add(media);

        using var process = new Process { StartInfo = startInfo };
        var stdout = new StringBuilder();
        var stderr = new StringBuilder();
        process.OutputDataReceived += (_, e) => {
            if (e.Data is null) return;
            lock (stdout) stdout.AppendLine(e.Data);
        };
        process.ErrorDataReceived += (_, e) => {
            if (e.Data is null) return;
            lock (stderr) stderr.AppendLine(e.Data);
        };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (!process.WaitForExit(120_000)) {
            try { process.Kill(entireProcessTree: true); } catch { }
            report.AppendLine("Timed out after 120s.");
            return (false, report);
        }
        process.WaitForExit();

        string outText;
        string errText;
        lock (stdout) outText = stdout.ToString();
        lock (stderr) errText = stderr.ToString();
        report.Append(outText);
        report.Append(errText);

        var badLines = new List<string>();
        foreach (string line in (outText + "\n" + errText).Split('\n')) {
            if (BadOutput.IsMatch(line)) badLines.Add(line.Trim());
        }
        bool hasDone = outText.Contains("DONE", StringComparison.Ordinal);
        bool passed = process.ExitCode == 0 && hasDone && badLines.Count == 0;
        if (!passed) {
            if (process.ExitCode != 0) report.AppendLine($"Exit code: {process.ExitCode}");
            if (!hasDone) report.AppendLine("Child did not reach DONE.");
            foreach (string line in badLines.Take(8)) report.AppendLine("BAD: " + line);
            if (badLines.Count > 8) report.AppendLine($"... and {badLines.Count - 8} more bad lines");
        }
        return (passed, report);
    }

    [STAThread]
    public static int Main (string[] args) {
        if (args.Length > 0 && args[0] == "--child") return RunChild(args);

        string media = ResolveMedia(args);
        Console.WriteLine($"Video lifecycle tests using {media}");
        if (!File.Exists(media)) {
            Console.Error.WriteLine("Test media not found.");
            return 2;
        }

        int failed = 0;
        foreach (string scenario in Scenarios) {
            Console.Write($"Running {scenario} ... ");
            Console.Out.Flush();
            var (ok, report) = RunScenario(scenario, media);
            Console.WriteLine(ok ? "PASS" : "FAIL");
            if (!ok) {
                failed++;
                Console.WriteLine(report.ToString());
            }
        }
        Console.WriteLine(failed == 0 ? "ALL VIDEO LIFECYCLE TESTS PASSED" : $"{failed} SCENARIO(S) FAILED");
        return failed == 0 ? 0 : 1;
    }
}
