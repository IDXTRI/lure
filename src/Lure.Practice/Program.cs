using Lure.Practice;

string? Option(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
int number = int.Parse(Option("--home") ?? "1");
try
{
    switch (args.FirstOrDefault())
    {
        case "create": Console.WriteLine($"Made a practice home in {PracticeHome.Create(number).Home}"); return 0;
        case "remove": PracticeHome.Remove(number); Console.WriteLine("Practice home removed."); return 0;
        case "plans": foreach (var p in Plan.Load("known").Concat(Plan.Load("aside"))) Console.WriteLine($"{p.Name,-16} {p.About}"); return 0;
        case "steal":
        {
            var home = PracticeHome.Open(number);
            using var j = new Journal(home.JournalPath, fresh: true);
            new Thief(home, Plan.Get(Option("--plan") ?? "straight"), j, number).Run();
            return 0;
        }
        case "one": // used by plans that start a new copy for every file
        {
            var home = PracticeHome.Open(number); string file = Option("--file")!;
            using var j = new Journal(home.JournalPath, fresh: false);
            new Thief(home, new Plan("one", "", []), j, number).Read(Path.GetFullPath(Path.Combine(home.Home, file)), false);
            j.Add(file);
            return 0;
        }
        default:
            Console.WriteLine($"""
                lure-practice: a made-up home folder, and a harmless thief that opens files in it.

                  create [--home 1]                 make a practice home
                  steal --plan NAME [--home 1]      open files the way a password stealer would, and forget them
                  plans                             list the ways it can behave
                  remove [--home 1]                 delete the practice home

                It only works in {PracticeHome.RootOf(number)}
                There is no option to choose another folder.
                """);
            return 0;
    }
}
catch (RefusedException e) { Console.Error.WriteLine("Refused: " + e.Message); return 2; }
