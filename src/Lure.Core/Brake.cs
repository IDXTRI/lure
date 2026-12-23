using Microsoft.Win32.SafeHandles;

namespace Lure;

/// <summary>Programs that are standing still. The handles are kept, so a pid can never point at something else later.</summary>
public sealed class Paused(List<(Who Who, SafeProcessHandle Handle)> held) : IDisposable
{
    public IReadOnlyList<Who> Programs => [.. held.Select(h => h.Who)];
    public bool Resumed { get; private set; }
    public void Resume() { lock (held) { if (Resumed) return; foreach (var (_, h) in held) Native.NtResumeProcess(h); Resumed = true; } }
    public void Dispose() { foreach (var (_, h) in held) h.Dispose(); }
}

/// <summary>Decides which programs may be paused at all, and pauses them. It cannot end a program: there is no code for that.</summary>
public sealed class Brake(Func<Who, bool> mayPause)
{
    /// <summary>Only tell. This is the default.</summary>
    public static Brake TellOnly => new(_ => false);
    /// <summary>Only programs started by the given one. Used by the demo, the measurements and every test.</summary>
    public static Brake OnlyStartedBy(int pid) => new(w => w.StartedBy(pid));
    public static Brake OrdinaryPrograms => new(_ => true);

    static readonly HashSet<(int, long)> Mine = Who.SelfAndAbove();

    /// <summary>Null when pausing is allowed, otherwise the reason it is not.</summary>
    public string? WhyNot(Who w)
    {
        if (w.Pid <= 4 || w.Kind is Kind.Service or Kind.Explorer or Kind.WindowsPart) return "it is part of Windows";
        if (w.Kind == Kind.Security) return "it is your antivirus";
        if (w.Kind == Kind.Unknown || w.Created == 0) return "it had already ended";
        if (Mine.Contains(w.Key)) return "LURE was started from it";
        return mayPause(w) ? null : "pausing is off";
    }

    /// <summary>Pauses a program and everything it started.</summary>
    /// <param name="stopped">Called the moment the first one stands still; looking for its copies takes a little longer.</param>
    public (Paused? Paused, string? Problem) Pause(Who first, Action? stopped = null)
    {
        if (WhyNot(first) is { } why) return (null, why);
        var held = new List<(Who, SafeProcessHandle)>();
        if (Stop(first) is { } h) held.Add((first, h)); else return (null, "Windows refused, or it had already ended");
        stopped?.Invoke();
        // It can start more copies while we look, but not after it stands still. So look until nothing new turns up.
        for (bool more = true; more;)
        {
            more = false;
            foreach (var p in Native.Processes().Values)
            {
                if (held.Any(x => x.Item1.Pid == p.Pid) || !held.Any(x => x.Item1.Pid == p.ParentPid && x.Item1.Created <= p.Created)) continue;
                var w = Who.Look(p.Pid);
                if (w.Created != p.Created || w.Kind is not (Kind.Helper or Kind.Program) || w.Name.Equals("conhost.exe", StringComparison.OrdinalIgnoreCase) || Mine.Contains(w.Key)) continue;
                if (Stop(w) is { } c) { held.Add((w, c)); more = true; }
            }
        }
        return (new Paused(held), null);
    }

    /// <summary>
    /// If LURE itself is closed by force, a paused program would stay frozen. So LURE writes down what it paused,
    /// and lets it go the next time it starts. Pid and start time must both fit, so it can never be another program.
    /// </summary>
    public static int LetGoFrom(string list)
    {
        if (!File.Exists(list)) return 0;
        int n = 0;
        foreach (var line in File.ReadAllLines(list))
        {
            if (line.Split(' ') is not [var pid, var created] || !int.TryParse(pid, out int id) || !long.TryParse(created, out long at)) continue;
            using var h = Native.OpenProcess(Native.ProcessSuspendResume | Native.ProcessQueryLimited, false, id);
            if (!h.IsInvalid && Native.CreatedAt(h) == at && Native.NtResumeProcess(h) == 0) n++;
        }
        File.Delete(list);
        return n;
    }

    static SafeProcessHandle? Stop(Who w)
    {
        var h = Native.OpenProcess(Native.ProcessSuspendResume | Native.ProcessQueryLimited, false, w.Pid);
        if (!h.IsInvalid && Native.CreatedAt(h) == w.Created && !(Native.IsProcessCritical(h, out bool critical) && critical) && Native.NtSuspendProcess(h) == 0) return h;
        h.Dispose(); return null;
    }
}
