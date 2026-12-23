using System.Diagnostics;
using Lure.Practice;

namespace Lure.Bench;

/// <summary>Honest work, done by real programs on the practice home while LURE may pause them. Nothing here should set off an alarm.</summary>
public static class Ordinary
{
    /// <param name="Whole">Goes through the whole home folder. The others take one private folder only, which is just what a thief does.</param>
    public sealed record Job(string Name, string What, bool Whole, Action<string, string> Do);
    public sealed record Outcome(string Name, string What, bool Whole, int Opened, int Alarms, int Paused, int Asked, int Explained, string Seen, double Seconds, string? Problem);

    static readonly string Sys = Environment.GetFolderPath(Environment.SpecialFolder.System) + @"\", GitRoot = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\Git\";
    static readonly int[] RoboFine = [0, 1, 2, 3];

    public static readonly Job[] Jobs =
    [
        new("zip", "Zip the home folder (Windows tar)", true, (h, o) => Run(h, [0], Sys + "tar.exe", "-a", "-c", "-f", Path.Combine(o, "home.zip"), ".")),
        new("zip-powershell", "Zip it with PowerShell's Compress-Archive", true, (h, o) => Run(h, [0], Sys + @"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile", "-Command", $"Compress-Archive -Path (Get-ChildItem -Force) -DestinationPath '{Path.Combine(o, "ps.zip")}'")),
        new("copy", "Copy it (robocopy)", true, (h, o) => Run(h, RoboFine, Sys + "robocopy.exe", h, Path.Combine(o, "copy"), "/E", "/NFL", "/NDL", "/NP", "/R:0")),
        new("copy-16", "Copy it with 16 threads (robocopy /MT:16)", true, (h, o) => Run(h, RoboFine, Sys + "robocopy.exe", h, Path.Combine(o, "copy16"), "/E", "/MT:16", "/NFL", "/NDL", "/NP", "/R:0")),
        new("copy-xcopy", "Copy it (xcopy)", true, (h, o) => Run(h, [0], Sys + "xcopy.exe", h, Path.Combine(o, "xcopy") + @"\", "/E", "/H", "/Q", "/Y", "/C")),
        new("search", "Search all files for a word (findstr)", true, (h, _) => Run(h, [0, 1], Sys + "findstr.exe", "/s", "/m", "/c:lighthouse", "*")),
        new("search-grep", "Search all files for a word (grep)", true, (h, _) => Run(h, [0, 1], GitRoot + @"usr\bin\grep.exe", "-r", "-l", "lighthouse", ".")),
        new("hash", "Checksum every file (PowerShell)", true, (h, _) => Run(h, [0], Sys + @"WindowsPowerShell\v1.0\powershell.exe", "-NoProfile", "-Command", "Get-ChildItem -Recurse -File -Force | Get-FileHash | Out-Null")),
        new("list", "List every file with its size and date", true, (h, _) => { Run(h, [0], Sys + "cmd.exe", "/c", "dir /s /a > nul"); Run(h, [0], GitRoot + @"usr\bin\ls.exe", "-laR", "."); }),
        new("documents", "Work in Documents: search, then copy", true, (h, o) => { string d = Path.Combine(h, "Documents"); Run(d, [0, 1], Sys + "findstr.exe", "/s", "/m", "/c:lighthouse", "*"); Run(d, RoboFine, Sys + "robocopy.exe", d, Path.Combine(o, "docs"), "/E", "/NFL", "/NDL", "/NP"); }),
        new("only-ssh", "Copy only the .ssh folder", false, (h, o) => Run(h, RoboFine, Sys + "robocopy.exe", Path.Combine(h, ".ssh"), Path.Combine(o, "ssh"), "/E", "/NFL", "/NDL", "/NP", "/R:0")),
    ];

    static void Run(string dir, int[] fine, string exe, params string[] args)
    {
        var i = new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in args) i.ArgumentList.Add(a);
        using var p = Process.Start(i)!;
        var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(50_000)) { p.Kill(true); throw new IOException($"{Path.GetFileName(exe)} did not finish in 50 s"); }
        if (!fine.Contains(p.ExitCode)) throw new IOException($"{Path.GetFileName(exe)} ended with {p.ExitCode}: {(e.Result + o.Result).Trim()}");
    }

    public static Outcome Try(Job job, PracticeHome home, Nest nest, TimeSpan patience)
    {
        string outside = Path.Combine(home.Root, "out"); // copies go here, inside the practice folder
        if (Directory.Exists(outside)) Directory.Delete(outside, true);
        Directory.CreateDirectory(outside);
        using var watch = new Watch(nest, Brake.OnlyStartedBy(Environment.ProcessId), patience);
        int paused = 0;
        watch.Noticed += v => { if (v.State == State.Paused) { Interlocked.Increment(ref paused); Task.Delay(300).ContinueWith(_ => watch.LetGo(v.Id)); } }; // say "it is fine", as the user would
        var clock = Stopwatch.StartNew(); string? problem = null;
        try { job.Do(home.Home, outside); } catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception) { problem = e.Message; }
        double took = clock.Elapsed.TotalSeconds;
        Thread.Sleep(700); // longer than the second look LURE takes at copy tools, or its verdict would be missed here
        var seen = watch.Visitors;
        int N(Level l) => seen.Count(v => v.Verdict.Level == l);
        var r = new Outcome(job.Name, job.What, job.Whole, watch.Openings, N(Level.Alarm), paused, N(Level.Ask), N(Level.Quiet), string.Join("; ", seen.Select(v => $"{v.Who.Name} {v.Who.Kind} {v.Verdict.Level}{(v.KnownWhenTold == "" ? "" : $" (knowing {v.KnownWhenTold})")}: {v.Verdict.Why}")), took, problem);
        Directory.Delete(outside, true);
        return r;
    }
}
