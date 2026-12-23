using System.Diagnostics;
using Lure.Practice;

namespace Lure.Tests;

/// <summary>Real fake files, the real watcher and real practice thieves, in a practice home of their own. Only programs started here can be paused.</summary>
public class WholeThing : IDisposable
{
    static readonly int Number = int.Parse(Environment.GetEnvironmentVariable("LURE_TEST_HOME") ?? "91"); // another number for each part, when parts run at the same time
    static readonly string Bin = AppContext.BaseDirectory;
    readonly PracticeHome _home;
    readonly List<Process> _started = [];
    Nest? _nest;

    public WholeThing()
    {
        Watch.Ringer = Path.Combine(Bin, "lure.exe");
        Nest.Open(Path.Combine(PracticeHome.RootOf(Number), "nest.json"))?.Remove();
        _home = PracticeHome.Create(Number);
    }

    public void Dispose()
    {
        foreach (var p in _started) { if (!p.HasExited) p.Kill(true); p.WaitForExit(); p.Dispose(); }
        if (File.Exists(_home.BookPath)) Nest.Open(_home.BookPath)!.Remove();
        PracticeHome.Remove(Number);
        GC.SuppressFinalize(this);
    }

    Nest Place() => _nest = Nest.Place(_home.Home, _home.BookPath, practice: true);
    Process Start(string exe, params string[] args) { var p = Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true })!; _started.Add(p); return p; }
    Process Thief(string plan) => Start(Path.Combine(Bin, "lure-practice.exe"), "steal", "--plan", plan, "--home", Number.ToString());
    static bool Until(Func<bool> f) { var w = Stopwatch.StartNew(); while (!f()) { if (w.ElapsedMilliseconds > 30_000) return false; Thread.Sleep(5); } return true; }
    static Brake Ours => Brake.OnlyStartedBy(Environment.ProcessId);
    Dictionary<string, string> Everything() => Directory.EnumerateFileSystemEntries(_home.Home, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = 0 })
        .ToDictionary(p => p, p => Directory.Exists(p) ? "folder" : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(p))));

    static void Same(string different) => Assert.True(different == "", "Different:\n" + different);

    [Fact]
    public void Taking_the_fakes_away_leaves_the_home_exactly_as_it_was()
    {
        var before = Everything();
        Place();
        Assert.True(Everything().Count > before.Count + 30);
        Assert.Empty(_nest!.Remove());
        var after = Everything();
        Same(string.Join("\n", after.Keys.Except(before.Keys)));
        Same(string.Join("\n", before.Where(b => after.GetValueOrDefault(b.Key) != b.Value).Select(b => b.Key)));
        Assert.False(File.Exists(_home.BookPath));
    }

    [Fact]
    public void A_folder_that_exists_is_never_used()
    {
        string mine = Path.Combine(_home.Home, @"AppData\Roaming\Electrum\wallets"); Directory.CreateDirectory(mine);
        File.WriteAllText(Path.Combine(mine, "default_wallet"), "mine");
        Place();
        Assert.DoesNotContain(_nest!.Folders, f => f.Folder.Contains("Electrum"));
        _nest.Remove();
        Assert.Equal("mine", File.ReadAllText(Path.Combine(mine, "default_wallet")));
    }

    [Fact]
    public void A_fake_that_somebody_changed_is_left_alone()
    {
        Place();
        string f = Path.Combine(_home.Home, @".ssh\backup\config"); File.WriteAllText(f, "somebody wrote here");
        Assert.Equal([f], _nest!.Remove());
        Assert.Equal("somebody wrote here", File.ReadAllText(f));
        File.Delete(f); Assert.Empty(_nest.Remove());
    }

    [Fact] public void Placing_twice_is_refused() { Place(); Assert.Throws<Lure.RefusedException>(() => Place()); }

    [Theory, InlineData("straight"), InlineData("shuffled"), InlineData("eight-at-once"), InlineData("suspicious"), InlineData("through-cmd")]
    public void A_thief_is_named_and_stands_still_until_it_is_let_go(string plan)
    {
        Place();
        using var watch = new Watch(_nest!, Ours);
        Assert.Equal(watch.Folders, watch.Listening);
        var thief = Thief(plan);
        Assert.True(Until(() => watch.Visitors.Any(v => v.State == State.Paused)), "not paused");
        var v = watch.Visitors.Single(v => v.State == State.Paused);
        Assert.Equal((thief.Id, Level.Alarm), (v.Who.Pid, v.Verdict.Level));
        Thread.Sleep(100);
        using var j = new Journal(_home.JournalPath, false);
        int read = j.Lines().Count; Thread.Sleep(400);
        Assert.Equal(read, j.Lines().Count);
        Assert.False(thief.HasExited);
        Assert.True(watch.LetGo(v.Id));
        Assert.True(thief.WaitForExit(20_000), "did not go on");
        Assert.True(j.Finished != 0, "it ended without finishing its list"); // on a busy PC it may have had nothing left to read, so counting files proves nothing here
    }

    /// <summary>The honest limit: whoever knows exactly which file to read, and reads only that one, meets no fake.</summary>
    [Fact]
    public void A_thief_that_takes_one_exact_real_file_is_not_noticed()
    {
        Place();
        using var watch = new Watch(_nest!, Ours);
        var thief = Start(Path.Combine(Bin, "lure-practice.exe"), "one", "--file", "AppData/Local/Google/Chrome/User Data/Default/Login Data", "--home", Number.ToString());
        Assert.True(thief.WaitForExit(30_000), "the thief did not finish");
        Thread.Sleep(500);
        Assert.Equal(0, thief.ExitCode);
        Assert.DoesNotContain(watch.Visitors, v => v.Who.Pid == thief.Id);
    }

    /// <summary>The rehearsal at the start uses numbers too. They were given out a second time once, and "let it go on" freed the wrong program.</summary>
    [Fact]
    public void A_visitor_number_is_never_used_twice()
    {
        Place();
        using var watch = new Watch(_nest!, Ours);
        int used = watch.LastNumber;
        Assert.True(used > 0);
        var thief = Thief("straight");
        Assert.True(Until(() => watch.Visitors.Any(v => v.Who.Pid == thief.Id && v.State == State.Paused)), "not paused");
        Assert.True(watch.Visitors.Single(v => v.Who.Pid == thief.Id).Id > used);
    }

    [Fact]
    public void By_default_it_only_tells()
    {
        Place();
        using var watch = new Watch(_nest!, Brake.TellOnly);
        var thief = Thief("straight");
        Assert.True(thief.WaitForExit(30_000), "the thief did not finish");
        Assert.True(Until(() => watch.Visitors.Any(v => v.Verdict.Level == Level.Alarm)), "no alarm");
        var v = watch.Visitors.Single(v => v.Verdict.Level == Level.Alarm);
        Assert.Equal((thief.Id, State.Running, "pausing is off"), (v.Who.Pid, v.State, v.NotPaused));
    }

    [Fact]
    public void Closing_lure_lets_the_paused_program_go()
    {
        Place();
        Process thief;
        using (var watch = new Watch(_nest!, Ours)) { thief = Thief("straight"); Assert.True(Until(() => watch.Visitors.Any(v => v.State == State.Paused)), "not paused"); }
        Assert.True(thief.WaitForExit(30_000), "the thief did not finish");
        Assert.False(File.Exists(_home.BookPath + ".paused"));
    }

    [Fact]
    public void After_a_crash_the_next_start_lets_the_paused_program_go()
    {
        var thief = Thief("patient");
        Assert.True(Until(() => Who.Look(thief.Id).Created != 0), "the thief is gone");
        var (hold, problem) = Ours.Pause(Who.Look(thief.Id));
        Assert.Null(problem);
        string list = Path.Combine(_home.Root, "crash.paused");
        File.WriteAllLines(list, [$"{thief.Id} {hold!.Programs[0].Created + 1}"]); // same number, other program: must not be touched
        Assert.Equal(0, Brake.LetGoFrom(list));
        File.WriteAllLines(list, [.. hold.Programs.Select(p => $"{p.Pid} {p.Created}")]);
        Assert.Equal(hold.Programs.Count, Brake.LetGoFrom(list));
        Assert.False(File.Exists(list));
        Assert.True(thief.WaitForExit(30_000), "the thief did not finish");
    }
}
