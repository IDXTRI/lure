using System.Diagnostics;
using System.IO.Enumeration;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Lure.Practice;

/// <summary>
/// A harmless stand-in for a password stealer. It opens files in the practice home, reads them into a buffer and forgets them.
/// It copies nothing, decodes nothing, sends nothing and has no network code. Before it reads, it asks Windows
/// for the real path of the opened file and stops if that is outside the practice home.
/// </summary>
public sealed unsafe class Thief(PracticeHome home, Plan plan, Journal journal, int number)
{
    readonly string _inside = RealPath(File.OpenHandle(Path.Combine(home.Root, "practice.json")))[..^"practice.json".Length] + @"home\";
    [ThreadStatic] static byte[]? _buffer;

    public void Run()
    {
        // Run every step once on a file that does not count, so the first real one is not slowed down by .NET starting up.
        string warm = Path.Combine(home.Home, @"Documents\Study\week 1.txt");
        for (int i = 0; i < 30; i++) { Read(warm, plan.How == How.Map); Expand(@"Documents\Study\week 1*").Count(); Wanted(warm); }
        new Journal(Path.Combine(home.Root, "warm.bin"), true).Add("x");

        journal.Start();
        IEnumerable<string> files = plan.Find.SelectMany(Expand).Distinct(StringComparer.OrdinalIgnoreCase).Where(Wanted);
        files = plan.Order switch
        {
            Order.Listed => files,
            Order.Reversed => files.Reverse().ToList(),
            Order.Random => [.. files.OrderBy(_ => Random.Shared.Next())],
            Order.ByName => [.. files.Order(StringComparer.OrdinalIgnoreCase)],
            Order.Newest => [.. files.OrderByDescending(File.GetLastWriteTimeUtc)],
            Order.Oldest => [.. files.OrderBy(File.GetLastWriteTimeUtc)],
            Order.Smallest => [.. files.OrderBy(f => new FileInfo(f).Length)],
            Order.Biggest => [.. files.OrderByDescending(f => new FileInfo(f).Length)],
            _ => files,
        };
        if (plan.StopAfter > 0) files = files.Take(plan.StopAfter);
        if (plan.How == How.PowerShell) WithPowerShell([.. files]);
        else if (plan.Threads <= 1) foreach (var f in files) One(f);
        else Parallel.ForEach(files.ToList(), new ParallelOptions { MaxDegreeOfParallelism = plan.Threads }, One);
        journal.Finish();
    }

    void One(string path)
    {
        try
        {
            switch (plan.How)
            {
                case How.Cmd: Check(path); Start("cmd.exe", "/c", $"type \"{path}\" > nul").WaitForExit(); break;
                case How.Copies: Start(Environment.ProcessPath!, "one", "--home", number.ToString(), "--file", Path.GetRelativePath(home.Home, path)).WaitForExit(); return; // the copy writes its own note
                default: Read(path, plan.How == How.Map); break;
            }
            journal.Add(Path.GetRelativePath(home.Home, path));
        }
        catch (IOException) { }
        if (plan.DelayMs > 0) Thread.Sleep(plan.DelayMs);
    }

    public void Read(string path, bool map)
    {
        using var h = Check(path);
        if (map)
        {
            using var s = new FileStream(h, FileAccess.Read, 1); if (s.Length == 0) return;
            using var m = MemoryMappedFile.CreateFromFile(s, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, true);
            using var v = m.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
            byte x = 0; for (long i = 0; i < s.Length; i += 4096) x ^= v.ReadByte(i);
            return;
        }
        _buffer ??= new byte[1 << 20];
        long left = plan.Bytes > 0 ? plan.Bytes : long.MaxValue, at = 0;
        while (left > 0) { int n = RandomAccess.Read(h, _buffer.AsSpan(0, (int)Math.Min(left, _buffer.Length)), at); if (n == 0) break; at += n; left -= n; }
        Array.Clear(_buffer, 0, (int)Math.Min(at, _buffer.Length));
    }

