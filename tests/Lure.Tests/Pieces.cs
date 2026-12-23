using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Lure.App;
using Lure.Practice;

namespace Lure.Tests;

/// <summary>The parts that need no running thief.</summary>
public class Pieces
{
    static Verdict Decide(Kind kind, int secrets, int ordinary = 0, bool adminOnly = false, bool script = false, bool trusted = false) => Judge.Decide(new(kind, adminOnly, script, secrets, ordinary, () => trusted));

    [Fact] public void Picking_a_secret_is_an_alarm() => Assert.Equal((Level.Alarm, true), (Decide(Kind.Program, 1).Level, Decide(Kind.Program, 1).MayPause));
    [Fact] public void Reading_only_ordinary_files_is_nothing() => Assert.Equal(Level.None, Decide(Kind.Program, 0, 9).Level);
    [Fact] public void Going_through_everything_with_a_known_tool_is_quiet() => Assert.Equal(Level.Quiet, Decide(Kind.Helper, 9, 2, adminOnly: true, trusted: true).Level);
    [Fact] public void Going_through_everything_with_an_unknown_program_asks() => Assert.Equal((Level.Ask, false), (Decide(Kind.Program, 9, 9).Level, Decide(Kind.Program, 9, 9).MayPause));
    [Fact] public void A_script_that_goes_through_everything_asks_even_if_its_engine_is_signed() => Assert.Equal(Level.Ask, Decide(Kind.Helper, 9, 9, script: true, trusted: true).Level);
    [Fact] public void One_ordinary_file_is_not_enough_of_an_excuse() => Assert.Equal(Level.Alarm, Decide(Kind.Program, 1, 1).Level);
    [Fact]
    public void A_copy_tool_with_nobody_behind_it_is_asked_about_and_never_paused()
    {
        Verdict V(int ordinary) => Judge.Decide(new(Kind.Helper, true, false, 5, ordinary, () => true, FileTool: true));
        Assert.Equal((Level.Ask, false), (V(0).Level, V(0).MayPause)); Assert.Equal(Level.Quiet, V(2).Level);
    }
    [Fact] public void An_installed_program_is_reported_but_not_paused() => Assert.Equal((Level.Alarm, false), (Decide(Kind.Program, 1, adminOnly: true).Level, Decide(Kind.Program, 1, adminOnly: true).MayPause));

    [Theory, InlineData(Kind.Security), InlineData(Kind.Service), InlineData(Kind.Explorer), InlineData(Kind.WindowsPart), InlineData(Kind.Unknown)]
    public void Windows_and_antivirus_never_raise_an_alarm(Kind kind)
    {
        for (int ordinary = 0; ordinary < 4; ordinary++) { var v = Decide(kind, 5, ordinary, adminOnly: true, trusted: true); Assert.NotEqual(Level.Alarm, v.Level); Assert.False(v.MayPause); }
    }

    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    [Fact] public void The_windows_kernel_is_windows() => Assert.Equal(Kind.Service, Who.Look(4).Kind); // it was accused once, see docs/DECISIONS.md
    [Fact] public void The_real_explorer_is_the_desktop() => Assert.Equal(Kind.Explorer, Who.KindOf(5000, Windows + @"\explorer.exe", 1, true, false));
    [Fact] public void A_program_that_only_calls_itself_explorer_is_not() => Assert.Equal(Kind.Program, Who.KindOf(5000, @"C:\Users\x\AppData\Local\Temp\explorer.exe", 1, false, false));
    [Fact] public void A_program_that_only_calls_itself_svchost_is_not() => Assert.Equal(Kind.Program, Who.KindOf(5000, @"C:\Users\x\Downloads\svchost.exe", 1, false, false));
    [Theory, InlineData(@"C:\Windows\System32\Robocopy.exe", true, true), InlineData(@"C:\Users\x\Downloads\robocopy.exe", false, false), InlineData(@"C:\Windows\System32\cmd.exe", true, false), InlineData(@"C:\Program Files\Python\python.exe", true, false)]
    public void Only_real_file_tools_get_a_second_look(string path, bool adminOnly, bool expected) => Assert.Equal(expected, new Who(5000, 1, path, 0, Who.KindOf(5000, path, 1, adminOnly, false), adminOnly).IsFileTool);
    [Fact] public void The_windows_folder_is_admin_only_and_this_project_is_not() => Assert.Equal((true, false), (Native.AdminOnlyPlace(Windows + @"\explorer.exe"), Native.AdminOnlyPlace(Environment.ProcessPath!.Contains("dotnet") ? typeof(Pieces).Assembly.Location : Environment.ProcessPath!)));

