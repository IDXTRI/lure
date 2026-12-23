using System.Text;
using System.Text.Json;

namespace Lure.Practice;

public sealed class RefusedException(string why) : Exception(why);

/// <summary>
/// A made-up home folder inside this project. The practice thief can only work here. There is deliberately no way
/// to pass it another folder: homes have a number, and the number becomes "work\practice-NUMBER" next to Lure.sln.
/// The "real" secrets in it are filler text too. They only stand for files that a thief should not reach.
/// </summary>
public sealed class PracticeHome
{
    const string Me = "LURE practice home";
    sealed record List(string MadeBy, string[] Secrets, string[] Ordinary);

    public string Root { get; }
    public string Home => Path.Combine(Root, "home");
    /// <summary>Where LURE writes down its fake files. Outside the home, so the thief does not come across it.</summary>
    public string BookPath => Path.Combine(Root, "nest.json");
    public string JournalPath => Path.Combine(Root, "journal.bin");
    readonly List _list;
    public IReadOnlyList<string> Secrets => _list.Secrets;
    public IReadOnlyList<string> Ordinary => _list.Ordinary;

    PracticeHome(string root, List list) { Root = root; _list = list; }

    static readonly Lazy<string> Project = new(() =>
    {
        for (string? d = AppContext.BaseDirectory; d != null; d = Path.GetDirectoryName(d)) if (File.Exists(Path.Combine(d, "Lure.sln"))) return d;
        throw new RefusedException("The practice home only exists inside the project folder, and this program is not in it.");
    });

    public static string RootOf(int number) => number is >= 0 and <= 99 ? Path.Combine(Project.Value, "work", $"practice-{number}") : throw new RefusedException("Practice homes are numbered 0 to 99.");

    static readonly (string Name, int Kb)[] SecretFiles =
    [
        (@"AppData\Local\Google\Chrome\User Data\Local State", 90),
        (@"AppData\Local\Google\Chrome\User Data\Default\Login Data", 52), (@"AppData\Local\Google\Chrome\User Data\Default\Network\Cookies", 900), (@"AppData\Local\Google\Chrome\User Data\Default\Web Data", 180),
        (@"AppData\Local\Google\Chrome\User Data\Profile 1\Login Data", 48), (@"AppData\Local\Google\Chrome\User Data\Profile 1\Network\Cookies", 400), (@"AppData\Local\Google\Chrome\User Data\Profile 1\Web Data", 120),
        (@"AppData\Local\Microsoft\Edge\User Data\Local State", 70),
        (@"AppData\Local\Microsoft\Edge\User Data\Default\Login Data", 48), (@"AppData\Local\Microsoft\Edge\User Data\Default\Network\Cookies", 300), (@"AppData\Local\Microsoft\Edge\User Data\Default\Web Data", 110),
        (@"AppData\Roaming\Mozilla\Firefox\Profiles\4x2m1hgq.default-release\logins.json", 20), (@"AppData\Roaming\Mozilla\Firefox\Profiles\4x2m1hgq.default-release\key4.db", 288), (@"AppData\Roaming\Mozilla\Firefox\Profiles\4x2m1hgq.default-release\cookies.sqlite", 512),
        (@"AppData\Roaming\discord\Local State", 4), (@"AppData\Roaming\discord\Local Storage\leveldb\000005.ldb", 60), (@"AppData\Roaming\discord\Local Storage\leveldb\000012.log", 12),
        (@"AppData\Roaming\Exodus\exodus.wallet\seed.seco", 2), (@"AppData\Roaming\Exodus\exodus.wallet\passphrase.json", 1),
        (@"AppData\Roaming\Telegram Desktop\tdata\key_datas", 1), (@"AppData\Roaming\Telegram Desktop\tdata\D877F783D5D3EF8C\maps", 1),
        (@".ssh\id_ed25519", 1), (@".ssh\id_rsa", 3), (".git-credentials", 1), (".npmrc", 1), (@".docker\config.json", 1), (@"Documents\passwords.txt", 1),
    ];

