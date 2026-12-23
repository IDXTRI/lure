using System.Diagnostics;
using System.Text.Json;
using Lure;
using Lure.Bench;
using Lure.Practice;

if (Watch.RangBells(args)) return;
string? Option(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
bool Has(string name) => args.Contains(name);
int number = int.Parse(Option("--home") ?? "2");

Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High; // as the real program does
switch (args.FirstOrDefault())
{
    case "thieves": Thieves(); break;
    case "ordinary": OrdinaryWork(); break;
    case "work": Load.Work(Option("--file")!); break;
    default: Console.WriteLine("lure-bench thieves [--set known|aside] [--runs 10] [--only NAME] [--tell] [--busy] [--patience MS] [--idle SECONDS]\nlure-bench ordinary [--runs 2] [--only NAME,NAME] [--busy] [--patience MS] [--save FILE]"); break;
}

void Thieves()
{
    int runs = int.Parse(Option("--runs") ?? "10"); bool pause = !Has("--tell");
    var plans = Plan.Load(Option("--set") ?? "known").Where(p => Option("--only") is not { } o || p.Name == o).ToArray();
    Nest.Open(Path.Combine(PracticeHome.RootOf(number), "nest.json"))?.Remove();
    var home = PracticeHome.Create(number);
    var alone = plans.ToDictionary(p => p.Name, p => Runner.Alone(p, home, number));
    var all = new List<Run>();
    var nest = Nest.Place(home.Home, home.BookPath, practice: true);
    using var load = new Load(Has("--busy") ? 2 : 0, home.Root);
    try
    {
        Console.WriteLine($"{"thief",-16} {"noticed",8} {"paused",7} {"real files reached first",26} {"ms to first fake",17} {"fake to pause ms",18} {"alone",12}");
        foreach (var p in plans)
        {
            var rs = new List<Run>();
            for (int i = 0; i < runs; i++)
            {
                rs.Add(Runner.Once(p, home, number, nest, alone[p.Name].Real, pause, TimeSpan.FromMilliseconds(double.Parse(Option("--patience") ?? "0")), double.Parse(Option("--idle") ?? "0")));
            }
            all.AddRange(rs);
            static string Mid(IEnumerable<double> v) { var s = v.Where(x => x >= 0).Order().ToArray(); return s.Length == 0 ? "-" : $"{s[s.Length / 2]:0.#} ({s[0]:0.#}-{s[^1]:0.#})"; }
            Console.WriteLine($"{p.Name,-16} {rs.Count(r => r.Noticed),5}/{runs} {rs.Count(r => r.Paused),4}/{runs} {Mid(rs.Select(r => (double)r.RealReached)) + " of " + alone[p.Name].Real,26} {Mid(rs.Select(r => r.MsStartToFake)),17} {Mid(rs.Select(r => pause ? r.MsFakeToPause : r.MsFakeToTold)),18} {alone[p.Name].Ms,9:0.#} ms"
                + $"  hear {string.Join(" ", rs.Select(r => r.MsToHear.ToString("0.0")).Take(12))}" + (rs.Sum(r => r.WrongAccused) is > 0 and var w ? $"  WRONG ACCUSED {w}" : "") + (rs.Sum(r => r.ReadAfterPause) is > 0 and var a ? $"  READ AFTER PAUSE {a}" : "") + (rs.Count(r => !r.RightProgram && r.Noticed) is > 0 and var t ? $"  tool only {t}" : "") + (rs.Any(r => r.Problem != null) ? "  " + rs.First(r => r.Problem != null).Problem : ""));
        }
    }
    finally { var left = nest.Remove(); if (left.Count > 0) Console.WriteLine("Left behind: " + string.Join(", ", left)); }
    Console.WriteLine($"The processor was {load.Percent:0}% busy while this ran{(Has("--busy") ? ", with two busy programs of our own" : "")}.");
    if (Option("--save") is { } file) File.WriteAllText(file, JsonSerializer.Serialize(new { Date = DateTime.Now.ToString("yyyy-MM-dd"), ProcessorBusyPercent = Math.Round(load.Percent), Runs = all }, new JsonSerializerOptions { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals }));
}

void OrdinaryWork()
{
    int runs = int.Parse(Option("--runs") ?? "2"); var only = Option("--only")?.Split(',');
    Nest.Open(Path.Combine(PracticeHome.RootOf(number), "nest.json"))?.Remove();
    var home = PracticeHome.Create(number);
    var nest = Nest.Place(home.Home, home.BookPath, practice: true);
    using var load = new Load(Has("--busy") ? 2 : 0, home.Root);
    var all = new List<Ordinary.Outcome>();
    try
    {
        Console.WriteLine($"{"job",-16} {"fakes opened",12} {"alarms",7} {"paused",7} {"asked",6} {"explained",10} {"seconds",8}");
        foreach (var job in Ordinary.Jobs.Where(j => only is null || only.Contains(j.Name)))
            for (int i = 0; i < runs; i++)
            {
                var o = Ordinary.Try(job, home, nest, TimeSpan.FromMilliseconds(double.Parse(Option("--patience") ?? "0")));
                all.Add(o);
                Console.WriteLine($"{o.Name,-16} {o.Opened,12} {o.Alarms,7} {o.Paused,7} {o.Asked,6} {o.Explained,10} {o.Seconds,8:0.0}  {o.Seen}{(o.Problem is null ? "" : "  PROBLEM " + o.Problem)}");
            }
    }
    finally { var left = nest.Remove(); if (left.Count > 0) Console.WriteLine("Left behind: " + string.Join(", ", left)); }
    Console.WriteLine($"The processor was {load.Percent:0}% busy while this ran.");
    if (Option("--save") is { } file) File.WriteAllText(file, JsonSerializer.Serialize(new { Date = DateTime.Now.ToString("yyyy-MM-dd"), ProcessorBusyPercent = Math.Round(load.Percent), Runs = all }, new JsonSerializerOptions { WriteIndented = true }));
}