    [Fact]
    public void Nothing_above_lure_or_part_of_windows_can_be_paused()
    {
        foreach (var w in new[] { Who.Look(Environment.ProcessId), Who.Look(Environment.ProcessId).Parent(), Who.Look(4) })
            if (w != null) Assert.NotNull(Brake.OrdinaryPrograms.Pause(w).Problem);
        Assert.Equal("pausing is off", Brake.TellOnly.WhyNot(new Who(999_996, 1, @"D:\x.exe", 0, Kind.Program, false)));
    }

    public static IEnumerable<object[]> Fakes => Baits.All.SelectMany(f => f.Files.Select(b => new object[] { f.Folder, b.Name }));

    [Theory, MemberData(nameof(Fakes))]
    public void Fake_files_are_worthless(string folder, string name)
    {
        var bait = Baits.All.First(f => f.Folder == folder).Files.First(b => b.Name == name);
        var bytes = bait.Make();
        string text = Encoding.Latin1.GetString(bytes);
        // The text of keys and logins is packed as base64; unpack it, so nothing can hide in there.
        foreach (Match m in Regex.Matches(text.Replace("\n", ""), "[A-Za-z0-9+/]{40,}={0,2}")) if (m.Length % 4 == 0) text += "\n" + Encoding.Latin1.GetString(Convert.FromBase64String(m.Value));
        Assert.DoesNotMatch(@"AKIA[0-9A-Z]{16}|ASIA[0-9A-Z]{16}|gh[pousr]_\w{20}|sk-\w{20}|xox[abp]-|AIza[\w-]{30}|eyJ[\w-]{10,}\.|openssh-key-v1|\b[13][1-9A-HJ-NP-Za-km-z]{30,34}\b|\b0x[0-9a-fA-F]{40}\b", text);
        foreach (Match m in Regex.Matches(text, @"https?://([^/""'\s]+)|@([\w.-]+\.\w+)")) Assert.Matches(@"\.invalid|//site\d+\.inv", m.Value); // a database packs its columns together and keeps torn old rows
        if (bait.Secret) Assert.Contains("decoy", text, StringComparison.OrdinalIgnoreCase);
        if (text.StartsWith("SQLite format 3")) Assert.True(bytes.Length >= 4096 && bytes.Length % 4096 == 0, "not a whole database");
    }

    [Fact]
    public void Whoever_walks_through_everything_meets_ordinary_files_first_from_either_end()
    {
        var all = Baits.All.Select(b => b.Folder).ToList();
        var plain = Baits.All.Where(b => b.Ordinary).ToList();
        Assert.All(plain, p => Assert.True(p.Files.Length >= Judge.GoingThroughEverything));
        foreach (var root in new[] { @"AppData\Local\", @"AppData\Roaming\" })
        {
            var here = all.Where(f => f.StartsWith(root)).Order(StringComparer.OrdinalIgnoreCase).ToList();
            Assert.Contains(here[0], plain.Select(p => p.Folder));
            Assert.Contains(here[^1], plain.Select(p => p.Folder));
        }
        Assert.Contains(all.Min(StringComparer.OrdinalIgnoreCase)!, plain.Select(p => p.Folder)); // from the far end of the home folder, AppData comes before the hidden folders
    }

    [Theory, InlineData("../x"), InlineData("C:/Users/*"), InlineData("a/../../b")]
    public void The_practice_thief_cannot_leave_its_home(string pattern)
    {
        var home = PracticeHome.Create(90);
        try { using var j = new Journal(home.JournalPath, true); Assert.Throws<Lure.Practice.RefusedException>(() => new Thief(home, new Plan("x", "", [pattern]), j, 90).Run()); }
        finally { GC.Collect(); GC.WaitForPendingFinalizers(); PracticeHome.Remove(90); }
    }
    [Theory, InlineData(-1), InlineData(100)] public void Practice_homes_only_have_numbers(int n) => Assert.Throws<Lure.Practice.RefusedException>(() => PracticeHome.RootOf(n));

    [Fact]
    public async Task The_page_answers_only_with_the_key()
    {
        using var page = new Page(5399, () => new { hello = 1 }, (what, _) => what == "ok");
        using var web = new HttpClient();
        string root = page.Address.Split('#')[0], key = page.Address.Split('#')[1];
        Assert.Contains("<title>LURE</title>", await web.GetStringAsync(root));
        Assert.Equal(HttpStatusCode.Forbidden, (await web.GetAsync(root + "state")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await web.PostAsync(root + "press?what=ok", null)).StatusCode);
        web.DefaultRequestHeaders.Add("X-Lure-Key", key);
        Assert.Contains("\"hello\":1", await web.GetStringAsync(root + "state"));
        Assert.Equal(HttpStatusCode.NoContent, (await web.PostAsync(root + "press?what=ok", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await web.PostAsync(root + "press?what=other", null)).StatusCode);
    }
}
