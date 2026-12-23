using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lure.Practice;

public enum Order { Listed, Reversed, Random, ByName, Newest, Oldest, Smallest, Biggest }
public enum How
{
    /// <summary>Opens and reads the file itself.</summary>
    Read,
    /// <summary>Maps the file into memory.</summary>
    Map,
    /// <summary>Starts "cmd /c type FILE" for every file and throws the output away.</summary>
    Cmd,
    /// <summary>Lets one PowerShell read all files.</summary>
    PowerShell,
    /// <summary>Starts a new copy of itself for every file.</summary>
    Copies,
}

public sealed record Skip(bool OnlineOnly = false, bool Links = false, int SmallerThan = 0, int BiggerThan = 0, int OlderThanDays = 0, string[]? NamesWith = null);

/// <summary>How a practice thief behaves. It is only a description; <see cref="Thief"/> carries it out inside the practice home.</summary>
/// <param name="Find">Patterns inside the home folder. * is part of one name, ** is any number of folders.</param>
/// <param name="Bytes">How much of each file to read. 0 is all of it.</param>
/// <param name="StopAfter">Give up after this many files. 0 is never.</param>
public sealed record Plan(string Name, string About, string[] Find, Order Order = Order.Listed, int Threads = 1, int DelayMs = 0, How How = How.Read, int Bytes = 0, int StopAfter = 0, Skip? Skip = null)
{
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() }, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    /// <summary>The plans in one of the two sets: "known" was used while building LURE, "aside" only afterwards.</summary>
    public static Plan[] Load(string set)
    {
        using var s = typeof(Plan).Assembly.GetManifestResourceStream(set + ".json") ?? throw new RefusedException($"There is no set of plans called {set}.");
        return JsonSerializer.Deserialize<Plan[]>(s, Json)!;
    }
    public static Plan Get(string name) => Load("known").Concat(Load("aside")).FirstOrDefault(p => p.Name == name) ?? throw new RefusedException($"There is no plan called {name}.");
}
