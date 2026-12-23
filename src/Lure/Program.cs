using System.Diagnostics;
using Lure;
using Lure.App;
using Lure.Practice;

if (Watch.RangBells(args)) return 0;
const int Port = 5312;
string userHome = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
string userBook = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lure", "nest.json");
bool Has(string name) => args.Contains(name);

try
{
    return args.FirstOrDefault() switch { "demo" => Demo(), "place" => PlaceFakes(), "watch" => WatchHome(), "remove" => RemoveFakes(), _ => Help() };
}
catch (Exception e) when (e is Lure.RefusedException or Lure.Practice.RefusedException or IOException) { Console.Error.WriteLine("Stopped: " + e.Message); return 2; }

int Help()
{
    Console.WriteLine("""
        lure: fake passwords that tell you who reads them.

          lure demo                a safe rehearsal in a made-up home folder, with a harmless practice thief
               --quick               no window: print the result and end

        For your own home folder:
          lure place               show which fake files would be placed. Changes nothing
               --yes                 place them
          lure watch               listen at them, and tell you who opens one
               --pause               also pause that program until you decide
          lure remove              take the fake files away again

        Nothing is installed, nothing starts with Windows, and your antivirus is not touched.
        LURE never opens your real passwords. It only knows its own fake ones.
        """);
    return 0;
}

int Demo()
{
    const int Number = 1;
    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
    Nest.Open(Path.Combine(PracticeHome.RootOf(Number), "nest.json"))?.Remove();
    Console.WriteLine("Making a practice home with made-up files, and putting the fake secrets in it...");
    var home = PracticeHome.Create(Number);
    var nest = Nest.Place(home.Home, home.BookPath, practice: true);
    Process? thief = null; int runs = 0;
    try
    {
        using var watch = new Watch(nest, Brake.OnlyStartedBy(Environment.ProcessId)); // may pause nothing but its own practice thief
        void LetThiefIn()
        {
            if (thief is { HasExited: false }) return;
            runs++;
            thief = Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory, "lure-practice.exe"), ["steal", "--plan", "backwards", "--home", Number.ToString()]) { UseShellExecute = false, CreateNoWindow = true });
        }
        int Reached()
        {
            if (!File.Exists(home.JournalPath)) return 0;
            using var j = new Journal(home.JournalPath, fresh: false);
            return j.Lines().Select(l => l.Name).Distinct().Count(n => home.Secrets.Contains(n, StringComparer.OrdinalIgnoreCase));
        }
        if (Has("--quick"))
        {
            LetThiefIn();
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < 10 && !thief!.HasExited && !watch.Visitors.Any(v => v.State == State.Paused)) Thread.Sleep(10);
            Thread.Sleep(300);
            var card = watch.Cards().FirstOrDefault(c => c.Level == Level.Alarm);
            Console.WriteLine(card is { State: State.Paused }
                ? $"{card.Program} opened a fake file ({string.Join(", ", card.Titles)}) and was paused {card.MsToPause} ms later.\nBefore that it had read {Reached()} of the {home.Secrets.Count} made-up \"real\" secrets."
                : "The practice thief was NOT paused.");
            return card is { State: State.Paused } ? 0 : 1;
        }
        var done = new ManualResetEventSlim();
        using var page = new Page(Port, () => new { mode = "demo", pausing = true, watch.Listening, watch.Folders, Places = Places(nest), Cards = watch.Cards(), Reached = runs == 0 ? (int?)null : Reached(), Secrets = home.Secrets.Count },
            (what, id) => { switch (what) { case "go": return watch.LetGo(int.Parse(id ?? "0")); case "thief": LetThiefIn(); return true; case "close": done.Set(); return true; default: return false; } });
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; done.Set(); };
        Console.WriteLine($"Open: {page.Address}\nThe page has a button that lets the practice thief in. Press Ctrl+C here to end.");
        if (!Has("--no-open")) page.Show();
        done.Wait();
        return 0;
    }
    finally
    {
        // Watch has let the practice thief go on by now, and it ends by itself.
        if (thief != null) { thief.WaitForExit(5000); thief.Dispose(); }
        nest.Remove(); PracticeHome.Remove(Number);
        Console.WriteLine("The practice home is gone again.");
    }
}

object Places(Nest nest) => nest.Folders.Select(f => new { f.Title, f.Ordinary, Files = f.Files.Count }).ToList();

int PlaceFakes()
{
    if (Nest.Open(userBook) != null) { Console.WriteLine("Your fake files are already in place. Take them away with: lure remove"); return 0; }
    var plan = Nest.Plan(userHome);
    if (!Has("--yes"))
    {
        Console.WriteLine($"LURE would make these {plan.Count} new folders in {userHome}:\n");
        foreach (var f in plan) Console.WriteLine($"  {f.Folder,-72} {f.Files.Length} files, {(f.Ordinary ? "ordinary ones" : f.Title)}");
        Console.WriteLine("""

            Nothing has been changed. Good to know before you say yes:
              - Folders that exist are never written to, and your real files are never opened.
              - Some fake folders stand where a program you do not have would keep its data. If you install that
                program later (Brave, Electrum, FileZilla, the Amazon command line), run "lure remove" first.
              - A backup of your home folder will include the fake files.

            To place them:  lure place --yes
            """);
        return 0;
    }
    var nest = Nest.Place(userHome, userBook);
    Console.WriteLine($"Placed {nest.Folders.Sum(f => f.Files.Count)} fake files in {nest.Folders.Count} new folders. Now run: lure watch");
    return 0;
}

int RemoveFakes()
{
    if (Nest.Open(userBook) is not { } nest) { Console.WriteLine("There are no fake files."); return 0; }
    var left = nest.Remove();
    foreach (var f in left) Console.WriteLine($"Left alone, because it has changed since LURE made it: {f}");
    Console.WriteLine("The fake files are gone.");
    return 0;
}

int WatchHome()
{
    if (Nest.Open(userBook) is not { } nest) { Console.WriteLine("There are no fake files yet. See: lure place"); return 1; }
    bool pause = Has("--pause");
    Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
    using var watch = new Watch(nest, pause ? Brake.OrdinaryPrograms : Brake.TellOnly);
    var done = new ManualResetEventSlim();
    using var page = new Page(Port, () => new { mode = "watch", pausing = pause, watch.Listening, watch.Folders, Places = Places(nest), Cards = watch.Cards(), Reached = (int?)null, Secrets = 0 },
        (what, id) => { switch (what) { case "go": return watch.LetGo(int.Parse(id ?? "0")); case "close": done.Set(); return true; default: return false; } });
    watch.Noticed += v =>
    {
        Console.WriteLine($"{DateTime.Now:HH:mm:ss}  {v.Verdict.Level}: {v.Who.Name}. {v.Verdict.Why}{(v.State == State.Paused ? " PAUSED." : "")}");
        if (v.Verdict.Level == Level.Alarm) page.Show();
    };
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; done.Set(); };
    Console.WriteLine($"Listening at {watch.Listening} of {watch.Folders} fake folders. {(pause ? "A program that goes for them is paused until you decide." : "Only telling you. Add --pause to let LURE pause a program.")}\nWindow: {page.Address}\nPress Ctrl+C to end.");
    page.Show();
    while (!done.Wait(TimeSpan.FromMinutes(10))) watch.Ring();
    return 0;
}
