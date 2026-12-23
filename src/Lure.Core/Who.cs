using System.Collections.Concurrent;

namespace Lure;

public enum Kind
{
    /// <summary>Could not be looked at any more, usually because it had already ended.</summary>
    Unknown,
    /// <summary>A registered antivirus, running in the protected mode that only Windows can give.</summary>
    Security,
    /// <summary>Runs outside the user's session, where services live. Search indexing and most backup services do.</summary>
    Service,
    /// <summary>The desktop and its folder windows: the user, browsing.</summary>
    Explorer,
    /// <summary>Another program that is part of Windows, such as Notepad.</summary>
    WindowsPart,
    /// <summary>A tool that does what somebody else tells it to: cmd, PowerShell, Python, Node, robocopy.</summary>
    Helper,
    Program,
}

/// <summary>One running program, looked at without a list of all others, so it takes well under a millisecond.</summary>
public sealed record Who(int Pid, long Created, string? Path, int ParentPid, Kind Kind, bool AdminOnly)
{
    public string Name => Path is null ? "a program that already ended" : Pid <= 4 ? "Windows" : System.IO.Path.GetFileName(Path);
    public (int, long) Key => (Pid, Created);

    static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    static readonly HashSet<string> Shells = new(["cmd", "powershell", "pwsh", "bash", "sh", "zsh", "fish", "nu"], StringComparer.OrdinalIgnoreCase);
    static readonly HashSet<string> Helpers = new([.. Shells, "powershell_ise", "wscript", "cscript", "mshta", "rundll32", "regsvr32", "robocopy", "xcopy", "tar", "curl", "certutil", "esentutl", "forfiles",
        "findstr", "find", "more", "sort", "fc", "comp", "print", "expand", "makecab", "msbuild", "installutil", "wmic", "bitsadmin", "ftp", "scp", "sftp", "ssh", "openfiles", "dllhost-run", "regasm", "regsvcs", "applaunch",
        "python", "pythonw", "python3", "py", "pyw", "node", "bun", "deno", "java", "javaw", "ruby", "perl", "php", "lua", "git", "dotnet", "wsl", "conhost"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Tools that only copy, pack or search files, and cannot be made to run anything else.</summary>
    static readonly HashSet<string> FileTools = new(["robocopy", "xcopy", "tar", "findstr", "find", "grep", "cp", "ls", "gzip", "zip"], StringComparer.OrdinalIgnoreCase);

    static readonly ConcurrentDictionary<(int, long), Who> _known = new();

    public static Who Look(int pid, string? pathFromWindows = null)
    {
        using var h = Native.OpenProcess(Native.ProcessQueryLimited, false, pid);
        long created = h.IsInvalid ? 0 : Native.CreatedAt(h);
        if (created != 0 && _known.TryGetValue((pid, created), out var known)) return known;
        string? path = (h.IsInvalid ? null : Native.ImagePath(h)) ?? (pathFromWindows is null or "UNKNOWN" ? null : Native.DosPath(pathFromWindows));
        int session = Native.SessionOf(pid);
        bool adminOnly = path != null && Native.AdminOnlyPlace(path);
        var who = new Who(pid, created, path, h.IsInvalid ? 0 : Native.ParentOf(h), KindOf(pid, path, session, adminOnly, !h.IsInvalid && Native.IsProtectedAntivirus(h)), adminOnly);
        if (created != 0) { if (_known.Count > 2000) _known.Clear(); _known[who.Key] = who; }
        return who;
    }

    internal static Kind KindOf(int pid, string? path, int session, bool adminOnly, bool protectedAntivirus)
    {
        if (pid is > 0 and <= 4) return Kind.Service; // Windows itself. It opens files again after others have used them, and does not say in which session it runs
        if (protectedAntivirus) return Kind.Security;
        if (session == 0) return Kind.Service; // a normal program cannot get there
        if (path is null) return Kind.Unknown;
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        if (Helpers.Contains(name) || path.Contains(@"\usr\bin\", StringComparison.OrdinalIgnoreCase)) return Kind.Helper;
        // The name alone proves nothing: malware likes to call itself explorer.exe or svchost.exe.
        if (!adminOnly || !Native.Inside(path, Windows)) return Kind.Program;
        return path.Equals(System.IO.Path.Combine(Windows, "explorer.exe"), StringComparison.OrdinalIgnoreCase) ? Kind.Explorer : Kind.WindowsPart;
    }

    /// <summary>The program that started this one, or null when that is no longer running. A parent must be older than its child; otherwise the number was reused.</summary>
    public Who? Parent()
    {
        if (ParentPid <= 4 || Created == 0) return null;
        var p = Look(ParentPid);
        return p.Created != 0 && p.Created <= Created ? p : null;
    }

    /// <summary>One of those, from a place only an administrator can change. A program that merely calls itself robocopy is not.</summary>
    public bool IsFileTool => Kind == Kind.Helper && AdminOnly && FileTools.Contains(System.IO.Path.GetFileNameWithoutExtension(Path!));
    public bool IsShell => Path != null && Shells.Contains(System.IO.Path.GetFileNameWithoutExtension(Path));
    public bool IsScriptEngine => Kind == Kind.Helper && Path != null && System.IO.Path.GetFileNameWithoutExtension(Path).ToLowerInvariant() is "python" or "pythonw" or "python3" or "node" or "bun" or "deno" or "java" or "javaw" or "powershell" or "pwsh" or "wscript" or "cscript" or "mshta" or "ruby" or "perl" or "php" or "rundll32" or "regsvr32";

    /// <summary>
    /// A helper only does what it was told, so look at who told it. Returns the program to hold responsible:
    /// this one, or the one that started it. Copies of the same program count as one.
    /// </summary>
    public Who Responsible(IReadOnlySet<(int, long)> neverAbove)
    {
        var me = this;
        for (int i = 0; i < 16; i++)
        {
            var up = me.Parent();
            if (up is null || neverAbove.Contains(up.Key) || up.Kind is Kind.Explorer or Kind.Service or Kind.Security or Kind.WindowsPart or Kind.Unknown) return me;
            if (up.Path != null && up.Path.Equals(me.Path, StringComparison.OrdinalIgnoreCase)) { me = up; continue; }
            if (me.Kind != Kind.Helper) return me;
            if (up.Kind == Kind.Helper)
            {
                // The window the user types in is not to blame for what is typed.
                if (up.IsShell && up.Parent() is not { Kind: Kind.Helper or Kind.Program } above) return me;
                me = up; continue;
            }
            // A signed or installed program above a helper is usually a terminal or an editor. Blame the helper alone.
            return up.AdminOnly || Native.Signed(up.Path!) ? me : up;
        }
        return me;
    }

    /// <summary>Was this started by the given program, directly or through others?</summary>
    public bool StartedBy(int pid)
    {
        var p = Parent();
        for (int i = 0; i < 32 && p != null; i++) { if (p.Pid == pid) return true; p = p.Parent(); }
        return false;
    }

    public static HashSet<(int, long)> SelfAndAbove()
    {
        var set = new HashSet<(int, long)>();
        for (Who? p = Look(Environment.ProcessId); p != null && set.Count < 32; p = p.Parent()) set.Add(p.Key);
        return set;
    }
}
