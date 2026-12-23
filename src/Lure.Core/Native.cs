using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Lure;

/// <summary>The other Windows calls LURE needs. All of them work for a normal, non-admin program.</summary>
public static unsafe class Native
{
    public const uint ProcessQueryLimited = 0x1000, ProcessSuspendResume = 0x0800;
    public const uint FileReadAttributes = 0x80, FlagOpenLink = 0x00200000, FlagFolder = 0x02000000;

    [DllImport("ntdll")] static extern int NtQuerySystemInformation(int cls, byte* buf, int len, out int needed);
    [DllImport("ntdll")] static extern int NtQueryInformationProcess(SafeProcessHandle h, int cls, void* buf, int len, nint returned);
    [DllImport("ntdll")] public static extern int NtSuspendProcess(SafeProcessHandle h);
    [DllImport("ntdll")] public static extern int NtResumeProcess(SafeProcessHandle h);
    [DllImport("kernel32", SetLastError = true)] public static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32", SetLastError = true)] public static extern bool IsProcessCritical(SafeProcessHandle h, out bool critical);
    [DllImport("kernel32")] static extern bool ProcessIdToSessionId(int pid, out int session);
    [DllImport("kernel32")] static extern bool GetProcessInformation(SafeProcessHandle h, int cls, void* buf, int len);
    [DllImport("kernel32", SetLastError = true)] static extern bool GetProcessTimes(SafeProcessHandle h, out long create, out long exit, out long kernel, out long user);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(SafeProcessHandle h, int flags, char* name, ref int size);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] static extern int GetFinalPathNameByHandleW(SafeFileHandle h, char* path, int len, int flags);
    [DllImport("kernel32", SetLastError = true, CharSet = CharSet.Unicode)] public static extern SafeFileHandle CreateFileW(string p, uint access, uint share, nint sa, uint mode, uint flags, nint t);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern int QueryDosDeviceW(string name, char* target, int max);
    [DllImport("wintrust", CharSet = CharSet.Unicode)] static extern int WinVerifyTrust(nint window, Guid* action, void* data);

    /// <summary>One running program. Pid and Created together name it for certain; a pid alone can be reused.</summary>
    public sealed record Proc(int Pid, int ParentPid, long Created, string Name);

    /// <summary>Every running program.</summary>
    public static Dictionary<int, Proc> Processes()
    {
        for (int size = 1 << 20; ;)
        {
            var buf = new byte[size];
            fixed (byte* p = buf)
            {
                int st = NtQuerySystemInformation(5, p, size, out int need);
                if (st == unchecked((int)0xC0000004)) { size = need + (256 << 10); continue; }
                if (st != 0) throw new InvalidOperationException($"process list failed: 0x{st:X8}");
                var list = new Dictionary<int, Proc>(400);
                for (byte* e = p; ;)
                {
                    int pid = (int)*(long*)(e + 80); char* name = *(char**)(e + 64);
                    list[pid] = new(pid, (int)*(long*)(e + 88), *(long*)(e + 32), name == null ? "" : new string(name, 0, *(ushort*)(e + 56) / 2));
                    uint next = *(uint*)e;
                    if (next == 0) return list;
                    e += next;
                }
            }
        }
    }

    public static long CreatedAt(SafeProcessHandle h) => GetProcessTimes(h, out long c, out _, out _, out _) ? c : 0;
    public static int SessionOf(int pid) => ProcessIdToSessionId(pid, out int s) ? s : -1;

    public static int ParentOf(SafeProcessHandle h)
    {
        long* b = stackalloc long[6];
        return NtQueryInformationProcess(h, 0, b, 48, 0) == 0 ? (int)b[5] : 0;
    }

    public static string? ImagePath(SafeProcessHandle h)
    {
        char* b = stackalloc char[1024]; int n = 1024;
        return QueryFullProcessImageNameW(h, 0, b, ref n) ? new string(b, 0, n) : null;
    }

    /// <summary>
    /// Windows starts registered antivirus programs in a protected mode. A program cannot give itself that mode;
    /// it needs a special Microsoft signature. That makes it good evidence.
    /// </summary>
    public static bool IsProtectedAntivirus(SafeProcessHandle h) { uint level = 0; return GetProcessInformation(h, 7, &level, 4) && level == 3; }

    static readonly Lazy<(string Device, string Drive)[]> Drives = new(() =>
    {
        var list = new List<(string, string)>(); char* b = stackalloc char[512];
        foreach (var d in Environment.GetLogicalDrives()) if (QueryDosDeviceW(d[..2], b, 512) > 0) list.Add((new string(b) + @"\", d[..2] + @"\"));
        return [.. list];
    });
    /// <summary>\Device\HarddiskVolume3\... to C:\...</summary>
    public static string DosPath(string nt)
    {
        foreach (var (device, drive) in Drives.Value) if (nt.StartsWith(device, StringComparison.OrdinalIgnoreCase)) return drive + nt[device.Length..];
        return nt;
    }

    static readonly ConcurrentDictionary<string, bool> _adminOnly = new(StringComparer.OrdinalIgnoreCase), _signed = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Would Windows stop a normal program from putting or changing files in this program's folder? Asked, not guessed from the name.</summary>
    public static bool AdminOnlyPlace(string exe) => _adminOnly.GetOrAdd(Path.GetDirectoryName(exe) ?? "", dir =>
    {
        if (dir == "") return false;
        if (Environment.IsPrivilegedProcess)
            return new[] { Environment.SpecialFolder.Windows, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }.Any(f => Inside(dir, Environment.GetFolderPath(f)));
        using var h = CreateFileW(dir, 0x0002, 7, 0, 3, FlagFolder, 0); // "may I add a file here?"
        return h.IsInvalid && Marshal.GetLastWin32Error() == 5;
    });

    [StructLayout(LayoutKind.Sequential)] struct TrustFile { public uint Size; public char* Path; public nint File; public Guid* Subject; }
    [StructLayout(LayoutKind.Sequential)] struct TrustData { public uint Size; public nint Policy, Sip; public uint Ui, Revocation, Union; public TrustFile* File; public uint State; public nint StateData; public char* Url; public uint Flags, Context; public nint Settings; }

    /// <summary>Does the program file carry a signature that Windows accepts? Never goes to the internet.</summary>
    public static bool Signed(string exe) => _signed.GetOrAdd(exe, static path =>
    {
        fixed (char* p = path)
        {
            var f = new TrustFile { Size = (uint)sizeof(TrustFile), Path = p };
            var d = new TrustData { Size = (uint)sizeof(TrustData), Ui = 2, Union = 1, File = &f, Flags = 0x1010 }; // no windows, no revocation, cache only
            var verify = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            return WinVerifyTrust(-1, &verify, &d) == 0;
        }
    });

    /// <summary>The real location of a folder after following links, or null.</summary>
    public static string? RealFolder(string dir)
    {
        using var h = CreateFileW(dir, FileReadAttributes, 7, 0, 3, FlagFolder, 0);
        return h.IsInvalid ? null : FinalPath(h);
    }
    public static string? FinalPath(SafeFileHandle h)
    {
        char* b = stackalloc char[2048];
        int n = GetFinalPathNameByHandleW(h, b, 2048, 0);
        if (n is <= 0 or >= 2048) return null;
        var s = new string(b, 0, n);
        return (s.StartsWith(@"\\?\UNC\") ? @"\\" + s[8..] : s.StartsWith(@"\\?\") ? s[4..] : s).TrimEnd('\\');
    }

    /// <summary>Is a the same as b, or somewhere under it?</summary>
    public static bool Inside(string a, string b) => b != "" && (a.TrimEnd('\\') + '\\').StartsWith(b.TrimEnd('\\') + '\\', StringComparison.OrdinalIgnoreCase);
}
