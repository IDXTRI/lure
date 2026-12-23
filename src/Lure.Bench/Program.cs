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
    default: Console.WriteLine("lure-bench thieves [--set known|aside] [--runs 10] [--only NAME] [--tell] [--patience MS] [--idle SECONDS]"); break;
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
    if (Option("--save") is { } file) File.WriteAllText(file, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals }));
}