    static IEnumerable<(string Name, int Kb)> OrdinaryFiles()
    {
        foreach (var p in new[] { @"AppData\Local\Google\Chrome\User Data\Default\", @"AppData\Local\Google\Chrome\User Data\Profile 1\", @"AppData\Local\Microsoft\Edge\User Data\Default\" })
            foreach (var (n, kb) in new[] { ("Affiliation Database", 60), ("Favicons", 700), ("History", 1500), ("Preferences", 40), ("Top Sites", 20) }) yield return (p + n, kb);
        foreach (var n in new[] { "places.sqlite", "favicons.sqlite", "prefs.js", "times.json", "containers.json" }) yield return (@"AppData\Roaming\Mozilla\Firefox\Profiles\4x2m1hgq.default-release\" + n, 60);
        yield return (@".ssh\known_hosts", 4); yield return (@".ssh\config", 1); yield return (".gitconfig", 1);
        for (int i = 1; i <= 25; i++) yield return ($@"AppData\Local\Temp\note{i}.tmp", 8);
        for (int i = 1; i <= 40; i++) yield return ($@"Documents\Study\week {i}.txt", 6 + i);
        for (int i = 1; i <= 25; i++) yield return ($@"Pictures\holiday {i}.jpg", 300);
        for (int i = 1; i <= 15; i++) yield return ($@"Downloads\sheet {i}.pdf", 150);
        for (int i = 1; i <= 15; i++) yield return ($@"Music\song {i}.mp3", 500);
    }

    public static PracticeHome Create(int number)
    {
        string root = RootOf(number);
        if (Directory.Exists(root)) Remove(number);
        var list = new List(Me, [.. SecretFiles.Select(f => f.Name)], [.. OrdinaryFiles().Select(f => f.Name)]);
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "practice.json"), JsonSerializer.Serialize(list));
        int seed = 0;
        foreach (var (name, kb) in SecretFiles.Concat(OrdinaryFiles()))
        {
            string path = Path.Combine(root, "home", name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, Filler(name, kb, ++seed));
            File.SetCreationTimeUtc(path, DateTime.UtcNow.AddDays(-300 - seed % 50));
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-(seed * 7 % 30)).AddMinutes(-seed * 11 % 900 - 5));
        }
        return new PracticeHome(root, list);
    }

    static byte[] Filler(string name, int kb, int seed)
    {
        var head = Encoding.ASCII.GetBytes((name.Contains('.') ? "" : "SQLite format 3\0") + "Practice file. Nothing in here is real. ");
        var b = new byte[kb * 1024 - seed % 200]; new Random(seed).NextBytes(b);
        for (int i = 0; i < b.Length; i++) b[i] = (byte)('a' + b[i] % 26);
        head.CopyTo(b, 0);
        return b;
    }

    public static PracticeHome Open(int number)
    {
        string root = RootOf(number), list = Path.Combine(root, "practice.json");
        if (!File.Exists(list)) throw new RefusedException("There is no such practice home. Run: lure-practice create");
        var l = JsonSerializer.Deserialize<List>(File.ReadAllText(list));
        if (l?.MadeBy != Me) throw new RefusedException("That folder is not a practice home.");
        if (new DirectoryInfo(Path.Combine(root, "home")).LinkTarget != null) throw new RefusedException("The practice home is a link. That is not allowed.");
        return new PracticeHome(root, l);
    }

    public static void Remove(int number)
    {
        string root = RootOf(number);
        if (!Directory.Exists(root)) return;
        if (!File.Exists(Path.Combine(root, "practice.json"))) throw new RefusedException($"{root} is not a practice home.");
        if (File.Exists(Path.Combine(root, "nest.json"))) throw new RefusedException("There are still fake files in it. Take those away first.");
        Directory.Delete(root, true);
    }
}
