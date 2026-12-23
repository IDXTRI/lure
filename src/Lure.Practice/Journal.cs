using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace Lure.Practice;

/// <summary>
/// The thief's own notes: which file it finished reading, and when. Kept in shared memory, so writing takes almost no time
/// and nothing is lost when the thief is paused. The scores count from these notes, not from what LURE says.
/// </summary>
public sealed unsafe class Journal : IDisposable
{
    const int Slot = 512, Slots = 4000;
    readonly MemoryMappedFile _file; readonly MemoryMappedViewAccessor _view; readonly byte* _p;
    public sealed record Line(long Ticks, string Name);

    public Journal(string path, bool fresh)
    {
        if (fresh) File.Delete(path);
        _file = MemoryMappedFile.CreateFromFile(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete), null, (long)Slot * Slots, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, false);
        _view = _file.CreateViewAccessor();
        _view.SafeMemoryMappedViewHandle.AcquirePointer(ref _p);
    }

    public void Start() => Volatile.Write(ref *(long*)(_p + 8), Stopwatch.GetTimestamp());
    public void Finish() => Volatile.Write(ref *(long*)(_p + 16), Stopwatch.GetTimestamp());
    public long Started => Volatile.Read(ref *(long*)(_p + 8));
    public long Finished => Volatile.Read(ref *(long*)(_p + 16));

    public void Add(string name)
    {
        int i = Interlocked.Increment(ref *(int*)_p);
        if (i >= Slots) return;
        byte* s = _p + (long)i * Slot;
        *(int*)(s + 8) = Encoding.UTF8.GetBytes(name, new Span<byte>(s + 12, Slot - 12));
        Volatile.Write(ref *(long*)s, Stopwatch.GetTimestamp());
    }

    public List<Line> Lines()
    {
        var list = new List<Line>();
        for (int i = 1; i <= Math.Min(Volatile.Read(ref *(int*)_p), Slots - 1); i++)
        {
            byte* s = _p + (long)i * Slot; long t = Volatile.Read(ref *(long*)s);
            if (t != 0) list.Add(new(t, Encoding.UTF8.GetString(s + 12, *(int*)(s + 8))));
        }
        return list;
    }

    public void Dispose() { _view.SafeMemoryMappedViewHandle.ReleasePointer(); _view.Dispose(); _file.Dispose(); }
}
