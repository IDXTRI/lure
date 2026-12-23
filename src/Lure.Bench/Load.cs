using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Lure.Bench;

/// <summary>Makes the PC busy with a few programs that calculate and write their own scratch file, and measures how busy the processor really was.</summary>
public sealed class Load : IDisposable
{
    readonly List<(Process Program, string File)> _own = [];
    readonly long _idle, _all;

    public Load(int programs, string folder)
    {
        for (int i = 0; i < programs; i++)
        {
            string file = Path.Combine(folder, $"busy-{i}.tmp");
            _own.Add((Process.Start(new ProcessStartInfo(Environment.ProcessPath!, ["work", "--file", file]) { UseShellExecute = false, CreateNoWindow = true })!, file));
        }
        (_idle, _all) = Times();
    }

    public double Percent { get { var (idle, all) = Times(); return all == _all ? 0 : 100.0 * (1 - (double)(idle - _idle) / (all - _all)); } }

    /// <summary>One busy program. It stops by itself after three minutes, should nobody stop it.</summary>
    public static void Work(string file)
    {
        Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal;
        var clock = Stopwatch.StartNew(); var b = new byte[1 << 20]; new Random(1).NextBytes(b);
        using var f = new FileStream(file, FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 1, FileOptions.DeleteOnClose);
        while (clock.Elapsed.TotalMinutes < 3)
        {
            for (int i = 0; i < 8; i++) System.Security.Cryptography.SHA256.HashData(b).CopyTo(b, i * 32);
            f.Position = 0; f.Write(b);
        }
    }

    public void Dispose()
    {
        foreach (var (p, file) in _own) { if (!p.HasExited) p.Kill(); p.WaitForExit(); p.Dispose(); File.Delete(file); }
        _own.Clear();
    }

    static (long Idle, long All) Times() { GetSystemTimes(out long idle, out long kernel, out long user); return (idle, kernel + user); } // kernel time contains idle time
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
}
