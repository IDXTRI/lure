using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Lure;

public enum State { Running, Paused, LetGo }

/// <summary>What LURE knows about one program that opened its files.</summary>
public sealed class Visitor(int id, Who who, Who reader)
{
    public int Id => id;
    public Who Who => who;
    /// <summary>The tool that did the reading, when that is not the responsible program itself.</summary>
    public Who Reader => reader;
    public DateTime At { get; } = DateTime.Now;
    public Verdict Verdict { get; internal set; } = new(Level.None, false, "");
    public State State { get; internal set; }
    public string? NotPaused { get; internal set; }
    public string? StartedBy { get; internal set; }
    internal readonly HashSet<string> Secrets = new(StringComparer.OrdinalIgnoreCase), Ordinary = new(StringComparer.OrdinalIgnoreCase), Titles = [];
    internal readonly HashSet<After> Hoped = [];
    internal Paused? Hold;
    internal bool Waiting;
    /// <summary>For measuring: Stopwatch times of the first fake secret, the first alarm and the pause.</summary>
    public long FirstSecret { get; internal set; }
    public long ToldAt { get; internal set; }
    public long PausedAt { get; internal set; }
    public int SecretsAtPause { get; internal set; }
    public string KnownWhenTold { get; internal set; } = "";
}

public sealed record Card(int Id, DateTime At, Level Level, State State, string Program, string? Place, int Pid, string? ReadWith, string? StartedBy, string Why, string? NotPaused, string[] Titles, After[] Hoped, int Files, double? MsToPause);

/// <summary>Listens at the fake files. For each visit: who is it, what has it opened so far, what does that mean, and pause it if that is allowed.</summary>
public sealed unsafe class Watch : IDisposable
{
    sealed class Bell(Watch owner, Nest.Placed folder, string full)
    {
        public Watch Owner => owner; public Nest.Placed Folder => folder;
        public readonly Dictionary<string, Nest.Item> Files = folder.Files.ToDictionary(f => Path.Combine(full, f.Name)[2..], StringComparer.OrdinalIgnoreCase);
        public GCHandle Self; public long Key, Rang;
    }

    readonly List<Bell> _bells = [];
    readonly Brake _brake;
    readonly HashSet<(int, long)> _mine = Who.SelfAndAbove();
    readonly Dictionary<(int, long), Visitor> _visitors = [];
    readonly HashSet<(int, long)> _fine = [];
    readonly Lock _gate = new();
    readonly TimeSpan _patience;
    int _next; // never set back: Windows can be a visitor during the rehearsal already, and two visitors with one number means letting the wrong one go
    internal int LastNumber { get { lock (_gate) return _next; } }
    /// <summary>Raised when a program gets a new or a more serious verdict.</summary>
    public event Action<Visitor>? Noticed;
    public int Openings;
    public Nest Nest { get; }

    /// <param name="patience">How long to wait before pausing, to see whether the program also opens ordinary files.</param>
    public Watch(Nest nest, Brake brake, TimeSpan patience = default)
    {
        Nest = nest; _brake = brake; _patience = patience;
        Brake.LetGoFrom(PausedList);
        Native.Signed(Environment.ProcessPath!);
        foreach (var f in nest.Folders)
        {
            var b = new Bell(this, f, nest.Full(f));
            b.Self = GCHandle.Alloc(b);
            _bells.Add(b);
            b.Key = Cloud.Connect(nest.Full(f), &Opened, GCHandle.ToIntPtr(b.Self));
        }
        Ring(times: 3);
    }

