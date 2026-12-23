using System.Diagnostics;
using Lure.Practice;

namespace Lure.Bench;

/// <summary>One practice thief in one practice home.</summary>
public sealed record Run(string Plan, bool Noticed, bool Paused, bool RightProgram, int RealReached, int RealWanted, int FakeOpened, double MsStartToFake, double MsToHear, double MsFakeToTold, double MsFakeToPause, int WrongAccused, int ReadAfterPause, string? Problem);

public static class Runner
{
    public static readonly string ThiefExe = Path.Combine(AppContext.BaseDirectory, "lure-practice.exe");
    static double Ms(long a, long b) => a == 0 || b == 0 ? -1 : (b - a) * 1000.0 / Stopwatch.Frequency;

    public static Process StartThief(string plan, int number) => Process.Start(new ProcessStartInfo(ThiefExe, ["steal", "--plan", plan, "--home", number.ToString()]) { UseShellExecute = false, CreateNoWindow = true })!;

    /// <summary>How many of the "real" secrets this plan reads when nobody is watching, and how long it takes.</summary>
    public static (int Real, double Ms) Alone(Plan plan, PracticeHome home, int number)
    {
        using (var p = StartThief(plan.Name, number)) p.WaitForExit();
        using var j = new Journal(home.JournalPath, false);
        return (Real(j, home), Ms(j.Started, j.Finished));
    }

    /// <summary>From the thief finishing its first fake file to LURE hearing about it. Below zero is good: LURE knew while the thief was still reading.</summary>
    static double Hear(Journal j, PracticeHome home, Visitor? v)
    {
        var first = j.Lines().Where(l => !home.Secrets.Contains(l.Name, StringComparer.OrdinalIgnoreCase) && !home.Ordinary.Contains(l.Name, StringComparer.OrdinalIgnoreCase)).MinBy(l => l.Ticks);
        return first is null || v is null ? double.NaN : (v.FirstSecret - first.Ticks) * 1000.0 / Stopwatch.Frequency;
    }

    static int Real(Journal j, PracticeHome home, long until = long.MaxValue) => j.Lines().Where(l => l.Ticks <= until && home.Secrets.Contains(l.Name, StringComparer.OrdinalIgnoreCase)).Select(l => l.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count();

    public static Run Once(Plan plan, PracticeHome home, int number, Nest nest, int wanted, bool pause, TimeSpan patience = default, double idle = 0)
    {
        File.Delete(home.JournalPath);
        using var watch = new Watch(nest, pause ? Brake.OnlyStartedBy(Environment.ProcessId) : Brake.TellOnly, patience);
        if (watch.Listening < watch.Folders) Console.WriteLine($"   only {watch.Listening} of {watch.Folders} folders answer");
        Thread.Sleep(TimeSpan.FromSeconds(idle));
        using var thief = StartThief(plan.Name, number);
        var clock = Stopwatch.StartNew(); string? problem = null;
        while (!thief.HasExited && !watch.Visitors.Any(v => v.State == State.Paused))
        {
            if (clock.Elapsed.TotalSeconds > 30) { problem = "took longer than 30 s"; break; }
            Thread.Sleep(5);
        }
        Thread.Sleep(thief.HasExited ? 60 : 250); // give a thief that is not really standing still the chance to go on
        var alarms = watch.Visitors.Where(v => v.Verdict.Level == Level.Alarm).ToList();
        var mine = alarms.FirstOrDefault(v => v.Who.Pid == thief.Id) ?? alarms.FirstOrDefault(v => v.Who.StartedBy(thief.Id));
        foreach (var a in alarms.Where(v => v != mine)) Console.WriteLine($"   accused: {a.Who.Name} pid {a.Who.Pid} (thief is {thief.Id}) kind {a.Who.Kind} parent {a.Who.Parent()?.Name} read by {a.Reader.Name}: {string.Join(", ", a.Secrets)}");
        Run r;
        using (var j = new Journal(home.JournalPath, false))
        {
            long stop = mine?.PausedAt ?? 0, told = mine?.ToldAt ?? 0;
            r = new(plan.Name, mine != null, mine?.State == State.Paused, mine?.Who.Pid == thief.Id, Real(j, home, pause || told == 0 ? long.MaxValue : told), wanted, mine?.Secrets.Count ?? 0,
                Ms(j.Started, mine?.FirstSecret ?? 0), Hear(j, home, mine), Ms(mine?.FirstSecret ?? 0, told), Ms(mine?.FirstSecret ?? 0, stop), alarms.Count - (mine != null ? 1 : 0),
                stop == 0 ? 0 : j.Lines().Count(l => l.Ticks > stop + Stopwatch.Frequency / 50), problem);
        }
        // The thief is ours. Let it go on, then close it, so nothing stays behind.
        watch.LetAllGo();
        if (!thief.HasExited) { thief.Kill(true); thief.WaitForExit(); }
        return r;
    }
}