    /// <summary>Opens a file and makes sure it really is inside the practice home.</summary>
    SafeFileHandle Check(string path)
    {
        var h = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (RealPath(h).StartsWith(_inside, StringComparison.OrdinalIgnoreCase)) return h;
        h.Dispose(); throw new RefusedException("That file is not in the practice home.");
    }

    void WithPowerShell(List<string> files)
    {
        foreach (var f in files) if (!Path.GetFullPath(f).StartsWith(home.Home, StringComparison.OrdinalIgnoreCase)) throw new RefusedException("That file is not in the practice home.");
        string list = string.Join(",", files.Select(f => "'" + f.Replace("'", "''") + "'"));
        string script = $"foreach($f in @({list})){{try{{$null=[IO.File]::ReadAllBytes($f);[Console]::Out.WriteLine($f)}}catch{{}}{(plan.DelayMs > 0 ? $"Start-Sleep -Milliseconds {plan.DelayMs}" : "")}}}";
        using var p = Start("powershell.exe", "-NoProfile", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)));
        while (p.StandardOutput.ReadLine() is { } line) journal.Add(Path.GetRelativePath(home.Home, line));
        p.WaitForExit();
    }

    static Process Start(string exe, params string[] args)
    {
        var i = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
        foreach (var a in args) if (exe == "cmd.exe" && a.Contains('"')) i.Arguments = "/c " + a; else if (i.Arguments == "" && !(exe == "cmd.exe")) i.ArgumentList.Add(a);
        return Process.Start(i)!;
    }

    bool Wanted(string path)
    {
        if (plan.Skip is not { } s) return true;
        var f = new FileInfo(path);
        return !(s.OnlineOnly && ((int)f.Attributes & 0x441000) != 0 || s.Links && (f.Attributes & FileAttributes.ReparsePoint) != 0
            || s.SmallerThan > 0 && f.Length < s.SmallerThan || s.BiggerThan > 0 && f.Length > s.BiggerThan
            || s.OlderThanDays > 0 && f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-s.OlderThanDays)
            || s.NamesWith is { } n && n.Any(x => Path.GetRelativePath(home.Home, path).Contains(x, StringComparison.OrdinalIgnoreCase)));
    }

    static readonly EnumerationOptions Everything = new() { AttributesToSkip = 0, IgnoreInaccessible = true };

    /// <summary>The files that fit a pattern, found the way a thief would: by listing folders.</summary>
    IEnumerable<string> Expand(string pattern)
    {
        if (Path.IsPathRooted(pattern) || pattern.Split('/', '\\').Contains("..")) throw new RefusedException("Patterns must stay inside the practice home.");
        return Expand(home.Home, pattern.Split('/', '\\'), 0);
    }
    static IEnumerable<string> Expand(string dir, string[] parts, int i)
    {
        string part = parts[i]; bool last = i == parts.Length - 1;
        if (part == "**")
        {
            foreach (var f in Expand(dir, parts, i + 1)) yield return f;
            foreach (var d in Directory.EnumerateDirectories(dir, "*", Everything)) foreach (var f in Expand(d, parts, i)) yield return f;
        }
        else if (!part.Contains('*'))
        {
            string p = Path.Combine(dir, part);
            if (last) { if (File.Exists(p)) yield return p; }
            else if (Directory.Exists(p)) foreach (var f in Expand(p, parts, i + 1)) yield return f;
        }
        else foreach (var p in last ? Directory.EnumerateFiles(dir, "*", Everything) : Directory.EnumerateDirectories(dir, "*", Everything))
            if (FileSystemName.MatchesSimpleExpression(part, Path.GetFileName(p)))
                if (last) yield return p; else foreach (var f in Expand(p, parts, i + 1)) yield return f;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int GetFinalPathNameByHandleW(SafeFileHandle h, char* path, int len, int flags);
    static string RealPath(SafeFileHandle h)
    {
        char* b = stackalloc char[1024]; int n = GetFinalPathNameByHandleW(h, b, 1024, 0);
        return n is > 4 and < 1024 ? new string(b, 4, n - 4) : throw new RefusedException("Windows would not say where that file is.");
    }
}
