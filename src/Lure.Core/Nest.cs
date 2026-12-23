using System.Security.Cryptography;
using System.Text.Json;

namespace Lure;

public sealed class RefusedException(string why) : Exception(why);

/// <summary>
/// Puts the fake files into a home folder and takes them away again. It writes down everything it makes, before it makes it.
/// It never writes into a folder that was already there, and it removes only files that are still exactly the ones it made.
/// It checks whether folders exist, but never lists or opens anything that belongs to the user.
/// </summary>
public sealed class Nest
{
    public sealed record Placed(string Folder, string Title, bool Ordinary, List<Item> Files);
    public sealed record Item(string Name, After Hoped, string Sha256);
    sealed record Book(string MadeBy, string Home, List<Placed> Folders, List<string> Parents);
    const string Me = "LURE nest 1";

    readonly Book _book; readonly string _path;
    Nest(Book b, string path) { _book = b; _path = path; }
    public string Home => _book.Home;
    public string BookPath => _path;
    public IReadOnlyList<Placed> Folders => _book.Folders;
    public string Full(Placed p) => Path.Combine(Home, p.Folder);

    /// <summary>What would be placed in this home folder, without doing it.</summary>
    /// <param name="practice">A practice home does not depend on what is installed on this PC, so that measurements are the same everywhere.</param>
    public static List<BaitFolder> Plan(string home, bool practice = false) => [.. Baits.All.Where(b =>
        (b.Needs is null || Directory.Exists(Path.Combine(home, b.Needs)))
        && !Path.Exists(Path.Combine(home, b.Folder))
        && !b.Unless.Any(u => !(practice && u.StartsWith('%')) && Path.Exists(Path.Combine(home, Environment.ExpandEnvironmentVariables(u)))))];

    public static Nest Place(string home, string book, bool practice = false)
    {
        if (File.Exists(book)) throw new RefusedException("There are fake files already. Take those away first.");
        home = Native.RealFolder(home) ?? throw new RefusedException($"There is no folder at {home}.");
        var plan = Plan(home, practice);
        var made = plan.Select(f => (Folder: f, Files: f.Files.Select(b => (Bait: b, Bytes: b.Make())).ToList())).ToList();
        var parents = new List<string>();
        foreach (var f in plan)
            for (string? d = Path.GetDirectoryName(f.Folder); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d))
                if (!Directory.Exists(Path.Combine(home, d)) && !parents.Contains(d)) parents.Add(d);
        var b = new Book(Me, home, [.. made.Select(m => new Placed(m.Folder.Folder, m.Folder.Title, m.Folder.Ordinary, [.. m.Files.Select(x => new Item(x.Bait.Name, x.Bait.Hoped, Hash(x.Bytes)))]))], parents);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(book))!);
        File.WriteAllText(book, JsonSerializer.Serialize(b, new JsonSerializerOptions { WriteIndented = true }));
        var nest = new Nest(b, book);
        try
        {
            foreach (var (folder, files) in made)
            {
                string dir = Path.Combine(home, folder.Folder);
                Directory.CreateDirectory(dir);
                Cloud.Register(dir);
                int n = 0;
                foreach (var (bait, bytes) in files)
                {
                    string path = Path.Combine(dir, bait.Name);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    using (var f = new FileStream(path, FileMode.CreateNew)) f.Write(bytes);
                    // Lived-in dates: made months ago, changed in the last days.
                    var born = DateTime.UtcNow.AddDays(-200 - folder.Folder.Length).AddMinutes(-37 * n);
                    File.SetCreationTimeUtc(path, born);
                    File.SetLastWriteTimeUtc(path, bait.Name.EndsWith("Cookies") ? DateTime.UtcNow.AddHours(-5) : DateTime.UtcNow.AddDays(-2 - n++).AddMinutes(-folder.Folder.Length * 13));
                    if (!Cloud.Convert(path)) throw new IOException($"Windows did not accept the fake file {path}.");
                }
            }
        }
        catch { nest.Remove(); throw; }
        return nest;
    }

    public static Nest? Open(string book)
    {
        if (!File.Exists(book)) return null;
        var b = JsonSerializer.Deserialize<Book>(File.ReadAllText(book));
        return b?.MadeBy == Me ? new Nest(b, book) : throw new RefusedException($"{book} is not a list made by LURE.");
    }

    /// <summary>Takes the fake files away. Returns the ones it left because they are no longer as LURE made them.</summary>
    public List<string> Remove()
    {
        var left = new List<string>();
        foreach (var p in Folders)
        {
            string dir = Full(p);
            if (!Directory.Exists(dir)) continue;
            Cloud.Unregister(dir);
            foreach (var f in p.Files)
            {
                string path = Path.Combine(dir, f.Name);
                if (!File.Exists(path)) continue;
                if (Hash(File.ReadAllBytes(path)) == f.Sha256) File.Delete(path); else left.Add(path);
            }
            foreach (var sub in p.Files.SelectMany(f => Above(f.Name)).Distinct().OrderByDescending(s => s.Length)) DropIfEmpty(Path.Combine(dir, sub));
            DropIfEmpty(dir);
        }
        foreach (var d in _book.Parents.OrderByDescending(d => d.Length)) DropIfEmpty(Path.Combine(Home, d));
        if (left.Count == 0) File.Delete(_path);
        return left;
    }

    static IEnumerable<string> Above(string file) { for (var d = Path.GetDirectoryName(file); !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) yield return d; }
    static void DropIfEmpty(string dir) { try { Directory.Delete(dir, false); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    static string Hash(byte[] b) => Convert.ToHexString(SHA256.HashData(b));
}
