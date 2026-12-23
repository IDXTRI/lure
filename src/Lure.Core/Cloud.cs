using System.Runtime.InteropServices;

namespace Lure;

/// <summary>
/// The Windows Cloud Files calls that programs like OneDrive use for their folders. LURE uses them only for its own fake
/// files. For such a file Windows tells the owner which program opened it, by number and by path. No admin rights, and no driver of our own.
/// </summary>
static unsafe class Cloud
{
    const int OpenDone = 5, End = -1;

    [StructLayout(LayoutKind.Sequential)] public struct ProcessInfo { public uint Size, Pid; public char* Image, Package, App, CommandLine; public uint Session; }
    [StructLayout(LayoutKind.Sequential)]
    public struct CallInfo
    {
        public uint Size; public long Connection; public nint Context; public char* VolumeGuid, VolumeDos; public uint VolumeSerial;
        public long RootId; public void* RootIdentity; public uint RootIdentityLength; public long FileId, FileSize; public void* Identity; public uint IdentityLength;
        public char* Path; public long Transfer; public byte Priority; public nint Correlation; public ProcessInfo* Process; public long Request;
    }
    [StructLayout(LayoutKind.Sequential)] struct Callback { public int Type; public delegate* unmanaged[Stdcall]<CallInfo*, void*, void> Call; }
    [StructLayout(LayoutKind.Sequential)] struct Registration { public uint Size; public char* Name, Version; public void* RootIdentity; public uint RootIdentityLength; public void* FileIdentity; public uint FileIdentityLength; public Guid Provider; }
    [StructLayout(LayoutKind.Sequential)] struct Policies { public uint Size; public ushort Hydration, HydrationModifier, Population, PopulationModifier; public uint InSync, HardLink, Management; }

    [DllImport("cldapi", CharSet = CharSet.Unicode)] static extern int CfRegisterSyncRoot(string path, Registration* r, Policies* p, uint flags);
    [DllImport("cldapi", CharSet = CharSet.Unicode)] static extern int CfUnregisterSyncRoot(string path);
    [DllImport("cldapi", CharSet = CharSet.Unicode)] static extern int CfConnectSyncRoot(string path, Callback* table, nint context, uint flags, out long key);
    [DllImport("cldapi")] static extern int CfDisconnectSyncRoot(long key);
    [DllImport("cldapi")] static extern int CfConvertToPlaceholder(nint file, void* id, uint idLength, uint flags, nint usn, nint ov);

    static void Check(int hr, string what) { if (hr < 0) throw new IOException($"Windows refused to {what} (0x{hr:X8}).", hr); }

    static readonly Guid Provider = new("5a1c2f0e-6c1e-4f57-9a35-3f0b8f1f6a10");

    /// <summary>Tells Windows that LURE looks after this folder. Lasts until <see cref="Unregister"/>, also across restarts.</summary>
    public static void Register(string dir)
    {
        fixed (char* name = "LURE", version = "1")
        {
            int id = 1;
            var r = new Registration { Size = (uint)sizeof(Registration), Name = name, Version = version, RootIdentity = &id, RootIdentityLength = 4, Provider = Provider };
            // Population "always full": the list of files is complete, so Windows never asks for it.
            var p = new Policies { Size = (uint)sizeof(Policies), Hydration = 2, Population = 3, HardLink = 1 };
            Check(CfRegisterSyncRoot(dir, &r, &p, 1 | 2 | 4), "look after the fake folder");
        }
    }

    public static bool Unregister(string dir) => CfUnregisterSyncRoot(dir) >= 0;

    public static long Connect(string dir, delegate* unmanaged[Stdcall]<CallInfo*, void*, void> opened, nint context)
    {
        var t = stackalloc Callback[2];
        t[0] = new() { Type = OpenDone, Call = opened };
        t[1] = new() { Type = End };
        Check(CfConnectSyncRoot(dir, t, context, 2 | 4, out long key), "listen at the fake folder"); // which program, and the full path
        return key;
    }
    public static void Disconnect(long key) => CfDisconnectSyncRoot(key);

    /// <summary>Puts an ordinary, complete file under LURE's care. It stays readable for everybody, also when LURE is not running.</summary>
    public static bool Convert(string path)
    {
        using var h = Native.CreateFileW(path, 0x40000000 | Native.FileReadAttributes, 7, 0, 3, Native.FlagOpenLink, 0);
        int id = 1;
        return !h.IsInvalid && CfConvertToPlaceholder(h.DangerousGetHandle(), &id, 4, 1, 0, 0) >= 0;
    }
}