    /// <summary>The argument that makes any LURE program act as the bell ringer: "ring COUNT FILE...".</summary>
    public const string RingWord = "ring-the-bells";
    /// <summary>The program to start for that: this one, unless told otherwise.</summary>
    public static string Ringer { get; set; } = Environment.ProcessPath!;
    /// <summary>Call this first in Main. A small copy of this program opens LURE's own fake files a few times and ends.</summary>
    public static bool RangBells(string[] args)
    {
        if (args is not [RingWord, var count, .. var files]) return false;
        for (int i = int.Parse(count); i > 0; i--)
            foreach (var f in files)
                try { using var h = File.OpenHandle(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return true;
    }

    /// <summary>
    /// Lets a small copy of LURE open the fake files, and counts which folders Windows reports. (Windows does not report LURE's own openings.)
    /// This shows that every folder is really being listened to. The copy is also paused and let go like a real thief, when pausing is on.
    /// That gets the whole path ready: without it the first visitor, the only one that matters, took ten times longer to stop.
    /// </summary>
    public int Ring(int times = 1)
    {
        long before = Stopwatch.GetTimestamp();
        var info = new ProcessStartInfo(Ringer) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var a in new[] { RingWord, times.ToString() }.Concat(_bells.Select(b => Path.Combine(Nest.Full(b.Folder), (b.Folder.Files.FirstOrDefault(f => f.Hoped != After.Nothing) ?? b.Folder.Files[0]).Name)))) info.ArgumentList.Add(a);
        lock (_ringer)
        {
            using var p = Process.Start(info)!;
            Volatile.Write(ref _ringer.Value, p.Id);
            p.WaitForExit(5000);
            Thread.Sleep(50); // the last reports arrive just after the copy has ended
            Volatile.Write(ref _ringer.Value, 0);
        }
        return Listening = _bells.Count(b => Volatile.Read(ref b.Rang) >= before);
    }
    readonly StrongBox<int> _ringer = new();

    /// <summary>How many folders answered at the last check, out of <see cref="Folders"/>.</summary>
    public int Listening { get; private set; }
    public int Folders => _bells.Count;

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    static void Opened(Cloud.CallInfo* call, void* _) => Handle(call);

    static void Handle(Cloud.CallInfo* call)
    {
        long now = Stopwatch.GetTimestamp();
        try
        {
            int pid = call->Process == null ? 0 : (int)call->Process->Pid;
            if (pid == 0 || pid == Environment.ProcessId || GCHandle.FromIntPtr(call->Context).Target is not Bell bell) return;
            string path = new(call->Path);
            bool own = pid == Volatile.Read(ref bell.Owner._ringer.Value);
            if (bell.Files.TryGetValue(path, out var file)) bell.Owner.Visit(bell.Folder, file, pid, call->Process->Image == null ? null : new string(call->Process->Image), now, rehearsal: own);
            if (own) Volatile.Write(ref bell.Rang, now);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or UnauthorizedAccessException) { Trace.WriteLine(e); } // must not cross into Windows
    }

    void Visit(Nest.Placed folder, Nest.Item file, int pid, string? image, long now, bool rehearsal = false)
    {
        if (!rehearsal) Interlocked.Increment(ref Openings);
        var reader = Who.Look(pid, image);
        var who = reader.Responsible(_mine);
        Visitor v;
        lock (_gate)
        {
            if (!_visitors.TryGetValue(who.Key, out v!)) _visitors[who.Key] = v = new Visitor(++_next, who, reader);
            string id = folder.Folder + "|" + file.Name;
            if (file.Hoped != After.Nothing) { if (v.Secrets.Add(id) && v.FirstSecret == 0) v.FirstSecret = now; v.Hoped.Add(file.Hoped); v.Titles.Add(folder.Title); }
            else if (folder.Ordinary) v.Ordinary.Add(id);
            if (v.State != State.Running || _fine.Contains(who.Key)) return;
        }
        // With many threads a secret can be opened a moment before the ordinary files next door, so a copy or search tool gets a second look.
        // When another program started the tool, "who" is that program, and it is judged at once.
        // Never wait right here: this thread belongs to Windows, and it brings the news that is being waited for.
        var wait = who.IsFileTool && _patience < SecondLook ? SecondLook : _patience;
        if (wait > TimeSpan.Zero && !rehearsal)
        {
            lock (_gate)
                if (v.Secrets.Count > 0 && v.Ordinary.Count < Judge.GoingThroughEverything && v.ToldAt == 0)
                {
                    if (!v.Waiting) { v.Waiting = true; Task.Delay(wait).ContinueWith(_ => Settle(v, reader, false), TaskScheduler.Default); }
                    return;
                }
        }
        Settle(v, reader, rehearsal);
    }

    /// <summary>Judges what is known about this visitor now, and acts on it.</summary>
    void Settle(Visitor v, Who reader, bool rehearsal)
    {
        var who = v.Who; Verdict verdict; bool news;
        lock (_gate)
        {
            if (v.State != State.Running || _closed) return;
            verdict = Judge.Decide(new(who.Kind, who.AdminOnly, who.IsScriptEngine || reader.IsScriptEngine, v.Secrets.Count, v.Ordinary.Count, () => who.AdminOnly || who.Path != null && Native.Signed(who.Path), who.IsFileTool));
            news = verdict.Level > v.Verdict.Level || verdict.Level != Level.None && v.Verdict.Level == Level.None;
            // Once alarmed, stay alarmed: reading ordinary files afterwards does not make up for it.
            if (verdict.Level >= v.Verdict.Level) v.Verdict = verdict;
            if (verdict.Level == Level.Alarm && v.ToldAt == 0) v.ToldAt = Stopwatch.GetTimestamp();
            if (verdict.Level >= Level.Ask && v.KnownWhenTold == "") v.KnownWhenTold = $"{v.Secrets.Count} secret and {v.Ordinary.Count} ordinary files, {(Stopwatch.GetTimestamp() - v.FirstSecret) * 1000 / Stopwatch.Frequency} ms after the first secret";
            if (verdict is { Level: Level.Alarm, MayPause: true }) TryPause(v);
        }
        if (rehearsal) lock (_gate) { v.Hold?.Resume(); v.Hold?.Dispose(); _visitors.Remove(who.Key); return; }
        if (v.State == State.Paused) WriteDown();
        if (news) { v.StartedBy ??= who.Parent()?.Name; Noticed?.Invoke(v); }
    }

    static readonly TimeSpan SecondLook = TimeSpan.FromMilliseconds(250);

    void TryPause(Visitor v)
    {
        var (hold, problem) = _brake.Pause(v.Who, () => { v.PausedAt = Stopwatch.GetTimestamp(); v.SecretsAtPause = v.Secrets.Count; });
        v.NotPaused = problem;
        if (hold is null) return;
        v.Hold = hold; v.State = State.Paused;
    }

    string PausedList => Nest.BookPath + ".paused";
    void WriteDown()
    {
        lock (_gate)
        {
            var now = _visitors.Values.Where(v => v.State == State.Paused).SelectMany(v => v.Hold!.Programs).Select(p => $"{p.Pid} {p.Created}").ToList();
            // The list only helps after a crash. When it cannot be written, the user must still hear about the paused program.
            try { if (now.Count > 0) File.WriteAllLines(PausedList, now); else File.Delete(PausedList); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.WriteLine(e); }
        }
    }

    public IReadOnlyList<Visitor> Visitors { get { lock (_gate) return [.. _visitors.Values.Where(v => v.Verdict.Level != Level.None)]; } }

    public List<Card> Cards()
    {
        lock (_gate) return [.. _visitors.Values.Where(v => v.Verdict.Level != Level.None).OrderByDescending(v => v.Id).Take(50).Select(v => new Card(v.Id, v.At, v.Verdict.Level, v.State, v.Who.Name, v.Who.Path is null ? null : Path.GetDirectoryName(v.Who.Path), v.Who.Pid,
            v.Reader.Key == v.Who.Key || v.Reader.Name == v.Who.Name ? null : v.Reader.Name, v.StartedBy, v.Verdict.Why, v.NotPaused, [.. v.Titles], [.. v.Hoped.Order()], v.Secrets.Count,
            v.PausedAt == 0 ? null : Math.Round((v.PausedAt - v.FirstSecret) * 1000.0 / Stopwatch.Frequency, 1)))];
    }

    /// <summary>The user says this program is fine: let it go on and stop talking about it.</summary>
    public bool LetGo(int id)
    {
        lock (_gate)
        {
            if (_visitors.Values.FirstOrDefault(v => v.Id == id) is not { } v) return false;
            v.Hold?.Resume(); v.State = State.LetGo; _fine.Add(v.Who.Key);
            WriteDown();
            return true;
        }
    }

    /// <summary>Lets every paused program go on. Also runs when LURE closes, so nothing stays frozen behind the user's back.</summary>
    public void LetAllGo()
    {
        lock (_gate)
        {
            foreach (var v in _visitors.Values) if (v.State == State.Paused) { v.Hold!.Resume(); v.State = State.LetGo; }
            WriteDown();
        }
    }

    bool _closed;
    public void Dispose()
    {
        lock (_gate) _closed = true; // a second look that comes later must not pause anybody any more
        foreach (var b in _bells) { if (b.Key != 0) Cloud.Disconnect(b.Key); if (b.Self.IsAllocated) b.Self.Free(); }
        LetAllGo();
    }
}
